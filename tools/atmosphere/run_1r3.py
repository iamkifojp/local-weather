# SPDX-License-Identifier: GPL-3.0-or-later
"""Run the registered atmospheric ladder with python3 -m tools.atmosphere.run_1r3."""
from dataclasses import asdict
import json
from pathlib import Path
import platform
import subprocess

import numpy as np

from . import regional_1r3 as reg
from .contract import angular_diff_deg, vec_to_bearing_from
from .model import evaluate_date, prepare_grid
from .monsoon import CANDIDATE_MAP, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256, planetsmith_prevailing_wind, read_planetsmith_tsv
from .readers.real_earth import read_real_earth
from .render import CMAP_SPEED, _compose_grid, _render_panel
from .render_1c import LAYERS, NAMES, _region
from .render_1m import CMAP_TERRAIN
from .run_1a import _belt_comparison, _guard_not_reserved, _seam_and_geometry_checks
from .run_1c import (HEIGHTS, HIGH_GROUND_M, REF, SEASONS, check_reference, interpolate,
                     load_reference, reference_fields)
from .run_1d import CFG, FREEZE, M5, verify_freeze
from .run_1m import (DEV_WORLDS, _describe_monsoon_geography, _eval_earth, _evaluate_marks,
                     _score_earth, _write_csv)
from .run_1r import Z850, pressure_checks

OUT = Path(".local/atmosphere/1r3")
MAPS = OUT / "maps"
BELTS = ("surface", "lower")


def health(grid, state):
    fields = [state.p_sfc_rel_hpa, state.p_low_rel_hpa, state.p_upp_rel_hpa]
    for h in HEIGHTS:
        wind = getattr(state, h)
        fields.extend([wind.u, wind.v, wind.speed, wind.source_bearing_deg[wind.speed >= CFG.calm_threshold]])
    geom = _seam_and_geometry_checks(state, grid)
    return dict(nonfinite=sum(int((~np.isfinite(a)).sum()) for a in fields),
                seams=geom["seam_flagged_rows"], wrap_wind=geom["max_seam_wind_diff_rel"],
                wrap_pressure=geom["max_seam_pressure_diff_hpa"])


def healthy(rows):
    return all(not any(r[k] for k in ("nonfinite", "seams", "wrap_wind", "wrap_pressure")) for r in rows)


def earth_maps(grid, states, name, reference, scales):
    high = grid.land_elev_m * grid.land_frac > HIGH_GROUND_M
    for region, box in (("South_Asia", (45, 110, -5, 35)), ("East_Asia", (100, 165, 10, 58))):
        panels = []
        for h, (code, label, vmax) in LAYERS.items():
            for d in (20, 50):
                w = getattr(states[d], h)
                panels.append(_region(
                    grid, (w.u, w.v), (reference[d]["u" + code], reference[d]["v" + code]),
                    box, f"{label} | {NAMES[d]}", vmax, HEIGHTS[h][1], CFG.calm_threshold,
                    scales[h], mask_high=high if h == "lower" else None))
        _compose_grid(panels, 2, f"1R-3 | {name} | {region.replace('_', ' ')}",
                      "Orange model, blue ERA5. Shared M5 scales. Gray excludes high ground at 850 hPa.",
                      MAPS / f"{name}_{region}.png")


def dev_map(grid, states, name):
    a, b = states[20].surface, states[50].surface
    turn = angular_diff_deg(a.source_bearing_deg, b.source_bearing_deg)
    land = grid.land_frac
    panels = [_render_panel(np.where(land >= 0.5, grid.land_elev_m, np.nan), land, 0, 4000,
                            CMAP_TERRAIN, "Land elevation", "m"),
              _render_panel(turn, land, 0, 180, CMAP_SPEED, "Surface turning (gray = calm)", "degrees")]
    for d in (20, 50):
        w = states[d].surface
        panels.append(_render_panel(w.speed, land, 0, 2.5, CMAP_SPEED, f"Surface | day {d}", "relative",
                                    u=w.u, v=w.v, calm_threshold=CFG.calm_threshold,
                                    arrow_ref_speed=1.5, arrow_color=(250, 250, 252)))
    _compose_grid(panels, 2, f"1R-3 | {name} | 11-dev",
                  "Day 20 is northern summer, day 50 northern winter. Reversal threshold is 90 degrees.",
                  MAPS / f"{name}_11-dev.png")


