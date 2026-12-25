# SPDX-License-Identifier: GPL-3.0-or-later
"""Pure, provider-agnostic pressure and three-height wind baseline (Stage 1A).

Frozen revision: ``1a-baseline-v1``.
This module consumes ONLY ``WorldInput`` from ``contract.py`` and never imports
any provider reader. Every equation, sign, drag coefficient and smoothing scale
is declared explicitly in ``ModelConfig``.
"""

from __future__ import annotations

from dataclasses import asdict, dataclass
import math
from typing import Any

import numpy as np

from .contract import (
    MODEL_REVISION,
    LocationAtmosphereSample,
    WindLayerSample,
    WorldInput,
    vec_to_bearing_from,
    vec_to_bearing_from_scalar,
)


@dataclass(frozen=True)
class ModelConfig:
    """Frozen configuration for Stage 1A baseline (``1a-baseline-v1``)."""

    revision: str = MODEL_REVISION

    # Coarse spherical lat/lon grid (2.5° × 2.5° -> 72 × 144)
    grid_deg: float = 2.5

    # RimWorld 60-day year sample dates (NH Spring, Summer, Autumn, Winter)
    year_days: float = 60.0
    sample_days: tuple[float, ...] = (5.0, 20.0, 35.0, 50.0)
    season_ref_day_nh_winter: float = 50.0
    land_lag_days: float = 1.5
    ocean_lag_days: float = 7.0
    belt_lag_days: float = 3.0
    equatorial_blend_width_deg: float = 10.0

    # Sea-level lapse rate reduction (matches Planetsmith 2.3.1 ClimatePass)
    lapse_base_m: float = 250.0
    lapse_rate_c_per_m: float = 0.006
    lapse_max_cooling_c: float = 45.0

    # Seasonal belt migration & planetary pressure knots (rel_hPa)
    # Single-source entry point for planetary belts (no double counting).
    belt_shift_amp_deg: float = 6.0
    belt_pressure_knots_deg: tuple[float, ...] = (0.0, 30.0, 60.0, 90.0)
    belt_pressure_knots_hpa: tuple[float, ...] = (-4.0, 9.0, -12.0, -2.0)

    # Land/sea thermal pressure anomaly (rel_hPa / °C)
    thermal_enabled: bool = True
    thermal_pressure_coeff: float = 0.85
    thermal_sigma_deg: float = 8.0

    # Three-height pressure smoothing & hypsometric thickness (rel_hPa / °C)
    t_ref_c: float = 10.0
    p_sfc_sigma_deg: float = 3.0
    p_low_sigma_deg: float = 5.0
    p_low_temp_sigma_deg: float = 10.0
    alpha_low_hpa_per_c: float = 0.25
    p_upp_sigma_deg: float = 7.5
    p_upp_temp_sigma_deg: float = 12.0
    alpha_upp_hpa_per_c: float = 1.15

    # Damped geostrophic / Ekman balance (dimensionless Coriolis f = sin(lat))
    wind_scale: float = 0.85
    r_sfc_ocean: float = 0.22
    r_sfc_land: float = 0.42
    r_sfc_elev_coeff: float = 0.22
    r_sfc_elev_norm_m: float = 3000.0
    r_sfc_rough_coeff: float = 0.16
    r_sfc_rough_norm_m: float = 800.0
    r_eq_sfc: float = 0.30

    r_low_base: float = 0.10
    r_low_land_coeff: float = 0.05
    r_low_elev_coeff: float = 0.04
    r_eq_low: float = 0.25

    r_upp_base: float = 0.05
    r_eq_upp: float = 0.28
    eq_damping_width_deg: float = 10.0

    # Shared-flow control speed multipliers relative to lower atmosphere
    shared_ctrl_sfc_mult: float = 0.65
    shared_ctrl_low_mult: float = 1.00
    shared_ctrl_upp_mult: float = 1.65

    # Calm threshold below which source bearing is undefined (None / NaN)
    calm_threshold: float = 0.08

    def to_dict(self) -> dict[str, Any]:
        return asdict(self)


