# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T-5 runner. See docs/atmosphere/1t5-ice-sheets.md. Use --check for structure without scores."""
import json
from pathlib import Path
import subprocess
import sys

import numpy as np

from . import ice_1t5 as rule, run_1c as c, run_1t as t, run_1t4 as four
from .run_1m import _write_csv

p, DAYS = t.p, (5, 20, 35, 50)
OUT = Path(".local/atmosphere/1t5")
MAX_ICE_MS = 15.


def names():
    return [o.name for o in rule.OPTIONS]


def winds(grid, states, ice=None):
    high = {d: rule.apply_high_ground(grid, s, rule.E5) for d, s in states.items()}
    return dict(O3=states, e5=high,
                **{o.name: {d: rule.apply(grid, s, o, ice) for d, s in states.items()} for o in rule.OPTIONS})


def vectors(states, scale):
    return np.array([[states[d].surface.u * scale, states[d].surface.v * scale] for d in DAYS])


def score(wind, ref, mask, area, ks=range(4)):
    ks = list(ks)
    x, y, w = wind[ks][:, :, mask], ref[ks][:, :, mask], area[mask]
    sx, sy = np.hypot(x[:, 0], x[:, 1]), np.hypot(y[:, 0], y[:, 1])
    angle = np.degrees(np.abs(np.angle((x[:, 0] + 1j * x[:, 1]) * np.conj(y[:, 0] + 1j * y[:, 1]))))
    ww = np.broadcast_to(w, sx.shape)
    moving = sy >= 1
    clear = moving & (sx >= .3)
    share = lambda b: float(ww[moving & b].sum() / ww[moving].sum())
    ms = lambda q: float(np.average((q**2).sum(1), weights=ww))
    return dict(cells=int(mask.sum()), moving=int(moving.sum()),
                similarity=float((w * (x * y).sum(1)).sum() / np.sqrt((w * (x**2).sum(1)).sum() * (w * (y**2).sum(1)).sum())),
                within45=share(clear & (angle <= 45)), opposed=share(clear & (angle > 90)),
                median=c.weighted_median(angle[clear], ww[clear]), rmse=ms(x - y)**.5, calm_rmse=ms(y)**.5,
                speed=float(np.average(sx, weights=ww)), ref_speed=float(np.average(sy, weights=ww)),
                speed_within2=share((sx > .5 * sy) & (sx < 2 * sy)))


def interval(base, new, ref, mask, area, lat, lon, draws=2000):
    """Block interval for the similarity gain. Blocks are 10 degrees of latitude by 30 of longitude."""
    _, ids = np.unique((np.floor(lat / 10) * 100 + np.floor(lon / 30))[mask], return_inverse=True)
    dot = lambda a, b: np.bincount(ids, area[mask] * (a * b).sum((0, 1))[mask])
    pick = np.random.default_rng(13).multinomial(ids.max() + 1, np.full(ids.max() + 1, 1 / (ids.max() + 1)), draws)
    sim = lambda a: (pick @ dot(a, ref)) / np.sqrt((pick @ dot(a, a)) * (pick @ dot(ref, ref)))
    return [float(q) for q in np.percentile(sim(new) - sim(base), (2.5, 97.5))]


def generated(scale):
    rows = []
    for path in map(Path, p.DEV_WORLDS):
        p._guard_not_reserved(path)
        world, _ = p.read_planetsmith_tsv(path)
        g = p.prepare_grid(world, p.CFG)
        annual = p.annual_mean(g)
        states = t.fields({d: (g, annual) for d in DAYS})["off"]
        ice, lat = rule.ice_weight(g), np.broadcast_to(g.lat_centers[:, None], g.land_frac.shape)
        area = np.cos(np.radians(lat))
        for name, st in winds(g, states).items():
            w = vectors(st, scale)
            if not np.isfinite(w).all():
                raise ValueError(f"Non-finite wind in {path.name}")
            speed = np.hypot(w[:, 0], w[:, 1])
            for label, m in {"all ice": ice > .5, "ice below 1000 m": (ice > .5) & (g.land_elev_m < 1000),
                             "ice from 1000 m": (ice > .5) & (g.land_elev_m >= 1000),
                             "outside 60 degrees": (ice > .5) & (np.abs(lat) < 60)}.items():
                if m.any():
                    rows.append(dict(world=path.stem.removeprefix("full-local-weather-"), candidate=name, sample=label,
                                     cells=int(m.sum()), ground_m=float(np.median(g.land_elev_m[m])),
                                     mean_ms=float(np.average(speed[:, m], weights=np.broadcast_to(area[m], speed[:, m].shape))),
                                     winter_ms=float(np.average(np.where(lat > 0, speed[3], speed[1])[m], weights=area[m])),
                                     p95_ms=float(np.percentile(speed[:, m], 95)), max_ms=float(speed[:, m].max())))
    return rows


