# SPDX-License-Identifier: GPL-3.0-or-later
"""Score the one 1R prescription against frozen M5. Run with python3 -m tools.atmosphere.run_1r."""
from dataclasses import replace
import json
from pathlib import Path
import platform
import time

import numpy as np

from . import regional
from .contract import angular_diff_deg
from .geography import offshore
from .model import prepare_grid, spherical_gradient
from .monsoon import CANDIDATE_MAP, annual_mean, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import read_real_earth
from .render import CMAP_DIVERGING_PRES, CMAP_DIVERGING_TEMP, _compose_grid, _render_panel
from .render_1c import LAYERS, NAMES, _region
from .run_1a import _seam_and_geometry_checks
from .run_1c import (HEIGHTS, HIGH_GROUND_M, REF, SEASONS, check_reference, interpolate,
                     load_reference, reference_fields, region_mask, season_mean)
from .run_1d import CFG, FREEZE, M5, SEAS, verify_freeze
from .run_1m import ARABIAN, _eval_earth, _evaluate_marks, _score_earth, _write_csv

OUT = Path(".local/atmosphere/1r")
SST = Path(".local/atmosphere/1d/sst.npz")
Z850 = Path(".local/atmosphere/1d-gradient/z850.npz")
PRESSURE_BOX = (40, 100, -35, 35)
UPWELLING_BOX = (48, 62, 3, 22)
SOUTH_ASIA = ("Arabian Sea", "India and Bay of Bengal")


def prescribed_runs(world, ref, grid, system):
    """1B plus the same three ERA5 temperature substitutions as 1M."""
    data, lat, lon, days = ref

    def substituted(mask, months):
        t = interpolate(season_mean(data["t2m"], days, months), lat, lon, world.lat_deg, world.lon_deg)
        return prepare_grid(replace(world, winter_temp_c=np.where(mask, t, world.winter_temp_c),
                                    summer_temp_c=np.where(mask, t, world.summer_temp_c)), CFG)

    runs = {"1b": {d: regional.prescribe(grid, d, system) for d in SEASONS}}
    for name, mask in (("observed_land", world.is_land), ("observed_ocean", world.is_ocean),
                       ("observed_temperature", np.ones_like(world.is_land, dtype=bool))):
        mean = annual_mean(substituted(mask, tuple(range(12))))
        runs[name] = {d: regional.prescribe(substituted(mask, months), d, system, annual=mean,
                                            observed_ocean=name != "observed_land")
                      for d, months in SEASONS.items()}
    return runs


def pressure_checks(grid, states, reference, phi):
    """Anomalies use 1C's global low-ground mean. Force bearings are of regional mean vectors."""
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat))
    low = grid.land_elev_m * grid.land_frac <= HIGH_GROUND_M
    box = region_mask(lat, lon, PRESSURE_BOX) & low

    def anomaly(p):
        return p - np.average(p[low], weights=area[low])

    def bearing(p, mask):
        x, y = spherical_gradient(p, grid.lat_centers, CFG.grid_deg)
        return float(np.degrees(np.arctan2(*(-np.average(a[mask], weights=area[mask]) for a in (x, y)))) % 360)

    rmse = {}
    for d in SEASONS:
        gap = anomaly(states[d].p_sfc_rel_hpa) - anomaly(reference[d]["msl"])
        rmse[str(d)] = float(np.sqrt(np.average(gap[box]**2, weights=area[box])))
    sea = region_mask(lat, lon, ARABIAN) & low
    force = {}
    for name, mask in (("all", sea), ("south", sea & (lat < 15)), ("north", sea & (lat >= 15))):
        model, observed = bearing(states[20].p_low_rel_hpa, mask), bearing(phi, mask)
        force[name] = dict(model_to=model, era5_to=observed, error=float(angular_diff_deg(model, observed)))
    return dict(rmse_hpa=rmse, lower_force=force)


