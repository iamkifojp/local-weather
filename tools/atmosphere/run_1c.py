# SPDX-License-Identifier: GPL-3.0-or-later
"""Run the frozen 1A model on Real Earth and score it against ERA5. No tuning.

Protocol and results: docs/atmosphere/1c-earth-comparison.md.
"""
from __future__ import annotations

import csv
from dataclasses import replace
import json
from pathlib import Path
import platform
import subprocess

import numpy as np

from .contract import angular_diff_deg, vec_to_bearing_from_scalar
from .model import ModelConfig, evaluate_date, prepare_grid
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import read_real_earth

OUT = Path(".local/atmosphere/1c")
REF = OUT / "era5_monthly.npz"
# Real months (0 = January) matched to the model's sample days.
SEASONS = {5: (2, 3, 4), 20: (5, 6, 7), 35: (8, 9, 10), 50: (11, 0, 1)}
HEIGHTS = {"surface": ("10", 1.0), "lower": ("850", 1.0), "upper": ("250", 2.0)}
HIGH_GROUND_M = 1500.0
REGIONS = {
    "Japan": (128, 146, 30, 45),
    "Arabian Sea": (55, 72, 8, 22),
    "India and Bay of Bengal": (75, 95, 8, 24),
    "North Atlantic westerlies": (-50, -10, 42, 57),
    "North Pacific westerlies": (160, -140, 38, 52),
    "North Pacific trades": (-170, -120, 10, 20),
    "North Atlantic trades": (-55, -25, 10, 20),
    "South Pacific trades": (-150, -100, -20, -10),
    "South Atlantic trades": (-30, 5, -22, -8),
    "Southern Indian Ocean westerlies": (40, 110, -55, -42),
    "South Pacific westerlies": (-170, -90, -55, -42),
    "Northern Australia": (120, 145, -20, -10),
}


def season_mean(monthly, month_days, months):
    return np.average(monthly[list(months)], axis=0, weights=month_days[list(months)])


def interpolate(field, lat, lon, to_lat, to_lon):
    """Bilinear on the sphere's lat/lon grid with periodic longitude (lon starts at 0)."""
    step = 360.0 / len(lon)
    x = np.mod(np.asarray(to_lon, float) - lon[0], 360.0) / step
    j = np.floor(x).astype(int) % len(lon)
    tx = x - np.floor(x)
    i = np.clip(np.searchsorted(lat, to_lat, side="right") - 1, 0, len(lat) - 2)
    ty = (np.asarray(to_lat, float) - lat[i]) / (lat[i + 1] - lat[i])
    k = (j + 1) % len(lon)
    return ((1 - ty) * ((1 - tx) * field[i, j] + tx * field[i, k])
            + ty * ((1 - tx) * field[i + 1, j] + tx * field[i + 1, k]))


def region_mask(lat2, lon2, box):
    west, east, south, north = box
    mask = ((lat2 >= south) & (lat2 <= north)
            & (np.mod(lon2 - west, 360.0) <= np.mod(east - west, 360.0)))
    if not mask.any():
        raise ValueError(f"Empty region {box}")
    return mask


def weighted_median(values, weights):
    order = np.argsort(values)
    total = np.cumsum(weights[order])
    return float(values[order][np.searchsorted(total, total[-1] / 2)])


def score(mu, mv, ru, rv, mask, weights, ref_calm, model_calm):
    """Compare model and reference winds inside one mask."""
    w = weights[mask]
    a, b, c, d = (x[mask] for x in (mu, mv, ru, rv))
    moving = (np.hypot(a, b) >= model_calm) & (np.hypot(c, d) >= ref_calm)
    error = angular_diff_deg(np.degrees(np.arctan2(a, b)), np.degrees(np.arctan2(c, d)))
    mean = [float(np.average(x, weights=w)) for x in (a, b, c, d)]
    m_from = vec_to_bearing_from_scalar(mean[0], mean[1], model_calm)
    r_from = vec_to_bearing_from_scalar(mean[2], mean[3], ref_calm)
    regional = None if m_from is None or r_from is None else angular_diff_deg(m_from, r_from)
    label = ("calm" if regional is None else "agrees" if regional <= 45
             else "partial" if regional <= 90 else "opposes")
    return dict(
        cells=int(mask.sum()), model_from=m_from, ref_from=r_from, regional_error=regional, label=label,
        model_speed=float(np.hypot(*mean[:2])), ref_speed_ms=float(np.hypot(*mean[2:])),
        median_cell_error=weighted_median(error[moving], w[moving]) if moving.any() else None,
        within_45=float(w[moving & (error <= 45)].sum() / w[moving].sum()) if moving.any() else None,
        calm_share=float(1 - w[moving].sum() / w.sum()))


