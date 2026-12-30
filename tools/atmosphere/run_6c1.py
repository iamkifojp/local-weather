# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 6C-1 runner: build canonical ERA5 Earth input, city stats, terrain baseline, and manifest.

Run with: .local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.run_6c1
See docs/atmosphere/6c1-earth-era5.md.
"""
from __future__ import annotations

import csv
import json
from pathlib import Path
import platform
import sys

import numpy as np

from .earth_6c1 import (
    CITIES_DIR,
    CLIMATE_NPZ,
    EARTH_BIN,
    EARTH_NPZ,
    ERA5_025_DIR,
    ERA5_COARSE_DIR,
    ROOT,
    build_earth_era5,
    decode_coarse_precip_annual,
    decode_era5_025,
    write_earth_bin,
)
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import DEFAULT_PRESET
from .terrain_1t3 import neighbours, unit


def _terrain_groups(land: np.ndarray, hill: np.ndarray, near: np.ndarray) -> dict[str, np.ndarray]:
    """Same terrain classification as tools.atmosphere.run_1t3.groups (inlined to avoid PIL import)."""
    good = near >= 0
    touch = lambda mask: (mask[near] & good).any(1)
    mountain, hills = land & (hill == 4), land & ((hill == 2) | (hill == 3))
    edge = land & ~mountain & touch(mountain)
    flat = land & (hill == 1)
    close = touch(mountain | hills)
    return {
        "mountain edge": edge,
        "mountainous": mountain,
        "hill edge": flat & touch(hills) & ~edge,
        "open": flat & ~close & ~touch(close),
    }

PREV_CITIES_JSON = Path(".local/atmosphere/4f/cities/era5.json")
PREV_CITIES_META = Path(".local/atmosphere/4f/cities/cities.json")
PREV_CITY_ORDER = ("London", "New York", "Beijing", "Cape Town", "Sydney")

SLUG_MAP = {
    "Numazu": "numazu",
    "Mumbai": "mumbai",
    "Ulaanbaatar": "ulaanbaatar",
    "Buenos Aires": "buenos_aires",
    "Seattle": "seattle",
    "Miami": "miami",
    "Hamburg": "hamburg",
    "Tromsø": "tromso",
    "Casey Station": "casey_station",
    "Anchorage": "anchorage",
    "Darwin": "darwin",
    "Singapore": "singapore",
    "Antofagasta": "antofagasta",
}

PRESSURE_CITIES = {
    "Hamburg": "pmsl_hamburg",
    "Halifax": "pmsl_halifax",
    "Sapporo": "pmsl_sapporo",
    "Seattle": "pmsl_seattle",
    "New York": "pmsl_new_york",
}

EXPECTED_HOURS = np.arange("2010-01-01", "2020-01-01", dtype="datetime64[h]")


def _city_stats(name: str, obj: dict, tile_info: dict, world, aux: dict[str, float]) -> dict:
    h = obj["hourly"]
    times = np.array(h["time"], dtype="datetime64[h]")
    if not np.array_equal(times, EXPECTED_HOURS):
        raise ValueError(f"{name}: unexpected timestamp sequence (len={len(times)})")
    if obj.get("hourly_units", {}).get("wind_speed_10m") != "m/s":
        raise ValueError(f"{name}: unexpected wind unit {obj.get('hourly_units')}")
    ws = np.asarray(h["wind_speed_10m"], dtype=np.float64)
    wd = np.asarray(h["wind_direction_10m"], dtype=np.float64)
    if not np.isfinite(ws).all() or np.any(ws < 0):
        raise ValueError(f"{name}: invalid wind speeds")
    if not np.isfinite(wd).all():
        missing_dir = int(np.sum(~np.isfinite(wd)))
        if missing_dir > 0:
            raise ValueError(f"{name}: {missing_dir} missing wind directions")

    obs_lat = float(obj["latitude"])
    obs_lon = float(obj["longitude"])
    dlat = abs(obs_lat - tile_info["lat"])
    dlon = abs((obs_lon - tile_info["lon"] + 180.0) % 360.0 - 180.0)

    years = times.astype("datetime64[Y]").astype(int) + 1970
    months = (times.astype("datetime64[M]").astype(int) % 12) + 1
    annual = [float(ws[years == y].mean()) for y in np.unique(years)]

    # Vector mean using meteorological "from" bearing convention (matches 4f/cities/compare.py)
    vec = ws * np.exp(1j * np.radians(wd))
    vmean = vec.mean()

    season_means = {
        "MAM": float(ws[np.isin(months, (3, 4, 5))].mean()),
        "JJA": float(ws[np.isin(months, (6, 7, 8))].mean()),
        "SON": float(ws[np.isin(months, (9, 10, 11))].mean()),
        "DJF": float(ws[np.isin(months, (12, 1, 2))].mean()),
    }

    ti = int(tile_info["tile"])
    return {
        "city": name,
        "split": tile_info["split"],
        "tile": ti,
        "tile_lat": round(float(world.lat_deg[ti]), 4),
        "tile_lon": round(float(world.lon_deg[ti]), 4),
        "tile_elev_m": round(float(world.elevation_m[ti]), 1),
        "tile_hilliness": int(world.hilliness[ti]),
        "tile_biome": str(world.biome_names[ti]),
        "tile_dist_km": tile_info["dist_km"],
        "obs_lat": round(obs_lat, 4),
        "obs_lon": round(obs_lon, 4),
        "obs_offset_deg": round(max(dlat, dlon), 4),
        "offset_flag": bool(max(dlat, dlon) >= 0.4),
        "era_winter_c": round(float(world.winter_temp_c[ti]), 2),
        "era_summer_c": round(float(world.summer_temp_c[ti]), 2),
        "era_rain_mm": round(float(world.annual_rainfall_mm[ti]), 1),
        "aridity_moisture": round(float(aux["aridity_moisture"]), 4),
        "continentality": round(float(aux["continentality"]), 4),
        "monsoon_strength": round(float(aux["monsoon_strength"]), 4),
        "hours": int(len(ws)),
        "mean_ms": round(float(ws.mean()), 4),
        "annual_min_ms": round(min(annual), 4),
        "annual_max_ms": round(max(annual), 4),
        "below_3_pct": round(float(100.0 * np.mean(ws < 3.0)), 2),
        "at_least_5_pct": round(float(100.0 * np.mean(ws >= 5.0)), 2),
        "p95_ms": round(float(np.percentile(ws, 95)), 4),
        "sd_ms": round(float(ws.std()), 4),
        "vector_ms": round(float(abs(vmean)), 4),
        "mean_from_deg": round(float(np.degrees(np.angle(vmean)) % 360.0), 2),
        "mam_ms": round(season_means["MAM"], 4),
        "jja_ms": round(season_means["JJA"], 4),
        "son_ms": round(season_means["SON"], 4),
        "djf_ms": round(season_means["DJF"], 4),
    }


def _collect_cities(world, tile_map: dict, aux_map: dict) -> tuple[list[dict], dict[str, dict]]:
    prev_obs = json.loads(PREV_CITIES_JSON.read_text())
    prev_meta = json.loads(PREV_CITIES_META.read_text())
    if len(prev_obs) != len(PREV_CITY_ORDER):
        raise ValueError("Expected 5 saved cities in 4f/cities/era5.json")
    raw_by_city: dict[str, dict] = {}
    for name, obj in zip(PREV_CITY_ORDER, prev_obs):
        if int(prev_meta[name][0]) != int(tile_map[name]["tile"]):
            raise ValueError(f"Tile mismatch for reused city {name}")
        raw_by_city[name] = obj
    for name, slug in SLUG_MAP.items():
        raw_by_city[name] = json.loads((CITIES_DIR / f"{slug}.json").read_text())

    rows = []
    for name, info in tile_map.items():
        if info["split"] not in ("calibration", "check"):
            continue
        rows.append(_city_stats(name, raw_by_city[name], info, world, aux_map[name]))
    rows.sort(key=lambda r: (0 if r["split"] == "calibration" else 1, r["city"]))

    # Write combined wind JSON (for 6C-2/6C-3/6C-4)
    (ROOT / "cities_era5.json").write_text(json.dumps(
        {r["city"]: raw_by_city[r["city"]] for r in rows},
        separators=(",", ":"),
    ))
    with (ROOT / "cities_summary.csv").open("w", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0].keys()), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    return rows, raw_by_city


def _collect_pressure(tile_map: dict) -> dict[str, dict]:
    out = {}
    summary = {}
    for name, slug in PRESSURE_CITIES.items():
        obj = json.loads((CITIES_DIR / f"{slug}.json").read_text())
        h = obj["hourly"]
        times = np.array(h["time"], dtype="datetime64[h]")
        if not np.array_equal(times, EXPECTED_HOURS):
            raise ValueError(f"{name} pmsl: unexpected timestamps")
        p = np.asarray(h["pressure_msl"], dtype=np.float64)
        if not np.isfinite(p).all() or np.any((p < 900.0) | (p > 1080.0)):
            raise ValueError(f"{name} pmsl: out of plausible range [{np.nanmin(p)}, {np.nanmax(p)}]")
        out[name] = obj
        summary[name] = {
            "tile": int(tile_map[name]["tile"]),
            "obs_lat": round(float(obj["latitude"]), 4),
            "obs_lon": round(float(obj["longitude"]), 4),
            "hours": int(len(p)),
            "min_hpa": round(float(p.min()), 2),
            "p01_hpa": round(float(np.percentile(p, 1)), 2),
            "median_hpa": round(float(np.median(p)), 2),
            "max_hpa": round(float(p.max()), 2),
        }
    # Supplementary record only, outside both wind scoring sets.
    wind = json.loads((CITIES_DIR / "halifax_wind.json").read_text())
    if any(wind[k] != out["Halifax"][k] for k in ("latitude", "longitude", "utc_offset_seconds")) or (
        wind["hourly"]["time"] != out["Halifax"]["hourly"]["time"]
        or wind["hourly_units"]["wind_speed_10m"] != "m/s"
    ):
        raise ValueError("Halifax wind and pressure must match by cell and UTC hour")
    speed = np.asarray(wind["hourly"]["wind_speed_10m"], dtype=float)
    if speed.shape != EXPECTED_HOURS.shape or not np.isfinite(speed).all() or np.any(speed < 0):
        raise ValueError("Invalid Halifax wind record")
    (CITIES_DIR / "cold_cyclone_pressure.json").write_text(json.dumps(out, separators=(",", ":")))
    return summary


def _terrain_edges_baseline(world) -> list[dict]:
    """Summarize saved 0.25 deg ERA5 wind (4B hourly.npz) across Real Earth terrain groups."""
    from .earth_6c1 import _interp_periodic

    era = np.load(".local/atmosphere/4b/hourly.npz")
    lat_s, lon_s = era["lat"].astype(np.float64), era["lon"].astype(np.float64)
    # Annual mean speed (average across 4 seasons x 4 synoptic hours)
    speed_ann = era["speed"].mean(axis=(0, 1), dtype=np.float64)
    u_ann = era["u"].mean(axis=(0, 1), dtype=np.float64)
    v_ann = era["v"].mean(axis=(0, 1), dtype=np.float64)
    # Also seasonal speeds (MAM, JJA, SON, DJF)
    sp_s = era["speed"].mean(axis=1, dtype=np.float64)

    speed_t = _interp_periodic(speed_ann, lat_s, lon_s, world.lat_deg, world.lon_deg)
    u_t = _interp_periodic(u_ann, lat_s, lon_s, world.lat_deg, world.lon_deg)
    v_t = _interp_periodic(v_ann, lat_s, lon_s, world.lat_deg, world.lon_deg)
    vec_t = np.hypot(u_t, v_t)
    sp_seas_t = [_interp_periodic(sp_s[k], lat_s, lon_s, world.lat_deg, world.lon_deg) for k in range(4)]

    pts = unit(world.lat_deg, world.lon_deg)
    near = neighbours(pts)
    g = _terrain_groups(world.is_land, world.hilliness.astype(int), near)
    study = world.is_land & (world.lat_deg > -60.0) & (world.lat_deg < 70.0)
    coast = world.is_land & (world.is_ocean[near] & (near >= 0)).any(axis=1)

    rows = []
    for label, mask in (
        ("mountain edge", study & g["mountain edge"]),
        ("hill edge", study & g["hill edge"]),
        ("open flat (inland)", study & g["open"] & ~coast),
        ("coast", study & coast),
        ("mountainous", study & g["mountainous"]),
    ):
        # The spherical tiles already sample approximately equal areas.
        tile_mean = lambda a: float(np.mean(a[mask]))
        rows.append({
            "group": label,
            "tiles": int(mask.sum()),
            "era5_mean_ms": round(tile_mean(speed_t), 3),
            "era5_median_ms": round(float(np.median(speed_t[mask])), 3),
            "era5_vector_ms": round(tile_mean(vec_t), 3),
            "era5_mam_ms": round(tile_mean(sp_seas_t[0]), 3),
            "era5_jja_ms": round(tile_mean(sp_seas_t[1]), 3),
            "era5_son_ms": round(tile_mean(sp_seas_t[2]), 3),
            "era5_djf_ms": round(tile_mean(sp_seas_t[3]), 3),
        })
    with (ROOT / "terrain_edges_era5.csv").open("w", newline="") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0].keys()), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    return rows


def _precip_crosscheck(climate: dict[str, np.ndarray], coarse: dict[str, np.ndarray]) -> dict:
    w_fine = np.cos(np.radians(climate["lat"]))[:, None] * np.ones_like(climate["annual_precip_mm"])
    w_coarse = np.cos(np.radians(coarse["lat"]))[:, None] * np.ones_like(coarse["annual_mm_full"])
    fine_mean = float(np.average(climate["annual_precip_mm"], weights=w_fine))
    coarse_full_mean = float(np.average(coarse["annual_mm_full"], weights=w_coarse))
    coarse_blocks_mean = float(np.average(coarse["annual_mm_blocks"], weights=w_coarse))
    return {
        "fine_20block_global_mm_yr": round(fine_mean, 1),
        "coarse_full366_global_mm_yr": round(coarse_full_mean, 1),
        "coarse_20block_global_mm_yr": round(coarse_blocks_mean, 1),
        "fine_vs_coarse_full_pct": round(100.0 * (fine_mean - coarse_full_mean) / coarse_full_mean, 2),
        "blocks_vs_full_same_grid_pct": round(100.0 * (coarse_blocks_mean - coarse_full_mean) / coarse_full_mean, 2),
    }


def _re_vs_era5_coarse_check(climate: dict[str, np.ndarray]) -> dict:
    """Cross-check decoded 0.25 deg 2m_temperature and SST against saved 1c/1d 128x64 fields."""
    c_ref = np.load(".local/atmosphere/1c/era5_monthly.npz")
    sst_ref = np.load(".local/atmosphere/1d/sst.npz")["sst"]
    t2m_c = c_ref["t2m"] - (273.15 if np.nanmean(c_ref["t2m"]) > 100 else 0.0)
    sst_c = sst_ref - (273.15 if np.nanmean(sst_ref) > 100 else 0.0)
    w_c = np.cos(np.radians(c_ref["lat"]))[:, None]
    w_f = np.cos(np.radians(climate["lat"]))[:, None]
    t2m_coarse_mean = float(np.sum(t2m_c.mean(axis=0) * w_c) / np.sum(w_c * np.ones_like(t2m_c[0])))
    t2m_fine_mean = float(np.sum(climate["t2m_c"].mean(axis=0) * w_f) / np.sum(w_f * np.ones_like(climate["t2m_c"][0])))
    sst_c_ann = np.nanmean(sst_c, axis=0)
    sst_f_ann = np.nanmean(climate["sst_c"], axis=0)
    mc = np.isfinite(sst_c_ann)
    mf = np.isfinite(sst_f_ann)
    wc_b = np.broadcast_to(w_c, sst_c_ann.shape)
    wf_b = np.broadcast_to(w_f, sst_f_ann.shape)
    return {
        "t2m_fine_global_c": round(t2m_fine_mean, 2),
        "t2m_coarse_global_c": round(t2m_coarse_mean, 2),
        "sst_fine_global_c": round(float(np.average(sst_f_ann[mf], weights=wf_b[mf])), 2),
        "sst_coarse_global_c": round(float(np.average(sst_c_ann[mc], weights=wc_b[mc])), 2),
    }


def main() -> None:
    print("1/5 Decoding WeatherBench 2 0.25 deg climate fields...", flush=True)
    if CLIMATE_NPZ.exists() and CLIMATE_NPZ.stat().st_size > 0:
        loaded = np.load(CLIMATE_NPZ)
        climate = {k: loaded[k] for k in loaded.files}
        print(f"  reused {CLIMATE_NPZ}", flush=True)
    else:
        climate = decode_era5_025()
    coarse = decode_coarse_precip_annual()
    precip_check = _precip_crosscheck(climate, coarse)
    temp_check = _re_vs_era5_coarse_check(climate)
    print("  precip cross-check:", precip_check, flush=True)
    print("  temp cross-check:  ", temp_check, flush=True)

    print("2/5 Building canonical 590,492-tile Earth input...", flush=True)
    world, stats = build_earth_era5(climate, DEFAULT_PRESET)
    tile_map = json.loads((CITIES_DIR / "tile_map.json").read_text())
    aux_map = write_earth_bin(world, tile_map)
    print("  Real Earth vs ERA5:", stats["real_earth_vs_era5"], flush=True)

    print("3/5 Collecting 18 city wind records (11 calibration + 7 check)...", flush=True)
    city_rows, _ = _collect_cities(world, tile_map, aux_map)
    flagged = [r["city"] for r in city_rows if r["offset_flag"]]
    print(f"  {len(city_rows)} cities verified; offset>=0.4 deg flags: {flagged}", flush=True)

    print("4/5 Collecting 5 cold-cyclone pressure records...", flush=True)
    pressure_summary = _collect_pressure(tile_map)
    print(f"  {len(pressure_summary)} pressure series verified.", flush=True)

    print("5/5 Summarizing ERA5 0.25 deg terrain-edge wind baseline...", flush=True)
    terrain_rows = _terrain_edges_baseline(world)
    for row in terrain_rows:
        print(" ", row, flush=True)

    # Manifest with SHA-256 hashes of inputs and outputs
    input_hashes = {
        "halifax_wind.json": compute_sha256(CITIES_DIR / "halifax_wind.json"),
        "4f_cities_era5.json": compute_sha256(PREV_CITIES_JSON),
        "4b_hourly.npz": compute_sha256(Path(".local/atmosphere/4b/hourly.npz")),
        "1c_era5_monthly.npz": compute_sha256(Path(".local/atmosphere/1c/era5_monthly.npz")),
        "1d_sst.npz": compute_sha256(Path(".local/atmosphere/1d/sst.npz")),
        "era5_coarse_precip": compute_sha256(ERA5_COARSE_DIR / "total_precipitation_24hr__0.0.0.0"),
        "era5_025_chunk_count": len(list(ERA5_025_DIR.glob("*__*"))),
    }
    output_hashes = {
        p.name: compute_sha256(p)
        for p in (
            CLIMATE_NPZ,
            EARTH_NPZ,
            EARTH_BIN,
            ROOT / "cities_era5.json",
            ROOT / "cities_summary.csv",
            ROOT / "terrain_edges_era5.csv",
            CITIES_DIR / "cold_cyclone_pressure.json",
        )
    }
    manifest = {
        "stage": "6C-1",
        "command": [sys.executable, "-B", "-m", "tools.atmosphere.run_6c1"],
        "environment": {"python": platform.python_version(), "numpy": np.__version__, "platform": platform.platform()},
        "sources": {
            "wb2_025": "gs://weatherbench2/datasets/era5-hourly-climatology/1990-2019_6h_1440x721.zarr",
            "wb2_coarse": "gs://weatherbench2/datasets/era5-hourly-climatology/1990-2019_6h_128x64_equiangular_with_poles_conservative.zarr",
            "open_meteo": "https://archive-api.open-meteo.com/v1/archive (models=era5, 2010-2019 UTC, CC BY 4.0)",
            "real_earth": str(DEFAULT_PRESET),
        },
        "attribution": "ERA5 data provided by Copernicus Climate Change Service (C3S), accessed via WeatherBench 2 and Open-Meteo (CC BY 4.0).",
        "input_hashes": input_hashes,
        "re_preset_hashes": stats["re_audit_hashes"],
        "output_hashes": output_hashes,
        "precip_crosscheck": precip_check,
        "temp_crosscheck": temp_check,
        "earth_stats": {k: v for k, v in stats.items() if k != "re_audit_hashes"},
        "terrain_edges": terrain_rows,
        "pressure_summary": pressure_summary,
        "offset_flags": flagged,
    }
    (ROOT / "manifest.json").write_text(json.dumps(manifest, indent=2, ensure_ascii=False) + "\n")
    print(f"Wrote {ROOT / 'manifest.json'}")


if __name__ == "__main__":
    main()
