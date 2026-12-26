# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T. See docs/atmosphere/1t-terrain.md for the registered rule."""
from collections import defaultdict
import csv
from dataclasses import replace
import json
from pathlib import Path
import platform
import subprocess

import numpy as np

from . import run_1c as c, run_1o as o, run_1p as p, run_1r5 as r5, run_1r5b as r5b
from . import render_1c, terrain_1t as terrain
from .geography import slope
from .run_1d import RIDGES
from .run_1m import _write_csv
from .run_1o import P0, P3, PRIMARY, SUMMER_SIGN

OUT = Path(".local/atmosphere/1t")
O3 = o.o1o.LADDER[3]
CAPS = {(r5.SEA, "surface", 50): 20.34, ("North Atlantic westerlies", "surface", 50): 18.06}


def fields(dates, observed=False):
    p0, p3, u2 = o._base_fields(dates)
    off, _, _ = o.o1o.evaluate_ocean_coupled(dates, u2, O3, p.CFG, observed_ocean=observed)
    geometry = slope(dates[20][0])
    arms = {a: {d: terrain.apply(st, geometry, a, p.CFG.calm_threshold)
                for d, st in off.items()} for a in terrain.ARMS}
    return {P0: p0, P3: p3, **arms}


def ridge_rows(grid, states, obs, scale):
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    nx, ny, strength, _ = slope(grid)
    for day in p.SEASONS:
        control = states["off"][day].surface
        u, v = obs[day]["u10"], obs[day]["v10"]
        ref = p.vec_to_bearing_from(u, v, 1.)
        q = nx * control.u + ny * control.v
        for region, box in RIDGES.items():
            mask = p.region_mask(lat, lon, box) & (strength >= 10)
            for i, j in zip(*np.where(mask)):
                before = control.source_bearing_deg[i, j]
                speed = control.speed[i, j]
                target = np.hypot(u[i, j], v[i, j])
                for arm in terrain.ARMS:
                    wind = states[arm][day].surface
                    after = wind.source_bearing_deg[i, j]
                    z = ref[i, j]
                    matched = np.isfinite(before + after + z)
                    yield dict(arm=arm, region=region, day=day, lat=lat[i,j], lon=lon[i,j],
                               side="windward" if q[i,j] > 0 else "lee",
                               flow="cross" if abs(q[i,j]) * np.sqrt(2) >= speed else "parallel",
                               matched=matched, before_calm=not np.isfinite(before),
                               after_calm=not np.isfinite(after), ref_calm=not np.isfinite(z),
                               before_deg=p.angular_diff_deg(before, z) if matched else None,
                               after_deg=p.angular_diff_deg(after, z) if matched else None,
                               ref_ms=target, before_ms=scale * speed, after_ms=scale * wind.speed[i,j])


def summarize(rows):
    groups = defaultdict(list)
    for r in rows:
        for region in ("all", r["region"]):
            for side in ("all", r["side"]):
                for flow in ("all", r["flow"]):
                    groups[r["arm"], region, side, flow].append(r)
    for (arm, region, side, flow), group in groups.items():
        moving = [r for r in group if r["matched"]]
        row = dict(arm=arm, region=region, side=side, flow=flow, total=len(group), moving=len(moving),
                   to_calm=sum(r["after_calm"] and not r["before_calm"] for r in group),
                   from_calm=sum(r["before_calm"] and not r["after_calm"] for r in group))
        for when in ("before", "after"):
            row[when+"_deg"] = np.median([r[when+"_deg"] for r in moving]) if moving else None
            for key, subset in (("_ms", moving), ("_all_ms", group)):
                row[when+key] = np.mean([abs(r[when+"_ms"] - r["ref_ms"]) for r in subset]) if subset else None
        yield row


def choose(results, summary):
    for arm, result in results.items():
        pool = {r["side"]: r for r in summary if r["arm"] == arm and r["region"] == r["flow"] == "all"}
        def better(side, key):
            return pool[side]["after_"+key] < pool[side]["before_"+key] - 1e-12
        result["direction"] = bool(better("all", "deg"))
        result["speed"] = bool(better("lee", "ms") and better("lee", "all_ms"))
    d = results["deflect"]["passed"] and results["deflect"]["direction"]
    s = results["shelter"]["passed"] and results["shelter"]["speed"]
    if d and s and all(results["both"][k] for k in ("passed", "direction", "speed")):
        return "both"
    return "deflect" if d else "shelter" if s else "off"