def main(check=False):
    if (OUT / "results.json").exists():
        raise FileExistsError(OUT / "results.json")
    scale = json.loads((t.OUT / "results.json").read_text())["common_scales"]["surface"]
    world, cache, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area, land, ice = np.cos(np.radians(lat)), grid.land_frac > .5, rule.ice_weight(grid)
    states = winds(grid, t.fields(inputs[t.PRIMARY])["off"])
    w = {n: vectors(s, scale) for n, s in states.items()}
    for name in names():
        if not np.array_equal(w[name][:, :, ice == 0], w["e5"][:, :, ice == 0]):
            raise ValueError(f"{name} changed cells without ice")
        if not np.array_equal(w[name][:, :, grid.land_frac == 0], w["O3"][:, :, grid.land_frac == 0]):
            raise ValueError(f"{name} changed open ocean")
    if check:
        print("Structure passed. Earth cells with ice weight:", int((ice > 0).sum()),
              "of which between 60S and 60N:", int(((ice > 0) & (np.abs(lat) < 60)).sum()))
        return

    fields = p.reference_fields(ref, grid)
    truth = np.array([[fields[d]["u10"], fields[d]["v10"]] for d in DAYS])
    greenland = land & (lat > 59) & (lon > -75) & (lon < -10)
    samples = {"Antarctica": land & (lat < -60), "Greenland": greenland, "other land": land & (lat >= -60) & ~greenland,
               "world": np.ones_like(land)}
    rows = [dict(sample=s, candidate=n, day=label, **score(x, truth, m, area, ks))
            for s, m in samples.items() for n, x in w.items()
            for label, ks in (("all", range(4)), *((str(d), [k]) for k, d in enumerate(DAYS)))]
    at = {(r["sample"], r["candidate"], r["day"]): r for r in rows}
    dev = generated(scale)

    # Observed-temperature grids hold a single date, so they use the ice found from the seasonal input.
    def adapter(option):
        def run(g, s):
            single = np.array_equal(g.t_sl_land_winter, g.t_sl_land_summer)
            return rule.apply(g, s, option, ice if single else None)
        return run

    exact, _, caps, tables = four.run_inherited({o.name: adapter(o) for o in rule.OPTIONS})
    verdicts = {}
    for name in names():
        checks, gains = {}, {}
        for s in ("Antarctica", "Greenland"):
            r, o3, e5 = (at[s, n, "all"] for n in (name, "O3", "e5"))
            gains[s] = {b: interval(w[b], w[name], truth, samples[s], area, lat, lon) for b in ("O3", "e5")}
            checks[f"{s} similarity"] = r["similarity"] > max(o3["similarity"], e5["similarity"])
            checks[f"{s} direction"] = all(at[s, name, d]["within45"] >= max(at[s, b, d]["within45"] for b in ("O3", "e5"))
                                           for d in ("all", *map(str, DAYS)))
            checks[f"{s} error"] = r["rmse"] < min(o3["rmse"], e5["rmse"])
            checks[f"{s} strength"] = .5 <= r["speed"] / r["ref_speed"] <= 2
        checks["Antarctica interval"] = all(v[0] > 0 for v in gains["Antarctica"].values())
        checks["inherited"] = exact[name]["passed"]
        checks["generated strength"] = max(r["max_ms"] for r in dev if r["candidate"] == name) <= MAX_ICE_MS
        verdicts[name] = dict(checks=checks, intervals=gains, passed=all(checks.values()),
                              mean_similarity=(at["Antarctica", name, "all"]["similarity"]
                                               + at["Greenland", name, "all"]["similarity"]) / 2)
    passing = [n for n in names() if verdicts[n]["passed"]]
    best = max((verdicts[n]["mean_similarity"] for n in passing), default=None)
    choice = next((n for n in passing if verdicts[n]["mean_similarity"] >= best - .01), None)

    OUT.mkdir(parents=True, exist_ok=True)
    for name, table in dict(earth=rows, generated=dev, inherited_dev=tables["dev"], inherited_jets=tables["jets"]).items():
        _write_csv(OUT / f"{name}.csv", table)
    t.write_json(OUT / "results.json", dict(choice=choice, verdicts=verdicts, caps=caps, inherited=exact))
    here = Path(__file__).parent
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1t5", numpy=np.__version__, inputs=hashes, scale=scale,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        code={n: p.compute_sha256(here / n) for n in ("run_1t5.py", "ice_1t5.py", "mountain_1t4.py", "run_1t4.py", "run_1t.py")},
        outputs={q.name: p.compute_sha256(q) for q in sorted(OUT.iterdir()) if q.is_file()}))
    print("choice:", choice)
    for name, v in verdicts.items():
        print(name, v["passed"], round(v["mean_similarity"], 3), [k for k, ok in v["checks"].items() if not ok])


if __name__ == "__main__":
    main("--check" in sys.argv)