@dataclass
class PreparedGrid:
    """Coarse spherical grid aggregated once per world from ``WorldInput``."""

    config: ModelConfig
    lat_centers: np.ndarray  # (n_lat,) [-88.75 .. +88.75]
    lon_centers: np.ndarray  # (n_lon,) [-178.75 .. +178.75]
    tile_count: np.ndarray  # (n_lat, n_lon) int64
    land_frac: np.ndarray  # (n_lat, n_lon) [0, 1]
    ocean_frac: np.ndarray  # (n_lat, n_lon) [0, 1]
    other_water_frac: np.ndarray  # (n_lat, n_lon) [0, 1]
    elev_mean_m: np.ndarray  # (n_lat, n_lon) m
    land_elev_m: np.ndarray  # (n_lat, n_lon) m (mean of max(elev, 0) on land)
    elev_std_m: np.ndarray  # (n_lat, n_lon) m (within-cell std)
    t_sl_winter: np.ndarray  # (n_lat, n_lon) °C
    t_sl_summer: np.ndarray  # (n_lat, n_lon) °C
    t_sl_land_winter: np.ndarray  # (n_lat, n_lon) °C (fallback to t_sl_winter)
    t_sl_land_summer: np.ndarray  # (n_lat, n_lon) °C (fallback to t_sl_summer)
    t_sl_water_winter: np.ndarray  # (n_lat, n_lon) °C (fallback to t_sl_winter)
    t_sl_water_summer: np.ndarray  # (n_lat, n_lon) °C (fallback to t_sl_summer)
    belt_lat_grid: np.ndarray  # (n_lat, n_lon) deg (signed)
    metadata: dict[str, Any]


@dataclass
class LayerWindField:
    """Gridded wind field at one atmospheric height."""

    u: np.ndarray  # (n_lat, n_lon) toward east, rel_wind
    v: np.ndarray  # (n_lat, n_lon) toward north, rel_wind
    speed: np.ndarray  # (n_lat, n_lon) rel_wind
    source_bearing_deg: np.ndarray  # (n_lat, n_lon) deg CW from N, NaN in calm


@dataclass
class AtmosphereDateField:
    """Full three-height atmosphere state plus shared-flow control for one date."""

    day_of_year: float
    season_label: str
    phi_nh_land: float
    phi_nh_ocean: float
    phi_nh_belt: float
    belt_shift_deg: float
    t_sl_c: np.ndarray  # (n_lat, n_lon) °C
    t_anom_c: np.ndarray  # (n_lat, n_lon) °C (zonal anomaly)
    p_belt_rel_hpa: np.ndarray  # (n_lat, n_lon)
    p_therm_rel_hpa: np.ndarray  # (n_lat, n_lon)
    p_sfc_rel_hpa: np.ndarray  # (n_lat, n_lon)
    p_low_rel_hpa: np.ndarray  # (n_lat, n_lon)
    p_upp_rel_hpa: np.ndarray  # (n_lat, n_lon)
    surface: LayerWindField
    lower: LayerWindField
    upper: LayerWindField
    shared_ctrl_surface: LayerWindField
    shared_ctrl_lower: LayerWindField
    shared_ctrl_upper: LayerWindField
    r_sfc_eff: np.ndarray  # (n_lat, n_lon)
    r_low_eff: np.ndarray  # (n_lat, n_lon)
    r_upp_eff: np.ndarray  # (n_lat, n_lon)


def season_label_for_day(day_of_year: float) -> str:
    """Human-readable label for a RimWorld 60-day calendar date."""
    d = float(day_of_year) % 60.0
    if abs(d - 5.0) < 0.5:
        return "Day 5 (5 Aprimay) · NH Spring / SH Autumn"
    if abs(d - 20.0) < 0.5:
        return "Day 20 (5 Jugust) · NH Midsummer / SH Midwinter"
    if abs(d - 35.0) < 0.5:
        return "Day 35 (5 Septober) · NH Autumn / SH Spring"
    if abs(d - 50.0) < 0.5:
        return "Day 50 (5 Decembary) · NH Midwinter / SH Midsummer"
    return f"Day {d:.1f}"


def phi_nh(day_of_year: float, lag_days: float, cfg: ModelConfig) -> float:
    """Northern hemisphere seasonal phase in [-1, +1] (+1 NH summer, -1 NH winter)."""
    angle = 2.0 * math.pi * ((day_of_year - lag_days) - cfg.season_ref_day_nh_winter) / cfg.year_days
    return -math.cos(angle)


