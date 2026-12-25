# SPDX-License-Identifier: GPL-3.0-or-later
"""Score the registered H ladder with python3 -m tools.atmosphere.run_1r4.

Use --check for the structural checks alone. That mode prints no scores and writes nothing.
"""
from dataclasses import asdict, replace
import json
from pathlib import Path
import platform
import subprocess
import sys

import numpy as np

from . import regional_1r3, regional_1r4 as reg
from .contract import angular_diff_deg, vec_to_bearing_from
from .model import evaluate_date, prepare_grid
from .monsoon import CANDIDATE_MAP, annual_mean, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256, planetsmith_prevailing_wind, read_planetsmith_tsv
from .readers.real_earth import read_real_earth
from .render import CMAP_SPEED, _compose_grid, _render_panel
from .render_1c import LAYERS, NAMES, _region
from .render_1m import CMAP_TERRAIN
from .run_1a import _belt_comparison, _guard_not_reserved
from .run_1c import (HEIGHTS, HIGH_GROUND_M, REF, SEASONS, check_reference, interpolate, load_reference,
                     reference_fields, score, season_mean)
from .run_1d import CFG, FREEZE, M5, verify_freeze
from .run_1m import (ALL_REGIONS, ARABIAN, DEV_WORLDS, _describe_monsoon_geography, _eval_earth,
                     _evaluate_marks, _score_earth, _write_csv)
from .run_1r import Z850, pressure_checks
from .run_1r3 import BELTS, health, healthy
from .run_1r4_diagnosis import Frame, bearing, heating_parts, m5_with_capture, pressure_split

OUT = Path(".local/atmosphere/1r4/ladder")
MAPS = OUT / "maps"
M0 = CANDIDATE_MAP["M0_baseline"]
CONTROLS = ("observed_land", "observed_ocean", "observed_temperature")
TOLERANCE = 1e-9
SOUTH_ASIA = ("Arabian Sea", "India and Bay of Bengal")


def earth_inputs(world, fields, ref):
    """Prepared grids and annual means for 1B, the daily-free input and the three 1M controls."""
    data, lat, lon, days = ref
    swing = np.where(world.is_land, fields["seasonal_amplitude_c"] - fields["daily_amplitude_c"], 0.0)
    mean = fields["mean_temp_c"]
    seasonal = replace(world, winter_temp_c=np.where(world.is_land, mean - swing, world.winter_temp_c),
                       summer_temp_c=np.where(world.is_land, mean + swing, world.summer_temp_c))
    median = float(np.median(swing[world.is_land]))
    if abs(median - 9.34) > 0.01:
        raise ValueError(f"Unexpected daily-free land swing {median}")
    grid, daily_free = prepare_grid(world, CFG), prepare_grid(seasonal, CFG)
    out = {"1b": {d: (grid, None) for d in SEASONS}, "1b_seasonal": {d: (daily_free, None) for d in SEASONS}}

    def observed(mask, months):
        t = interpolate(season_mean(data["t2m"], days, months), lat, lon, world.lat_deg, world.lon_deg)
        return prepare_grid(replace(world, winter_temp_c=np.where(mask, t, world.winter_temp_c),
                                    summer_temp_c=np.where(mask, t, world.summer_temp_c)), CFG)

    for name, mask in zip(CONTROLS, (world.is_land, world.is_ocean, np.ones_like(world.is_land))):
        annual = annual_mean(observed(mask, tuple(range(12))))
        out[name] = {d: (observed(mask, months), annual) for d, months in SEASONS.items()}
    return grid, out


def evaluate(inputs, config):
    return {k: {d: evaluate_monsoon_date(g, d, CFG, config, annual=a) for d, (g, a) in dates.items()}
            for k, dates in inputs.items()}