def _development(hashes: dict[str, str], scale_lower: float):
    rows, jets = [], []
    for path in map(Path, p.DEV_WORLDS):
        p._guard_not_reserved(path)
        hashes[str(path)] = p.compute_sha256(path)
        world, _ = p.read_planetsmith_tsv(path)
        g = p.prepare_grid(world, p.CFG)
        annual = p.annual_mean(g)
        dates = {d: (g, annual) for d in p.SEASONS}
        states = fields(dates)
        label = path.stem.removeprefix("full-local-weather-")

        lon, lat = np.meshgrid(g.lon_centers, g.lat_centers)
        target = p.vec_to_bearing_from(*p.planetsmith_prevailing_wind(
            lon, lat, world.storm_track_north, world.storm_track_south), 0.1)
        ocean, full = g.land_frac < 0.1, np.ones_like(g.land_frac, bool)

        for day in p.SEASONS:
            coast = r5b.monsoon_coast(g, states[P3][day], annual, day)
            controls = {}
            for name, dmap in states.items():
                st = dmap[day]
                row = dict(candidate=name, world=label, day=day, excluded_cells=int(coast.sum()), **p.health(g, st))
                for h in p.BELTS:
                    w = getattr(st, h)
                    for key, uv, mask in (("ann", p._annual_wind_layer(dmap, h), full),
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
                                     added_easterly_ms=r5b.jet(g, states[P3][day], st, day, scale_lower)))
            for row in controls.values():
                for h in p.BELTS:
                    for kind in ("ann", "ocn", "away", "coast", "full"):
                        col = f"{h}_{kind}"
                        for ref_name, suffix in ((P0, "_delta"), (P3, "_vs_p3"), ("off", "_vs_o3")):
                            a, b = row[col], controls[ref_name][col]
                            row[col + suffix] = None if None in (a, b) else a - b

    return rows, jets


def evaluate(name, scores, dev, tables, scales):
    sc = scores[name]
    mine = [r for r in dev if r["candidate"] == name]
    summary = {f"{k}_{h}_max_delta": max(r[f"{h}_{k}_delta"] for r in mine)
               for k in ("ann", "ocn", "away", "full") for h in p.BELTS}
    raw = p._evaluate_gates(name, sc, scores[P0], dev, summary)
    b, fixed, current = [r5.index(scores[n], PRIMARY) for n in (P0, P3, name)]

    def winter_cap(key):
        return CAPS.get(key, fixed[key]["regional_error"] + r5b.TOLERANCE)

    failures = []
    for key, before in b.items():
        if before["label"] != "agrees":
            continue
        limit = (winter_cap(key) if key in r5b.P3_CAPPED and key[2] == 50
                 else before["regional_error"] + 10)
        row = current[key]
        if row["label"] != "agrees" or row["regional_error"] > limit:
            failures.append(dict(**row, p0=before["regional_error"],
                                 p3=fixed[key]["regional_error"], limit=limit))
    tables["regressions"].extend(failures)

    recovered = []
    for key in r5.RECOVERY:
        row, summer = current[key], key[2] == 20
        reference = "off"
        limit = 45 if summer else winter_cap(key)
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
            speeds.append(r5b.SPEED_RANGE[0] <= ratio <= r5b.SPEED_RANGE[1])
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
        false_jet=max(jets) <= r5b.JET_LIMIT,
        pressure_limit=all(r["correlation"] >= q["correlation"] - .02
            for r, q in zip(sc["pressure"], scores[P0]["pressure"], strict=True) if r["input"] == PRIMARY),
        south_asia=all(reversal[k]["passed"] and current[k, "lower", 20]["label"] == "agrees"
                       for k in (r5.SEA, r5.INDIA)),
        other_reversals=all(reversal[k]["passed"] for k in (r5.WEST, r5.NORTH)))
    return dict(original_1p=raw, checks=checks, regional_rows=sum(recovered), reversals=reversal,
                max_jet_ms=max(jets), violations=len(failures), passed=all(checks.values()))


def verify_control(rows):
    with (o.OUT / "regions.csv").open() as stream:
        old = [r for r in csv.DictReader(stream) if r["candidate"] == O3.name]
    if not old:
        raise ValueError("Missing 1O control")
    for a, b in zip(old, rows, strict=True):
        for key, value in b.items():
            if key != "candidate" and a[key] != ("" if value is None else str(value)):
                raise ValueError(f"O3 control differs at {key}: {a[key]} vs {value}")