def _sample_track_periodic(disp: np.ndarray, lon_deg: np.ndarray) -> np.ndarray:
    pos = np.mod(lon_deg + 180.0, 360.0)
    west = np.floor(pos).astype(np.int64)
    blend = pos - west
    return disp[west % 360] * (1.0 - blend) + disp[(west + 1) % 360] * blend


def _belt_lat_from_track(
    lon_2d: np.ndarray,
    lat_2d: np.ndarray,
    north: np.ndarray,
    south: np.ndarray,
) -> np.ndarray:
    abs_lat = np.abs(lat_2d)
    reach = np.sin(2.0 * np.radians(abs_lat))
    disp = np.where(lat_2d < 0.0, _sample_track_periodic(south, lon_2d), _sample_track_periodic(north, lon_2d))
    sign = np.where(lat_2d < 0.0, -1.0, 1.0)
    return sign * (abs_lat - disp * reach)


def _raised_cosine_profile(x: np.ndarray, knots_x: tuple[float, ...], knots_y: tuple[float, ...]) -> np.ndarray:
    """C1 raised-cosine interpolation with zero slope at every knot."""
    x_arr = np.asarray(x, dtype=np.float64)
    out = np.full(x_arr.shape, knots_y[0], dtype=np.float64)
    for i in range(1, len(knots_x)):
        x0, x1 = knots_x[i - 1], knots_x[i]
        y0, y1 = knots_y[i - 1], knots_y[i]
        mask = (x_arr > x0) & (x_arr <= x1)
        if np.any(mask):
            u = (x_arr[mask] - x0) / (x1 - x0)
            t = 0.5 - 0.5 * np.cos(np.pi * u)
            out[mask] = y0 + (y1 - y0) * t
    out = np.where(x_arr > knots_x[-1], knots_y[-1], out)
    return out


def smooth_spherical(
    field: np.ndarray,
    sigma_deg: float,
    lat_centers_deg: np.ndarray,
    grid_deg: float,
) -> np.ndarray:
    """Sphere-safe Gaussian smoothing with periodic longitude wrap and polar extension.

    1. Meridional Gaussian convolution with across-the-pole extension (180° lon shift).
    2. Zonal Fourier Gaussian filter whose wavenumber cutoff scales with cos(lat),
       preventing polar noise amplification when computing (1/cos lat) dP/dlon.
    """
    arr = np.asarray(field, dtype=np.float64)
    if sigma_deg <= 0.0:
        return arr.copy()

    n_lat, n_lon = arr.shape
    half_lon = n_lon // 2

    # 1. Meridional pass with across-the-pole padding
    sigma_cells = sigma_deg / grid_deg
    radius = max(1, int(math.ceil(3.0 * sigma_cells)))
    offsets = np.arange(-radius, radius + 1, dtype=np.float64)
    kernel = np.exp(-0.5 * (offsets / sigma_cells) ** 2)
    kernel /= np.sum(kernel)

    # Pad south pole: row -(m+1) mirrors row m shifted 180°
    south_pad = np.empty((radius, n_lon), dtype=np.float64)
    for m in range(radius):
        src_row = min(m, n_lat - 1)
        south_pad[radius - 1 - m] = np.roll(arr[src_row], half_lon)
    # Pad north pole: row n_lat+m mirrors row n_lat-1-m shifted 180°
    north_pad = np.empty((radius, n_lon), dtype=np.float64)
    for m in range(radius):
        src_row = max(n_lat - 1 - m, 0)
        north_pad[m] = np.roll(arr[src_row], half_lon)

    padded = np.vstack([south_pad, arr, north_pad])
    merid = np.zeros_like(arr)
    for k, w in enumerate(kernel):
        merid += w * padded[k : k + n_lat]

    # 2. Zonal Fourier Gaussian pass scaled by cos(lat)
    sigma_rad = math.radians(sigma_deg)
    cos_lat = np.maximum(np.cos(np.radians(lat_centers_deg)), 1e-4)[:, None]
    wavenumbers = np.fft.rfftfreq(n_lon, d=1.0 / n_lon)[None, :]  # 0..n_lon/2
    eff_sigma = wavenumbers * sigma_rad / cos_lat
    transfer = np.exp(-0.5 * np.minimum(eff_sigma**2, 80.0))

    spec = np.fft.rfft(merid, axis=1)
    smoothed = np.fft.irfft(spec * transfer, n=n_lon, axis=1)
    return smoothed