def vector_correlation(mu, mv, ru, rv, w):
    """Cosine similarity of two vector fields. 1 = same pattern, 0 = unrelated, -1 = reversed."""
    return float(np.sum(w * (mu * ru + mv * rv))
                 / np.sqrt(np.sum(w * (mu**2 + mv**2)) * np.sum(w * (ru**2 + rv**2))))


def load_reference():
    data = dict(np.load(REF))
    return data, data.pop("lat"), data.pop("lon"), data.pop("month_days")


def check_reference(data, lat, lon, days):
    """Known features that fail if axes, levels, signs or units are wrong."""
    def at(name, day, x, y):
        return float(interpolate(season_mean(data[name], days, SEASONS[day]), lat, lon,
                                 np.array([y]), np.array([x]))[0])
    south = (lat <= -45) & (lat >= -55)
    values = dict(
        siberia_minus_aleutians_hpa=at("msl", 50, 100, 50) - at("msl", 50, 180, 52),
        arabian_jja=[at("u10", 20, 62, 14), at("v10", 20, 62, 14)],
        arabian_djf=[at("u10", 50, 62, 14), at("v10", 50, 62, 14)],
        southern_u850=[float(season_mean(data["u850"], days, m)[south].mean()) for m in SEASONS.values()],
        tibet_minus_bengal_c=at("t2m", 20, 88, 33) - at("t2m", 20, 90, 14),
        max_u250=float(data["u250"].max()), mean_msl_hpa=float(data["msl"].mean()))
    ok = (values["siberia_minus_aleutians_hpa"] > 0 and min(values["arabian_jja"]) > 0
          and max(values["arabian_djf"]) < 0 and min(values["southern_u850"]) > 0
          and values["tibet_minus_bengal_c"] < 0)
    if not ok:
        raise ValueError(f"Reference check failed: {values}")
    return values


def evaluate(world, reference, cfg):
    """Return grid and unchanged, belts-only and observed-temperature states by day."""
    data, lat, lon, days = reference
    grid = prepare_grid(world, cfg)
    belts_cfg = replace(cfg, thermal_enabled=False)
    states = {"unchanged": {}, "belts_only": {}, "observed_temperature": {}}
    observed = {}
    for day in cfg.sample_days:
        day = int(day)
        t = interpolate(season_mean(data["t2m"], days, SEASONS[day]), lat, lon, world.lat_deg, world.lon_deg)
        observed[day] = prepare_grid(replace(world, winter_temp_c=t, summer_temp_c=t), cfg)
        states["unchanged"][day] = evaluate_date(grid, day, cfg)
        states["belts_only"][day] = evaluate_date(grid, day, belts_cfg)
        states["observed_temperature"][day] = evaluate_date(observed[day], day, cfg)
    return grid, observed, states


def reference_fields(reference, grid, shift=0):
    data, lat, lon, days = reference
    lon2, lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
    return {day: {k: interpolate(season_mean(data[k], days, [(m + shift) % 12 for m in months]),
                                 lat, lon, lat2, lon2) for k in data}
            for day, months in SEASONS.items()}


def winds(states, run, day, height):
    layer = (getattr(states["unchanged"][day], "shared_ctrl_" + height) if run == "shared_flow"
             else getattr(states[run][day], height))
    return layer.u, layer.v