def structural_checks(grid, inputs, m5):
    """Registered identities. Raise on any failure."""
    f, worst = Frame(grid), {}

    def close(name, a, b):
        worst[name] = max(worst.get(name, 0.0), float(np.max(np.abs(np.asarray(a) - b))))
        if worst[name] > TOLERANCE:
            raise ValueError(f"{name} differs by {worst[name]}")

    by = {c.name[:2]: c for c in reg.LADDER}
    g3 = next(c for c in regional_1r3.LADDER if c.name.startswith("G3"))
    lat = grid.lat_centers
    for k, dates in inputs.items():
        for d, (g, annual) in dates.items():
            state = m5[k][d]
            _, kept = m5_with_capture(g, d, annual)
            close("activation equals M5", reg.activation(g, state, M5, annual), heating_parts(f, kept)["active"])
            parts = {n: reg.corrections(g, state, c, M5, annual) for n, c in by.items() if n != "H0"}
            old = regional_1r3.apply(g, state, g3, M5)
            close("H1 surface equals G3", state.p_sfc_rel_hpa + parts["H1"][0], old.p_sfc_rel_hpa)
            for i in range(3):
                def rows(n):
                    return parts[n][i].mean(axis=1)
                close("H2 latitude means", rows("H2"), 0)
                close("H4 latitude means", rows("H4"), 0)
                near, far = np.abs(lat) <= 45, np.abs(lat) >= 60
                close("H5 equals H1 to 45 degrees", parts["H5"][i][near], parts["H1"][i][near])
                close("H5 equals H2 from 60 degrees", parts["H5"][i][far], parts["H2"][i][far])
                close("H5 deviations equal H1", parts["H5"][i] - rows("H5")[:, None],
                      parts["H1"][i] - rows("H1")[:, None])
    return worst


def tropics_correlation(f, state, observed):
    w = f.w * (np.abs(f.lat2) <= 30)
    a, b = (p - (p * w).sum() / w.sum() for p in (state.p_sfc_rel_hpa, observed))
    return float((w * a * b).sum() / np.sqrt((w * a * a).sum() * (w * b * b).sum()))


def arabian_rows(f, state, reference, phi):
    code, calm = HEIGHTS["lower"]
    ru, rv = (reference[20][c + code] for c in "uv")
    sea = f.box(ARABIAN)
    for part, m in (("whole", sea), ("south", sea & (f.lat2 < 15)), ("north", sea & (f.lat2 >= 15))):
        s = score(state.lower.u, state.lower.v, ru, rv, m, f.area, calm, CFG.calm_threshold)
        yield dict(part=part, cells=s["cells"], error=s["regional_error"], within_45=s["within_45"],
                   force_to=bearing(*f.force(state.p_low_rel_hpa, m)), era5_force_to=bearing(*f.force(phi, m)))


def south_asia(regions, name):
    """The 1M South Asian marks for any input."""
    r = {(x["region"], x["height"], x["day"]): x for x in regions if x["input"] == name}
    errors = [r[p, h, 20]["regional_error"] for p in SOUTH_ASIA for h in ("surface", "lower")]
    turns = []
    for p in SOUTH_ASIA:
        a, b = (r[p, "surface", d]["model_from"] for d in (20, 50))
        turns.append(None if a is None or b is None else float(angular_diff_deg(a, b)))
    passed = all(e is not None and e <= 45 for e in errors) and all(t is not None and t >= 90 for t in turns)
    return dict(passed=passed, errors=errors, turns=turns)


def lost(regions, base):
    """Agreements in the base run that a candidate loses or worsens by over 10 degrees, on the same input."""
    old = {(r["input"], r["region"], r["height"], r["day"]): r for r in base}
    rows = []
    for r in regions:
        b = old[r["input"], r["region"], r["height"], r["day"]]
        if b["label"] == "agrees" and (r["label"] != "agrees" or r["regional_error"] > b["regional_error"] + 10):
            rows.append(dict(input=r["input"], region=r["region"], height=r["height"], day=r["day"],
                             before=b["regional_error"], after=r["regional_error"], label=r["label"]))
    return rows


def earth_maps(grid, states, name, reference, scales):
    high = grid.land_elev_m * grid.land_frac > HIGH_GROUND_M
    for region, box in (("South_Asia", (45, 110, -5, 35)), ("East_Asia", (100, 165, 10, 58))):
        panels = []
        for h, (code, label, vmax) in LAYERS.items():
            for d in (20, 50):
                w = getattr(states[d], h)
                panels.append(_region(
                    grid, (w.u, w.v), (reference[d]["u" + code], reference[d]["v" + code]), box,
                    f"{label} | {NAMES[d]}", vmax, HEIGHTS[h][1], CFG.calm_threshold, scales[h],
                    mask_high=high if h == "lower" else None))
        _compose_grid(panels, 2, f"1R-4-2 | {name} | {region.replace('_', ' ')} | 1B input",
                      "Orange model, blue ERA5. Shared M5 scales. Gray excludes high ground at 850 hPa.",
                      MAPS / f"{name}_{region}.png")