def spherical_gradient(
    p: np.ndarray,
    lat_centers_deg: np.ndarray,
    grid_deg: float,
) -> tuple[np.ndarray, np.ndarray]:
    """Compute (G_x, G_y) in rel_hPa / deg with periodic lon wrap and polar reflection."""
    n_lat, n_lon = p.shape
    half_lon = n_lon // 2

    # Meridional gradient dP/dlat
    g_y = np.empty_like(p, dtype=np.float64)
    g_y[1:-1, :] = (p[2:, :] - p[:-2, :]) / (2.0 * grid_deg)
    # Across south pole: row -1 is row 0 shifted 180°
    g_y[0, :] = (p[1, :] - np.roll(p[0, :], half_lon)) / (2.0 * grid_deg)
    # Across north pole: row n_lat is row n_lat-1 shifted 180°
    g_y[-1, :] = (np.roll(p[-1, :], half_lon) - p[-2, :]) / (2.0 * grid_deg)

    # Zonal gradient (1/cos lat) dP/dlon with periodic longitude wrap
    cos_lat = np.maximum(np.cos(np.radians(lat_centers_deg)), 1e-4)[:, None]
    dp_dlon = (np.roll(p, -1, axis=1) - np.roll(p, 1, axis=1)) / (2.0 * grid_deg)
    g_x = dp_dlon / cos_lat
    return g_x, g_y


def solve_damped_wind(
    g_x: np.ndarray,
    g_y: np.ndarray,
    lat_centers_deg: np.ndarray,
    r_eff: np.ndarray,
    cfg: ModelConfig,
) -> LayerWindField:
    """Solve steady linear damped geostrophic / Ekman balance.

    r*u - f*v = -G_x
    f*u + r*v = -G_y
    with f = sin(lat_rad).
    """
    f = np.sin(np.radians(lat_centers_deg))[:, None]
    denom = f * f + r_eff * r_eff
    u = cfg.wind_scale * (-r_eff * g_x - f * g_y) / denom
    v = cfg.wind_scale * (f * g_x - r_eff * g_y) / denom
    speed = np.hypot(u, v)
    bearing = vec_to_bearing_from(u, v, cfg.calm_threshold)
    return LayerWindField(u=u, v=v, speed=speed, source_bearing_deg=bearing)


