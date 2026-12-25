# SPDX-License-Identifier: GPL-3.0-or-later
"""Matched 1D experiments. Run with python3 -m tools.atmosphere.run_1d."""
from dataclasses import replace
import json
from pathlib import Path
import platform

import numpy as np

from .contract import angular_diff_deg, vec_to_bearing_from
from .geography import ocean_grid, offshore, shelter, slope
from .model import ModelConfig, prepare_grid, evaluate_date
from .monsoon import CANDIDATE_MAP, annual_mean, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256, planetsmith_prevailing_wind, read_planetsmith_tsv
from .readers.real_earth import read_real_earth
from .render import _compose_grid, _render_panel, CMAP_DIVERGING_TEMP, CMAP_SPEED
from .render_1c import LAYERS, NAMES, _region
from .run_1a import _belt_comparison, _guard_not_reserved, _seam_and_geometry_checks
from .run_1c import (HEIGHTS, SEASONS, REF, check_reference, interpolate, load_reference,
                     reference_fields, region_mask, season_mean)
from .run_1m import DEV_WORLDS, _eval_earth, _evaluate_marks, _score_earth, _write_csv

OUT = Path(".local/atmosphere/1d")
FREEZE = Path(".local/atmosphere/1m-m5-provisional")
CFG = ModelConfig()
M5 = CANDIDATE_MAP["M5_heat"]
ARMS = ("off", "terrain", "ocean", "both")
RIDGES = {"Taiwan": (118, 124, 21, 26), "Rockies": (-120, -104, 38, 52),
          "New Zealand": (165, 179, -47, -39)}
SEAS = {"Japan": (140, 160, 28, 38), "North Atlantic": (-65, -30, 35, 48),
        "California": (-135, -120, 27, 40), "Atacama": (-85, -70, -28, -16)}


def seasons(grid):
    return {d: evaluate_monsoon_date(grid, d, CFG, M5) for d in SEASONS}


def experiments(grid, off):
    geometry = slope(grid)
    anomaly = offshore(grid, off)
    ocean = seasons(ocean_grid(grid, anomaly))

    def terrain(states):
        return {d: shelter(s, geometry, CFG.calm_threshold) for d, s in states.items()}

    return dict(off=off, terrain=terrain(off), ocean=ocean, both=terrain(ocean)), anomaly


def verify_freeze(grid, off, manifest):
    archive = FREEZE / "frozen_run.npz"
    if compute_sha256(archive) != manifest["frozen_run_sha256"] or M5.to_dict() != manifest["candidate"]:
        raise ValueError("M5 freeze mismatch")
    fields = dict(lat=grid.lat_centers, lon=grid.lon_centers)
    for day, state in off.items():
        for layer in HEIGHTS:
            for component in "uv":
                fields[f"{layer}_{component}_day{day}"] = getattr(getattr(state, layer), component)
        for key, attr in (("p_sfc", "p_sfc_rel_hpa"), ("p_low", "p_low_rel_hpa"),
                          ("p_upp", "p_upp_rel_hpa"), ("t_sl", "t_sl_c")):
            fields[f"{key}_day{day}"] = getattr(state, attr)
    with np.load(archive) as data:
        if set(fields) != set(data.files) or any(not np.array_equal(v, data[k]) for k, v in fields.items()):
            raise ValueError("M5 fields drifted")


