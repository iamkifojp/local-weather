# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1M monsoon experiment equations and pre-registered candidates.

Keeps ``model.py`` and ``contract.py`` completely untouched so ``1a-baseline-v1``
and the Stage 1C baseline remain byte-for-byte reproducible.
"""

from __future__ import annotations

from dataclasses import asdict, dataclass, replace
from typing import Any

import numpy as np

from .contract import WorldInput, vec_to_bearing_from
from .model import (
    AtmosphereDateField,
    LayerWindField,
    ModelConfig,
    PreparedGrid,
    _raised_cosine_profile,
    phi_nh,
    season_label_for_day,
    smooth_spherical,
    solve_damped_wind,
    spherical_gradient,
)
from .readers.planetsmith_tsv import storm_track_belt_lat


@dataclass(frozen=True)
class MonsoonConfig:
    """Global monsoon rule settings (zero region-specific parameters)."""

    name: str
    revision: str
    description: str

    # Cause 1: planetary pressure belts weaken over opposing thermal anomaly
    # and shift locally over heated/cooled land.
    belt_weaken_t_c: float = 0.0
    belt_shift_max_deg: float = 0.0
    belt_shift_t_c: float = 6.0
    land_sigma_deg: float = 6.0

    # Cause 2: replace straight Earth storm tracks with deterministic
    # Planetsmith land-wave storm tracks (omitting random free waves).
    use_planetsmith_land_track: bool = False

    # Cause 3: thermal pressure strength, smoothing, and reference temperature.
    thermal_pressure_coeff: float = 0.85
    thermal_sigma_deg: float = 8.0
    use_ocean_ref: bool = False
    thermal_rule: str = "standard"

    def to_dict(self) -> dict[str, Any]:
        return asdict(self)


CANDIDATES: tuple[MonsoonConfig, ...] = (
    MonsoonConfig(
        name="M0_baseline",
        revision="1a-baseline-v1",
        description="Unchanged Stage 1A baseline (control).",
    ),
    MonsoonConfig(
        name="M1_belt",
        revision="1m-belt-v1",
        description="Cause 1: planetary belts weaken and shift locally over heated/cooled land.",
        belt_weaken_t_c=4.0,
        belt_shift_max_deg=12.0,
        belt_shift_t_c=6.0,
        land_sigma_deg=6.0,
    ),
    MonsoonConfig(
        name="M2_bent",
        revision="1m-bent-v1",
        description="Cause 2: deterministic Planetsmith land-wave bent belts on Real Earth.",
        use_planetsmith_land_track=True,
    ),
    MonsoonConfig(
        name="M3_heat",
        revision="1m-heat-v2",
        description="Cause 3: stronger, less smoothed land heating referenced to zonal water mean.",
        thermal_pressure_coeff=1.20,
        thermal_sigma_deg=4.5,
        use_ocean_ref=True,
    ),
    MonsoonConfig(
        name="M4_combo",
        revision="1m-combo-v2",
        description="Single combination: moderate Cause 1 belt response + moderate Cause 3 thermal forcing.",
        belt_weaken_t_c=6.0,
        belt_shift_max_deg=6.0,
        belt_shift_t_c=6.0,
        land_sigma_deg=6.0,
        thermal_pressure_coeff=0.95,
        thermal_sigma_deg=5.0,
        use_ocean_ref=True,
    ),
)

M4 = CANDIDATES[-1]
FOLLOW_UP = (CANDIDATES[0], M4) + tuple(
    replace(M4, name=name, revision=name.lower().replace("_", "-") + "-v1",
            thermal_rule=rule, description=description)
    for name, rule, description in (
        ("M5_heat", "heating", "Enhance thermal pressure over seasonally heated continents."),
        ("M6_cool", "cooling", "Broaden the response over seasonally cooled continents."),
        ("M7_ref", "continental", "Limit the water reference to continental areas."),
        ("M8_combo", "combined", "Combine seasonal heating, broad cooling and continental reference."),
    )
)

CANDIDATE_MAP: dict[str, MonsoonConfig] = {c.name: c for c in (*CANDIDATES, *FOLLOW_UP)}


def planetsmith_land_storm_track(
    lon_deg: np.ndarray,
    lat_deg: np.ndarray,
    elevation_m: np.ndarray,
) -> tuple[np.ndarray, np.ndarray]:
    """Deterministic port of Planetsmith ``StormTrackPass`` + ``StormTrack.AddLandWaves``.

    Omits the random-seed ``AddFreeWaves`` term so Earth's track is derived solely
    from its midlatitude (30-65 deg) land elevation profile, never from ERA5 winds.
    """
    samples = 360
    max_disp = 16.0
    standing_wave = 4.0
    friction = 6.0
    shortest_land_wave = 8
    disp_per_m = 0.03

    north_tot = np.zeros(samples, dtype=np.float64)
    north_cnt = np.zeros(samples, dtype=np.int64)
    south_tot = np.zeros(samples, dtype=np.float64)
    south_cnt = np.zeros(samples, dtype=np.int64)

    alat = np.abs(lat_deg)
    band = (alat >= 30.0) & (alat <= 65.0)
    if np.any(band):
        idx = np.floor(np.mod(lon_deg[band] + 180.0, 360.0) * samples / 360.0).astype(np.int64) % samples
        h = np.maximum(0.0, elevation_m[band])
        is_south = lat_deg[band] < 0.0
        np.add.at(south_tot, idx[is_south], h[is_south])
        np.add.at(south_cnt, idx[is_south], 1)
        np.add.at(north_tot, idx[~is_south], h[~is_south])
        np.add.at(north_cnt, idx[~is_south], 1)

    north_heights = np.where(north_cnt > 0, north_tot / np.maximum(north_cnt, 1), 0.0)
    south_heights = np.where(south_cnt > 0, south_tot / np.maximum(south_cnt, 1), 0.0)

    angles = np.arange(samples, dtype=np.float64) * (2.0 * np.pi / samples)

    def _land_waves(heights: np.ndarray) -> np.ndarray:
        disp = np.zeros(samples, dtype=np.float64)
        for wave in range(1, shortest_land_wave + 1):
            cos_w = np.cos(wave * angles)
            sin_w = np.sin(wave * angles)
            cosine = (2.0 / samples) * float(np.sum(heights * cos_w))
            sine = (2.0 / samples) * float(np.sum(heights * sin_w))
            mismatch = wave * wave - standing_wave * standing_wave
            strength = disp_per_m * friction / (mismatch * mismatch + friction * friction)
            cos_ans = strength * (mismatch * cosine + friction * sine)
            sin_ans = strength * (mismatch * sine - friction * cosine)
            disp += cos_ans * cos_w + sin_ans * sin_w
        return max_disp * np.tanh(disp / max_disp)

    return _land_waves(north_heights), _land_waves(south_heights)


def apply_planetsmith_land_track(world: WorldInput) -> WorldInput:
    """Replace straight Earth storm tracks with Planetsmith's deterministic land-wave track.

    Leaves Planetsmith procedural worlds (which already carry their own tracks) untouched.
    """
    if world.source_name != "primor.realearth":
        return world
    north, south = planetsmith_land_storm_track(world.lon_deg, world.lat_deg, world.elevation_m)
    belt_lat = storm_track_belt_lat(world.lon_deg, world.lat_deg, north, south)
    return replace(world, storm_track_north=north, storm_track_south=south, belt_lat_deg=belt_lat)


def annual_mean(grid: PreparedGrid) -> np.ndarray:
    land = (grid.t_sl_land_winter + grid.t_sl_land_summer) * 0.5
    water = (grid.t_sl_water_winter + grid.t_sl_water_summer) * 0.5
    return grid.land_frac * land + (1.0 - grid.land_frac) * water


def _ramp(x, lo, hi):
    z = np.clip((x - lo) / (hi - lo), 0.0, 1.0)
    return z * z * (3.0 - 2.0 * z)


def _seasonal_anomaly(grid, cfg, candidate, temperature, zonal, water_ref, annual):
    """Return effective anomaly in degrees C before the M4 pressure coefficient."""
    def smooth(field, width):
        return smooth_spherical(field, width, grid.lat_centers, cfg.grid_deg)

    rule = candidate.thermal_rule
    continent = _ramp(smooth(grid.land_frac, candidate.land_sigma_deg), 0.10, 0.60)
    reference = water_ref
    if rule in ("continental", "combined"):
        reference = zonal + continent * (water_ref - zonal)
    enhanced = smooth(temperature - reference, candidate.thermal_sigma_deg)
    if rule == "continental":
        return enhanced

    contrast = smooth(temperature - water_ref, 5.0)
    season = smooth(temperature - (annual_mean(grid) if annual is None else annual), 5.0)
    cooling = continent * _ramp(-contrast, 0, 6) * _ramp(-season, 0, 5)
    if rule in ("cooling", "combined"):
        broad = smooth(temperature - reference, 12.0)
        if rule == "cooling":
            return enhanced + cooling * (broad - enhanced)

    heating = continent * _ramp(contrast, 0, 6) * _ramp(season, 0, 5)
    baseline = smooth(temperature - zonal, cfg.thermal_sigma_deg) * (
        cfg.thermal_pressure_coeff / candidate.thermal_pressure_coeff
    )
    result = baseline + heating * (enhanced - baseline)
    if rule == "combined":
        result += cooling * (broad - baseline)
    elif rule != "heating":
        raise ValueError(f"Unknown thermal rule: {rule}")
    return result


def evaluate_monsoon_date(
    grid: PreparedGrid,
    day_of_year: float,
    base_cfg: ModelConfig,
    m_cfg: MonsoonConfig,
    *, annual: np.ndarray | None = None,
) -> AtmosphereDateField:
    """Evaluate pressure and three-height wind fields for one date under a 1M candidate."""
    lat = grid.lat_centers
    cos_lat = np.cos(np.radians(lat))[:, None]
    h_lat = np.tanh(lat / base_cfg.equatorial_blend_width_deg)[:, None]

    # Seasonal phases (+1 NH summer, -1 NH winter)
    p_land = phi_nh(day_of_year, base_cfg.land_lag_days, base_cfg)
    p_ocean = phi_nh(day_of_year, base_cfg.ocean_lag_days, base_cfg)
    p_belt = phi_nh(day_of_year, base_cfg.belt_lag_days, base_cfg)

    # Smooth land & water sea-level temperature on day
    t_land = 0.5 * (grid.t_sl_land_winter + grid.t_sl_land_summer) + 0.5 * (
        grid.t_sl_land_summer - grid.t_sl_land_winter
    ) * h_lat * p_land
    t_water = 0.5 * (grid.t_sl_water_winter + grid.t_sl_water_summer) + 0.5 * (
        grid.t_sl_water_summer - grid.t_sl_water_winter
    ) * h_lat * p_ocean
    t_sl = grid.land_frac * t_land + (1.0 - grid.land_frac) * t_water

    # Zonal mean temperature and optional water-referenced anomaly
    t_zonal_mean = np.mean(t_sl, axis=1, keepdims=True)
    t_anom_zonal = t_sl - t_zonal_mean
    if m_cfg.use_ocean_ref:
        w_ocn = 1.0 - grid.land_frac
        ocn_sum = np.sum(w_ocn, axis=1, keepdims=True)
        ocn_frac_row = np.mean(w_ocn, axis=1, keepdims=True)
        # Weight only water temperatures, even in mixed coastal cells.
        t_ocn = np.sum(t_water * w_ocn, axis=1, keepdims=True) / np.maximum(ocn_sum, 1e-6)
        blend = np.clip(ocn_frac_row / 0.20, 0.0, 1.0)
        t_ref_row = blend * t_ocn + (1.0 - blend) * t_zonal_mean
        t_anom_raw = t_sl - t_ref_row
    else:
        t_anom_raw = t_anom_zonal
    if m_cfg.thermal_rule == "standard":
        t_anom_s = smooth_spherical(t_anom_raw, m_cfg.thermal_sigma_deg, lat, base_cfg.grid_deg)
    else:
        t_anom_s = _seasonal_anomaly(grid, base_cfg, m_cfg, t_sl, t_zonal_mean, t_ref_row, annual)

    # Belt-response anomaly stays decoupled from Cause 3 thermal smoothing/reference
    belt_shift_deg = base_cfg.belt_shift_amp_deg * p_belt
    need_belt_mod = (m_cfg.belt_shift_max_deg > 0.0) or (m_cfg.belt_weaken_t_c > 0.0)
    if need_belt_mod:
        land_s = smooth_spherical(grid.land_frac, m_cfg.land_sigma_deg, lat, base_cfg.grid_deg)
        t_anom_belt = smooth_spherical(t_anom_zonal, base_cfg.thermal_sigma_deg, lat, base_cfg.grid_deg)
    else:
        land_s = None
        t_anom_belt = None

    if m_cfg.belt_shift_max_deg > 0.0:
        local_shift = m_cfg.belt_shift_max_deg * h_lat * land_s * np.tanh(t_anom_belt / m_cfg.belt_shift_t_c)
        beta = np.clip(grid.belt_lat_grid - (belt_shift_deg + local_shift) * cos_lat, -90.0, 90.0)
    else:
        beta = np.clip(grid.belt_lat_grid - belt_shift_deg * cos_lat, -90.0, 90.0)

    p_belt_field = _raised_cosine_profile(
        np.abs(beta),
        base_cfg.belt_pressure_knots_deg,
        base_cfg.belt_pressure_knots_hpa,
    )

    if m_cfg.belt_weaken_t_c > 0.0:
        conflict = np.maximum(0.0, np.sign(p_belt_field) * t_anom_belt)
        weaken = land_s * (1.0 - np.exp(-conflict / m_cfg.belt_weaken_t_c))
        p_belt_field = p_belt_field * (1.0 - weaken)

    if base_cfg.thermal_enabled:
        p_therm_field = -m_cfg.thermal_pressure_coeff * t_anom_s
        p_sfc = smooth_spherical(p_belt_field + p_therm_field, base_cfg.p_sfc_sigma_deg, lat, base_cfg.grid_deg)
        t_low_s = smooth_spherical(t_sl - base_cfg.t_ref_c, base_cfg.p_low_temp_sigma_deg, lat, base_cfg.grid_deg)
        t_upp_s = smooth_spherical(t_sl - base_cfg.t_ref_c, base_cfg.p_upp_temp_sigma_deg, lat, base_cfg.grid_deg)
        p_low = smooth_spherical(p_sfc, base_cfg.p_low_sigma_deg, lat, base_cfg.grid_deg) + base_cfg.alpha_low_hpa_per_c * t_low_s
        p_upp = smooth_spherical(p_sfc, base_cfg.p_upp_sigma_deg, lat, base_cfg.grid_deg) + base_cfg.alpha_upp_hpa_per_c * t_upp_s
    else:
        p_therm_field = np.zeros_like(p_belt_field)
        p_sfc = smooth_spherical(p_belt_field, base_cfg.p_sfc_sigma_deg, lat, base_cfg.grid_deg)
        p_low = smooth_spherical(p_sfc, base_cfg.p_low_sigma_deg, lat, base_cfg.grid_deg)
        p_upp = smooth_spherical(p_sfc, base_cfg.p_upp_sigma_deg, lat, base_cfg.grid_deg)

    # Layer damping (identical to model.evaluate_date)
    eq_gauss = np.exp(-((lat / base_cfg.eq_damping_width_deg) ** 2))[:, None]
    elev_norm = np.clip(grid.land_elev_m / base_cfg.r_sfc_elev_norm_m, 0.0, 1.0)
    rough_norm = np.clip(grid.elev_std_m / base_cfg.r_sfc_rough_norm_m, 0.0, 1.0)

    r_sfc_base = (
        base_cfg.r_sfc_ocean * (1.0 - grid.land_frac)
        + base_cfg.r_sfc_land * grid.land_frac
        + base_cfg.r_sfc_elev_coeff * elev_norm
        + base_cfg.r_sfc_rough_coeff * rough_norm
    )
    r_low_base = base_cfg.r_low_base + base_cfg.r_low_land_coeff * grid.land_frac + base_cfg.r_low_elev_coeff * elev_norm
    r_upp_base = np.full_like(r_low_base, base_cfg.r_upp_base)

    r_sfc_eff = np.sqrt(r_sfc_base**2 + (base_cfg.r_eq_sfc * eq_gauss) ** 2)
    r_low_eff = np.sqrt(r_low_base**2 + (base_cfg.r_eq_low * eq_gauss) ** 2)
    r_upp_eff = np.sqrt(r_upp_base**2 + (base_cfg.r_eq_upp * eq_gauss) ** 2)

    gx_s, gy_s = spherical_gradient(p_sfc, lat, base_cfg.grid_deg)
    gx_l, gy_l = spherical_gradient(p_low, lat, base_cfg.grid_deg)
    gx_u, gy_u = spherical_gradient(p_upp, lat, base_cfg.grid_deg)

    sfc = solve_damped_wind(gx_s, gy_s, lat, r_sfc_eff, base_cfg)
    low = solve_damped_wind(gx_l, gy_l, lat, r_low_eff, base_cfg)
    upp = solve_damped_wind(gx_u, gy_u, lat, r_upp_eff, base_cfg)

    def _scale_layer(base: LayerWindField, mult: float) -> LayerWindField:
        u_s = base.u * mult
        v_s = base.v * mult
        sp_s = np.hypot(u_s, v_s)
        br_s = vec_to_bearing_from(u_s, v_s, base_cfg.calm_threshold)
        return LayerWindField(u=u_s, v=v_s, speed=sp_s, source_bearing_deg=br_s)

    ctrl_sfc = _scale_layer(low, base_cfg.shared_ctrl_sfc_mult)
    ctrl_low = _scale_layer(low, base_cfg.shared_ctrl_low_mult)
    ctrl_upp = _scale_layer(low, base_cfg.shared_ctrl_upp_mult)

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
