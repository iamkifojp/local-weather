# SPDX-License-Identifier: GPL-3.0-or-later
"""Run the registered 1R-5 comparison without touching 1P evidence."""
from dataclasses import asdict
import json
from pathlib import Path
import platform
import subprocess

import numpy as np

from . import regional_1r5 as reg, run_1p as p
from .run_1m import _write_csv

OUT = Path(".local/atmosphere/1r5")
P0, P3, M5 = "P0_control", "P3_belts", "M5_ref"
PRIMARY = "1b_seasonal"
SEA, INDIA = "Arabian Sea", "India and Bay of Bengal"
WEST, NORTH = "West Africa", "Northern Australia"
RECOVERY = (
    (WEST, "surface", 20), (WEST, "lower", 20),
    (SEA, "upper", 20), (INDIA, "upper", 20),
    (SEA, "surface", 50), (INDIA, "lower", 50),
)
EXCEPTIONS = {("North Atlantic westerlies", "surface", 50),
              ("North Pacific westerlies", "surface", 20)}


def fields(dates, include_m5=False):
    sets = {P0: {}, P3: {}, **{c.name: {} for c in reg.LADDER}}
    if include_m5:
        sets[M5] = {}
    for day, (g, annual) in dates.items():
        sets[P0][day] = p.evaluate_date(g, day, p.CFG)
        base = p.p1p.evaluate_1p_date(g, day, p.CFG, p.p1p.LADDER[-1], annual=annual)
        sets[P3][day] = base
        for c in reg.LADDER:
            sets[c.name][day] = reg.apply(g, base, annual, c)
        if include_m5:
            sets[M5][day] = p.evaluate_monsoon_date(g, day, p.CFG, p.M5, annual=annual)
    return sets


def development(hashes):
    rows = []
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
        full = np.ones_like(g.land_frac, bool)
        label = path.stem.removeprefix("full-local-weather-")
        for day in p.SEASONS:
            controls = {}
            for name, dates in states.items():
                st = dates[day]
                row = dict(candidate=name, world=label, day=day, **p.health(g, st))
                for h in p.BELTS:
                    w = getattr(st, h)
                    for key, uv, mask in (("ann", p._annual_wind_layer(dates, h), full),
                                          ("ocn", (w.u, w.v), g.land_frac < 0.1),
                                          ("full", (w.u, w.v), full)):
                        col = f"{h}_{key}"
                        value = p._belt_median_masked(*uv, g, target, mask)
                        row[col] = value
                controls[name] = row
                rows.append(row)
            for row in controls.values():
                for h in p.BELTS:
                    for kind in ("ann", "ocn", "full"):
                        col = f"{h}_{kind}"
                        row[col + "_delta"] = row[col] - controls[P0][col]
                        row[col + "_vs_p3"] = row[col] - controls[P3][col]
        if label == "11-dev":
            for name, dates in states.items():
                if name != P0:
                    panels = []
                    for h in p.BELTS:
                        for d in (20, 50):
                            w = getattr(dates[d], h)
                            panels.append(p._render_panel(w.speed, g.land_frac, 0, 2.5, p.CMAP_SPEED,
                                f"{h} | day {d}", "relative", u=w.u, v=w.v,
                                calm_threshold=p.CFG.calm_threshold, arrow_ref_speed=1.5))
                    p._compose_grid(panels, 2, f"1R-5 | 11-dev | {name}", "Relative speed and flow",
                                    OUT / "maps" / f"{name}_dev.png")
    return rows


def maps(name, f, dates, obs, scales):
    for region, box in (("Asia", (45, 110, -5, 35)), ("Africa", (-25, 40, -5, 35)),
                        ("Australia", (105, 170, -40, 0))):
        panels = []
        for h, (code, label, vmax) in p.LAYERS.items():
            for d in (20, 50):
                w = getattr(dates[d], h)
                panels.append(p._region(f.grid, (w.u, w.v), (obs[d]["u"+code], obs[d]["v"+code]),
                    box, f"{label} | {p.NAMES[d]}", vmax, p.HEIGHTS[h][1], p.CFG.calm_threshold,
                    scales[h], mask_high=~f.low if h == "lower" else None))
        p._compose_grid(panels, 2, f"1R-5 | {name} | {region}",
                        "Orange model (P3 scale), blue ERA5. Gray masks high terrain at 850 hPa.",
                        OUT / "maps" / f"{name}_{region}.png")
    panels = []
    for d, st in dates.items():
        diff = f.anomaly(st.p_sfc_rel_hpa) - f.anomaly(obs[d]["msl"])
        panels.append(p._render_panel(np.where(f.low, diff, np.nan), f.grid.land_frac, -20, 20,
                                      p.CMAP_DIVERGING_PRES, p.NAMES[d], "hPa"))
    p._compose_grid(panels, 2, f"1R-5 | {name} | SLP anomaly minus ERA5", "Low ground only",
                    OUT / "maps" / f"{name}_pressure.png")


def index(sc, inp):
    return {(r["region"], r["height"], r["day"]): r for r in sc["regions"] if r["input"] == inp}


