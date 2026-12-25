# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1P core planetary physics ladder built directly on 1a-baseline-v1.

Zero Earth-specific coordinates, region names, or isotropic 2D broad-blur
temperature references. Leaves model.py, contract.py, monsoon.py, regional*.py
and run_1r*.py untouched.
"""

from __future__ import annotations

from dataclasses import dataclass
from typing import Any

import numpy as np

from .contract import vec_to_bearing_from
from .model import (
    AtmosphereDateField,
    LayerWindField,
    ModelConfig,
    PreparedGrid,
    _raised_cosine_profile,
    evaluate_date,
    phi_nh,
    season_label_for_day,
    smooth_spherical,
    solve_damped_wind,
    spherical_gradient,
)
from .monsoon import _ramp, annual_mean


@dataclass(frozen=True)
class PlanetaryCandidate:
    name: str
    tier: int
    drag: bool = False
    vertical: bool = False
    belts: bool = False


LADDER: tuple[PlanetaryCandidate, ...] = (
    PlanetaryCandidate("P0_control", 0),
    PlanetaryCandidate("P1_drag", 1, drag=True),
    PlanetaryCandidate("P2_vertical", 2, drag=True, vertical=True),
    PlanetaryCandidate("P3_belts", 3, drag=True, vertical=True, belts=True),
)

# P1: Land-only roughness + recalibrated ocean/tropical drag
R_SFC_OCEAN = 0.13
R_EQ_SFC = 0.20
R_LOW_BASE = 0.06
R_EQ_LOW = 0.14
DRAG_SMOOTH_DEG = 2.5

# P2: Separated vertical decay + damped free-tropospheric seasonal temperature aloft
W_BELT_LOW = 0.90
W_THERM_LOW = 0.65
W_BELT_UPP = 0.10
W_THERM_UPP = 0.0
C_SEASON_UPP = 0.40

# P3: Geography-aware subpolar ocean scaling + row-conserving continental breakdown
SUBPOLAR_BAND_DEG = (50.0, 70.0)
OCN_LO = 0.35
OCN_SPAN = 0.45
EQ_BELT_BLEND_DEG = 10.0

BELT_KNOTS_DEG = (0.0, 30.0, 62.0, 90.0)
K0_HPA = -2.0
K30_BASE_HPA = 8.0
K30_SEASON_HPA = -1.5
K62_LAND_BASE_HPA = -3.0
K62_LAND_SEASON_HPA = 1.5
K62_OCEAN_HPA = -24.0
K90_LAND_HPA = 2.0
K90_OCEAN_HPA = -16.0

BELT_LAND_SIGMA_DEG = 6.0
RIDGE_SUPPRESS_MAX = 0.70
TROUGH_SUPPRESS_MAX = 0.50
BELT_REDIST_FRAC = 0.50
BELT_REDIST_CAP_HPA = 4.0
SEASON_RAMP_C = 6.0


def parameters_dict() -> dict[str, Any]:
    """Serialize all Stage 1P physical constants for the run manifest."""
    return dict(
        drag=dict(
            r_sfc_ocean=R_SFC_OCEAN,
            r_eq_sfc=R_EQ_SFC,
            r_low_base=R_LOW_BASE,
            r_eq_low=R_EQ_LOW,
            drag_smooth_deg=DRAG_SMOOTH_DEG,
        ),
        vertical=dict(
            w_belt_low=W_BELT_LOW,
            w_therm_low=W_THERM_LOW,
            w_belt_upp=W_BELT_UPP,
            w_therm_upp=W_THERM_UPP,
            c_season_upp=C_SEASON_UPP,
        ),
        belts=dict(
            subpolar_band_deg=list(SUBPOLAR_BAND_DEG),
            ocn_lo=OCN_LO,
            ocn_span=OCN_SPAN,
            eq_belt_blend_deg=EQ_BELT_BLEND_DEG,
            belt_knots_deg=list(BELT_KNOTS_DEG),
            k0_hpa=K0_HPA,
            k30_base_hpa=K30_BASE_HPA,
            k30_season_hpa=K30_SEASON_HPA,
            k62_land_base_hpa=K62_LAND_BASE_HPA,
            k62_land_season_hpa=K62_LAND_SEASON_HPA,
            k62_ocean_hpa=K62_OCEAN_HPA,
            k90_land_hpa=K90_LAND_HPA,
            k90_ocean_hpa=K90_OCEAN_HPA,
            belt_land_sigma_deg=BELT_LAND_SIGMA_DEG,
            ridge_suppress_max=RIDGE_SUPPRESS_MAX,
            trough_suppress_max=TROUGH_SUPPRESS_MAX,
            belt_redist_frac=BELT_REDIST_FRAC,
            belt_redist_cap_hpa=BELT_REDIST_CAP_HPA,
            season_ramp_c=SEASON_RAMP_C,
        ),
    )


def _subpolar_ocean_factor(grid: PreparedGrid, north: bool) -> float:
    lo, hi = SUBPOLAR_BAND_DEG
    lat = grid.lat_centers
    mask = (lat >= lo) & (lat <= hi) if north else (lat >= -hi) & (lat <= -lo)
    weights = np.cos(np.radians(lat[mask]))[:, None]
    f_ocn = float(np.sum(weights * grid.ocean_frac[mask]) / (np.sum(weights) * grid.ocean_frac.shape[1]))
    return float(np.clip((f_ocn - OCN_LO) / OCN_SPAN, 0.0, 1.0))


def _geography_aware_belt(
    grid: PreparedGrid,
    beta: np.ndarray,
    p_belt: float,
    t_sl: np.ndarray,
    t_ann: np.ndarray,
    cfg: ModelConfig,
) -> np.ndarray:
    """Geography-aware planetary pressure belts with row-conserving continental breakdown."""
    lat = grid.lat_centers

    def smooth(field: np.ndarray, sigma: float) -> np.ndarray:
        return smooth_spherical(field, sigma, lat, cfg.grid_deg)

    def hemisphere_profile(p_h: float, ocn_factor: float) -> np.ndarray:
        k30 = K30_BASE_HPA + K30_SEASON_HPA * p_h
        k62_land = K62_LAND_BASE_HPA + K62_LAND_SEASON_HPA * p_h
        k62 = k62_land + ocn_factor * (K62_OCEAN_HPA - k62_land)
        k90 = K90_LAND_HPA + ocn_factor * (K90_OCEAN_HPA - K90_LAND_HPA)
        return _raised_cosine_profile(np.abs(beta), BELT_KNOTS_DEG, (K0_HPA, k30, k62, k90))

    f_nh = _subpolar_ocean_factor(grid, north=True)
    f_sh = _subpolar_ocean_factor(grid, north=False)
    p_belt_nh = hemisphere_profile(+p_belt, f_nh)
    p_belt_sh = hemisphere_profile(-p_belt, f_sh)

    w_nh = 0.5 * (1.0 + np.tanh(beta / EQ_BELT_BLEND_DEG))
    p_belt_raw = w_nh * p_belt_nh + (1.0 - w_nh) * p_belt_sh

    land_s = smooth(grid.land_frac, BELT_LAND_SIGMA_DEG)
    warm_s = _ramp(smooth(t_sl - t_ann, BELT_LAND_SIGMA_DEG), 0.0, SEASON_RAMP_C)
    cool_s = _ramp(smooth(t_ann - t_sl, BELT_LAND_SIGMA_DEG), 0.0, SEASON_RAMP_C)

    # Positive ridge breaks down over heated summer land and redistributes partially along the row
    p_pos = np.maximum(0.0, p_belt_raw)
    sup_pos = RIDGE_SUPPRESS_MAX * land_s * warm_s
    rem_pos = p_pos * sup_pos
    w_pos = 1.0 - sup_pos
    red_pos = np.minimum(
        BELT_REDIST_CAP_HPA,
        BELT_REDIST_FRAC
        * rem_pos.mean(axis=1, keepdims=True)
        * w_pos
        / np.maximum(w_pos.mean(axis=1, keepdims=True), 1e-6),
    )
    p_pos_new = p_pos - rem_pos + red_pos

    # Negative trough weakens over cooled winter land and redistributes partially along the row
    p_neg = np.minimum(0.0, p_belt_raw)
    sup_neg = TROUGH_SUPPRESS_MAX * land_s * cool_s
    rem_neg = p_neg * sup_neg
    w_neg = 1.0 - sup_neg
    red_neg = np.maximum(
        -BELT_REDIST_CAP_HPA,
        BELT_REDIST_FRAC
        * rem_neg.mean(axis=1, keepdims=True)
        * w_neg
        / np.maximum(w_neg.mean(axis=1, keepdims=True), 1e-6),
    )
    p_neg_new = p_neg - rem_neg + red_neg

    return p_pos_new + p_neg_new


def evaluate_1p_date(
    grid: PreparedGrid,
    day_of_year: float,
    cfg: ModelConfig,
    candidate: PlanetaryCandidate,
    *,
    annual: np.ndarray | None = None,
) -> AtmosphereDateField:
    """Evaluate one date under a pre-registered Stage 1P candidate."""
    if candidate == LADDER[0]:
        return evaluate_date(grid, day_of_year, cfg)

    lat = grid.lat_centers
    cos_lat = np.cos(np.radians(lat))[:, None]
    h_lat = np.tanh(lat / cfg.equatorial_blend_width_deg)[:, None]

    def smooth(field: np.ndarray, sigma: float) -> np.ndarray:
        return smooth_spherical(field, sigma, lat, cfg.grid_deg)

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
    t_ann = annual_mean(grid) if annual is None else annual

    # Zonal temperature anomaly (zero isotropic 2D broad blur)
    t_zonal_mean = np.mean(t_sl, axis=1, keepdims=True)
    t_anom_s = smooth(t_sl - t_zonal_mean, cfg.thermal_sigma_deg)

    # Planetary belt pressure
    belt_shift_deg = cfg.belt_shift_amp_deg * p_belt
    beta = np.clip(grid.belt_lat_grid - belt_shift_deg * cos_lat, -90.0, 90.0)
    if candidate.belts:
        p_belt_field = _geography_aware_belt(grid, beta, p_belt, t_sl, t_ann, cfg)
    else:
        p_belt_field = _raised_cosine_profile(
            np.abs(beta),
            cfg.belt_pressure_knots_deg,
            cfg.belt_pressure_knots_hpa,
        )

    # Pressure at three heights
    if cfg.thermal_enabled:
        p_therm_field = -cfg.thermal_pressure_coeff * t_anom_s
        p_belt_sfc = smooth(p_belt_field, cfg.p_sfc_sigma_deg)
        p_therm_sfc = smooth(p_therm_field, cfg.p_sfc_sigma_deg)
        p_sfc = p_belt_sfc + p_therm_sfc
        t_low_s = smooth(t_sl - cfg.t_ref_c, cfg.p_low_temp_sigma_deg)
        if candidate.vertical:
            p_low = (
                smooth(W_BELT_LOW * p_belt_sfc + W_THERM_LOW * p_therm_sfc, cfg.p_low_sigma_deg)
                + cfg.alpha_low_hpa_per_c * t_low_s
            )
            t_col = t_ann + C_SEASON_UPP * (t_sl - t_ann)
            t_upp_s = smooth(t_col - cfg.t_ref_c, cfg.p_upp_temp_sigma_deg)
            p_upp = (
                smooth(W_BELT_UPP * p_belt_sfc + W_THERM_UPP * p_therm_sfc, cfg.p_upp_sigma_deg)
                + cfg.alpha_upp_hpa_per_c * t_upp_s
            )
        else:
            t_upp_s = smooth(t_sl - cfg.t_ref_c, cfg.p_upp_temp_sigma_deg)
            p_low = smooth(p_sfc, cfg.p_low_sigma_deg) + cfg.alpha_low_hpa_per_c * t_low_s
            p_upp = smooth(p_sfc, cfg.p_upp_sigma_deg) + cfg.alpha_upp_hpa_per_c * t_upp_s
    else:
        p_therm_field = np.zeros_like(p_belt_field)
        p_sfc = smooth(p_belt_field, cfg.p_sfc_sigma_deg)
        p_low = smooth(p_sfc, cfg.p_low_sigma_deg)
        p_upp = smooth(p_sfc, cfg.p_upp_sigma_deg)

    # Layer damping
    eq_gauss = np.exp(-((lat / cfg.eq_damping_width_deg) ** 2))[:, None]
    elev_norm = np.clip(grid.land_elev_m / cfg.r_sfc_elev_norm_m, 0.0, 1.0)
    rough_norm = np.clip(grid.elev_std_m / cfg.r_sfc_rough_norm_m, 0.0, 1.0)

    if candidate.drag:
        r_sfc_base = (
            R_SFC_OCEAN * (1.0 - grid.land_frac)
            + cfg.r_sfc_land * grid.land_frac
            + cfg.r_sfc_elev_coeff * elev_norm
            + cfg.r_sfc_rough_coeff * grid.land_frac * rough_norm
        )
        r_low_base = R_LOW_BASE + cfg.r_low_land_coeff * grid.land_frac + cfg.r_low_elev_coeff * elev_norm
        r_sfc_base = smooth(r_sfc_base, DRAG_SMOOTH_DEG)
        r_low_base = smooth(r_low_base, DRAG_SMOOTH_DEG)
        r_sfc_eff = np.sqrt(r_sfc_base**2 + (R_EQ_SFC * eq_gauss) ** 2)
        r_low_eff = np.sqrt(r_low_base**2 + (R_EQ_LOW * eq_gauss) ** 2)
    else:
        r_sfc_base = (
            cfg.r_sfc_ocean * (1.0 - grid.land_frac)
            + cfg.r_sfc_land * grid.land_frac
            + cfg.r_sfc_elev_coeff * elev_norm
            + cfg.r_sfc_rough_coeff * rough_norm
        )
        r_low_base = cfg.r_low_base + cfg.r_low_land_coeff * grid.land_frac + cfg.r_low_elev_coeff * elev_norm
        r_sfc_eff = np.sqrt(r_sfc_base**2 + (cfg.r_eq_sfc * eq_gauss) ** 2)
        r_low_eff = np.sqrt(r_low_base**2 + (cfg.r_eq_low * eq_gauss) ** 2)

    r_upp_base = np.full_like(r_low_base, cfg.r_upp_base)
    r_upp_eff = np.sqrt(r_upp_base**2 + (cfg.r_eq_upp * eq_gauss) ** 2)

    gx_s, gy_s = spherical_gradient(p_sfc, lat, cfg.grid_deg)
    gx_l, gy_l = spherical_gradient(p_low, lat, cfg.grid_deg)
    gx_u, gy_u = spherical_gradient(p_upp, lat, cfg.grid_deg)

    sfc = solve_damped_wind(gx_s, gy_s, lat, r_sfc_eff, cfg)
    low = solve_damped_wind(gx_l, gy_l, lat, r_low_eff, cfg)
    upp = solve_damped_wind(gx_u, gy_u, lat, r_upp_eff, cfg)

    def _scale_layer(base: LayerWindField, mult: float) -> LayerWindField:
        u_s = base.u * mult
        v_s = base.v * mult
        sp_s = np.hypot(u_s, v_s)
        br_s = vec_to_bearing_from(u_s, v_s, cfg.calm_threshold)
        return LayerWindField(u=u_s, v=v_s, speed=sp_s, source_bearing_deg=br_s)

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
        shared_ctrl_surface=_scale_layer(low, cfg.shared_ctrl_sfc_mult),
        shared_ctrl_lower=_scale_layer(low, cfg.shared_ctrl_low_mult),
        shared_ctrl_upper=_scale_layer(low, cfg.shared_ctrl_upp_mult),
        r_sfc_eff=r_sfc_eff,
        r_low_eff=r_low_eff,
        r_upp_eff=r_upp_eff,
    )
