# SPDX-License-Identifier: GPL-3.0-or-later
"""Run the registered 1R-5b correction round without touching earlier evidence."""
from dataclasses import asdict
import json
from pathlib import Path
import platform
import subprocess

import numpy as np

from . import regional_1r5 as old, regional_1r5b as reg, run_1p as p, run_1r5 as r5
from .monsoon import _ramp
from .run_1m import _write_csv

OUT = Path(".local/atmosphere/1r5b")
P0, P3, T3, M5 = r5.P0, r5.P3, "T3_column", r5.M5
PRIMARY = r5.PRIMARY
# Limits measured against P3 carry this tolerance.
TOLERANCE = 0.01
P3_CAPPED = r5.EXCEPTIONS | {(r5.SEA, "surface", 50), (r5.INDIA, "lower", 50)}
SPEED_RANGE = (0.5, 1.5)
JET_LIMIT = 5.0
SUMMER_SIGN = {20: 1, 50: -1}


def fields(dates, include_m5=False):
    sets = {n: {} for n in (P0, P3, T3, *(c.name for c in reg.LADDER), *((M5,) if include_m5 else ()))}
    for day, (g, annual) in dates.items():
        sets[P0][day] = p.evaluate_date(g, day, p.CFG)
        base = p.p1p.evaluate_1p_date(g, day, p.CFG, p.p1p.LADDER[-1], annual=annual)
        sets[P3][day] = base
        sets[T3][day] = old.apply(g, base, annual, old.LADDER[2])
        for c in reg.LADDER:
            sets[c.name][day] = reg.apply(g, base, annual, c)
        if include_m5:
            sets[M5][day] = p.evaluate_monsoon_date(g, day, p.CFG, p.M5, annual=annual)
    return sets


def monsoon_coast(g, base, annual, day):
    """Summer-tropical ocean within 10 degrees of heated land, on solstice dates."""
    if day not in SUMMER_SIGN:
        return np.zeros_like(g.land_frac, bool)
    lon, lat = np.meshgrid(g.lon_centers, g.lat_centers)
    y = SUMMER_SIGN[day] * lat
    hot = (g.land_frac * _ramp(base.t_sl_c - annual, 0, 5) > 0.5) & (y > 0) & (y < 45)
    if not hot.any():
        return np.zeros_like(hot)
    lo, la = np.radians(lon), np.radians(lat)
    xyz = np.stack([np.cos(la) * np.cos(lo), np.cos(la) * np.sin(lo), np.sin(la)], -1)
    near = (xyz.reshape(-1, 3) @ xyz[hot].T).max(axis=1).reshape(lat.shape) >= np.cos(np.radians(10))
    return near & (y > 0) & (y < 30) & (g.land_frac < 0.1)


def jet(g, base, state, day, scale):
    """Strongest easterly added poleward of the trough, averaged over 30 degrees of longitude, in m/s."""
    y = SUMMER_SIGN[day] * g.lat_centers
    added = (base.lower.u - state.lower.u)[(y >= 28) & (y <= 55)]
    cells = round(30 / g.config.grid_deg)
    mean = sum(np.roll(added, k, axis=1) for k in range(cells)) / cells
    return float(max(mean.max(), 0) * scale)


