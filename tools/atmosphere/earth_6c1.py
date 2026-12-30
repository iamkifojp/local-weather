# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 6C-1: canonical Earth input with Real Earth terrain and ERA5 0.25 deg climate.

See docs/atmosphere/6c1-earth-era5.md. All frozen Phase 1-4 modules remain untouched.
"""
from __future__ import annotations

import json
from pathlib import Path
import struct
import xml.etree.ElementTree as ET

import numpy as np

from .contract import WorldInput
from .model import ModelConfig, prepare_grid
from .readers.era5_1t3 import BLOCKS, SRC as AXES_SRC
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import DEFAULT_PRESET, _decode, read_real_earth
from .terrain_1t3 import unit

ROOT = Path(".local/atmosphere/6c1")
ERA5_025_DIR = ROOT / "era5_025"
ERA5_COARSE_DIR = ROOT / "era5_coarse"
CITIES_DIR = ROOT / "cities"
CLIMATE_NPZ = ROOT / "era5_025_climate.npz"
EARTH_NPZ = ROOT / "earth_era5.npz"
EARTH_BIN = ROOT / "earth_era5.bin"

SEASONS = ("MAM", "JJA", "SON", "DJF")
SEASON_BLOCKS = (BLOCKS[5], BLOCKS[20], BLOCKS[35], BLOCKS[50])
DAY_GROUPS = {5: (2, 3, 4), 20: (5, 6, 7), 35: (8, 9, 10), 50: (11, 0, 1)}
MONTH_DAYS = (31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31)


def _decode_blosc_array(path: Path, spec: dict) -> np.ndarray:
    from numcodecs import Blosc
    raw = np.frombuffer(Blosc().decode(path.read_bytes()), spec["dtype"])
    return raw.reshape(spec["chunks"])


def decode_era5_025() -> dict[str, np.ndarray]:
    """Decode 2m_temperature, sea_surface_temperature, and total_precipitation_24hr at 0.25 deg."""
    lat = _decode_blosc_array(AXES_SRC / "latitude.0", json.loads((AXES_SRC / "latitude.zarray").read_text()))
    lon = _decode_blosc_array(AXES_SRC / "longitude.0", json.loads((AXES_SRC / "longitude.zarray").read_text()))
    hour = _decode_blosc_array(AXES_SRC / "hour.0", json.loads((AXES_SRC / "hour.zarray").read_text()))
    day = _decode_blosc_array(AXES_SRC / "dayofyear.0", json.loads((AXES_SRC / "dayofyear.zarray").read_text()))
    if hour[:4].tolist() != [0, 6, 12, 18] or not np.array_equal(day, np.arange(1, 367)):
        raise ValueError("Unexpected WeatherBench 2 0.25 deg time axes")

    lat_order = np.argsort(lat)
    lon_order = np.argsort(lon)
    out: dict[str, np.ndarray] = {"lat": lat[lat_order].astype(np.float64), "lon": lon[lon_order].astype(np.float64)}

    for short, var, expected_unit, convert in (
        ("t2m_c", "2m_temperature", "K", lambda a: a - 273.15),
        ("sst_c", "sea_surface_temperature", "K", lambda a: a - 273.15),
        ("precip_mm_day", "total_precipitation_24hr", "m", lambda a: np.maximum(a, 0.0) * 1000.0),
    ):
        spec = json.loads((ERA5_025_DIR / f"{var}.zarray").read_text())
        attrs = json.loads((ERA5_025_DIR / f"{var}.zattrs").read_text())
        if attrs.get("_ARRAY_DIMENSIONS") != ["hour", "dayofyear", "latitude", "longitude"]:
            raise ValueError(f"Unexpected dimensions for {var}: {attrs.get('_ARRAY_DIMENSIONS')}")
        if attrs.get("units") != expected_unit:
            raise ValueError(f"Unexpected units for {var}: {attrs.get('units')} != {expected_unit}")

        seasons = []
        for blocks in SEASON_BLOCKS:
            if short == "sst_c":
                acc = np.zeros((721, 1440), dtype=np.float64)
                cnt = np.zeros((721, 1440), dtype=np.int32)
                for b in blocks:
                    c0 = _decode_blosc_array(ERA5_025_DIR / f"{var}__0.{b}", spec)  # (3, 3, 721, 1440)
                    c1 = _decode_blosc_array(ERA5_025_DIR / f"{var}__1.{b}", spec)[0:1]  # (1, 3, 721, 1440)
                    block = np.concatenate((c0, c1), axis=0)
                    valid = np.isfinite(block)
                    acc += np.where(valid, block, 0.0).sum(axis=(0, 1))
                    cnt += valid.sum(axis=(0, 1))
                mean = np.where(cnt > 0, acc / np.maximum(cnt, 1), np.nan)
            else:
                total = np.zeros((721, 1440), dtype=np.float64)
                for b in blocks:
                    c0 = _decode_blosc_array(ERA5_025_DIR / f"{var}__0.{b}", spec)
                    c1 = _decode_blosc_array(ERA5_025_DIR / f"{var}__1.{b}", spec)[0]
                    total += c0.sum(axis=(0, 1), dtype=np.float64) + c1.sum(axis=0, dtype=np.float64)
                mean = total / (4 * 3 * len(blocks))
            seasons.append(convert(mean))

        field = np.asarray(seasons, dtype=np.float64)[:, lat_order][:, :, lon_order]
        if short != "sst_c" and not np.isfinite(field).all():
            raise ValueError(f"Non-finite values in {var}")
        out[short] = field.astype(np.float32)

    out["annual_precip_mm"] = (out["precip_mm_day"].mean(axis=0, dtype=np.float64) * 365.25).astype(np.float32)
    np.savez_compressed(CLIMATE_NPZ, **out)
    return out


def decode_coarse_precip_annual() -> dict[str, np.ndarray]:
    """Decode full 366-day 128x64 total_precipitation_24hr for seasonal sampling cross-check."""
    coarse_src = Path(".local/atmosphere/1c/era5")
    meta = json.loads((coarse_src / "zmetadata.json").read_text())["metadata"]
    lat = _decode_blosc_array(coarse_src / "latitude__0", meta["latitude/.zarray"])
    lon = _decode_blosc_array(coarse_src / "longitude__0", meta["longitude/.zarray"])
    spec = json.loads((ERA5_COARSE_DIR / "total_precipitation_24hr.zarray").read_text())
    attrs = json.loads((ERA5_COARSE_DIR / "total_precipitation_24hr.zattrs").read_text())
    if attrs.get("_ARRAY_DIMENSIONS") != ["hour", "dayofyear", "longitude", "latitude"]:
        raise ValueError(f"Unexpected coarse precip dims: {attrs.get('_ARRAY_DIMENSIONS')}")
    if attrs.get("units") != "m":
        raise ValueError(f"Unexpected coarse precip units: {attrs.get('units')}")
    raw = _decode_blosc_array(ERA5_COARSE_DIR / "total_precipitation_24hr__0.0.0.0", spec)  # (4, 366, 128, 64)
    mm_day_full = np.maximum(raw, 0.0).mean(axis=(0, 1), dtype=np.float64) * 1000.0
    annual_mm = (mm_day_full * 365.25).T  # (lat, lon)
    lat_order = np.argsort(lat)
    lon_order = np.argsort(lon)
    annual_mm = annual_mm[lat_order][:, lon_order]

    # Also compute the 20-block subset on the same coarse grid for exact apples-to-apples comparison
    block_days = np.concatenate([np.arange(b * 3, b * 3 + 3) for blocks in SEASON_BLOCKS for b in blocks])
    mm_day_blocks = np.maximum(raw[:, block_days], 0.0).mean(axis=(0, 1), dtype=np.float64) * 1000.0
    annual_blocks_mm = (mm_day_blocks * 365.25).T[lat_order][:, lon_order]
    return {
        "lat": lat[lat_order].astype(np.float64),
        "lon": lon[lon_order].astype(np.float64),
        "annual_mm_full": annual_mm,
        "annual_mm_blocks": annual_blocks_mm,
    }


def _interp_periodic(field_2d: np.ndarray, lat_src: np.ndarray, lon_src: np.ndarray,
                     lat_q: np.ndarray, lon_q: np.ndarray) -> np.ndarray:
    """Bilinear interpolation on regular lat (ascending) x lon (0..360 periodic) grid."""
    if np.any(np.diff(lat_src) <= 0) or np.any(np.diff(lon_src) <= 0):
        raise ValueError("Source grid axes must be strictly ascending")
    # Pad longitude with periodic wrap at lon_src[0] + 360
    lon_pad = np.concatenate((lon_src, [lon_src[0] + 360.0]))
    fld = np.concatenate((field_2d, field_2d[:, :1]), axis=1)

    q_lat = np.clip(lat_q, lat_src[0], lat_src[-1])
    q_lon = np.mod(lon_q, 360.0)
    # Shift into [lon_pad[0], lon_pad[-1]]
    q_lon = np.where(q_lon < lon_pad[0], q_lon + 360.0, q_lon)

    iy = np.clip(np.searchsorted(lat_src, q_lat, side="right") - 1, 0, len(lat_src) - 2)
    ix = np.clip(np.searchsorted(lon_pad, q_lon, side="right") - 1, 0, len(lon_pad) - 2)

    wy = (q_lat - lat_src[iy]) / (lat_src[iy + 1] - lat_src[iy])
    wx = (q_lon - lon_pad[ix]) / (lon_pad[ix + 1] - lon_pad[ix])

    v00 = fld[iy, ix]
    v01 = fld[iy, ix + 1]
    v10 = fld[iy + 1, ix]
    v11 = fld[iy + 1, ix + 1]
    return ((1.0 - wy) * ((1.0 - wx) * v00 + wx * v01) + wy * ((1.0 - wx) * v10 + wx * v11)).astype(np.float64)


def _interp_sst_coastal_aware(sst_2d: np.ndarray, t2m_2d: np.ndarray, lat_src: np.ndarray, lon_src: np.ndarray,
                              lat_q: np.ndarray, lon_q: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Interpolate SST without spreading land NaNs across coastal ocean tiles.

    Returns (values, fallback_mask) where fallback_mask is True where no finite SST corner existed
    (sea ice, lakes, narrow inland seas) and 2 m air temperature was used instead.
    """
    lon_pad = np.concatenate((lon_src, [lon_src[0] + 360.0]))
    sst_p = np.concatenate((sst_2d, sst_2d[:, :1]), axis=1)
    t2m_p = np.concatenate((t2m_2d, t2m_2d[:, :1]), axis=1)

    q_lat = np.clip(lat_q, lat_src[0], lat_src[-1])
    q_lon = np.mod(lon_q, 360.0)
    q_lon = np.where(q_lon < lon_pad[0], q_lon + 360.0, q_lon)

    iy = np.clip(np.searchsorted(lat_src, q_lat, side="right") - 1, 0, len(lat_src) - 2)
    ix = np.clip(np.searchsorted(lon_pad, q_lon, side="right") - 1, 0, len(lon_pad) - 2)

    wy = (q_lat - lat_src[iy]) / (lat_src[iy + 1] - lat_src[iy])
    wx = (q_lon - lon_pad[ix]) / (lon_pad[ix + 1] - lon_pad[ix])

    w00 = (1.0 - wy) * (1.0 - wx)
    w01 = (1.0 - wy) * wx
    w10 = wy * (1.0 - wx)
    w11 = wy * wx

    v00, v01, v10, v11 = sst_p[iy, ix], sst_p[iy, ix + 1], sst_p[iy + 1, ix], sst_p[iy + 1, ix + 1]
    w_sum = (np.where(np.isfinite(v00), w00, 0.0) + np.where(np.isfinite(v01), w01, 0.0)
             + np.where(np.isfinite(v10), w10, 0.0) + np.where(np.isfinite(v11), w11, 0.0))
    val_sum = (np.where(np.isfinite(v00), w00 * v00, 0.0) + np.where(np.isfinite(v01), w01 * v01, 0.0)
               + np.where(np.isfinite(v10), w10 * v10, 0.0) + np.where(np.isfinite(v11), w11 * v11, 0.0))

    air = (w00 * t2m_p[iy, ix] + w01 * t2m_p[iy, ix + 1] + w10 * t2m_p[iy + 1, ix] + w11 * t2m_p[iy + 1, ix + 1])
    fallback = w_sum <= 1e-12
    out = np.where(fallback, air, val_sum / np.maximum(w_sum, 1e-12))
    return out.astype(np.float64), fallback


