# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 2A weather-blind site, control, and equal-area sample selector.

Locks 9 primary land sites (3 per dev world: coast, interior, lower-slope),
preselected geographic controls, and a deterministic 600-point Fibonacci sphere
using ONLY static WorldInput geography and frozen annual-mean wind vectors.
"""
from __future__ import annotations

import csv
import json
import math
from pathlib import Path
from typing import Any

import numpy as np

from . import run_1e as e
from . import run_1u as r1u
from .contract import WorldInput, angular_diff_deg
from .model import _bilinear_periodic

DEV = tuple(Path(x) for x in r1u.DEV)
EXCLUDED_PRIMARY_BIOMES = {"IceSheet", "SeaIce", "Ocean", "Lake"}
DESERT_BIOMES = {"Desert", "ExtremeDesert"}
TARGET_HEMI = {
    "11-dev": 1,           # Northern Hemisphere (35..55 N)
    "11-dev-earth30": -1,  # Southern Hemisphere (35..55 S)
    "11-dev-earth40": 1,   # Northern Hemisphere (35..55 N)
}


def _to_xyz(lon_deg: np.ndarray, lat_deg: np.ndarray) -> np.ndarray:
    lr = np.radians(lon_deg)
    la = np.radians(lat_deg)
    cl = np.cos(la)
    return np.column_stack([cl * np.cos(lr), cl * np.sin(lr), np.sin(la)])


def _great_circle_deg(xyz_a: np.ndarray, xyz_b: np.ndarray) -> np.ndarray:
    dot = np.clip(np.sum(xyz_a * xyz_b, axis=-1), -1.0, 1.0)
    return np.degrees(np.arccos(dot))


def _initial_bearing_deg(lon1: float, lat1: float, lon2: float, lat2: float) -> float:
    """Initial great-circle bearing from point 1 TOWARD point 2 (deg CW from N)."""
    p1 = math.radians(lat1)
    p2 = math.radians(lat2)
    dl = math.radians(lon2 - lon1)
    y = math.sin(dl) * math.cos(p2)
    x = math.cos(p1) * math.sin(p2) - math.sin(p1) * math.cos(p2) * math.cos(dl)
    return float(math.degrees(math.atan2(y, x)) % 360.0)


class _SpatialIndex:
    """Fast 2x2-deg cell bin lookup on the unit sphere (NumPy only)."""

    def __init__(self, lon_deg: np.ndarray, lat_deg: np.ndarray, bin_deg: float = 2.0):
        self.bin_deg = float(bin_deg)
        self.n_lat = int(round(180.0 / self.bin_deg))
        self.n_lon = int(round(360.0 / self.bin_deg))
        self.lon = np.asarray(lon_deg, dtype=np.float64)
        self.lat = np.asarray(lat_deg, dtype=np.float64)
        self.xyz = _to_xyz(self.lon, self.lat)
        ilat = np.clip(np.floor((self.lat + 90.0) / self.bin_deg).astype(np.int64), 0, self.n_lat - 1)
        ilon = np.clip(np.floor(np.mod(self.lon + 180.0, 360.0) / self.bin_deg).astype(np.int64), 0, self.n_lon - 1)
        flat = ilat * self.n_lon + ilon
        self.order = np.argsort(flat, kind="mergesort")
        self.flat_sorted = flat[self.order]
        self.starts = np.searchsorted(self.flat_sorted, np.arange(self.n_lat * self.n_lon), side="left")
        self.ends = np.searchsorted(self.flat_sorted, np.arange(self.n_lat * self.n_lon), side="right")

    def query_radius(self, lon: float, lat: float, radius_deg: float) -> np.ndarray:
        """Return indices of all indexed points within radius_deg great-circle distance."""
        rad_lat = int(math.ceil(radius_deg / self.bin_deg))
        c_lat = min(self.n_lat - 1, max(0, int(math.floor((lat + 90.0) / self.bin_deg))))
        cos_l = max(0.05, math.cos(math.radians(abs(lat))))
        rad_lon = min(self.n_lon // 2, int(math.ceil(radius_deg / (self.bin_deg * cos_l))) + 1)
        c_lon = int(math.floor(((lon + 180.0) % 360.0) / self.bin_deg)) % self.n_lon

        chunks = []
        for il in range(max(0, c_lat - rad_lat), min(self.n_lat, c_lat + rad_lat + 1)):
            row = il * self.n_lon
            for dl in range(-rad_lon, rad_lon + 1):
                jl = (c_lon + dl) % self.n_lon
                s = self.starts[row + jl]
                t = self.ends[row + jl]
                if t > s:
                    chunks.append(self.order[s:t])
        if not chunks:
            return np.empty(0, dtype=np.int64)
        cand = np.unique(np.concatenate(chunks))
        pt = _to_xyz(np.array([lon]), np.array([lat]))[0]
        dots = np.clip(self.xyz[cand] @ pt, -1.0, 1.0)
        cos_r = math.cos(math.radians(radius_deg))
        return cand[dots >= cos_r]

    def nearest_distance(self, lon: float, lat: float, max_radius_deg: float = 12.0) -> tuple[float, int]:
        """Return (distance_deg, index) to nearest indexed point, or (inf, -1) beyond max_radius."""
        pt = _to_xyz(np.array([lon]), np.array([lat]))[0]
        r = 1.5
        while True:
            rad = min(r, max_radius_deg)
            cand = self.query_radius(lon, lat, rad)
            if cand.size > 0:
                dots = np.clip(self.xyz[cand] @ pt, -1.0, 1.0)
                k = int(np.argmax(dots))
                return float(math.degrees(math.acos(float(dots[k])))), int(cand[k])
            if rad >= max_radius_deg:
                return float("inf"), -1
            r *= 2.0


def _bin_best_per_deg(idxs: np.ndarray, lon: np.ndarray, lat: np.ndarray, key: np.ndarray, bin_deg: float = 1.0) -> np.ndarray:
    """Keep the single tile with lowest ``key`` (tie-break: lowest index) in each 1x1-deg bin."""
    if idxs.size == 0:
        return idxs
    ilat = np.floor((lat[idxs] + 90.0) / bin_deg).astype(np.int64)
    ilon = np.floor(np.mod(lon[idxs] + 180.0, 360.0) / bin_deg).astype(np.int64)
    b = ilat * 1000 + ilon
    # Lexicographic sort: bin, then key, then idx
    order = np.lexsort((idxs, key[idxs], b))
    b_sorted = b[order]
    first = np.ones(b_sorted.shape[0], dtype=bool)
    first[1:] = b_sorted[1:] != b_sorted[:-1]
    return idxs[order[first]]


def _annual_frozen_winds(grid):
    base = e.frozen(grid)
    states = {k: r1u.up.apply(grid, base[k], r1u.up.OPTIONS["FZ"]) for k in e.DAYS}
    u_low = sum(states[k].lower.u for k in e.DAYS) / 4.0
    v_low = sum(states[k].lower.v for k in e.DAYS) / 4.0
    u_sfc_20, v_sfc_20 = states[20].surface.u, states[20].surface.v
    u_sfc_50, v_sfc_50 = states[50].surface.u, states[50].surface.v
    return u_low, v_low, (u_sfc_20, v_sfc_20), (u_sfc_50, v_sfc_50)


def _sample_uv(u_arr: np.ndarray, v_arr: np.ndarray, grid_deg: float, lon: float, lat: float) -> tuple[float, float]:
    u = _bilinear_periodic(u_arr, grid_deg, lon, lat, wind_component=True)
    v = _bilinear_periodic(v_arr, grid_deg, lon, lat, wind_component=True)
    return u, v


def _make_site_record(
    world_id: str,
    role: str,
    category: str,
    world: WorldInput,
    idx: int,
    dist_ocean_deg: float,
    relief_1deg_m: float,
    dist_high_deg: float,
    flow_toward_deg: float | None,
    pair_sep_deg: float | None = None,
    pair_align_deg: float | None = None,
    note: str = "",
) -> dict[str, Any]:
    return dict(
        world_id=world_id,
        role=role,
        category=category,
        tile_id=int(world.tile_ids[idx]),
        lon_deg=round(float(world.lon_deg[idx]), 4),
        lat_deg=round(float(world.lat_deg[idx]), 4),
        biome=world.biome_names[idx] if world.biome_names else "",
        elevation_m=round(float(world.elevation_m[idx]), 1),
        relief_1deg_m=round(float(relief_1deg_m), 1),
        dist_ocean_deg=round(float(dist_ocean_deg), 3),
        dist_high_1000m_deg=round(float(dist_high_deg), 3) if math.isfinite(dist_high_deg) else None,
        winter_temp_c=round(float(world.winter_temp_c[idx]), 2),
        summer_temp_c=round(float(world.summer_temp_c[idx]), 2),
        continentality=round(float(world.continentality[idx]), 3) if world.continentality is not None and np.isfinite(world.continentality[idx]) else None,
        aridity_moisture=round(float(world.aridity_moisture[idx]), 3) if world.aridity_moisture is not None and np.isfinite(world.aridity_moisture[idx]) else None,
        flow_toward_deg=round(float(flow_toward_deg), 1) if flow_toward_deg is not None else None,
        pair_sep_deg=round(float(pair_sep_deg), 3) if pair_sep_deg is not None else None,
        pair_align_deg=round(float(pair_align_deg), 2) if pair_align_deg is not None else None,
        habitability_status="unverified (hilliness absent)",
        note=note,
    )


def _site_metrics(
    idx: int,
    world: WorldInput,
    ocean_idx: _SpatialIndex,
    land_idx: _SpatialIndex,
    high_land_mask: np.ndarray,
    land_global: np.ndarray,
) -> tuple[float, float, float, int]:
    """Return (dist_ocean_deg, relief_1deg_m, dist_high_1000m_deg, nearest_peak_global_idx)."""
    lon = float(world.lon_deg[idx])
    lat = float(world.lat_deg[idx])
    elev = float(world.elevation_m[idx])
    d_ocean, _ = ocean_idx.nearest_distance(lon, lat, max_radius_deg=25.0)
    nbrs_local = land_idx.query_radius(lon, lat, 1.0)
    if nbrs_local.size > 0:
        nb_elev = world.elevation_m[land_global[nbrs_local]]
        relief = float(nb_elev.max() - nb_elev.min())
    else:
        relief = 0.0

    # Nearest land tile >= elev + 1000 m within 3.5 deg
    d_high = float("inf")
    peak_idx = -1
    if high_land_mask.any():
        near_local = land_idx.query_radius(lon, lat, 3.5)
        if near_local.size > 0:
            near_g = land_global[near_local]
            tall = near_g[world.elevation_m[near_g] >= elev + 1000.0]
            if tall.size > 0:
                pt = _to_xyz(np.array([lon]), np.array([lat]))[0]
                t_xyz = _to_xyz(world.lon_deg[tall], world.lat_deg[tall])
                dots = np.clip(t_xyz @ pt, -1.0, 1.0)
                k = int(np.argmax(dots))
                d_high = float(math.degrees(math.acos(float(dots[k]))))
                peak_idx = int(tall[k])
    return d_ocean, relief, d_high, peak_idx


def select_world_sites(path: Path) -> tuple[list[dict[str, Any]], list[str]]:
    label = path.stem.removeprefix("full-local-weather-")
    world, grid, _ = e.load_world(path)
    hemi = TARGET_HEMI[label]
    gdeg = grid.config.grid_deg
    u_low, v_low, (u20, v20), (u50, v50) = _annual_frozen_winds(grid)

    ocean_global = np.flatnonzero(world.is_ocean)
    land_global = np.flatnonzero(world.is_land)
    ocean_idx = _SpatialIndex(world.lon_deg[ocean_global], world.lat_deg[ocean_global], bin_deg=2.0)
    land_idx = _SpatialIndex(world.lon_deg[land_global], world.lat_deg[land_global], bin_deg=2.0)

    biomes = np.array(world.biome_names or [""] * world.tile_count)
    valid_land = (
        world.is_land
        & np.isfinite(world.elevation_m)
        & (world.elevation_m > 0.0)
        & np.isfinite(world.winter_temp_c)
        & np.isfinite(world.summer_temp_c)
    )
    primary_ok = valid_land & (~np.isin(biomes, list(EXCLUDED_PRIMARY_BIOMES)))
    high_land_mask = valid_land & (world.elevation_m >= 1000.0)

    target_band = primary_ok & (hemi * world.lat_deg >= 35.0) & (hemi * world.lat_deg <= 55.0)
    inland_arr = world.continentality if world.continentality is not None else np.zeros(world.tile_count)
    moist_arr = world.aridity_moisture if world.aridity_moisture is not None else np.zeros(world.tile_count)

    # ---- 1. Coast + Interior pair along prevailing annual 850 hPa flow ----
    coast_cand = np.flatnonzero(target_band & (world.elevation_m <= 500.0) & (inland_arr <= 0.15))
    coast_binned = _bin_best_per_deg(coast_cand, world.lon_deg, world.lat_deg, inland_arr, bin_deg=1.0)
    coasts = []
    for idx in coast_binned:
        d_oc, rel, d_hi, _ = _site_metrics(int(idx), world, ocean_idx, land_idx, high_land_mask, land_global)
        if d_oc <= 1.0:
            ul, vl = _sample_uv(u_low, v_low, gdeg, float(world.lon_deg[idx]), float(world.lat_deg[idx]))
            sp = math.hypot(ul, vl)
            if sp >= 0.2:
                flow_deg = float(math.degrees(math.atan2(ul, vl)) % 360.0)
                coasts.append((int(idx), d_oc, rel, d_hi, flow_deg))

    int_cand = np.flatnonzero(target_band & (world.elevation_m <= 800.0) & (inland_arr >= 0.25))
    int_binned = _bin_best_per_deg(int_cand, world.lon_deg, world.lat_deg, -inland_arr, bin_deg=1.5)
    interiors = []
    for idx in int_binned:
        d_oc, rel, d_hi, _ = _site_metrics(int(idx), world, ocean_idx, land_idx, high_land_mask, land_global)
        if d_oc >= 5.0 and rel <= 400.0:
            interiors.append((int(idx), d_oc, rel, d_hi))

    if not coasts or not interiors:
        raise RuntimeError(f"{label}: empty coast ({len(coasts)}) or interior ({len(interiors)}) pool")

    int_xyz = _to_xyz(
        world.lon_deg[[x[0] for x in interiors]],
        world.lat_deg[[x[0] for x in interiors]],
    )
    best_pair = None
    best_pair_key = None
    for c_idx, c_doc, c_rel, c_dhi, flow_deg in coasts:
        c_lon = float(world.lon_deg[c_idx])
        c_lat = float(world.lat_deg[c_idx])
        c_xyz = _to_xyz(np.array([c_lon]), np.array([c_lat]))[0]
        seps = np.degrees(np.arccos(np.clip(int_xyz @ c_xyz, -1.0, 1.0)))
        ok = np.flatnonzero((seps >= 8.0) & (seps <= 20.0))
        for j in ok:
            i_idx, i_doc, i_rel, i_dhi = interiors[int(j)]
            brg = _initial_bearing_deg(c_lon, c_lat, float(world.lon_deg[i_idx]), float(world.lat_deg[i_idx]))
            ang = float(angular_diff_deg(brg, flow_deg))
            if ang <= 25.0:
                sep = float(seps[j])
                score = abs(sep - 14.0) + 0.4 * ang + 0.005 * i_rel + 0.1 * abs(abs(c_lat) - 45.0)
                key = (score, int(world.tile_ids[c_idx]), int(world.tile_ids[i_idx]))
                if best_pair_key is None or key < best_pair_key:
                    best_pair_key = key
                    best_pair = ((c_idx, c_doc, c_rel, c_dhi, flow_deg), (i_idx, i_doc, i_rel, i_dhi), sep, ang)

    if best_pair is None:
        raise RuntimeError(f"{label}: no valid coast-interior pair within 8-20 deg and 25 deg of flow")

    c_info, i_info, pair_sep, pair_align = best_pair
    i_ul, i_vl = _sample_uv(u_low, v_low, gdeg, float(world.lon_deg[i_info[0]]), float(world.lat_deg[i_info[0]]))
    i_flow = float(math.degrees(math.atan2(i_ul, i_vl)) % 360.0) if math.hypot(i_ul, i_vl) >= 0.05 else None
    sites = [
        _make_site_record(
            label, "primary", "coast", world, c_info[0],
            c_info[1], c_info[2], c_info[3], c_info[4],
            pair_sep_deg=pair_sep, pair_align_deg=pair_align,
            note="upstream coast of prevailing-flow pair",
        ),
        _make_site_record(
            label, "primary", "interior", world, i_info[0],
            i_info[1], i_info[2], i_info[3], i_flow,
            pair_sep_deg=pair_sep, pair_align_deg=pair_align,
            note="downstream low-relief interior of prevailing-flow pair",
        ),
    ]

    # ---- 2. Lower-slope (mountain-edge) site ----
    pair_xyz = _to_xyz(
        np.array([world.lon_deg[c_info[0]], world.lon_deg[i_info[0]]]),
        np.array([world.lat_deg[c_info[0]], world.lat_deg[i_info[0]]]),
    )
    # No arbitrary elevation cap: Planetsmith plateaus sit above 1200 m (e.g. 1682 m -> 2805 m).
    # Simply require target band, non-ice primary_ok, and a land tile >= elev + 1000 m within 2 deg.
    slope_cand = np.flatnonzero(target_band)
    slope_binned = _bin_best_per_deg(slope_cand, world.lon_deg, world.lat_deg, world.elevation_m, bin_deg=1.0)
    best_slope = None
    best_slope_key = None
    best_slope_fallback = None
    best_slope_fb_key = None
    for idx in slope_binned:
        s_lon = float(world.lon_deg[idx])
        s_lat = float(world.lat_deg[idx])
        s_xyz = _to_xyz(np.array([s_lon]), np.array([s_lat]))[0]
        if float(np.degrees(np.arccos(np.clip(pair_xyz @ s_xyz, -1.0, 1.0))).min()) < 3.0:
            continue
        d_oc, rel, d_hi, peak_idx = _site_metrics(int(idx), world, ocean_idx, land_idx, high_land_mask, land_global)
        if d_hi > 2.0 or peak_idx < 0:
            continue
        ul, vl = _sample_uv(u_low, v_low, gdeg, s_lon, s_lat)
        flow_deg = float(math.degrees(math.atan2(ul, vl)) % 360.0) if math.hypot(ul, vl) >= 0.05 else None
        score = abs(abs(s_lat) - 45.0) + 2.0 * abs(d_hi - 1.0) + 0.002 * float(world.elevation_m[idx])
        key = (score, int(world.tile_ids[idx]))
        if flow_deg is not None:
            to_peak = _initial_bearing_deg(s_lon, s_lat, float(world.lon_deg[peak_idx]), float(world.lat_deg[peak_idx]))
            if float(angular_diff_deg(to_peak, flow_deg)) <= 60.0:
                if best_slope_key is None or key < best_slope_key:
                    best_slope_key = key
                    best_slope = (int(idx), d_oc, rel, d_hi, flow_deg, peak_idx, "windward lower slope within 2 deg of +1000 m peak")
        if best_slope_fb_key is None or key < best_slope_fb_key:
            best_slope_fb_key = key
            best_slope_fallback = (int(idx), d_oc, rel, d_hi, flow_deg, peak_idx, "lower slope within 2 deg of +1000 m peak (orientation fallback)")

    slope_pick = best_slope or best_slope_fallback
    if slope_pick is None:
        raise RuntimeError(f"{label}: no valid lower-slope site within 2 deg of +1000 m land")
    s_idx, s_doc, s_rel, s_dhi, s_flow, peak_idx, s_note = slope_pick
    sites.append(_make_site_record(label, "primary", "lower_slope", world, s_idx, s_doc, s_rel, s_dhi, s_flow, note=s_note))

    # ---- 3. Preselected geographic controls ----
    missing_controls: list[str] = []

    def _pick_best(cand: np.ndarray, key_fn, category: str, note: str, extra_check=None) -> bool:
        if cand.size == 0:
            missing_controls.append(category)
            return False
        full_key = key_fn(np.arange(world.tile_count))
        binned = _bin_best_per_deg(cand, world.lon_deg, world.lat_deg, full_key, bin_deg=1.5)
        best = None
        best_k = None
        for idx in binned:
            d_oc, rel, d_hi, _ = _site_metrics(int(idx), world, ocean_idx, land_idx, high_land_mask, land_global)
            if extra_check is not None and not extra_check(int(idx), d_oc, rel, d_hi):
                continue
            ul, vl = _sample_uv(u_low, v_low, gdeg, float(world.lon_deg[idx]), float(world.lat_deg[idx]))
            flow_deg = float(math.degrees(math.atan2(ul, vl)) % 360.0) if math.hypot(ul, vl) >= 0.05 else None
            # Re-evaluate scalar key cleanly via single-element call
            k = (float(key_fn(np.array([int(idx)]))[0]), int(world.tile_ids[idx]))
            if best_k is None or k < best_k:
                best_k = k
                best = (int(idx), d_oc, rel, d_hi, flow_deg)
        if best is None:
            missing_controls.append(category)
            return False
        sites.append(_make_site_record(label, "control", category, world, best[0], best[1], best[2], best[3], best[4], note=note))
        return True

    # tropical
    _pick_best(
        np.flatnonzero(valid_land & (np.abs(world.lat_deg) <= 12.0) & (world.elevation_m <= 800.0) & (moist_arr >= 0.8)),
        lambda c: np.abs(np.abs(world.lat_deg[c]) - 6.0) - 0.5 * moist_arr[c],
        "tropical",
        "moist tropical control |lat|<=12",
    )

    # desert
    _pick_best(
        np.flatnonzero(
            valid_land
            & np.isin(biomes, list(DESERT_BIOMES))
            & (np.abs(world.lat_deg) >= 15.0)
            & (np.abs(world.lat_deg) <= 35.0)
            & (world.elevation_m <= 1000.0)
            & (moist_arr <= 0.35)
            & (world.summer_temp_c >= 30.0)
        ),
        lambda c: moist_arr[c] - 0.01 * world.summer_temp_c[c],
        "desert",
        "hot desert control",
    )

    # monsoon_nh and monsoon_sh
    for m_cat, m_cond in (
        ("monsoon_nh", (world.lat_deg >= 10.0) & (world.lat_deg <= 26.0)),
        ("monsoon_sh", (world.lat_deg <= -10.0) & (world.lat_deg >= -26.0)),
    ):
        cand = np.flatnonzero(
            valid_land
            & m_cond
            & (moist_arr >= 0.9)
            & ((world.summer_temp_c - world.winter_temp_c) >= 10.0)
            & (inland_arr <= 0.45)
        )
        binned = _bin_best_per_deg(cand, world.lon_deg, world.lat_deg, -moist_arr, bin_deg=1.5)
        best_m = None
        best_mk = None
        for idx in binned:
            lon_i, lat_i = float(world.lon_deg[idx]), float(world.lat_deg[idx])
            ux, vx = _sample_uv(u20, v20, gdeg, lon_i, lat_i)
            uy, vy = _sample_uv(u50, v50, gdeg, lon_i, lat_i)
            if math.hypot(ux, vx) < grid.config.calm_threshold or math.hypot(uy, vy) < grid.config.calm_threshold:
                continue
            b1 = math.degrees(math.atan2(-ux, -vx)) % 360.0
            b2 = math.degrees(math.atan2(-uy, -vy)) % 360.0
            turn = float(angular_diff_deg(b1, b2))
            if turn < 90.0:
                continue
            d_oc, rel, d_hi, _ = _site_metrics(int(idx), world, ocean_idx, land_idx, high_land_mask, land_global)
            if d_oc > 3.0:
                continue
            ul, vl = _sample_uv(u_low, v_low, gdeg, lon_i, lat_i)
            flow_deg = float(math.degrees(math.atan2(ul, vl)) % 360.0) if math.hypot(ul, vl) >= 0.05 else None
            mk = (-(turn + 20.0 * float(moist_arr[idx])), int(world.tile_ids[idx]))
            if best_mk is None or mk < best_mk:
                best_mk = mk
                best_m = (int(idx), d_oc, rel, d_hi, flow_deg, turn)
        if best_m is None:
            missing_controls.append(m_cat)
        else:
            sites.append(
                _make_site_record(
                    label, "control", m_cat, world, best_m[0], best_m[1], best_m[2], best_m[3], best_m[4],
                    note=f"surface sfc turn day20-50 = {best_m[5]:.1f} deg",
                )
            )

    # island
    isl_cand = np.flatnonzero(valid_land & (np.abs(world.lat_deg) <= 45.0) & (world.elevation_m <= 600.0) & (inland_arr <= 0.1))
    isl_binned = _bin_best_per_deg(isl_cand, world.lon_deg, world.lat_deg, inland_arr, bin_deg=2.0)
    best_isl = None
    best_ik = None
    for idx in isl_binned:
        lon_i, lat_i = float(world.lon_deg[idx]), float(world.lat_deg[idx])
        d_oc, rel, d_hi, _ = _site_metrics(int(idx), world, ocean_idx, land_idx, high_land_mask, land_global)
        if d_oc > 0.7:
            continue
        nl = land_idx.query_radius(lon_i, lat_i, 4.0).size
        no = ocean_idx.query_radius(lon_i, lat_i, 4.0).size
        lfrac = nl / max(1, nl + no)
        if lfrac <= 0.15:
            ul, vl = _sample_uv(u_low, v_low, gdeg, lon_i, lat_i)
            flow_deg = float(math.degrees(math.atan2(ul, vl)) % 360.0) if math.hypot(ul, vl) >= 0.05 else None
            ik = (lfrac, int(world.tile_ids[idx]))
            if best_ik is None or ik < best_ik:
                best_ik = ik
                best_isl = (int(idx), d_oc, rel, d_hi, flow_deg, lfrac)
    if best_isl is None:
        missing_controls.append("island")
    else:
        sites.append(
            _make_site_record(
                label, "control", "island", world, best_isl[0], best_isl[1], best_isl[2], best_isl[3], best_isl[4],
                note=f"4 deg land fraction = {best_isl[5]:.3f}",
            )
        )

    # opposite_slope (lee side of primary lower_slope's peak)
    pk_lon, pk_lat = float(world.lon_deg[peak_idx]), float(world.lat_deg[peak_idx])
    p_elev = float(world.elevation_m[s_idx])
    s_xyz = _to_xyz(np.array([float(world.lon_deg[s_idx])]), np.array([float(world.lat_deg[s_idx])]))[0]
    near_pk_local = land_idx.query_radius(pk_lon, pk_lat, 4.0)
    opp_best = None
    opp_key = None
    for li in near_pk_local:
        idx = int(land_global[li])
        if not valid_land[idx] or not primary_ok[idx]:
            continue
        lon_i, lat_i = float(world.lon_deg[idx]), float(world.lat_deg[idx])
        c_xyz = _to_xyz(np.array([lon_i]), np.array([lat_i]))[0]
        if float(math.degrees(math.acos(float(np.clip(c_xyz @ s_xyz, -1.0, 1.0))))) < 1.0:
            continue
        ul, vl = _sample_uv(u_low, v_low, gdeg, lon_i, lat_i)
        if math.hypot(ul, vl) < 0.05:
            continue
        flow_deg = float(math.degrees(math.atan2(ul, vl)) % 360.0)
        from_peak = _initial_bearing_deg(pk_lon, pk_lat, lon_i, lat_i)
        if float(angular_diff_deg(from_peak, flow_deg)) > 60.0:
            continue
        d_oc, rel, d_hi, _ = _site_metrics(idx, world, ocean_idx, land_idx, high_land_mask, land_global)
        if d_hi > 2.0:
            continue
        ok_score = abs(float(world.elevation_m[idx]) - p_elev) / 500.0 + abs(d_hi - 1.0)
        k = (ok_score, int(world.tile_ids[idx]))
        if opp_key is None or k < opp_key:
            opp_key = k
            opp_best = (idx, d_oc, rel, d_hi, flow_deg)
    if opp_best is None:
        missing_controls.append("opposite_slope")
    else:
        sites.append(
            _make_site_record(
                label, "control", "opposite_slope", world, opp_best[0], opp_best[1], opp_best[2], opp_best[3], opp_best[4],
                note=f"lee side of primary lower_slope peak tile {int(world.tile_ids[peak_idx])}",
            )
        )

    return sites, missing_controls


def make_equal_area_sample(n: int = 600) -> list[dict[str, float]]:
    """Deterministic golden-angle Fibonacci sphere sample (identical for all worlds)."""
    golden_deg = 180.0 * (3.0 - math.sqrt(5.0))
    pts = []
    for i in range(n):
        z = 1.0 - 2.0 * (i + 0.5) / n
        lat = math.degrees(math.asin(max(-1.0, min(1.0, z))))
        lon = ((i * golden_deg) % 360.0) - 180.0
        pts.append(dict(sample_idx=i, lon_deg=round(lon, 5), lat_deg=round(lat, 5)))
    return pts


def lock_all_sites(out_dir: Path) -> dict[str, Any]:
    out_dir.mkdir(parents=True, exist_ok=True)
    all_sites: list[dict[str, Any]] = []
    missing_by_world: dict[str, list[str]] = {}
    for path in DEV:
        label = path.stem.removeprefix("full-local-weather-")
        sites, missing = select_world_sites(path)
        all_sites.extend(sites)
        missing_by_world[label] = missing

    eq_sample = make_equal_area_sample(600)
    payload = {
        "primary_count": sum(1 for s in all_sites if s["role"] == "primary"),
        "control_count": sum(1 for s in all_sites if s["role"] == "control"),
        "missing_controls": missing_by_world,
        "sites": all_sites,
        "equal_area_sample_n": len(eq_sample),
        "equal_area_sample": eq_sample,
    }
    (out_dir / "locked_sites.json").write_text(json.dumps(payload, indent=2) + "\n", encoding="utf-8")

    keys = list(all_sites[0].keys())
    with (out_dir / "locked_sites.csv").open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=keys)
        w.writeheader()
        w.writerows(all_sites)
    return payload