def dev_map(grid, states, name):
    land = grid.land_frac
    turn = angular_diff_deg(*(states[d].surface.source_bearing_deg for d in (20, 50)))
    panels = [_render_panel(np.where(land >= 0.5, grid.land_elev_m, np.nan), land, 0, 4000, CMAP_TERRAIN,
                            "Land elevation", "m"),
              _render_panel(turn, land, 0, 180, CMAP_SPEED, "Surface turning (gray = calm)", "degrees")]
    for d in (20, 50):
        w = states[d].surface
        panels.append(_render_panel(w.speed, land, 0, 2.5, CMAP_SPEED, f"Surface | day {d}", "relative",
                                    u=w.u, v=w.v, calm_threshold=CFG.calm_threshold, arrow_ref_speed=1.5,
                                    arrow_color=(250, 250, 252)))
    _compose_grid(panels, 2, f"1R-4-2 | {name} | 11-dev", "Day 20 is northern summer, day 50 northern winter.",
                  MAPS / f"{name}_11-dev.png")


def dev_worlds(hashes):
    rows, geography = [], {}
    for path in map(Path, DEV_WORLDS):
        _guard_not_reserved(path)
        hashes[str(path)] = compute_sha256(path)
        world, _ = read_planetsmith_tsv(path)
        grid = prepare_grid(world, CFG)
        lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
        u, v = planetsmith_prevailing_wind(lon, lat, world.storm_track_north, world.storm_track_south)
        belts = vec_to_bearing_from(u, v, 0.1)
        label = path.stem.removeprefix("full-local-weather-")

        def median(state, height):
            return _belt_comparison(state, grid, belts, height)["ALL_core_bands"]["median_deg"]

        base = {d: evaluate_date(grid, d, CFG) for d in SEASONS}
        old = {(d, h): median(base[d], h) for d in SEASONS for h in BELTS}
        m5 = {d: evaluate_monsoon_date(grid, d, CFG, M5) for d in SEASONS}
        for c in reg.LADDER:
            states = {d: reg.apply(grid, s, c, M5) for d, s in m5.items()}
            for d, state in states.items():
                row = dict(candidate=c.name, world=label, day=d, **health(grid, state))
                for h in BELTS:
                    row[h] = median(state, h)
                    row[h + "_delta"] = row[h] - old[d, h]
                rows.append(row)
            if label == "11-dev":
                geography[c.name] = _describe_monsoon_geography(grid, states[20], states[50])
                dev_map(grid, states, c.name)
    _write_csv(OUT / "dev.csv", rows)
    return rows, geography


def write_json(name, value):
    (OUT / name).write_text(json.dumps(value, indent=2, allow_nan=False, default=lambda x: x.item()) + "\n")