def prepare_grid(world: WorldInput, cfg: ModelConfig | None = None) -> PreparedGrid:
    """Aggregate arbitrary ``WorldInput`` tiles onto the coarse spherical grid."""
    cfg = cfg or ModelConfig()
    world.validate()

    g = cfg.grid_deg
    n_lat = int(round(180.0 / g))
    n_lon = int(round(360.0 / g))
    lat_centers = -90.0 + g * (np.arange(n_lat, dtype=np.float64) + 0.5)
    lon_centers = -180.0 + g * (np.arange(n_lon, dtype=np.float64) + 0.5)
    n_cells = n_lat * n_lon

    # Lapse-rate reduction to sea-level temperature BEFORE binning
    cooling = np.minimum(
        cfg.lapse_max_cooling_c,
        np.maximum(0.0, world.elevation_m - cfg.lapse_base_m) * cfg.lapse_rate_c_per_m,
    )
    t_sl_w = world.winter_temp_c + cooling
    t_sl_s = world.summer_temp_c + cooling

    # Map each tile to its (i_lat, i_lon) cell index
    i_lat = np.clip(np.floor((world.lat_deg + 90.0) / g).astype(np.int64), 0, n_lat - 1)
    # Wrap +180° seamlessly onto longitude bin 0
    lon_wrapped = np.mod(world.lon_deg + 180.0, 360.0)
    i_lon = np.clip(np.floor(lon_wrapped / g).astype(np.int64), 0, n_lon - 1)
    flat = i_lat * n_lon + i_lon

    counts = np.bincount(flat, minlength=n_cells).astype(np.int64)
    land_f = world.is_land.astype(np.float64)
    ocean_f = world.is_ocean.astype(np.float64)
    other_f = world.is_other_water.astype(np.float64)

    land_cnt = np.bincount(flat, weights=land_f, minlength=n_cells)
    ocean_cnt = np.bincount(flat, weights=ocean_f, minlength=n_cells)
    other_cnt = np.bincount(flat, weights=other_f, minlength=n_cells)
    water_cnt = ocean_cnt + other_cnt

    elev_sum = np.bincount(flat, weights=world.elevation_m, minlength=n_cells)
    elev_sq_sum = np.bincount(flat, weights=world.elevation_m**2, minlength=n_cells)
    land_elev_sum = np.bincount(flat, weights=np.maximum(world.elevation_m, 0.0) * land_f, minlength=n_cells)

    tw_sum = np.bincount(flat, weights=t_sl_w, minlength=n_cells)
    ts_sum = np.bincount(flat, weights=t_sl_s, minlength=n_cells)
    tlw_sum = np.bincount(flat, weights=t_sl_w * land_f, minlength=n_cells)
    tls_sum = np.bincount(flat, weights=t_sl_s * land_f, minlength=n_cells)
    water_f = 1.0 - land_f
    tww_sum = np.bincount(flat, weights=t_sl_w * water_f, minlength=n_cells)
    tws_sum = np.bincount(flat, weights=t_sl_s * water_f, minlength=n_cells)

    pop = counts > 0
    pop_f = np.maximum(counts, 1).astype(np.float64)

    land_frac = np.where(pop, land_cnt / pop_f, 0.0)
    ocean_frac = np.where(pop, ocean_cnt / pop_f, 0.0)
    other_water_frac = np.where(pop, other_cnt / pop_f, 0.0)
    elev_mean = np.where(pop, elev_sum / pop_f, 0.0)
    elev_var = np.where(pop, np.maximum(0.0, elev_sq_sum / pop_f - elev_mean**2), 0.0)
    elev_std = np.sqrt(elev_var)
    land_elev = np.where(land_cnt > 0.0, land_elev_sum / np.maximum(land_cnt, 1.0), 0.0)

    t_winter = np.where(pop, tw_sum / pop_f, np.nan)
    t_summer = np.where(pop, ts_sum / pop_f, np.nan)
    t_land_w = np.where(land_cnt > 0.0, tlw_sum / np.maximum(land_cnt, 1.0), t_winter)
    t_land_s = np.where(land_cnt > 0.0, tls_sum / np.maximum(land_cnt, 1.0), t_summer)
    t_water_w = np.where(water_cnt > 0.0, tww_sum / np.maximum(water_cnt, 1.0), t_winter)
    t_water_s = np.where(water_cnt > 0.0, tws_sum / np.maximum(water_cnt, 1.0), t_summer)

    # Belt latitude: prefer exact smooth evaluation from 360-sample storm track
    lon_2d, lat_2d = np.meshgrid(lon_centers, lat_centers)
    if world.storm_track_north is not None and world.storm_track_south is not None:
        belt_source = "storm_track_exact"
        belt_grid = _belt_lat_from_track(lon_2d, lat_2d, world.storm_track_north, world.storm_track_south)
    elif world.belt_lat_deg is not None:
        belt_source = "tile_mean_binned"
        b_sum = np.bincount(flat, weights=world.belt_lat_deg, minlength=n_cells)
        belt_grid = np.where(pop, b_sum / pop_f, lat_2d.ravel()).reshape(n_lat, n_lon)
    else:
        belt_source = "straight_latitude_fallback"
        belt_grid = lat_2d.copy()

    # Fill any empty cells (typically near high-latitude polar caps) via nearest populated cell on unit sphere
    empty_idx = np.flatnonzero(~pop)
    filled_count = int(empty_idx.shape[0])
    if filled_count > 0:
        pop_idx = np.flatnonzero(pop)
        lat_rad = np.radians(lat_2d.ravel())
        lon_rad = np.radians(lon_2d.ravel())
        xyz = np.column_stack(
            [np.cos(lat_rad) * np.cos(lon_rad), np.cos(lat_rad) * np.sin(lon_rad), np.sin(lat_rad)]
        )
        dots = xyz[empty_idx] @ xyz[pop_idx].T
        nearest = pop_idx[np.argmax(dots, axis=1)]
        for arr in (
            land_frac,
            ocean_frac,
            other_water_frac,
            elev_mean,
            land_elev,
            elev_std,
            t_winter,
            t_summer,
            t_land_w,
            t_land_s,
            t_water_w,
            t_water_s,
        ):
            arr[empty_idx] = arr[nearest]
        if belt_source == "tile_mean_binned":
            b_flat = belt_grid.ravel()
            b_flat[empty_idx] = b_flat[nearest]
            belt_grid = b_flat.reshape(n_lat, n_lon)

    metadata = {
        "source_name": world.source_name,
        "world_id": world.world_id,
        "input_sha256": world.input_sha256,
        "grid_deg": g,
        "n_lat": n_lat,
        "n_lon": n_lon,
        "total_cells": n_cells,
        "populated_cells": int(np.sum(pop)),
        "filled_empty_cells": filled_count,
        "belt_grid_source": belt_source,
        "input_tile_count": world.tile_count,
    }

    return PreparedGrid(
        config=cfg,
        lat_centers=lat_centers,
        lon_centers=lon_centers,
        tile_count=counts.reshape(n_lat, n_lon),
        land_frac=land_frac.reshape(n_lat, n_lon),
        ocean_frac=ocean_frac.reshape(n_lat, n_lon),
        other_water_frac=other_water_frac.reshape(n_lat, n_lon),
        elev_mean_m=elev_mean.reshape(n_lat, n_lon),
        land_elev_m=land_elev.reshape(n_lat, n_lon),
        elev_std_m=elev_std.reshape(n_lat, n_lon),
        t_sl_winter=t_winter.reshape(n_lat, n_lon),
        t_sl_summer=t_summer.reshape(n_lat, n_lon),
        t_sl_land_winter=t_land_w.reshape(n_lat, n_lon),
        t_sl_land_summer=t_land_s.reshape(n_lat, n_lon),
        t_sl_water_winter=t_water_w.reshape(n_lat, n_lon),
        t_sl_water_summer=t_water_s.reshape(n_lat, n_lon),
        belt_lat_grid=belt_grid,
        metadata=metadata,
    )