def sst_table(grid, ref, fields):
    """1D zonal centring, mask and weights for each named {day: anomaly} field. Day 0 is annual."""
    _, lat, lon, days = ref
    xx, yy = np.meshgrid(grid.lon_centers, grid.lat_centers)
    weights = np.cos(np.radians(yy))
    with np.load(SST) as data:
        if not np.array_equal(lat, data["lat"]) or not np.array_equal(lon, data["lon"]):
            raise ValueError("SST axes differ from 1C")
        monthly = data["sst"]
    rows, annual_maps = [], {}
    for d, months in {0: tuple(range(12)), **SEASONS}.items():
        field = season_mean(monthly, days, months)
        mass = interpolate(np.isfinite(field).astype(float), lat, lon, yy, xx)
        observed = interpolate(np.nan_to_num(field), lat, lon, yy, xx) / np.maximum(mass, 1e-9)
        valid = (grid.ocean_frac >= .9) & (mass > 0)

        def centre(a):
            mean = np.where(valid, a, 0).sum(axis=1) / np.maximum(valid.sum(axis=1), 1)
            return np.where(valid, a - mean[:, None], np.nan)

        actual = centre(observed)
        predicted = {k: centre(v[d]) for k, v in fields.items()}
        if d == 0:
            annual_maps = {"ERA5 annual SST": actual, **predicted}
        for name, box in {**SEAS, "Western Arabian Sea": UPWELLING_BOX}.items():
            mask = region_mask(yy, xx, box) & valid

            def avg(values):
                return float(np.average(values[mask], weights=weights[mask]))

            row = dict(day=d, region=name, cells=int(mask.sum()), observed=avg(actual), zero_mae=avg(abs(actual)))
            for k, p in predicted.items():
                row[k + "_mean"], row[k + "_mae"] = avg(p), avg(abs(actual - p))
            rows.append(row)
    return rows, annual_maps


def timings(grid, system, repeats=30):
    """Interleaved four-date cost on prepared grids. Offline Python only."""
    samples = {"M5": [], "1R": []}
    for n in range(repeats + 1):
        for name, run in (("M5", lambda d: evaluate_monsoon_date(grid, d, CFG, M5)),
                          ("1R", lambda d: regional.prescribe(grid, d, system))):
            start = time.perf_counter()
            for d in SEASONS:
                run(d)
            if n:  # The first pass only warms caches.
                samples[name].append(1000 * (time.perf_counter() - start))
    return {k: dict(median_ms=float(np.median(v)), p95_ms=float(np.percentile(v, 95)), samples=repeats)
            for k, v in samples.items()}


def maps(grid, runs, reference, scales, sst_maps):
    out = OUT / "maps"
    out.mkdir(parents=True, exist_ok=True)
    high = grid.land_elev_m * grid.land_frac > HIGH_GROUND_M
    for name, box in (("Indian_Ocean", (35, 110, -35, 35)), ("East_Asia", (100, 165, 10, 58))):
        panels = [_region(grid, (getattr(states[d], h).u, getattr(states[d], h).v),
                          (reference[d]["u" + LAYERS[h][0]], reference[d]["v" + LAYERS[h][0]]), box,
                          f"{k} | {NAMES[d]} | {LAYERS[h][1]}", LAYERS[h][2], 1, CFG.calm_threshold,
                          scales[h], mask_high=high if h == "lower" else None)
                  for k, states in runs.items() for d in (20, 50) for h in ("surface", "lower")]
        _compose_grid(panels, 4, "Stage 1R | " + name.replace("_", " "),
                      "Orange model, blue ERA5. Shared M5 scales. Gray excludes high ground at 850 hPa.",
                      out / (name + ".png"))
    area = np.cos(np.radians(grid.lat_centers))[:, None] * np.ones_like(grid.land_frac)
    panels = []
    for d in (20, 50):
        for k, p in (*((k, s[d].p_sfc_rel_hpa) for k, s in runs.items()), ("ERA5", reference[d]["msl"])):
            anomaly = p - np.average(p[~high], weights=area[~high])
            panels.append(_render_panel(np.where(high, np.nan, anomaly), grid.land_frac, -25, 25,
                                        CMAP_DIVERGING_PRES, f"{k} | {NAMES[d]}", "hPa from global mean"))
    _compose_grid(panels, 3, "Stage 1R | Sea-level pressure", "Gray excludes high ground.", out / "pressure.png")
    panels = [_render_panel(a, grid.land_frac, -5, 5, CMAP_DIVERGING_TEMP, k, "deg C from zonal mean")
              for k, a in sst_maps.items()]
    _compose_grid(panels, 3, "Stage 1R | Annual offshore temperature", "Gray excludes land and missing SST.",
                  out / "sst.png")