def temperature_controls(world, ref, controls, grid, anomaly):
    # Replay the frozen ocean perturbation for land-only substitution. Where ERA5
    # replaces ocean air it supersedes the simulated increment entirely.
    data, lat, lon, days = ref

    def observed_land(months):
        t = interpolate(season_mean(data["t2m"], days, months), lat, lon, world.lat_deg, world.lon_deg)
        observed = replace(world, winter_temp_c=np.where(world.is_land, t, world.winter_temp_c),
                           summer_temp_c=np.where(world.is_land, t, world.summer_temp_c))
        return ocean_grid(prepare_grid(observed, CFG), anomaly)

    mean = annual_mean(observed_land(tuple(range(12))))
    ocean = dict(controls)
    ocean["observed_land"] = {
        d: evaluate_monsoon_date(observed_land(months), d, CFG, M5, annual=mean)
        for d, months in SEASONS.items()
    }
    geometry = slope(grid)

    def terrain(inputs):
        return {k: {d: shelter(s, geometry, CFG.calm_threshold) for d, s in states.items()}
                for k, states in inputs.items()}

    return dict(off=controls, terrain=terrain(controls), ocean=ocean, both=terrain(ocean))


def ridge_samples(grid, runs, reference):
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    nx, ny, strength, _ = slope(grid)
    rows = []
    for before, after in (("off", "terrain"), ("ocean", "both")):
        for d in SEASONS:
            a, b = runs[before][d].surface, runs[after][d].surface
            ref = vec_to_bearing_from(reference[d]["u10"], reference[d]["v10"], 1.0)
            incident = nx * a.u + ny * a.v
            moving = np.isfinite(a.source_bearing_deg + b.source_bearing_deg + ref)
            for name, bounds in RIDGES.items():
                mask = region_mask(lat, lon, bounds) & (strength >= 10) & moving
                for i, j in zip(*np.where(mask)):
                    x, y, z = a.source_bearing_deg[i, j], b.source_bearing_deg[i, j], ref[i, j]
                    rows.append(dict(arm=after, region=name, day=d, lat=lat[i,j], lon=lon[i,j],
                                     side="windward" if incident[i,j] > 0 else "lee",
                                     slope_m_deg=strength[i,j], before_speed=a.speed[i,j], after_speed=b.speed[i,j],
                                     turn=angular_diff_deg(x, y), before_error=angular_diff_deg(x, z),
                                     after_error=angular_diff_deg(y, z)))
    return rows


def sst_scores(grid, anomaly, ref):
    _, lat, lon, days = ref
    xx, yy = np.meshgrid(grid.lon_centers, grid.lat_centers)
    weights = np.cos(np.radians(yy))
    with np.load(OUT / "sst.npz") as data:
        if not np.array_equal(lat, data["lat"]) or not np.array_equal(lon, data["lon"]):
            raise ValueError("SST axes differ from 1C")
        monthly = data["sst"]
    rows, maps = [], []
    for d, months in {0: tuple(range(12)), **SEASONS}.items():
        field = season_mean(monthly, days, months)
        # Renormalize finite interpolation weights along coasts.
        mass = interpolate(np.isfinite(field).astype(float), lat, lon, yy, xx)
        obs = interpolate(np.nan_to_num(field), lat, lon, yy, xx) / np.maximum(mass, 1e-9)
        valid = (grid.ocean_frac >= .9) & (mass > 0)
        def centre(a):
            mean = np.where(valid, a, 0).sum(axis=1) / np.maximum(valid.sum(axis=1), 1)
            return np.where(valid, a - mean[:, None], np.nan)
        actual, predicted = centre(obs), centre(anomaly)
        if not d:
            for label, values in (("ERA5 annual SST", actual), ("Inferred route", predicted)):
                maps.append(_render_panel(values, grid.land_frac, -5, 5, CMAP_DIVERGING_TEMP,
                                          label, "deg C from zonal mean"))
        for name, box in SEAS.items():
            mask = region_mask(yy, xx, box) & valid
            def avg(values):
                return float(np.average(values[mask], weights=weights[mask]))
            rows.append(dict(day=d, region=name, cells=int(mask.sum()), observed=avg(actual),
                             predicted=avg(predicted), off_mae=avg(abs(actual)),
                             ocean_mae=avg(abs(actual-predicted))))
    _compose_grid(maps, 2, "Persistent offshore temperature", "Annual mean | gray excludes land and missing SST",
                  OUT / "maps/sst.png")
    return rows