def dev_worlds(inputs):
    rows, geography = [], {}
    for path in map(Path, DEV_WORLDS):
        _guard_not_reserved(path)
        inputs[str(path)] = compute_sha256(path)
        world, _ = read_planetsmith_tsv(path)
        grid = prepare_grid(world, CFG)
        lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
        u, v = planetsmith_prevailing_wind(lon, lat, world.storm_track_north, world.storm_track_south)
        bearing = vec_to_bearing_from(u, v, 0.1)
        label = path.stem.removeprefix("full-local-weather-")

        def median(state, height):
            return _belt_comparison(state, grid, bearing, height)["ALL_core_bands"]["median_deg"]

        base = {d: evaluate_date(grid, d, CFG) for d in SEASONS}
        medians = {(d, h): median(base[d], h) for d in SEASONS for h in BELTS}
        m5 = {d: evaluate_monsoon_date(grid, d, CFG, M5) for d in SEASONS}
        for c in reg.LADDER:
            states = {d: reg.apply(grid, s, c, M5) for d, s in m5.items()}
            for d, state in states.items():
                row = dict(candidate=c.name, world=label, day=d, **health(grid, state))
                for h in BELTS:
                    row[h] = median(state, h)
                    row[h + "_delta"] = row[h] - medians[d, h]
                rows.append(row)
            if label == "11-dev":
                geography[c.name] = _describe_monsoon_geography(grid, states[20], states[50])
                dev_map(grid, states, c.name)
    _write_csv(OUT / "dev.csv", rows)
    return rows, geography


def write_json(name, value):
    (OUT / name).write_text(json.dumps(value, indent=2, allow_nan=False,
                                       default=lambda x: x.item()) + "\n")


def main():
    MAPS.mkdir(parents=True, exist_ok=True)
    frozen = json.loads((FREEZE / "manifest.json").read_text())
    world, audit, _ = read_real_earth()
    inputs = {**audit["hashes"], REF.name: compute_sha256(REF)}
    if any(frozen["input_files"][k] != v for k, v in inputs.items()):
        raise ValueError("Earth inputs differ from frozen M5")
    inputs[str(Z850)] = compute_sha256(Z850)
    ref = load_reference()
    checks = check_reference(*ref)
    grid, m5, controls = _eval_earth(world, ref, CFG, M5)
    verify_freeze(grid, m5, frozen)
    reference = reference_fields(ref, grid)
    _, base, base_controls = _eval_earth(world, ref, CFG, CANDIDATE_MAP["M0_baseline"])
    baseline = _score_earth(grid, {"1b": base, **base_controls}, reference, CFG)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    with np.load(Z850) as z:
        phi = interpolate(z["phi"], z["lat"], z["lon"], lat, lon)
    dev, geography = dev_worlds(inputs)
    results, earth_health, eligible = {}, [], []
    tables = {key: [] for key in ("regions", "pressure", "centres", "gradients")}
    for c in reg.LADDER:
        states = {k: {d: reg.apply(grid, s, c, M5) for d, s in dates.items()}
                  for k, dates in {"1b": m5, **controls}.items()}
        rows = [dict(candidate=c.name, input=k, day=d, **health(grid, s))
                for k, dates in states.items() for d, s in dates.items()]
        earth_health.extend(rows)
        scores = _score_earth(grid, states, reference, CFG)
        if c.tier == 0:
            scales = scores["scale_ms_per_rel"]
        earth_maps(grid, states["1b"], c.name, reference, scales)
        for key, table in tables.items():
            table.extend(dict(candidate=c.name, **r) for r in scores[key])
        marks = _evaluate_marks(scores, baseline)
        dev_rows = [r for r in dev if r["candidate"] == c.name]
        worst = {h: max(r[h + "_delta"] for r in dev_rows) for h in BELTS}
        asia = marks["mark1_south_asia_1b"]
        gates = dict(asia=asia["passed"], regression=marks["mark2_non_regression"]["passed"],
                     earth_health=healthy(rows), dev_health=healthy(dev_rows),
                     belts=max(worst.values()) <= 10)
        if c.tier and all(gates.values()):
            eligible.append((c.tier, asia["arabian_jja_low"], c.name))
        results[c.name] = dict(gates=gates, marks=marks, max_belt_delta=worst,
                               pressure=pressure_checks(grid, states["1b"], reference, phi),
                               geography=geography[c.name])
        print(c.name, gates, flush=True)
    for key, table in tables.items():
        _write_csv(OUT / f"{key}.csv", table)
    _write_csv(OUT / "earth_health.csv", earth_health)
    winner = min(eligible)[2] if eligible else None
    write_json("results.json", dict(selected=winner, scales=scales, candidates=results))
    here = Path(__file__).parent
    outputs = [*OUT.glob("*.csv"), OUT / "results.json", *MAPS.glob("*.png")]
    write_json("manifest.json", dict(
        revision="1r3-atmosphere-v1", commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        command="python3 -m tools.atmosphere.run_1r3", python=platform.python_version(), platform=platform.platform(),
        numpy=np.__version__, inputs=inputs, checks=checks, freeze=frozen, model=CFG.to_dict(),
        ladder=[asdict(c) for c in reg.LADDER], reference_deg=reg.REFERENCE_DEG, eq_low=reg.EQ_LOW,
        retention=reg.RETENTION, reach_deg=reg.REACH_DEG,
        code={str(p.relative_to(here)): compute_sha256(p) for p in sorted(here.rglob("*.py"))},
        outputs={str(p.relative_to(OUT)): compute_sha256(p) for p in sorted(outputs)}))
    print("Selected:", winner)


if __name__ == "__main__":
    main()