def evaluate_date(
    grid: PreparedGrid,
    day_of_year: float,
    cfg: ModelConfig | None = None,
) -> AtmosphereDateField:
    """Evaluate pressure and three-height wind fields for one day of the 60-day year."""
    cfg = cfg or grid.config
    lat = grid.lat_centers
    cos_lat = np.cos(np.radians(lat))[:, None]
    h_lat = np.tanh(lat / cfg.equatorial_blend_width_deg)[:, None]

    # Seasonal phases (+1 NH summer, -1 NH winter)
    p_land = phi_nh(day_of_year, cfg.land_lag_days, cfg)
    p_ocean = phi_nh(day_of_year, cfg.ocean_lag_days, cfg)
    p_belt = phi_nh(day_of_year, cfg.belt_lag_days, cfg)

    # Smooth land & water sea-level temperature on day
    t_land = 0.5 * (grid.t_sl_land_winter + grid.t_sl_land_summer) + 0.5 * (
        grid.t_sl_land_summer - grid.t_sl_land_winter
    ) * h_lat * p_land
    t_water = 0.5 * (grid.t_sl_water_winter + grid.t_sl_water_summer) + 0.5 * (
        grid.t_sl_water_summer - grid.t_sl_water_winter
    ) * h_lat * p_ocean
    t_sl = grid.land_frac * t_land + (1.0 - grid.land_frac) * t_water

    # Zonal temperature anomaly
    t_zonal_mean = np.mean(t_sl, axis=1, keepdims=True)
    t_anom_raw = t_sl - t_zonal_mean
    t_anom_s = smooth_spherical(t_anom_raw, cfg.thermal_sigma_deg, lat, cfg.grid_deg)

    # Single-source planetary belt pressure (ONLY place belts enter wind math)
    belt_shift_deg = cfg.belt_shift_amp_deg * p_belt
    beta = np.clip(grid.belt_lat_grid - belt_shift_deg * cos_lat, -90.0, 90.0)
    p_belt_field = _raised_cosine_profile(
        np.abs(beta),
        cfg.belt_pressure_knots_deg,
        cfg.belt_pressure_knots_hpa,
    )

    if cfg.thermal_enabled:
        p_therm_field = -cfg.thermal_pressure_coeff * t_anom_s
        p_sfc = smooth_spherical(p_belt_field + p_therm_field, cfg.p_sfc_sigma_deg, lat, cfg.grid_deg)
        t_low_s = smooth_spherical(t_sl - cfg.t_ref_c, cfg.p_low_temp_sigma_deg, lat, cfg.grid_deg)
        t_upp_s = smooth_spherical(t_sl - cfg.t_ref_c, cfg.p_upp_temp_sigma_deg, lat, cfg.grid_deg)
        p_low = smooth_spherical(p_sfc, cfg.p_low_sigma_deg, lat, cfg.grid_deg) + cfg.alpha_low_hpa_per_c * t_low_s
        p_upp = smooth_spherical(p_sfc, cfg.p_upp_sigma_deg, lat, cfg.grid_deg) + cfg.alpha_upp_hpa_per_c * t_upp_s
    else:
        p_therm_field = np.zeros_like(p_belt_field)
        p_sfc = smooth_spherical(p_belt_field, cfg.p_sfc_sigma_deg, lat, cfg.grid_deg)
        p_low = smooth_spherical(p_sfc, cfg.p_low_sigma_deg, lat, cfg.grid_deg)
        p_upp = smooth_spherical(p_sfc, cfg.p_upp_sigma_deg, lat, cfg.grid_deg)

    # Layer damping (surface includes terrain elevation & sub-grid roughness drag)
    eq_gauss = np.exp(-((lat / cfg.eq_damping_width_deg) ** 2))[:, None]
    elev_norm = np.clip(grid.land_elev_m / cfg.r_sfc_elev_norm_m, 0.0, 1.0)
    rough_norm = np.clip(grid.elev_std_m / cfg.r_sfc_rough_norm_m, 0.0, 1.0)

    r_sfc_base = (
        cfg.r_sfc_ocean * (1.0 - grid.land_frac)
        + cfg.r_sfc_land * grid.land_frac
        + cfg.r_sfc_elev_coeff * elev_norm
        + cfg.r_sfc_rough_coeff * rough_norm
    )
    r_low_base = cfg.r_low_base + cfg.r_low_land_coeff * grid.land_frac + cfg.r_low_elev_coeff * elev_norm
    r_upp_base = np.full_like(r_low_base, cfg.r_upp_base)

    r_sfc_eff = np.sqrt(r_sfc_base**2 + (cfg.r_eq_sfc * eq_gauss) ** 2)
    r_low_eff = np.sqrt(r_low_base**2 + (cfg.r_eq_low * eq_gauss) ** 2)
    r_upp_eff = np.sqrt(r_upp_base**2 + (cfg.r_eq_upp * eq_gauss) ** 2)

    gx_s, gy_s = spherical_gradient(p_sfc, lat, cfg.grid_deg)
    gx_l, gy_l = spherical_gradient(p_low, lat, cfg.grid_deg)
    gx_u, gy_u = spherical_gradient(p_upp, lat, cfg.grid_deg)

    sfc = solve_damped_wind(gx_s, gy_s, lat, r_sfc_eff, cfg)
    low = solve_damped_wind(gx_l, gy_l, lat, r_low_eff, cfg)
    upp = solve_damped_wind(gx_u, gy_u, lat, r_upp_eff, cfg)

    # Shared-flow control: identical lower-atmosphere direction scaled by fixed height factors
    def _scale_layer(base: LayerWindField, mult: float) -> LayerWindField:
        u_s = base.u * mult
        v_s = base.v * mult
        sp_s = np.hypot(u_s, v_s)
        br_s = vec_to_bearing_from(u_s, v_s, cfg.calm_threshold)
        return LayerWindField(u=u_s, v=v_s, speed=sp_s, source_bearing_deg=br_s)

    ctrl_sfc = _scale_layer(low, cfg.shared_ctrl_sfc_mult)
    ctrl_low = _scale_layer(low, cfg.shared_ctrl_low_mult)
    ctrl_upp = _scale_layer(low, cfg.shared_ctrl_upp_mult)

    return AtmosphereDateField(
        day_of_year=float(day_of_year),
        season_label=season_label_for_day(day_of_year),
        phi_nh_land=p_land,
        phi_nh_ocean=p_ocean,
        phi_nh_belt=p_belt,
        belt_shift_deg=belt_shift_deg,
        t_sl_c=t_sl,
        t_anom_c=t_anom_s,
        p_belt_rel_hpa=p_belt_field,
        p_therm_rel_hpa=p_therm_field,
        p_sfc_rel_hpa=p_sfc,
        p_low_rel_hpa=p_low,
        p_upp_rel_hpa=p_upp,
        surface=sfc,
        lower=low,
        upper=upp,
        shared_ctrl_surface=ctrl_sfc,
        shared_ctrl_lower=ctrl_low,
        shared_ctrl_upper=ctrl_upp,
        r_sfc_eff=r_sfc_eff,
        r_low_eff=r_low_eff,
        r_upp_eff=r_upp_eff,
    )