def development(hashes, scale):
    rows, jets = [], []
    for path in map(Path, p.DEV_WORLDS):
        p._guard_not_reserved(path)
        hashes[str(path)] = p.compute_sha256(path)
        world, _ = p.read_planetsmith_tsv(path)
        g = p.prepare_grid(world, p.CFG)
        annual = p.annual_mean(g)
        states = fields({d: (g, annual) for d in p.SEASONS})
        lon, lat = np.meshgrid(g.lon_centers, g.lat_centers)
        target = p.vec_to_bearing_from(*p.planetsmith_prevailing_wind(
            lon, lat, world.storm_track_north, world.storm_track_south), 0.1)
        ocean, full = g.land_frac < 0.1, np.ones_like(g.land_frac, bool)
        label = path.stem.removeprefix("full-local-weather-")
        for day in p.SEASONS:
            coast = monsoon_coast(g, states[P3][day], annual, day)
            controls = {}
            for name, dates in states.items():
                st = dates[day]
                row = dict(candidate=name, world=label, day=day, excluded_cells=int(coast.sum()), **p.health(g, st))
                for h in p.BELTS:
                    w = getattr(st, h)
                    for key, uv, mask in (("ann", p._annual_wind_layer(dates, h), full),
                                          ("ocn", (w.u, w.v), ocean),
                                          ("away", (w.u, w.v), ocean & ~coast),
                                          ("coast", (w.u, w.v), coast),
                                          ("full", (w.u, w.v), full)):
                        moving = (mask & (np.hypot(*uv) >= p.CFG.calm_threshold)
                                  & (np.abs(lat) >= 5) & (np.abs(lat) <= 75))
                        row[f"{h}_{key}"] = (p._belt_median_masked(*uv, g, target, mask)
                                             if moving.any() else None)
                controls[name] = row
                rows.append(row)
                if day in SUMMER_SIGN:
                    jets.append(dict(candidate=name, world=label, day=day,
                                     added_easterly_ms=jet(g, states[P3][day], st, day, scale)))
            for row in controls.values():
                for h in p.BELTS:
                    for kind in ("ann", "ocn", "away", "coast", "full"):
                        col = f"{h}_{kind}"
                        for ref, suffix in ((P0, "_delta"), (P3, "_vs_p3")):
                            a, b = row[col], controls[ref][col]
                            row[col + suffix] = None if None in (a, b) else a - b
        if label == "11-dev":
            for name, dates in states.items():
                if name == P0:
                    continue
                panels = [p._render_panel(getattr(dates[d], h).speed, g.land_frac, 0, 2.5, p.CMAP_SPEED,
                                          f"{h} | day {d}", "relative", u=getattr(dates[d], h).u,
                                          v=getattr(dates[d], h).v, calm_threshold=p.CFG.calm_threshold,
                                          arrow_ref_speed=1.5)
                          for h in p.BELTS for d in (20, 50)]
                p._compose_grid(panels, 2, f"1R-5b | 11-dev | {name}", "Relative speed and flow",
                                OUT / "maps" / f"{name}_dev.png")
    return rows, jets


def evaluate(name, scores, dev, tables, scales):
    sc = scores[name]
    mine = [r for r in dev if r["candidate"] == name]
    summary = {f"{k}_{h}_max_delta": max(r[f"{h}_{k}_delta"] for r in mine)
               for k in ("ann", "ocn", "away", "full") for h in p.BELTS}
    raw = p._evaluate_gates(name, sc, scores[P0], dev, summary)
    b, fixed, current = [r5.index(scores[n], PRIMARY) for n in (P0, P3, name)]

    failures = []
    for key, before in b.items():
        if before["label"] != "agrees":
            continue
        limit = (fixed[key]["regional_error"] + TOLERANCE if key in P3_CAPPED
                 else before["regional_error"] + 10)
        row = current[key]
        if row["label"] != "agrees" or row["regional_error"] > limit:
            failures.append(dict(**row, p0=before["regional_error"],
                                 p3=fixed[key]["regional_error"], limit=limit))
    tables["regressions"].extend(failures)

    recovered = []
    for key in r5.RECOVERY:
        row, summer = current[key], key[2] == 20
        reference = M5 if summer else P0
        limit = 45 if summer else fixed[key]["regional_error"] + TOLERANCE
        err = row["regional_error"]
        ok = err is not None and err <= limit
        recovered.append(ok)
        tables["recovery"].append(dict(**row, p3=fixed[key]["regional_error"], reference=reference,
            baseline=r5.index(scores[reference], PRIMARY)[key]["regional_error"], limit=limit, passed=ok))

    speeds = []
    for region in (r5.SEA, r5.INDIA):
        for h in ("lower", "upper"):
            row = current[region, h, 20]
            model = row["model_speed"] * scales[h]
            ratio = model / row["ref_speed_ms"]
            speeds.append(SPEED_RANGE[0] <= ratio <= SPEED_RANGE[1])
            tables["speeds"].append(dict(candidate=name, region=region, height=h, model_ms=model,
                era5_ms=row["ref_speed_ms"], ratio=ratio, passed=speeds[-1]))

    reversal = {}
    for region in (r5.SEA, r5.INDIA, r5.WEST, r5.NORTH):
        a, z = [current[region, "surface", d] for d in (20, 50)]
        turn = None if None in (a["model_from"], z["model_from"]) else float(
            p.angular_diff_deg(a["model_from"], z["model_from"]))
        direction = all(r["label"] == "agrees" for r in (a, z) if r["ref_from"] is not None)
        reversal[region] = dict(turn=turn, jja=a["label"], djf=z["label"],
                                passed=turn is not None and turn >= 90 and direction)

    jets = [r["added_easterly_ms"] for r in tables["jets"] if r["candidate"] == name]
    checks = {k: v for k, v in raw["gates"].items() if k not in ("midlat_non_regression", "dev_belts")}
    checks.update(
        annual_belts=max(summary[f"ann_{h}_max_delta"] for h in p.BELTS) <= 10,
        ocean_away_from_monsoon=max(summary[f"away_{h}_max_delta"] for h in p.BELTS) <= 10,
        regional_limits=not failures, regional_rows=all(recovered), speeds=all(speeds),
        false_jet=max(jets) <= JET_LIMIT,
        pressure_limit=all(r["correlation"] >= q["correlation"] - .02
            for r, q in zip(sc["pressure"], scores[P0]["pressure"], strict=True) if r["input"] == PRIMARY),
        south_asia=all(reversal[k]["passed"] and current[k, "lower", 20]["label"] == "agrees"
                       for k in (r5.SEA, r5.INDIA)),
        other_reversals=all(reversal[k]["passed"] for k in (r5.WEST, r5.NORTH)))
    return dict(original_1p=raw, checks=checks, regional_rows=sum(recovered), reversals=reversal,
                max_jet_ms=max(jets), violations=len(failures), passed=all(checks.values()))


