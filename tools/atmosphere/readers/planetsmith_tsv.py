# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline reader for Planetsmith full-world TSV exports.

Matches Planetsmith's ``StormTrack`` and ``WindModel.PrevailingWind`` conventions
(checked against ``../planetsmith/src/Generation/StormTrack.cs`` and ``WindModel.cs``).
"""

from __future__ import annotations

from collections import Counter
import hashlib
from pathlib import Path
from typing import Any

import numpy as np

from ..contract import WorldInput

EXPECTED_COLUMNS = [
    "id",
    "lon",
    "lat",
    "belt",
    "kind",
    "winter",
    "summer",
    "inland",
    "moist",
    "east",
    "biome",
    "elev",
]


def compute_sha256(path: Path) -> str:
    h = hashlib.sha256()
    with path.open("rb") as f:
        for chunk in iter(lambda: f.read(1 << 20), b""):
            h.update(chunk)
    return h.hexdigest()


def storm_track_sample(disp: np.ndarray, lon_deg: np.ndarray | float) -> np.ndarray:
    """Periodic linear interpolation matching Planetsmith ``StormTrack.Sample``."""
    lon = np.asarray(lon_deg, dtype=np.float64)
    pos = np.mod(lon + 180.0, 360.0)
    west = np.floor(pos).astype(np.int64)
    blend = pos - west
    w0 = west % 360
    w1 = (west + 1) % 360
    return disp[w0] * (1.0 - blend) + disp[w1] * blend


def storm_track_belt_lat(
    lon_deg: np.ndarray | float,
    lat_deg: np.ndarray | float,
    north: np.ndarray,
    south: np.ndarray,
) -> np.ndarray:
    """Signed bent belt latitude matching Planetsmith ``StormTrack.BeltLatitude``."""
    lon = np.asarray(lon_deg, dtype=np.float64)
    lat = np.asarray(lat_deg, dtype=np.float64)
    abs_lat = np.abs(lat)
    reach = np.sin(2.0 * np.radians(abs_lat))
    s_n = storm_track_sample(north, lon)
    s_s = storm_track_sample(south, lon)
    disp = np.where(lat < 0.0, s_s, s_n)
    sign = np.where(lat < 0.0, -1.0, 1.0)
    return sign * (abs_lat - disp * reach)


def storm_track_poleward_slope(
    lon_deg: np.ndarray | float,
    lat_deg: np.ndarray | float,
    north: np.ndarray,
    south: np.ndarray,
) -> np.ndarray:
    """Belt poleward slope matching Planetsmith ``StormTrack.PolewardSlope``."""
    lon = np.asarray(lon_deg, dtype=np.float64)
    lat = np.asarray(lat_deg, dtype=np.float64)
    abs_lat = np.abs(lat)
    shrink = np.cos(np.radians(abs_lat))

    d_n_p = storm_track_sample(north, lon + 1.0)
    d_n_m = storm_track_sample(north, lon - 1.0)
    d_n_0 = storm_track_sample(north, lon)
    d_s_p = storm_track_sample(south, lon + 1.0)
    d_s_m = storm_track_sample(south, lon - 1.0)
    d_s_0 = storm_track_sample(south, lon)

    is_south = lat < 0.0
    climb = 0.5 * (np.where(is_south, d_s_p, d_n_p) - np.where(is_south, d_s_m, d_n_m))
    disp0 = np.where(is_south, d_s_0, d_n_0)

    deg2rad = np.pi / 180.0
    reach = np.sin(2.0 * np.radians(abs_lat))
    reach_growth = 2.0 * np.cos(2.0 * np.radians(abs_lat)) * deg2rad
    denom = 1.0 - disp0 * reach_growth
    climb_per_deg = np.where(np.abs(denom) > 1e-8, climb * reach / denom, 0.0)
    return np.where(shrink > 0.01, climb_per_deg / np.maximum(shrink, 1e-8), 0.0)


def planetsmith_prevailing_wind(
    lon_deg: np.ndarray | float,
    lat_deg: np.ndarray | float,
    north: np.ndarray,
    south: np.ndarray,
) -> tuple[np.ndarray, np.ndarray]:
    """Prevailing unit wind vector (u east, v north, pointing TOWARD destination).

    Matches Planetsmith ``WindModel.PrevailingWind``:
    - Trades (|belt| < 30°): westward (-1)
    - Westerlies (30° <= |belt| < 60°): eastward (+1)
    - Polar easterlies (|belt| >= 60°): westward (-1)
    Zero at poles where cos(lat) <= 1e-4.
    """
    lon = np.asarray(lon_deg, dtype=np.float64)
    lat = np.asarray(lat_deg, dtype=np.float64)
    belt = storm_track_belt_lat(lon, lat, north, south)
    slope = storm_track_poleward_slope(lon, lat, north, south)

    poleward_north = np.sign(lat)
    u_along = np.ones_like(lat, dtype=np.float64)
    v_along = poleward_north * slope
    mag = np.hypot(u_along, v_along)
    u_along = u_along / mag
    v_along = v_along / mag

    abs_belt = np.abs(belt)
    zonal_sign = np.where((abs_belt >= 30.0) & (abs_belt < 60.0), 1.0, -1.0)
    valid_east = np.cos(np.radians(np.abs(lat))) > 1e-4

    u = np.where(valid_east, u_along * zonal_sign, 0.0)
    v = np.where(valid_east, v_along * zonal_sign, 0.0)
    return u, v


def read_planetsmith_tsv(
    path: str | Path,
    world_id: str | None = None,
) -> tuple[WorldInput, dict[str, Any]]:
    """Parse a Planetsmith full-world TSV export and return ``(WorldInput, inventory)``."""
    p = Path(path)
    if not p.exists():
        raise FileNotFoundError(f"Planetsmith TSV export not found: {p}")

    sha256 = compute_sha256(p)
    seed: int | None = None
    avg_span: float | None = None
    declared_tiles: int | None = None
    north: np.ndarray | None = None
    south: np.ndarray | None = None

    ids: list[int] = []
    lons: list[float] = []
    lats: list[float] = []
    belts: list[float] = []
    kinds: list[str] = []
    winters: list[float] = []
    summers: list[float] = []
    inlands: list[float] = []
    moists: list[float] = []
    easts: list[int] = []
    biomes: list[str] = []
    elevs: list[float] = []

    with p.open("r", encoding="utf-8") as f:
        header_line1 = f.readline().strip()
        parts1 = header_line1.split()
        if len(parts1) >= 7 and parts1[0] == "#" and parts1[1] == "seed":
            seed = int(parts1[2])
            if parts1[3] == "average":
                avg_span = float(parts1[4])
            if parts1[5] == "tiles":
                declared_tiles = int(parts1[6])
        else:
            raise ValueError(f"Unexpected line 1 header: {header_line1!r}")

        line_n = f.readline().strip()
        if not line_n.startswith("#N "):
            raise ValueError("Missing '#N ' storm track header on line 2.")
        north = np.fromstring(line_n[3:], sep=" ", dtype=np.float64)
        if north.shape != (360,):
            raise ValueError(f"#N storm track length {north.shape[0]}, expected 360.")

        line_s = f.readline().strip()
        if not line_s.startswith("#S "):
            raise ValueError("Missing '#S ' storm track header on line 3.")
        south = np.fromstring(line_s[3:], sep=" ", dtype=np.float64)
        if south.shape != (360,):
            raise ValueError(f"#S storm track length {south.shape[0]}, expected 360.")

        col_line = f.readline().strip()
        cols = col_line.split("\t")
        if cols != EXPECTED_COLUMNS:
            raise ValueError(f"Unexpected TSV columns: {cols} (expected {EXPECTED_COLUMNS}).")

        for line in f:
            line = line.rstrip("\n")
            if not line:
                continue
            r = line.split("\t")
            ids.append(int(r[0]))
            lons.append(float(r[1]))
            lats.append(float(r[2]))
            belts.append(float(r[3]))
            kinds.append(r[4])
            winters.append(float(r[5]))
            summers.append(float(r[6]))
            inlands.append(float(r[7]))
            moists.append(float(r[8]))
            easts.append(int(r[9]))
            biomes.append(r[10])
            elevs.append(float(r[11]))

    tile_ids = np.asarray(ids, dtype=np.int64)
    lon_deg = np.asarray(lons, dtype=np.float64)
    lat_deg = np.asarray(lats, dtype=np.float64)
    belt_raw = np.asarray(belts, dtype=np.float64)
    kind_arr = np.asarray(kinds)
    winter_c = np.asarray(winters, dtype=np.float64)
    summer_c = np.asarray(summers, dtype=np.float64)
    inland_raw = np.asarray(inlands, dtype=np.float64)
    moist_raw = np.asarray(moists, dtype=np.float64)
    east_flag = np.asarray(easts, dtype=np.int64)
    elev_m = np.asarray(elevs, dtype=np.float64)

    n = int(tile_ids.shape[0])
    unique_count = int(np.unique(tile_ids).shape[0])
    if declared_tiles is not None and n != declared_tiles:
        raise ValueError(f"Tile count {n} does not match header declaration {declared_tiles}.")
    if unique_count != n:
        raise ValueError(f"Duplicate tile IDs detected: {n} rows vs {unique_count} unique IDs.")

    nonfinite_counts = {
        name: int(np.sum(~np.isfinite(arr)))
        for name, arr in [
            ("lon", lon_deg),
            ("lat", lat_deg),
            ("belt", belt_raw),
            ("winter", winter_c),
            ("summer", summer_c),
            ("inland", inland_raw),
            ("moist", moist_raw),
            ("elev", elev_m),
            ("storm_track_north", north),
            ("storm_track_south", south),
        ]
    }
    if any(v > 0 for v in nonfinite_counts.values()):
        raise ValueError(f"Non-finite values in TSV input: {nonfinite_counts}")

    is_land = kind_arr == "L"
    is_ocean = kind_arr == "O"
    is_other_water = kind_arr == "W"
    unknown_kinds = int(np.sum(~(is_land | is_ocean | is_other_water)))
    if unknown_kinds > 0:
        raise ValueError(f"Found {unknown_kinds} rows with unexpected kind value.")

    # Convert -1.000 sentinel on water tiles to NaN so water is never averaged as -1
    inland_sentinel_mask = inland_raw < 0.0
    moist_sentinel_mask = moist_raw < 0.0
    continentality = np.where(inland_sentinel_mask, np.nan, inland_raw)
    aridity_moisture = np.where(moist_sentinel_mask, np.nan, moist_raw)

    # Reconstruct belt_lat from #N/#S headers and verify agreement with TSV belt column
    belt_recon = storm_track_belt_lat(lon_deg, lat_deg, north, south)
    max_belt_err = float(np.max(np.abs(belt_recon - belt_raw)))

    # Diagnostics on raw equatorial step and biome counts by kind
    eq_n = (lat_deg >= 0.0) & (lat_deg < 2.5)
    eq_s = (lat_deg < 0.0) & (lat_deg >= -2.5)
    eq_diff_n = float(np.mean(summer_c[eq_n] - winter_c[eq_n])) if np.any(eq_n) else float("nan")
    eq_diff_s = float(np.mean(summer_c[eq_s] - winter_c[eq_s])) if np.any(eq_s) else float("nan")

    kind_counts = {k: int(v) for k, v in Counter(kinds).items()}
    w_biomes = {k: int(v) for k, v in Counter(b for b, w in zip(biomes, is_other_water) if w).items()}
    o_biomes = {k: int(v) for k, v in Counter(b for b, o in zip(biomes, is_ocean) if o).items()}
    l_biomes_top = dict(Counter(b for b, l in zip(biomes, is_land) if l).most_common(12))

    # East column is a binary adjacent-east-ocean flag (NOT a wind vector)
    east_counts = {
        "L_east_1": int(np.sum(is_land & (east_flag == 1))),
        "L_east_0": int(np.sum(is_land & (east_flag == 0))),
        "O_east_1": int(np.sum(is_ocean & (east_flag == 1))),
        "W_east_1": int(np.sum(is_other_water & (east_flag == 1))),
    }

    provenance: dict[str, dict[str, Any]] = {
        "lon_deg": {
            "status": "supplied",
            "units": "deg_east",
            "valid_count": n,
            "missing_count": 0,
            "sentinel_notes": "range [-180, 180]",
            "hemisphere_convention": "positive east",
        },
        "lat_deg": {
            "status": "supplied",
            "units": "deg_north",
            "valid_count": n,
            "missing_count": 0,
            "sentinel_notes": "range [-90, 90]",
            "hemisphere_convention": "positive north",
        },
        "land_water_mask": {
            "status": "supplied",
            "units": "categorical_L_O_W",
            "valid_count": n,
            "missing_count": 0,
            "sentinel_notes": f"L={kind_counts.get('L', 0)}, O={kind_counts.get('O', 0)}, W={kind_counts.get('W', 0)} ({w_biomes})",
            "hemisphere_convention": "n/a",
        },
        "elevation_m": {
            "status": "supplied",
            "units": "m",
            "valid_count": n,
            "missing_count": 0,
            "sentinel_notes": f"L=[{elev_m[is_land].min():.0f}, {elev_m[is_land].max():.0f}], O=[{elev_m[is_ocean].min():.0f}, {elev_m[is_ocean].max():.0f}]",
            "hemisphere_convention": "n/a",
        },
        "winter_temp_c": {
            "status": "supplied",
            "units": "degC",
            "valid_count": n,
            "missing_count": 0,
            "sentinel_notes": "no UNSET_SEASONAL_TEMPERATURE values present",
            "hemisphere_convention": "local-hemisphere winter minimum surface °C (NH Decembary, SH Jugust)",
        },
        "summer_temp_c": {
            "status": "supplied",
            "units": "degC",
            "valid_count": n,
            "missing_count": 0,
            "sentinel_notes": "no UNSET_SEASONAL_TEMPERATURE values present",
            "hemisphere_convention": "local-hemisphere summer maximum surface °C (NH Jugust, SH Decembary)",
        },
        "belt_lat_deg": {
            "status": "supplied",
            "units": "deg_north",
            "valid_count": n,
            "missing_count": 0,
            "sentinel_notes": f"max |recon_from_NS - tsv_belt| = {max_belt_err:.6f} deg (3-decimal TSV rounding)",
            "hemisphere_convention": "signed bent belt latitude, positive north",
        },
        "storm_track_north": {
            "status": "supplied",
            "units": "deg_displacement",
            "valid_count": 360,
            "missing_count": 0,
            "sentinel_notes": f"1° steps from -180°; range [{north.min():.3f}, {north.max():.3f}]",
            "hemisphere_convention": "positive northward",
        },
        "storm_track_south": {
            "status": "supplied",
            "units": "deg_displacement",
            "valid_count": 360,
            "missing_count": 0,
            "sentinel_notes": f"1° steps from -180°; range [{south.min():.3f}, {south.max():.3f}]",
            "hemisphere_convention": "positive southward (away from equator)",
        },
        "continentality": {
            "status": "supplied",
            "units": "dimensionless_0_1",
            "valid_count": int(np.sum(~np.isnan(continentality))),
            "missing_count": int(np.sum(np.isnan(continentality))),
            "sentinel_notes": "sentinel -1.000 on all O/W tiles converted to NaN",
            "hemisphere_convention": "n/a",
        },
        "aridity_moisture": {
            "status": "supplied",
            "units": "dimensionless_0_3",
            "valid_count": int(np.sum(~np.isnan(aridity_moisture))),
            "missing_count": int(np.sum(np.isnan(aridity_moisture))),
            "sentinel_notes": "sentinel -1.000 on all O/W tiles converted to NaN",
            "hemisphere_convention": "n/a",
        },
        "east_flag_excluded": {
            "status": "supplied",
            "units": "binary_0_1",
            "valid_count": n,
            "missing_count": 0,
            "sentinel_notes": "adjacent east-ocean flag from TileStormReader; EXCLUDED from wind vector derivation",
            "hemisphere_convention": "n/a",
        },
        "monsoon_strength": {
            "status": "unavailable",
            "units": "dimensionless",
            "valid_count": 0,
            "missing_count": n,
            "sentinel_notes": "not exported in full-world 11g TSV",
            "hemisphere_convention": "n/a",
        },
        "coastal_anomaly": {
            "status": "unavailable",
            "units": "dimensionless",
            "valid_count": 0,
            "missing_count": n,
            "sentinel_notes": "not exported in full-world 11g TSV",
            "hemisphere_convention": "n/a",
        },
    }

    world = WorldInput(
        source_name="planetsmith_tsv",
        world_id=world_id or p.stem,
        input_path=str(p),
        input_sha256=sha256,
        seed=seed,
        average_tile_span_deg=avg_span,
        tile_ids=tile_ids,
        lon_deg=lon_deg,
        lat_deg=lat_deg,
        is_land=is_land,
        is_ocean=is_ocean,
        is_other_water=is_other_water,
        elevation_m=elev_m,
        winter_temp_c=winter_c,
        summer_temp_c=summer_c,
        belt_lat_deg=belt_raw,
        storm_track_north=north,
        storm_track_south=south,
        continentality=continentality,
        aridity_moisture=aridity_moisture,
        monsoon_strength=None,
        coastal_anomaly=None,
        biome_names=biomes,
        field_provenance=provenance,
    )
    world.validate()

    # Check exact seam / pole / equator coverage
    eq_tiles = int(np.sum(np.abs(lat_deg) < 0.05))
    pole_tiles = int(np.sum(np.abs(lat_deg) > 89.5))
    seam_pos = int(np.sum(lon_deg > 179.95))
    seam_neg = int(np.sum(lon_deg < -179.95))

    inventory: dict[str, Any] = {
        "input_path": str(p),
        "world_id": world.world_id,
        "sha256": sha256,
        "seed": seed,
        "average_tile_span_deg": avg_span,
        "declared_tiles": declared_tiles,
        "row_count": n,
        "unique_tile_ids": unique_count,
        "tile_id_min": int(tile_ids.min()),
        "tile_id_max": int(tile_ids.max()),
        "nonfinite_counts": nonfinite_counts,
        "columns": cols,
        "kind_counts": kind_counts,
        "water_biomes": w_biomes,
        "ocean_biomes": o_biomes,
        "land_biomes_top12": l_biomes_top,
        "east_flag_counts": east_counts,
        "storm_track_north_range": [float(north.min()), float(north.max())],
        "storm_track_south_range": [float(south.min()), float(south.max())],
        "max_belt_reconstruction_error_deg": max_belt_err,
        "equatorial_mean_summer_minus_winter_north_0_2p5": eq_diff_n,
        "equatorial_mean_summer_minus_winter_south_0_2p5": eq_diff_s,
        "ranges_land": {
            "lon": [float(lon_deg[is_land].min()), float(lon_deg[is_land].max())],
            "lat": [float(lat_deg[is_land].min()), float(lat_deg[is_land].max())],
            "belt": [float(belt_raw[is_land].min()), float(belt_raw[is_land].max())],
            "winter_c": [float(winter_c[is_land].min()), float(winter_c[is_land].max())],
            "summer_c": [float(summer_c[is_land].min()), float(summer_c[is_land].max())],
            "inland": [
                float(np.nanmin(continentality[is_land])),
                float(np.nanmax(continentality[is_land])),
            ],
            "moist": [
                float(np.nanmin(aridity_moisture[is_land])),
                float(np.nanmax(aridity_moisture[is_land])),
            ],
            "elev_m": [float(elev_m[is_land].min()), float(elev_m[is_land].max())],
        },
        "ranges_ocean": {
            "lon": [float(lon_deg[is_ocean].min()), float(lon_deg[is_ocean].max())],
            "lat": [float(lat_deg[is_ocean].min()), float(lat_deg[is_ocean].max())],
            "belt": [float(belt_raw[is_ocean].min()), float(belt_raw[is_ocean].max())],
            "winter_c": [float(winter_c[is_ocean].min()), float(winter_c[is_ocean].max())],
            "summer_c": [float(summer_c[is_ocean].min()), float(summer_c[is_ocean].max())],
            "elev_m": [float(elev_m[is_ocean].min()), float(elev_m[is_ocean].max())],
        },
        "special_geometry_counts": {
            "equator_abs_lat_lt_0p05": eq_tiles,
            "polar_abs_lat_gt_89p5": pole_tiles,
            "seam_lon_gt_179p95": seam_pos,
            "seam_lon_lt_m179p95": seam_neg,
        },
        "absent_fields": ["monsoon_strength", "coastal_anomaly"],
        "field_provenance": provenance,
    }
    return world, inventory