def write_json(path, data):
    path.write_text(json.dumps(data, indent=2, allow_nan=False, default=lambda v: v.item()) + "\n")


def main():
    if OUT.exists():
        raise FileExistsError(OUT)
    here = Path(__file__).parent
    source = json.loads((o.OUT / "manifest.json").read_text())
    for root, key in ((here, "code"), (o.OUT, "outputs")):
        for file, digest in source[key].items():
            if p.compute_sha256(root / file) != digest:
                raise ValueError(file)
    scales = json.loads((o.OUT / "results.json").read_text())["p3_scales"]
    world, cache, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    checks = p.check_reference(*ref)
    grid, inputs, swing = p.build_earth_inputs(world, cache, ref)
    f, obs = p.Frame(grid), p.reference_fields(ref, grid)
    for path in (p.Z850, o.SST_NPZ):
        hashes[str(path)] = p.compute_sha256(path)
    with np.load(p.Z850) as z:
        phi = p.interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)
    dev, jets = _development(hashes, scales["lower"])
    if hashes != source["inputs"]:
        raise ValueError("Inputs differ from 1O")
    earth = {k: fields(dates, k != PRIMARY) for k, dates in inputs.items()}
    base = earth[PRIMARY]
    scores = {}
    tables = dict(dev=dev, jets=jets, recovery=[], regressions=[], speeds=[])
    for name, dates in base.items():
        for day in SUMMER_SIGN:
            jets.append(dict(candidate=name, world="Earth", day=day,
                             added_easterly_ms=r5b.jet(grid, base[P3][day], dates[day], day, scales["lower"])))
        sc = scores[name] = p._score_candidate(name, {k: v[name] for k, v in earth.items()}, f, obs, phi)
        for key, rows in sc.items():
            if key != "scales":
                tables.setdefault(key, []).extend(rows)
    verify_control(scores["off"]["regions"])
    if scores[P3]["scales"] != scales:
        raise ValueError("P3 scales differ")
    for key, metrics in (("pressure", ("correlation", "tropics", "bias_60_75s", "bias_60_75n")),
                         ("turning", ("model_deg",)), ("regions", ("regional_error",))):
        for sc in scores.values():
            for control, suffix in ((P3, "_vs_p3"), ("off", "_vs_o3")):
                for row, other in zip(sc[key], scores[control][key], strict=True):
                    for metric in metrics:
                        a, b = row[metric], other[metric]
                        row[metric+suffix] = None if None in (a, b) else a - b

    common = scores["off"]["scales"]
    tables["ridges"] = list(ridge_rows(grid, base, obs, common["surface"]))
    tables["summary"] = list(summarize(tables["ridges"]))
    results = {a: evaluate(a, scores, dev, tables, scales) for a in terrain.ARMS}
    winner = choose(results, tables["summary"])
    belts = {d: p.evaluate_date(grid, d, replace(p.CFG, thermal_enabled=False)) for d in p.SEASONS}
    OUT.mkdir()
    for arm in dict.fromkeys(("off", winner)):
        observed = earth["observed_temperature"][arm]
        states = dict(unchanged=base[arm], observed_temperature=observed, belts_only=belts)
        report, _ = c.compare(grid, None, states, ref, p.CFG)
        write_json(OUT / f"{arm}_1c.json", report)
        for key in ("globe", "regions", "seasonal_turning"):
            _write_csv(OUT / f"{arm}_{key}.csv", report[key])
        for label, dates in ((PRIMARY, base[arm]), ("observed_temperature", observed)):
            render_1c.render(grid, dates, obs, common, OUT / "maps" / arm / label, p.CFG)
    for key, rows in tables.items():
        if rows:
            _write_csv(OUT / f"{key}.csv", rows)
    write_json(OUT / "results.json", dict(recommendation=winner, candidates=results,
                                          common_scales=common, p3_scales=scales))
    write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1t",
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        source=source["commit"], inputs=hashes, checks=checks, swing=swing,
        model=p.CFG.to_dict(), ocean=O3.name, python=platform.python_version(), numpy=np.__version__,
        code={str(q.relative_to(here)): p.compute_sha256(q) for q in sorted(here.rglob("*.py"))},
        outputs={str(q.relative_to(OUT)): p.compute_sha256(q) for q in sorted(OUT.rglob("*")) if q.is_file()}))
    print("Recommendation", winner)


if __name__ == "__main__":
    main()