def evaluate(name, scores, dev, tables):
    sc = scores[name]
    summary = {f"{k}_{h}_max_delta": max(r[f"{h}_{k}_delta"] for r in dev if r["candidate"] == name)
               for k in ("ann", "ocn", "full") for h in p.BELTS}
    raw = p._evaluate_gates(name, sc, scores[P0], dev, summary)
    b, fixed, current = [index(scores[n], PRIMARY) for n in (P0, P3, name)]
    failures = []
    for key, old in b.items():
        if old["label"] != "agrees":
            continue
        limit = fixed[key]["regional_error"] if key in EXCEPTIONS else old["regional_error"] + 10
        row = current[key]
        if row["label"] != "agrees" or row["regional_error"] > limit:
            failures.append(dict(**row, p0=old["regional_error"], p3=fixed[key]["regional_error"], limit=limit))
    tables["regressions"].extend(failures)
    recovered = []
    for key in RECOVERY:
        row = current[key]
        ref = M5 if key[2] == 20 else P0
        baseline = index(scores[ref], PRIMARY)[key]["regional_error"]
        limit = 45 if ref == M5 else baseline + 10
        err = row["regional_error"]
        ok = err is not None and err <= limit
        recovered.append(ok)
        tables["recovery"].append(dict(**row, p3=fixed[key]["regional_error"], reference=ref,
            baseline=baseline, gap=None if err is None else err-baseline, limit=limit, recovered=ok))

    reversal = {}
    for region in (SEA, INDIA, WEST, NORTH):
        a, z = [current[region, "surface", d] for d in (20, 50)]
        turn = None if None in (a["model_from"], z["model_from"]) else float(
            p.angular_diff_deg(a["model_from"], z["model_from"]))
        direction = all(r["label"] == "agrees" for r in (a, z) if r["ref_from"] is not None)
        reversal[region] = dict(turn=turn, jja=a["label"], djf=z["label"],
            both_references=all(r["ref_from"] is not None for r in (a, z)),
            passed=turn is not None and turn >= 90 and direction)
    checks = {k: v for k, v in raw["gates"].items() if k != "midlat_non_regression"}
    checks.update(regional_limits=not failures, recovery=all(recovered),
        pressure_limit=all(r["correlation"] >= old["correlation"] - .02
            for r, old in zip(sc["pressure"], scores[P0]["pressure"]) if r["input"] == PRIMARY),
        south_asia=all(reversal[k]["passed"] and current[k, "lower", 20]["label"] == "agrees"
                       for k in (SEA, INDIA)),
        other_reversals=all(reversal[k]["passed"] for k in (WEST, NORTH)))
    return dict(original_1p=raw, checks=checks, recovered=sum(recovered), reversals=reversal,
                violations=len(failures), passed=all(checks.values()))


def main():
    if OUT.exists():
        raise FileExistsError(OUT)
    manifest = json.loads((p.OUT / "manifest.json").read_text())
    here = Path(__file__).parent
    for file, digest in manifest["code"].items():
        if file != "run_1p.py" and p.compute_sha256(here / file) != digest:
            raise ValueError(file)
    world, fields_1b, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    checks = p.check_reference(*ref)
    grid, inputs, swing = p.build_earth_inputs(world, fields_1b, ref)
    f, obs = p.Frame(grid), p.reference_fields(ref, grid)
    hashes[str(p.Z850)] = p.compute_sha256(p.Z850)
    with np.load(p.Z850) as z:
        phi = p.interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)
    (OUT / "maps").mkdir(parents=True)
    dev = development(hashes)
    if hashes != manifest["inputs"]:
        raise ValueError("Inputs differ from 1P")
    earth = {k: fields(dates, True) for k, dates in inputs.items()}
    scores = {}
    tables = dict(dev=dev, recovery=[], regressions=[])
    for name in earth[PRIMARY]:
        states = {k: sets[name] for k, sets in earth.items()}
        sc = scores[name] = p._score_candidate(name, states, f, obs, phi)
        for k, rows in sc.items():
            if k != "scales":
                tables.setdefault(k, []).extend(rows)
    results = {}
    for name in (P0, P3, *(c.name for c in reg.LADDER)):
        results[name] = evaluate(name, scores, dev, tables)
        if name != P0:
            maps(name, f, earth[PRIMARY][name], obs, scores[P3]["scales"])
    for table, metrics in (("pressure", ("correlation", "tropics", "bias_60_75s", "bias_60_75n")),
                           ("turning", ("model_deg",)), ("regions", ("regional_error",))):
        for sc in scores.values():
            for row, fixed in zip(sc[table], scores[P3][table], strict=True):
                for key in metrics:
                    a, b = row[key], fixed[key]
                    row[key + "_vs_p3"] = None if None in (a, b) else a - b
    for k, rows in tables.items():
        if rows:
            _write_csv(OUT / f"{k}.csv", rows)
    winner = next((c.name for c in reg.LADDER if results[c.name]["passed"]), None)
    report = dict(recommendation=winner, candidates=results, p3_scales=scores[P3]["scales"])
    (OUT / "results.json").write_text(json.dumps(report, indent=2, allow_nan=False,
                                                 default=lambda v: v.item()) + "\n")
    record = dict(command="python3 -B -m tools.atmosphere.run_1r5", revision="1r5-v1",
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        inputs=hashes, checks=checks, swing=swing, model=p.CFG.to_dict(), p3=p.p1p.parameters_dict(),
        ladder=[asdict(c) for c in reg.LADDER], python=platform.python_version(), numpy=np.__version__,
        code={str(q.relative_to(here)): p.compute_sha256(q) for q in sorted(here.rglob("*.py"))},
        outputs={str(q.relative_to(OUT)): p.compute_sha256(q) for q in sorted(OUT.rglob("*")) if q.is_file()})
    (OUT / "manifest.json").write_text(json.dumps(record, indent=2, allow_nan=False) + "\n")
    print("Recommendation:", winner)


if __name__ == "__main__":
    main()