def _bilinear_periodic(
    field: np.ndarray,
    grid_deg: float,
    lon_deg: float,
    lat_deg: float,
    *,
    wind_component: bool = False,
) -> float:
    """Interpolate the grid and blend the last half-cell into a single polar value."""
    n_lat, n_lon = field.shape
    # Longitude index relative to first center (-180 + g/2)
    lon_pos = ((lon_deg + 180.0 - 0.5 * grid_deg) % 360.0) / grid_deg
    j0 = int(math.floor(lon_pos)) % n_lon
    j1 = (j0 + 1) % n_lon
    tx = lon_pos - math.floor(lon_pos)

    # Latitude index relative to first center (-90 + g/2)
    lat_pos = (max(-90.0, min(90.0, lat_deg)) + 90.0 - 0.5 * grid_deg) / grid_deg
    lat_pos = max(0.0, min(float(n_lat - 1), lat_pos))
    i0 = int(math.floor(lat_pos))
    i1 = min(i0 + 1, n_lat - 1)
    ty = lat_pos - i0

    v00 = float(field[i0, j0])
    v01 = float(field[i0, j1])
    v10 = float(field[i1, j0])
    v11 = float(field[i1, j1])
    v0 = v00 * (1.0 - tx) + v01 * tx
    v1 = v10 * (1.0 - tx) + v11 * tx
    value = v0 * (1.0 - ty) + v1 * ty
    distance = max(0.0, 90.0 - abs(lat_deg))
    if distance >= 0.5 * grid_deg:
        return value
    # The local east/north basis is singular at the pole. Report calm there
    # and use the longitude mean of the nearest pressure ring for scalars.
    pole = 0.0 if wind_component else float(field[-1 if lat_deg > 0 else 0].mean())
    return pole + (value - pole) * (distance / (0.5 * grid_deg))