def decide(marks, scores, pressure, sst, health):
    """The committed protocol's requirements, one entry each."""
    def cell(run, region, height):
        return next(r for r in scores[run]["regions"] if (r["input"], r["region"], r["height"], r["day"]) ==
                    ("1b", region, height, 20))["within_45"]

    area = {f"{region} {h}": dict(M5=cell("M5", region, h), prescribed=cell("1R", region, h))
            for region in SOUTH_ASIA for h in ("surface", "lower")}
    annual = [r for r in sst if r["day"] == 0 and r["region"] in SEAS]
    mae = {k: float(np.mean([r[k + "_mae"] for r in annual])) for k in ("zero", "1D", "1R")}
    m = marks["1R"]
    gates = dict(
        south_asia_1b=m["mark1_south_asia_1b"]["passed"],
        non_regression_vs_1c=m["mark2_non_regression"]["passed"],
        within_45_area=all(v["prescribed"] > v["M5"] for v in area.values()),
        summer_pressure_rmse=pressure["1R"]["rmse_hpa"]["20"] < pressure["M5"]["rmse_hpa"]["20"],
        lower_force_bearing=(pressure["1R"]["lower_force"]["all"]["error"] <
                             pressure["M5"]["lower_force"]["all"]["error"]),
        south_asia_era5_land=m["isolated_controls"]["observed_land"]["south_asia"]["passed"],
        south_asia_era5_all=m["mark1_south_asia_obs_temp"]["passed"],
        annual_sst=mae["1R"] < mae["1D"],
        finite=health["1R"]["nonfinite"] == 0,
        seams=health["1R"]["seams"] == 0)
    return gates, area, mae


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    frozen = json.loads((FREEZE / "manifest.json").read_text())
    world, audit, _ = read_real_earth()
    if (any(frozen["input_files"][k] != v for k, v in audit["hashes"].items())
            or compute_sha256(REF) != frozen["input_files"][REF.name]):
        raise ValueError("Earth inputs changed since M5")
    ref = load_reference()
    checks = check_reference(*ref)
    grid, off, controls = _eval_earth(world, ref, CFG, M5)
    verify_freeze(grid, off, frozen)
    reference = reference_fields(ref, grid)
    _, baseline, baseline_controls = _eval_earth(world, ref, CFG, CANDIDATE_MAP["M0_baseline"])
    system = regional.prepare(world, grid)
    prescribed = prescribed_runs(world, ref, grid, system)
    inputs = {"M0": {"1b": baseline, **baseline_controls}, "M5": {"1b": off, **controls}, "1R": prescribed}
    runs = {k: v["1b"] for k, v in inputs.items()}
    scores = {k: _score_earth(grid, v, reference, CFG) for k, v in inputs.items()}
    marks = {k: _evaluate_marks(s, scores["M0"]) for k, s in scores.items()}
    versus_m5 = _evaluate_marks(scores["1R"], scores["M5"])["mark2_non_regression"]

    xx, yy = np.meshgrid(grid.lon_centers, grid.lat_centers)
    with np.load(Z850) as z:
        phi = interpolate(z["phi"], z["lat"], z["lon"], yy, xx)
    pressure = {k: pressure_checks(grid, s, reference, phi) for k, s in runs.items()}
    inferred = offshore(grid, off)
    sst, sst_maps = sst_table(grid, ref, {
        "1D": {d: inferred for d in (0, *SEASONS)},
        "1R": {0: system.persistent + .25*system.upwelling, **{d: regional.sst(system, d) for d in SEASONS}}})
    health = {k: dict(nonfinite=sum(int((~np.isfinite(a)).sum()) for states in v.values() for s in states.values()
                                    for a in (s.p_sfc_rel_hpa, s.p_low_rel_hpa, s.p_upp_rel_hpa,
                                              *(getattr(getattr(s, h), c) for h in HEIGHTS for c in "uv"))),
                      seams=sum(_seam_and_geometry_checks(s, grid)["seam_flagged_rows"] for s in v["1b"].values()))
              for k, v in inputs.items()}
    gates, area, mae = decide(marks, scores, pressure, sst, health)

    for name in ("regions", "pressure", "gradients", "centres"):
        _write_csv(OUT / (name + ".csv"), [dict(run=k, **r) for k, s in scores.items() for r in s[name]])
    _write_csv(OUT / "sst.csv", sst)
    maps(grid, {k: runs[k] for k in ("M5", "1R")}, reference, scores["M5"]["scale_ms_per_rel"], sst_maps)
    result = dict(revision=regional.REVISION, all_passed=all(gates.values()), gates=gates, within_45=area,
                  annual_sst_mae=mae, marks=marks, regression_vs_m5=versus_m5, pressure=pressure,
                  health=health, timings=timings(grid, system))
    (OUT / "results.json").write_text(json.dumps(result, indent=2, allow_nan=False) + "\n")
    here = Path(__file__).parent
    outputs = [*OUT.glob("*.csv"), OUT / "results.json", *OUT.glob("maps/*.png")]
    manifest = dict(protocol="f7d5c31", command="python3 -m tools.atmosphere.run_1r",
                    python=platform.python_version(), numpy=np.__version__, platform=platform.platform(),
                    checks=checks, freeze=frozen, references={str(p): compute_sha256(p) for p in (REF, SST, Z850)},
                    code={str(p.relative_to(here)): compute_sha256(p) for p in sorted(here.rglob("*.py"))},
                    outputs={str(p.relative_to(OUT)): compute_sha256(p) for p in sorted(outputs)})
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
    for name, passed in gates.items():
        print("PASS" if passed else "FAIL", name)


if __name__ == "__main__":
    main()