def compare(grid, observed, states, reference, cfg):
    lon2, lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat2))
    low_ground = grid.land_elev_m * grid.land_frac <= HIGH_GROUND_M
    everywhere = np.ones_like(low_ground)
    masks = {h: low_ground if h == "lower" else everywhere for h in HEIGHTS}
    boxes = {name: region_mask(lat2, lon2, box) for name, box in REGIONS.items()}
    ref = {s: reference_fields(reference, grid, s) for s in (-1, 0, 1)}
    runs = ("unchanged", "shared_flow", "belts_only", "observed_temperature")
    rows, globe, turning = [], [], []
    for run in runs:
        for shift in (0,) if run != "unchanged" else (-1, 0, 1):
            for height, (code, calm) in HEIGHTS.items():
                for day in SEASONS:
                    mu, mv = winds(states, run, day, height)
                    ru, rv = (ref[shift][day][c + code] for c in "uv")
                    key = dict(run=run, month_shift=shift, height=height, day=day)
                    m = masks[height]
                    globe.append({**key, **score(mu, mv, ru, rv, m, area, calm, cfg.calm_threshold),
                                  "vector_correlation": vector_correlation(
                                      mu[m], mv[m], ru[m], rv[m], area[m])})
                    for name, box in boxes.items():
                        rows.append({"region": name, **key,
                                     **score(mu, mv, ru, rv, box & m, area, calm, cfg.calm_threshold)})
    lookup = {(r["region"], r["run"], r["height"], r["day"]): r for r in rows if r["month_shift"] == 0}
    for name in REGIONS:
        for run in runs:
            for height in HEIGHTS:
                a, b = lookup[name, run, height, 20], lookup[name, run, height, 50]
                turn = {k: None if a[k] is None or b[k] is None else angular_diff_deg(a[k], b[k])
                        for k in ("model_from", "ref_from")}
                turning.append(dict(region=name, run=run, height=height,
                                    model_turn=turn["model_from"], ref_turn=turn["ref_from"]))

    scales = {}
    for height, (code, _) in HEIGHTS.items():
        m, top, bottom = masks[height], 0.0, 0.0
        for day in SEASONS:
            mu, mv = winds(states, "unchanged", day, height)
            ru, rv = (ref[0][day][c + code] for c in "uv")
            top += float(np.sum((area * np.hypot(mu, mv) * np.hypot(ru, rv))[m]))
            bottom += float(np.sum((area * (mu**2 + mv**2))[m]))
        scales[height] = top / bottom  # speed only, so direction errors do not shrink it

    def anomaly(p):
        return p - np.average(p[low_ground], weights=area[low_ground])

    pressure = []
    for run in ("unchanged", "belts_only", "observed_temperature"):
        for day in SEASONS:
            p, r = anomaly(states[run][day].p_sfc_rel_hpa), anomaly(ref[0][day]["msl"])
            w = area * low_ground
            pressure.append(dict(run=run, day=day, correlation=float(
                np.sum(w * p * r) / np.sqrt(np.sum(w * p * p) * np.sum(w * r * r))),
                model_std=float(np.sqrt(np.average(p**2, weights=w))),
                ref_std_hpa=float(np.sqrt(np.average(r**2, weights=w)))))

    # Where the pressure patterns differ, split into the model's two sources.
    centres = []
    for name, box in {"Northwest India and Pakistan": (65, 80, 24, 32), "Siberia": (95, 125, 45, 58),
                      "Aleutians": (165, -165, 45, 58)}.items():
        m = region_mask(lat2, lon2, box) & low_ground
        for day in (20, 50):
            state = states["unchanged"][day]
            mean = {k: float(np.average(v[m], weights=area[m])) for k, v in (
                ("era5_anomaly", anomaly(ref[0][day]["msl"])), ("model_anomaly", anomaly(state.p_sfc_rel_hpa)),
                ("belt_part", state.p_belt_rel_hpa), ("thermal_part", state.p_therm_rel_hpa),
                ("observed_temperature_anomaly", anomaly(states["observed_temperature"][day].p_sfc_rel_hpa)))}
            centres.append(dict(place=name, day=day, cells=int(m.sum()), **mean))

    # Turning between the two lowest heights over open ocean.
    turning_with_height = []
    for south, north in ((5, 20), (35, 55)):
        band = (grid.ocean_frac > .9) & (np.abs(lat2) >= south) & (np.abs(lat2) < north)
        for day in (20, 50):
            state, f = states["unchanged"][day], ref[0][day]
            entry = dict(latitude=[south, north], day=day)
            for who, calm, a, b in (
                    ("model", cfg.calm_threshold, (state.surface.u, state.surface.v), (state.lower.u, state.lower.v)),
                    ("era5", 1.0, (f["u10"], f["v10"]), (f["u850"], f["v850"]))):
                m = band & (np.hypot(*a) >= calm) & (np.hypot(*b) >= calm)
                turn = angular_diff_deg(np.degrees(np.arctan2(*a)), np.degrees(np.arctan2(*b)))
                entry[who] = weighted_median(turn[m], area[m])
            turning_with_height.append(entry)

    temperature = []
    places = {"East Asia land": (105, 122, 28, 45, "land"), "Northwest Pacific": (145, 170, 28, 45, "sea"),
              "India land": (72, 88, 10, 28, "land"), "Arabian Sea": (55, 72, 8, 22, "sea"),
              "North Atlantic": (-50, -10, 42, 57, "sea"), "Southern Ocean": (40, 110, -55, -42, "sea"),
              "Siberia": (90, 130, 50, 65, "land")}
    for name, (*box, kind) in places.items():
        m = region_mask(lat2, lon2, box) & ((grid.land_frac >= .8) if kind == "land" else (grid.land_frac <= .2))
        for day in SEASONS:
            temperature.append(dict(place=name, day=day, cells=int(m.sum()), **{
                k: float(np.average(states[r][day].t_sl_c[m], weights=area[m]))
                for k, r in (("input_c", "unchanged"), ("era5_c", "observed_temperature"))}))
    zonal = {day: {r: states[r][day].t_sl_c.mean(axis=1).round(2).tolist()
                   for r in ("unchanged", "observed_temperature")} for day in SEASONS}
    return dict(regions=rows, globe=globe, seasonal_turning=turning, scale_ms_per_rel=scales,
                pressure=pressure, pressure_centres=centres,
                turning_with_height=turning_with_height, temperature=temperature, zonal_temperature=zonal), ref[0]