def build_earth_era5(climate: dict[str, np.ndarray] | None = None, preset: Path = DEFAULT_PRESET) -> tuple[WorldInput, dict]:
    """Combine Real Earth terrain/coastlines with ERA5 0.25 deg daily-free seasonal climate."""
    if climate is None:
        loaded = np.load(CLIMATE_NPZ)
        climate = {k: loaded[k] for k in loaded.files}

    re_world, re_audit, re_ref = read_real_earth(preset)
    hilliness = _decode(ET.parse(preset / "TerrainData.xml").getroot(), "tileHilliness", "u1").astype(np.uint8)
    lat_s, lon_s = climate["lat"], climate["lon"]
    lat_t, lon_t = re_world.lat_deg, re_world.lon_deg

    # Seasons index: 0=MAM, 1=JJA, 2=SON, 3=DJF
    air_jja = _interp_periodic(climate["t2m_c"][1], lat_s, lon_s, lat_t, lon_t)
    air_djf = _interp_periodic(climate["t2m_c"][3], lat_s, lon_s, lat_t, lon_t)
    sea_jja, fb_jja = _interp_sst_coastal_aware(climate["sst_c"][1], climate["t2m_c"][1], lat_s, lon_s, lat_t, lon_t)
    sea_djf, fb_djf = _interp_sst_coastal_aware(climate["sst_c"][3], climate["t2m_c"][3], lat_s, lon_s, lat_t, lon_t)
    annual_rain = np.maximum(_interp_periodic(climate["annual_precip_mm"], lat_s, lon_s, lat_t, lon_t), 0.0)

    north = lat_t >= 0.0
    water = ~re_world.is_land
    winter = np.where(water, np.where(north, sea_djf, sea_jja), np.where(north, air_djf, air_jja))
    summer = np.where(water, np.where(north, sea_jja, sea_djf), np.where(north, air_jja, air_djf))
    sst_fallback = water & np.where(north, fb_djf | fb_jja, fb_jja | fb_djf)

    # Sanity check: ensure no NaNs on any tile
    for name, arr in (("winter_temp_c", winter), ("summer_temp_c", summer), ("annual_rainfall_mm", annual_rain)):
        if not np.isfinite(arr).all():
            raise ValueError(f"Non-finite values in {name}")

    prov = dict(re_world.field_provenance)
    prov["winter_temp_c"] = {"status": "supplied", "units": "°C", "valid_count": int(len(winter)), "missing_count": 0,
                             "source": "ERA5 0.25 deg (00/06/12/18 UTC daily mean, no diurnal swing)"}
    prov["summer_temp_c"] = {"status": "supplied", "units": "°C", "valid_count": int(len(summer)), "missing_count": 0,
                             "source": "ERA5 0.25 deg (00/06/12/18 UTC daily mean, no diurnal swing)"}
    prov["annual_rainfall_mm"] = {"status": "supplied", "units": "mm/year", "valid_count": int(len(annual_rain)), "missing_count": 0,
                                  "source": "ERA5 0.25 deg total_precipitation_24hr (20x3d seasonal blocks)"}
    prov["sst_fallback_tiles"] = {"ocean": int((sst_fallback & re_world.is_ocean).sum()),
                                  "other_water": int((sst_fallback & re_world.is_other_water).sum())}

    world = WorldInput(
        source_name="primor.realearth+era5_025",
        world_id="Real Earth (ERA5 0.25)",
        input_path=str(CLIMATE_NPZ),
        input_sha256=compute_sha256(CLIMATE_NPZ),
        seed=None,
        average_tile_span_deg=None,
        tile_ids=re_world.tile_ids.copy(),
        lon_deg=lat_t * 0 + lon_t,
        lat_deg=lat_t.copy(),
        is_land=re_world.is_land.copy(),
        is_ocean=re_world.is_ocean.copy(),
        is_other_water=re_world.is_other_water.copy(),
        elevation_m=re_world.elevation_m.copy(),
        winter_temp_c=winter,
        summer_temp_c=summer,
        belt_lat_deg=lat_t.copy(),
        storm_track_north=np.zeros(360),
        storm_track_south=np.zeros(360),
        biome_names=list(re_world.biome_names) if re_world.biome_names else None,
        field_provenance=prov,
        annual_rainfall_mm=annual_rain,
        hilliness=hilliness,
    )
    world.validate()
    grid = prepare_grid(world, ModelConfig())
    if any(not np.isfinite(v).all() for v in vars(grid).values() if isinstance(v, np.ndarray)):
        raise ValueError("Prepared grid contains non-finite values")

    np.savez_compressed(
        EARTH_NPZ,
        tile_ids=world.tile_ids,
        lon_deg=world.lon_deg,
        lat_deg=world.lat_deg,
        is_land=world.is_land,
        is_ocean=world.is_ocean,
        is_other_water=world.is_other_water,
        elevation_m=world.elevation_m,
        winter_temp_c=world.winter_temp_c,
        summer_temp_c=world.summer_temp_c,
        belt_lat_deg=world.belt_lat_deg,
        storm_track_north=world.storm_track_north,
        storm_track_south=world.storm_track_south,
        annual_rainfall_mm=world.annual_rainfall_mm,
        hilliness=hilliness,
        sst_fallback=sst_fallback,
        biome_names=np.asarray(world.biome_names),
    )

    stats = {
        "tile_count": int(world.tile_count),
        "populated_cells": int(grid.metadata["populated_cells"]),
        "sst_fallback_ocean": int((sst_fallback & world.is_ocean).sum()),
        "sst_fallback_other_water": int((sst_fallback & world.is_other_water).sum()),
        "real_earth_vs_era5": _compare_world_stats(re_world, re_ref, world),
        "re_audit_hashes": re_audit["hashes"],
    }
    return world, stats