def comparison_maps(grid, runs, name, anomaly):
    panels = [_render_panel(np.where(grid.ocean_frac >= .5, anomaly, np.nan), grid.land_frac,
                            -3, 3, CMAP_DIVERGING_TEMP, name + " | Offshore anomaly", "deg C"),
              _render_panel(grid.land_frac * grid.land_elev_m, grid.land_frac, 0, 3000,
                            CMAP_SPEED, "Grid-mean land relief", "m")]
    for k, states in runs.items():
        for d in (20, 50):
            wind = states[d].surface
            panels.append(_render_panel(wind.speed, grid.land_frac, 0, 2.5, CMAP_SPEED,
                                        f"{k} | day {d}", "relative speed", u=wind.u, v=wind.v,
                                        calm_threshold=CFG.calm_threshold, arrow_color=(255,255,255)))
    _compose_grid(panels, 2, name + " | Surface flow", "M0 is the original baseline. Off is frozen M5.",
                  OUT / "maps" / (name + ".png"))


def regional_maps(grid, runs, ref, scales):
    high = grid.land_elev_m * grid.land_frac > 1500
    for name, box in (("South Asia", (45, 110, -5, 35)), ("East Asia", (100, 165, 10, 58)),
                      ("Rockies", (-135, -90, 27, 60)), ("New Zealand", (152, 180, -55, -30))):
        panels = []
        for k in ("M0", *ARMS):
            for d in (20, 50):
                for h in ("surface", "lower"):
                    code, label, vmax = LAYERS[h]
                    wind = getattr(runs[k][d], h)
                    panels.append(_region(
                        grid, (wind.u, wind.v), (ref[d]["u"+code], ref[d]["v"+code]),
                        box, f"{k} | {NAMES[d]} | {label}", vmax, 1, CFG.calm_threshold,
                        scales[h], mask_high=high if h == "lower" else None))
        _compose_grid(panels, 4, "Stage 1D | " + name,
                      "Orange model, blue ERA5. Shared M5 scales. Gray excludes high ground at 850 hPa.",
                      OUT / "maps" / (name.replace(" ", "_") + ".png"))


def procedural(path, inputs):
    _guard_not_reserved(path)
    if compute_sha256(path) != inputs[path.name]:
        raise ValueError(f"Input drift: {path}")
    world, _ = read_planetsmith_tsv(path)
    grid = prepare_grid(world, CFG)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    u, v = planetsmith_prevailing_wind(lon, lat, world.storm_track_north, world.storm_track_south)
    prevailing = vec_to_bearing_from(u, v, .1)
    runs, anomaly = experiments(grid, seasons(grid))
    baseline = {d: evaluate_date(grid, d, CFG) for d in SEASONS}
    runs = dict(M0=baseline, **runs)
    name = path.stem.replace("full-local-weather-", "")
    comparison_maps(grid, runs, name, anomaly)
    rows = []
    for d in SEASONS:
        for k, states in runs.items():
            state = states[d]
            row = dict(world=name, arm=k, day=d, seams=_seam_and_geometry_checks(state, grid)["seam_flagged_rows"])
            for h in ("surface", "lower"):
                row[h] = _belt_comparison(state, grid, prevailing, h)["ALL_core_bands"]["median_deg"]
                if k == "M0":
                    base = row
                row[h + "_delta"] = row[h] - base[h]
            rows.append(row)
    return rows