def audit_bathymetry(world, grid, states, ref, cfg):
    """Separate seafloor bathymetry roughness drag from surface turning and wind errors."""
    flat_world = replace(world, elevation_m=np.where(world.is_land, world.elevation_m, 0.0))
    flat_grid = prepare_grid(flat_world, cfg)
    flat_states = {int(day): evaluate_date(flat_grid, int(day), cfg) for day in cfg.sample_days}
    lon2, lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat2))
    everywhere = np.ones_like(area, dtype=bool)

    roughness = {}
    for name, mask in (
        ("ocean_gt_90", grid.ocean_frac > 0.9),
        ("coastal", (grid.land_frac > 0.05) & (grid.ocean_frac > 0.05)),
        ("land_gt_90", grid.land_frac > 0.9),
    ):
        vals = grid.elev_std_m[mask]
        roughness[name] = dict(
            cells=int(mask.sum()),
            median=float(np.median(vals)),
            p90=float(np.percentile(vals, 90)),
        )

    turning = []
    for south, north in ((5, 20), (35, 55)):
        band = (grid.ocean_frac > 0.9) & (np.abs(lat2) >= south) & (np.abs(lat2) < north)
        for day in (20, 50):
            entry = dict(latitude=[south, north], day=day)
            for label, st in (("real_bathy", states["unchanged"][day]), ("flat_ocean", flat_states[day])):
                m = band & (st.surface.speed >= cfg.calm_threshold) & (st.lower.speed >= cfg.calm_threshold)
                turn = angular_diff_deg(
                    np.degrees(np.arctan2(st.surface.u, st.surface.v)),
                    np.degrees(np.arctan2(st.lower.u, st.lower.v)),
                )
                entry[label] = weighted_median(turn[m], area[m])
                entry[f"{label}_r_sfc_eff"] = weighted_median(st.r_sfc_eff[m], area[m])
            turning.append(entry)

    regional_flat = {}
    for name, box in REGIONS.items():
        m = region_mask(lat2, lon2, box)
        regional_flat[name] = {
            str(day): score(flat_states[day].surface.u, flat_states[day].surface.v,
                            ref[day]["u10"], ref[day]["v10"], m, area, 1.0, cfg.calm_threshold)["regional_error"]
            for day in SEASONS
        }

    globe_flat = {
        str(day): score(flat_states[day].surface.u, flat_states[day].surface.v,
                        ref[day]["u10"], ref[day]["v10"], everywhere, area, 1.0, cfg.calm_threshold)["median_cell_error"]
        for day in (20, 50)
    }

    return dict(
        elev_std_m=roughness,
        turning_with_height=turning,
        surface_regional_error_flat_ocean=regional_flat,
        globe_surface_median_flat_ocean=globe_flat,
    )