def _compare_world_stats(re_world: WorldInput, re_ref: dict, era_world: WorldInput) -> dict:
    def row(mask: np.ndarray) -> dict:
        # The spherical tiles already sample approximately equal areas.
        tile_mean = lambda a: float(np.mean(a[mask]))
        return {
            "count": int(mask.sum()),
            "re_winter_c": round(tile_mean(re_world.winter_temp_c), 2),
            "era_winter_c": round(tile_mean(era_world.winter_temp_c), 2),
            "re_summer_c": round(tile_mean(re_world.summer_temp_c), 2),
            "era_summer_c": round(tile_mean(era_world.summer_temp_c), 2),
            "re_rain_mm": round(tile_mean(re_ref["rainfall_mm"]), 1),
            "era_rain_mm": round(tile_mean(era_world.annual_rainfall_mm), 1),
        }
    return {
        "land": row(re_world.is_land),
        "ocean": row(re_world.is_ocean),
        "ocean_tropics_20": row(re_world.is_ocean & (np.abs(re_world.lat_deg) <= 20.0)),
        "other_water": row(re_world.is_other_water),
    }


def _lookalikes_standalone(cities: dict[str, dict], count: int = 60) -> dict[str, dict[str, float]]:
    """Same nearest-climate-analogue median as tools.atmosphere.cities_2c.lookalikes (no PIL import)."""
    from .readers.planetsmith_tsv import read_planetsmith_tsv

    dev_names = ("11-dev", "11-dev-earth30", "11-dev-earth40")
    parts = []
    for name in dev_names:
        world, _ = read_planetsmith_tsv(Path(f".local/11g-typhoon/full-local-weather-{name}.tsv"))
        extra = np.loadtxt(Path(f".local/atmosphere/2b/{name}.tsv"), delimiter="\t", skiprows=1, usecols=(0, 5, 7))
        order = np.argsort(extra[:, 0].astype(np.int64))
        extra = extra[order]
        tid_order = np.argsort(world.tile_ids)
        if not np.array_equal(world.tile_ids[tid_order], extra[:, 0].astype(np.int64)):
            raise ValueError(f"Tile ID mismatch joining {name}")
        inv = np.empty_like(tid_order)
        inv[tid_order] = np.arange(len(tid_order))
        rain = extra[inv, 1]
        monsoon = extra[inv, 2]
        land = world.is_land
        parts.append(np.stack([
            np.abs(world.lat_deg[land]),
            world.winter_temp_c[land],
            world.summer_temp_c[land],
            rain[land],
            world.aridity_moisture[land],
            world.continentality[land],
            monsoon[land],
        ]))
    v = np.concatenate(parts, axis=1)
    out = {}
    for city_name, c in cities.items():
        gap = (
            ((v[0] - abs(c["lat"])) / 5.0) ** 2
            + ((v[1] - c["winter"]) / 3.0) ** 2
            + ((v[2] - c["summer"]) / 3.0) ** 2
            + (np.log((v[3] + 20.0) / (c["rain"] + 20.0)) / 0.2) ** 2
        )
        near = np.argsort(gap)[:count]
        med = np.median(v[4:, near], axis=1)
        out[city_name] = {
            "aridity_moisture": float(med[0]),
            "continentality": float(med[1]),
            "monsoon_strength": float(med[2]),
        }
    return out