def main(check_only=False):
    frozen = json.loads((FREEZE / "manifest.json").read_text())
    world, audit, fields = read_real_earth()
    hashes = {**audit["hashes"], REF.name: compute_sha256(REF)}
    if any(frozen["input_files"][k] != v for k, v in hashes.items()):
        raise ValueError("Earth inputs differ from frozen M5")
    hashes[str(Z850)] = compute_sha256(Z850)
    ref = load_reference()
    reference_checks = check_reference(*ref)
    grid, inputs = earth_inputs(world, fields, ref)
    m5 = evaluate(inputs, M5)
    _, original, controls = _eval_earth(world, ref, CFG, M5)
    verify_freeze(grid, m5["1b"], frozen)
    for k, dates in {"1b": original, **controls}.items():
        for d, s in dates.items():
            if any(not np.array_equal(getattr(s, a), getattr(m5[k][d], a))
                   for a in ("p_sfc_rel_hpa", "p_low_rel_hpa", "p_upp_rel_hpa")):
                raise ValueError(f"{k} day {d} does not reproduce the 1M input")
    identities = structural_checks(grid, inputs, m5)
    print("Structural checks passed. Largest differences:", {k: f"{v:.1e}" for k, v in identities.items()})
    if check_only:
        return

    MAPS.mkdir(parents=True, exist_ok=True)
    reference = reference_fields(ref, grid)
    f = Frame(grid)
    with np.load(Z850) as z:
        phi = interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)
    m0 = evaluate(inputs, M0)
    base = _score_earth(grid, m0, reference, CFG)
    dev, geography = dev_worlds(hashes)
    results, eligible, runs = {}, [], {"1C": m0["1b"]}
    tables = {k: [] for k in ("regions", "pressure", "arabian", "lost", "earth_health")}
    control = None
    for c in reg.LADDER:
        states = {k: {d: reg.apply(inputs[k][d][0], s, c, M5, inputs[k][d][1]) for d, s in dates.items()}
                  for k, dates in m5.items()}
        runs[c.name] = states["1b"]
        scores = _score_earth(grid, states, reference, CFG)
        control = control or scores
        earth_maps(grid, states["1b"], c.name, reference, control["scale_ms_per_rel"])
        rows = [dict(candidate=c.name, input=k, day=d, **health(grid, s))
                for k, dates in states.items() for d, s in dates.items()]
        tables["earth_health"].extend(rows)
        tables["regions"].extend(dict(candidate=c.name, **r) for r in scores["regions"])
        for r in scores["pressure"]:
            tables["pressure"].append(dict(candidate=c.name, **r, tropics=tropics_correlation(
                f, states[r["input"]][r["day"]], reference[r["day"]]["msl"])))
        for k in inputs:
            tables["arabian"].extend(dict(candidate=c.name, input=k, **r)
                                     for r in arabian_rows(f, states[k][20], reference, phi))
        losses = {"M5": lost(scores["regions"], control["regions"]), "1C": lost(scores["regions"], base["regions"])}
        for against, found in losses.items():
            tables["lost"].extend(dict(candidate=c.name, against=against, **r) for r in found)
        marks = _evaluate_marks(scores, base)
        asia = {k: south_asia(scores["regions"], k) for k in inputs}
        if asia["1b"]["passed"] != marks["mark1_south_asia_1b"]["passed"]:
            raise ValueError("South Asian marks disagree with 1M")
        dev_rows = [r for r in dev if r["candidate"] == c.name]
        worst = {h: max(r[h + "_delta"] for r in dev_rows) for h in BELTS}
        gates = dict(asia=asia["1b"]["passed"], regression=marks["mark2_non_regression"]["passed"],
                     earth_health=healthy(rows), dev_health=healthy(dev_rows), belts=max(worst.values()) <= 10)
        if c.tier and all(gates.values()):
            eligible.append((c.tier, marks["mark1_south_asia_1b"]["arabian_jja_low"], c.name))
        results[c.name] = dict(gates=gates, holds_on_daily_free=asia["1b_seasonal"]["passed"], south_asia=asia,
                               marks=marks, max_belt_delta=worst, geography=geography[c.name],
                               pressure=pressure_checks(grid, states["1b"], reference, phi))
    # ALL_REGIONS adds West Africa to the twelve 1C regions.
    if {r["region"] for r in tables["regions"]} != set(ALL_REGIONS):
        raise ValueError("Missing regions")
    totals, bands = pressure_split(f, runs, reference)
    for name, rows in {**tables, "pressure_totals": totals, "pressure_bands": bands}.items():
        if rows:
            _write_csv(OUT / f"{name}.csv", rows)
    winner = min(eligible)[2] if eligible else None
    freeze = winner if winner and results[winner]["holds_on_daily_free"] else None
    write_json("results.json", dict(selected=winner, freeze_candidate=freeze, identities=identities,
                                    candidates=results))
    here = Path(__file__).parent
    outputs = [*OUT.glob("*.csv"), OUT / "results.json", *MAPS.glob("*.png")]
    write_json("manifest.json", dict(
        revision="1r4-regional-v1", command="python3 -m tools.atmosphere.run_1r4",
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        python=platform.python_version(), numpy=np.__version__, inputs=hashes, checks=reference_checks,
        model=CFG.to_dict(), m5=M5.to_dict(), ladder=[asdict(c) for c in reg.LADDER],
        reference_deg=reg.REFERENCE_DEG, fade=[reg.FADE_START_DEG, reg.FADE_WIDTH_DEG],
        code={str(p.relative_to(here)): compute_sha256(p) for p in sorted(here.rglob("*.py"))},
        outputs={str(p.relative_to(OUT)): compute_sha256(p) for p in sorted(outputs)}))
    for name, r in results.items():
        print(name, r["gates"], "daily-free:", r["holds_on_daily_free"])
    print("Selected on 1B:", winner, "| freeze candidate:", freeze)


if __name__ == "__main__":
    main("--check" in sys.argv[1:])