def write_csv(path, rows):
    with path.open("w", newline="") as f:
        writer = csv.DictWriter(f, rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)


def main():
    cfg = ModelConfig()
    frozen = subprocess.run(["git", "diff", "--quiet", "0fb0ab1", "--",
                             "tools/atmosphere/model.py", "tools/atmosphere/contract.py"])
    if frozen.returncode:
        raise ValueError("Model or contract differs from frozen 0fb0ab1")
    reference = load_reference()
    checks = check_reference(*reference)
    print("Reference checks passed:", json.dumps(checks))
    world, audit, _ = read_real_earth()
    grid, observed, states = evaluate(world, reference, cfg)
    results, ref = compare(grid, observed, states, reference, cfg)
    results["bathymetry_roughness"] = audit_bathymetry(world, grid, states, ref, cfg)
    for by_day in states.values():
        for state in by_day.values():
            for h in HEIGHTS:
                if not np.isfinite(getattr(state, h).speed).all():
                    raise ValueError("Non-finite wind")

    # Keep the unchanged run for 1D.
    fields = {f"{h}_{c}_day{d}": getattr(getattr(s, h), c)
              for d, s in states["unchanged"].items() for h in HEIGHTS for c in "uv"}
    fields.update({f"{n}_day{d}": getattr(s, a) for d, s in states["unchanged"].items()
                   for n, a in (("p_sfc", "p_sfc_rel_hpa"), ("p_low", "p_low_rel_hpa"),
                                ("p_upp", "p_upp_rel_hpa"), ("t_sl", "t_sl_c"))})
    np.savez_compressed(OUT / "unchanged_run.npz", lat=grid.lat_centers, lon=grid.lon_centers, **fields)
    write_csv(OUT / "regions.csv", results["regions"])
    write_csv(OUT / "globe.csv", results["globe"])
    (OUT / "results.json").write_text(json.dumps(results, indent=1) + "\n")

    from .render_1c import render
    maps = render(grid, states["unchanged"], ref, results["scale_ms_per_rel"], OUT / "maps", cfg)
    here = Path(__file__).parent
    manifest = dict(
        stage="1C", command="python3 -m tools.atmosphere.run_1c", config=cfg.to_dict(),
        environment=dict(python=platform.python_version(), numpy=np.__version__, platform=platform.platform()),
        input_sha256=world.input_sha256, input_files=audit["hashes"], grid=grid.metadata,
        reference_sha256=compute_sha256(REF), reference_source=json.loads(REF.with_suffix(".json").read_text()),
        reference_checks=checks, protocol_commit="0592704",
        code_sha256={n: compute_sha256(here / n) for n in (
            "contract.py", "model.py", "run_1c.py", "render_1c.py",
            "readers/real_earth.py", "readers/era5_climatology.py")},
        outputs={p.name: compute_sha256(p) for p in (
            OUT / "unchanged_run.npz", OUT / "regions.csv", OUT / "globe.csv", OUT / "results.json",
            *map(Path, maps))})
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
    print(f"Scored {len(REGIONS)} regions. Wrote {OUT}")


if __name__ == "__main__":
    main()