def write_earth_bin(world: WorldInput, tile_map: dict) -> dict[str, dict[str, float]]:
    """Write C#-readable binary matching .local/atmosphere/4f/cities/input.py for all 18 wind cities."""
    wind_cities = {n: v for n, v in tile_map.items() if v["split"] in ("calibration", "check")}
    # Compute Planetsmith lookalikes from the ERA5 temps & annual rainfall on each city's tile
    aux = _lookalikes_standalone({
        n: {
            "lat": float(world.lat_deg[v["tile"]]),
            "winter": float(world.winter_temp_c[v["tile"]]),
            "summer": float(world.summer_temp_c[v["tile"]]),
            "rain": float(world.annual_rainfall_mm[v["tile"]]),
        }
        for n, v in wind_cities.items()
    })

    xyz = unit(world.lat_deg, world.lon_deg)
    hill = world.hilliness
    with EARTH_BIN.open("wb") as f:
        f.write(struct.pack("<i", int(world.tile_count)))
        for arr in (
            world.lon_deg, world.lat_deg, world.elevation_m,
            world.winter_temp_c, world.summer_temp_c,
            world.is_land, world.is_ocean,
            world.storm_track_north, world.storm_track_south,
        ):
            np.asarray(arr, dtype="<f8").tofile(f)
        for name, info in wind_cities.items():
            i = int(info["tile"])
            near = []
            candidates = np.where((xyz @ xyz[i]) > np.cos(np.radians(2.0)))[0]
            seen = {i}
            edge = [i]
            for step in (1, 2, 3):
                ring = []
                for k in edge:
                    for j in candidates[(xyz[candidates] @ xyz[k]) > np.cos(np.radians(0.4))]:
                        jj = int(j)
                        if jj not in seen:
                            seen.add(jj)
                            ring.append(jj)
                            near.append((jj, step, int(hill[jj])))
                edge = ring
            f.write(struct.pack(
                "<ii4di",
                i, int(hill[i]),
                float(world.annual_rainfall_mm[i]),
                float(aux[name]["aridity_moisture"]),
                float(aux[name]["continentality"]),
                float(aux[name]["monsoon_strength"]),
                len(near),
            ))
            for row in near:
                f.write(struct.pack("<iii", *row))
    return {n: {k: float(aux[n][k]) for k in ("aridity_moisture", "continentality", "monsoon_strength")} for n in wind_cities}