def main():
    frozen = json.loads((FREEZE / "manifest.json").read_text())
    inputs = frozen["input_files"]
    world, audit, _ = read_real_earth()
    if any(inputs[k] != v for k, v in audit["hashes"].items()) or compute_sha256(REF) != inputs[REF.name]:
        raise ValueError("Earth inputs changed since M5")
    ref = load_reference()
    checks = check_reference(*ref)
    grid, off, controls = _eval_earth(world, ref, CFG, M5)
    verify_freeze(grid, off, frozen)
    reference = reference_fields(ref, grid)
    runs, anomaly = experiments(grid, off)
    controls = temperature_controls(world, ref, controls, grid, anomaly)
    _, runs["M0"], controls["M0"] = _eval_earth(world, ref, CFG, CANDIDATE_MAP["M0_baseline"])
    scores = {k: _score_earth(grid, {"1b": runs[k], **controls[k]}, reference, CFG)
              for k in ("M0", *ARMS)}
    marks = {k: _evaluate_marks(s, scores["M0"]) for k, s in scores.items()}
    comparison_maps(grid, {"M0": runs["M0"], **runs}, "Earth", anomaly)
    ridges = ridge_samples(grid, runs, reference)
    sst = sst_scores(grid, anomaly, ref)
    dev = []
    regional_maps(grid, runs, reference, scores["off"]["scale_ms_per_rel"])
    for filename in DEV_WORLDS:
        dev.extend(procedural(Path(filename), inputs))

    for name in ("regions", "pressure", "gradients", "centres", "ocean_turning"):
        _write_csv(OUT / (name + ".csv"), [dict(arm=k, **r) for k, s in scores.items() for r in s[name]])
    for name, rows in (("ridges", ridges), ("sst", sst), ("development", dev)):
        _write_csv(OUT / (name + ".csv"), rows)

    annual = [r for r in sst if r["day"] == 0]
    mae = {key: float(np.mean([r[key] for r in annual])) for key in ("off_mae", "ocean_mae")}
    passed = []
    for k, m in marks.items():
        samples = [r for r in dev if r["arm"] == k]
        m["dev"] = dict(seams=sum(r["seams"] for r in samples),
                        surface=max(r["surface_delta"] for r in samples),
                        lower=max(r["lower_delta"] for r in samples))
        valid = (m["mark1_south_asia_1b"]["passed"] and m["mark2_non_regression"]["passed"]
                 and m["dev"]["seams"] == 0 and max(m["dev"]["surface"], m["dev"]["lower"]) <= 10)
        if k in ("terrain", "both"):
            samples = [r for r in ridges if r["arm"] == k]
            med = {field: float(np.median([r[field] for r in samples]))
                   for field in ("before_error", "after_error")}
            m["ridge_medians"] = med
            valid = valid and med["after_error"] < med["before_error"]
        if k in ("ocean", "both"):
            valid = valid and mae["ocean_mae"] < mae["off_mae"]
        if valid and k in ARMS:
            passed.append(k)
        print(k, m["mark1_south_asia_1b"]["arabian_jja_low"], m["dev"], valid)
    chosen = min(passed, key=lambda k: (int(k != "off") + int(k == "both"),
                 marks[k]["mark1_south_asia_1b"]["arabian_jja_low"]), default=None)
    result = dict(marks=marks, sst_mae=mae, passing=passed, selected=chosen,
                  scales=scores["off"]["scale_ms_per_rel"])
    (OUT / "results.json").write_text(json.dumps(result, indent=2, allow_nan=False) + "\n")
    here = Path(__file__).parent
    outputs = [*OUT.glob("*.csv"), OUT / "results.json", *OUT.glob("maps/**/*.png")]
    manifest = dict(protocol="6ede9f6", command="python3 -m tools.atmosphere.run_1d",
                    python=platform.python_version(), numpy=np.__version__, platform=platform.platform(),
                    checks=checks, freeze=frozen, regions=SEAS, ridges=RIDGES,
                    sst={p.name: compute_sha256(p) for p in (OUT / "sst.npz", OUT / "sst.blosc")},
                    code={str(p.relative_to(here)): compute_sha256(p) for p in sorted(here.rglob("*.py"))},
                    outputs={str(p.relative_to(OUT)): compute_sha256(p) for p in sorted(outputs)})
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    main()