def main():
    if OUT.exists():
        raise FileExistsError(OUT)
    manifest = json.loads((r5.OUT / "manifest.json").read_text())
    here = Path(__file__).parent
    for file, digest in manifest["code"].items():
        if p.compute_sha256(here / file) != digest:
            raise ValueError(file)
    scales = json.loads((r5.OUT / "results.json").read_text())["p3_scales"]
    world, fields_1b, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    checks = p.check_reference(*ref)
    grid, inputs, swing = p.build_earth_inputs(world, fields_1b, ref)
    f, obs = p.Frame(grid), p.reference_fields(ref, grid)
    hashes[str(p.Z850)] = p.compute_sha256(p.Z850)
    with np.load(p.Z850) as z:
        phi = p.interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)
    (OUT / "maps").mkdir(parents=True)
    dev, jets = development(hashes, scales["lower"])
    if hashes != manifest["inputs"]:
        raise ValueError("Inputs differ from 1R-5")
    earth = {k: fields(dates, True) for k, dates in inputs.items()}
    for day in SUMMER_SIGN:
        g, annual = inputs[PRIMARY][day]
        for name, dates in earth[PRIMARY].items():
            jets.append(dict(candidate=name, world="Earth", day=day, added_easterly_ms=jet(
                g, earth[PRIMARY][P3][day], dates[day], day, scales["lower"])))
    tables = dict(dev=dev, jets=jets, recovery=[], regressions=[], speeds=[])
    scores = {}
    for name in earth[PRIMARY]:
        sc = scores[name] = p._score_candidate(name, {k: s[name] for k, s in earth.items()}, f, obs, phi)
        for k, rows in sc.items():
            if k != "scales":
                tables.setdefault(k, []).extend(rows)
    if scores[P3]["scales"] != scales:
        raise ValueError("P3 scales differ from 1R-5")
    r5.OUT = OUT  # The shared map helper writes below its module's output folder.
    results = {}
    for name in (P0, P3, T3, *(c.name for c in reg.LADDER)):
        results[name] = evaluate(name, scores, dev, tables, scales)
        if name != P0:
            r5.maps(name, f, earth[PRIMARY][name], obs, scales)
    for k, rows in tables.items():
        if rows:
            _write_csv(OUT / f"{k}.csv", rows)
    winner = next((c.name for c in reg.LADDER if results[c.name]["passed"]), None)
    (OUT / "results.json").write_text(json.dumps(
        dict(recommendation=winner, candidates=results, p3_scales=scales),
        indent=2, allow_nan=False, default=lambda v: v.item()) + "\n")
    record = dict(command="python3 -B -m tools.atmosphere.run_1r5b", revision="1r5b-v1",
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        inputs=hashes, checks=checks, swing=swing, model=p.CFG.to_dict(), p3=p.p1p.parameters_dict(),
        ladder=[asdict(c) for c in reg.LADDER], python=platform.python_version(), numpy=np.__version__,
        code={str(q.relative_to(here)): p.compute_sha256(q) for q in sorted(here.rglob("*.py"))},
        outputs={str(q.relative_to(OUT)): p.compute_sha256(q) for q in sorted(OUT.rglob("*")) if q.is_file()})
    (OUT / "manifest.json").write_text(json.dumps(record, indent=2, allow_nan=False) + "\n")
    print("Recommendation:", winner)


if __name__ == "__main__":
    main()