def load_earth_era5() -> WorldInput:
    """Load the canonical 6C-1 Earth WorldInput from .local/atmosphere/6c1/earth_era5.npz."""
    d = np.load(EARTH_NPZ, allow_pickle=True)
    world = WorldInput(
        source_name="primor.realearth+era5_025",
        world_id="Real Earth (ERA5 0.25)",
        input_path=str(EARTH_NPZ),
        input_sha256=compute_sha256(EARTH_NPZ),
        seed=None,
        average_tile_span_deg=None,
        tile_ids=d["tile_ids"],
        lon_deg=d["lon_deg"],
        lat_deg=d["lat_deg"],
        is_land=d["is_land"].astype(bool),
        is_ocean=d["is_ocean"].astype(bool),
        is_other_water=d["is_other_water"].astype(bool),
        elevation_m=d["elevation_m"],
        winter_temp_c=d["winter_temp_c"],
        summer_temp_c=d["summer_temp_c"],
        belt_lat_deg=d["belt_lat_deg"],
        storm_track_north=d["storm_track_north"],
        storm_track_south=d["storm_track_south"],
        biome_names=d["biome_names"].tolist(),
        annual_rainfall_mm=d["annual_rainfall_mm"],
        hilliness=d["hilliness"],
    )
    world.validate()
    return world