def _sample_layer(
    layer: LayerWindField,
    grid_deg: float,
    lon_deg: float,
    lat_deg: float,
    calm_threshold: float,
) -> WindLayerSample:
    u = _bilinear_periodic(layer.u, grid_deg, lon_deg, lat_deg, wind_component=True)
    v = _bilinear_periodic(layer.v, grid_deg, lon_deg, lat_deg, wind_component=True)
    speed = math.hypot(u, v)
    bearing = vec_to_bearing_from_scalar(u, v, calm_threshold)
    return WindLayerSample(u=u, v=v, speed=speed, source_bearing_deg=bearing)


def query_location(
    state: AtmosphereDateField,
    grid: PreparedGrid,
    lon_deg: float,
    lat_deg: float,
) -> LocationAtmosphereSample:
    """Query interpolated pressure and three-height wind at any (lon, lat) in degrees."""
    cfg = grid.config
    g = cfg.grid_deg
    return LocationAtmosphereSample(
        day_of_year=state.day_of_year,
        lon_deg=float(lon_deg),
        lat_deg=float(lat_deg),
        pressure_sfc_rel_hpa=_bilinear_periodic(state.p_sfc_rel_hpa, g, lon_deg, lat_deg),
        pressure_low_rel_hpa=_bilinear_periodic(state.p_low_rel_hpa, g, lon_deg, lat_deg),
        pressure_upp_rel_hpa=_bilinear_periodic(state.p_upp_rel_hpa, g, lon_deg, lat_deg),
        surface=_sample_layer(state.surface, g, lon_deg, lat_deg, cfg.calm_threshold),
        lower=_sample_layer(state.lower, g, lon_deg, lat_deg, cfg.calm_threshold),
        upper=_sample_layer(state.upper, g, lon_deg, lat_deg, cfg.calm_threshold),
        shared_control_surface=_sample_layer(state.shared_ctrl_surface, g, lon_deg, lat_deg, cfg.calm_threshold),
        shared_control_lower=_sample_layer(state.shared_ctrl_lower, g, lon_deg, lat_deg, cfg.calm_threshold),
        shared_control_upper=_sample_layer(state.shared_ctrl_upper, g, lon_deg, lat_deg, cfg.calm_threshold),
    )
