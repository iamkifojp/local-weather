# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T-6: coupled equatorial wind correction and extended monsoon season timing.

Pure NumPy, zero Earth-specific coordinates, region names, or reused 2D probe widths.
Leaves model.py, planetary_1p.py, regional_1r5b.py, ocean_1o.py, mountain_1t4.py,
and ice_1t5.py untouched. See docs/atmosphere/1t6-equator-monsoon.md.
"""
from __future__ import annotations

from dataclasses import dataclass, replace

import numpy as np

from . import ice_1t5, regional_1r5b as u_reg
from .contract import vec_to_bearing_from
from .model import (
    AtmosphereDateField,
    LayerWindField,
    ModelConfig,
    PreparedGrid,
    phi_nh,
    smooth_spherical,
    solve_damped_wind,
    spherical_gradient,
)
from .monsoon import _ramp
from .mountain_1t4 import Z_UPP_M
from .planetary_1p import DRAG_SMOOTH_DEG, R_EQ_SFC, R_SFC_OCEAN, _geography_aware_belt

U2 = u_reg.LADDER[1]
EQ_CUTOFF_DEG = 20.0
EQ_GATE_START_DEG = 16.0
V_REF = 0.40
N_PASSES = 2
MONSOON_PEAK_DAY = 20.0


@dataclass(frozen=True)
class EquatorOption:
    name: str
    c_shift: float
    c_flat: float
    l_p: float
    c_r: float
    l_r: float
    lam0: float
    l_m: float
    l_adv: float
    sigma_m: float
    shelter_pressure: bool = False
    shelter_momentum: bool = False


@dataclass(frozen=True)
class MonsoonOption:
    name: str
    power: float
    contrast_gamma: float
    foothill_low: bool = False
    inland: bool = False


EQUATOR_OPTIONS: tuple[EquatorOption, ...] = (
    EquatorOption("E1_light", c_shift=0.55, c_flat=0.25, l_p=16.0, c_r=0.50, l_r=12.0, lam0=0.16, l_m=14.0, l_adv=5.0, sigma_m=7.5),
    EquatorOption("E2_medium", c_shift=0.75, c_flat=0.35, l_p=16.0, c_r=0.70, l_r=12.0, lam0=0.28, l_m=14.0, l_adv=5.0, sigma_m=7.5),
    EquatorOption("E3_strong", c_shift=0.90, c_flat=0.45, l_p=16.0, c_r=0.85, l_r=12.0, lam0=0.42, l_m=14.0, l_adv=5.0, sigma_m=7.5),
)

_E2 = EQUATOR_OPTIONS[1]
EQUATOR_DIAGNOSTICS: tuple[EquatorOption, ...] = (
    replace(_E2, name="E2_pressure_only", c_r=0.0, lam0=0.0),
    replace(_E2, name="E2_drag_only", c_shift=0.0, c_flat=0.0, lam0=0.0),
    replace(_E2, name="E2_momentum_only", c_shift=0.0, c_flat=0.0, c_r=0.0),
)

MONSOON_OPTIONS: tuple[MonsoonOption, ...] = (
    MonsoonOption("M1_solar", power=1.00, contrast_gamma=0.00),
    MonsoonOption("M2_contrast", power=1.00, contrast_gamma=0.25),
    MonsoonOption("M3_broad", power=0.75, contrast_gamma=0.20),
)


def _eq_bump(lat_deg: np.ndarray, width_deg: float) -> np.ndarray:
    """Smooth C1 bump: cos^2(pi*lat/(2*width)) for |lat| < width, 0 outside."""
    x = np.abs(lat_deg) / width_deg
    return np.where(x < 1.0, np.cos(0.5 * np.pi * np.minimum(x, 1.0)) ** 2, 0.0)


def summer_footprints(grid: PreparedGrid, sign: int) -> tuple[np.ndarray, np.ndarray]:
    """Static continental and plateau summer heating footprints for one hemisphere."""
    cfg = grid.config
    lat = grid.lat_centers[:, None]
    y = sign * lat
    h_lat = np.tanh(grid.lat_centers / cfg.equatorial_blend_width_deg)[:, None]
    phi_peak_land = phi_nh(MONSOON_PEAK_DAY, cfg.land_lag_days, cfg)
    phi_peak_ocean = phi_nh(MONSOON_PEAK_DAY, cfg.ocean_lag_days, cfg)

    dt_peak = (
        grid.land_frac * 0.5 * (grid.t_sl_land_summer - grid.t_sl_land_winter) * h_lat * (sign * phi_peak_land)
        + (1.0 - grid.land_frac) * 0.5 * (grid.t_sl_water_summer - grid.t_sl_water_winter) * h_lat * (sign * phi_peak_ocean)
    )

    def smooth(field: np.ndarray, width: float) -> np.ndarray:
        return smooth_spherical(field, width, grid.lat_centers, cfg.grid_deg)

    def band(field: np.ndarray, center: float, width: float) -> np.ndarray:
        weights = np.cos(np.radians(lat)) * np.exp(-0.5 * ((y - center) / width) ** 2)
        return (weights * field).sum(axis=0, keepdims=True) / weights.sum()

    heated = grid.land_frac * _ramp(dt_peak, 0.0, 5.0)
    high = heated * _ramp(grid.land_elev_m, 500.0, 3000.0)
    return (
        _ramp(band(smooth(heated, 9.0), 23.0, 7.0), 0.04, 0.55),
        _ramp(band(smooth(high, 20.0), 31.0, 8.0), 0.045, 0.155),
    )


def open_ocean_weight(grid):
    """Reduce the trade correction near mountain-driven monsoons and island chains."""
    lat = grid.lat_centers
    plateau = np.maximum(*(summer_footprints(grid, sign)[1] for sign in (-1, 1)))
    land = smooth_spherical(grid.land_frac, 8., lat, grid.config.grid_deg)
    belt = np.exp(-0.5 * (lat / 6.) ** 2)
    islands = np.average(land, axis=0, weights=belt)
    return 1. - np.maximum(_ramp(plateau, .15, .85), _ramp(islands, .10, .45))


def foothill_pressure(grid, sign, day):
    """Transition-season low equatorward of a broad heated mountain range."""
    lat = grid.lat_centers[:, None]
    y = sign * lat
    terrain = grid.land_frac * _ramp(grid.land_elev_m, 500., 3000.)
    high = smooth_spherical(terrain, 8., grid.lat_centers, grid.config.grid_deg)
    weights = np.cos(np.radians(lat)) * np.exp(-.5 * ((y - 31.) / 7.) ** 2)
    ridge = (high * weights).sum(axis=0) / weights.sum()
    heated = summer_footprints(grid, sign)[1]
    transition = 1. - phi_nh(day, 0., grid.config) ** 2
    return -2.4 * transition * heated * np.minimum(ridge / .45, 1.) * np.exp(-.5 * ((y - 13.) / 9.) ** 2)


def monsoon_season_weight(day_of_year: float, sign: int, cfg: ModelConfig, opt: MonsoonOption) -> float:
    """Extended seasonal monsoon weight matching U2_broad exactly at hemisphere solstices."""
    u2_peak = phi_nh(MONSOON_PEAK_DAY, cfg.land_lag_days, cfg) ** 2
    phi0 = sign * phi_nh(day_of_year, 0.0, cfg)
    phi_l = sign * phi_nh(day_of_year, cfg.land_lag_days, cfg)
    phi_o = sign * phi_nh(day_of_year, cfg.ocean_lag_days, cfg)
    s_raw = float(np.clip(0.5 * (1.0 + phi0 + opt.contrast_gamma * (phi_l - phi_o)), 0.0, 1.0))
    return float(u2_peak * (s_raw ** opt.power))


def _u2_hemisphere_terms(
    grid: PreparedGrid,
    base: AtmosphereDateField,
    annual: np.ndarray,
    sign: int,
    weight: float,
    *,
    static_grid: PreparedGrid | None = None,
) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Compute one hemisphere's (sfc, low, upp) broad U2 pressure delta at the given seasonal weight."""
    if weight <= 0.0:
        z = np.zeros_like(grid.land_frac)
        return z, z, z
    lat = grid.lat_centers[:, None]
    y = sign * lat
    if static_grid is None:
        land, plateau = u_reg.footprints(grid, base, annual, sign, broad=True)
    else:
        land, plateau = summer_footprints(static_grid, sign)
    strength = 4.5 * land + 7.5 * plateau
    axis = 17.0 + 5.0 * weight + 4.0 * plateau
    trough = np.exp(-0.5 * ((y - axis) / np.where(y > axis, 14.0, 9.0)) ** 2)
    equator = 0.40 * np.exp(-0.5 * ((y - 3.0) / 9.0) ** 2)
    delta = weight * strength * (equator - trough)
    upper = weight * (0.8 * land + 3.6 * plateau) * np.exp(-0.5 * ((y - 28.0) / 12.0) ** 2)
    return delta, 0.88 * delta, upper


def apply_monsoon_timing(
    grid: PreparedGrid,
    state: AtmosphereDateField,
    annual: np.ndarray,
    opt: MonsoonOption,
    *,
    ref_grid: PreparedGrid | None = None,
) -> AtmosphereDateField:
    """Replace U2_broad's seasonal trough timing with opt, preserving solstices bit-for-bit."""
    cfg, lat = grid.config, grid.lat_centers
    fp_grid = grid if ref_grid is None else ref_grid
    fade = 1.0 - _ramp(np.abs(lat)[:, None], 32.0, 58.0)

    d_sfc = np.zeros_like(grid.land_frac)
    d_low = np.zeros_like(grid.land_frac)
    d_upp = np.zeros_like(grid.land_frac)
    changed = False

    for sign in (-1, 1):
        w_old = max(sign * state.phi_nh_land, 0.0) ** 2
        w_new = monsoon_season_weight(state.day_of_year, sign, cfg, opt)
        if abs(w_new - w_old) < 1e-12:
            continue
        changed = True
        os, ol, ou = _u2_hemisphere_terms(grid, state, annual, sign, w_old, static_grid=None)
        ns, nl, nu = _u2_hemisphere_terms(grid, state, annual, sign, w_new, static_grid=fp_grid)
        if opt.foothill_low:
            d_sfc += foothill_pressure(fp_grid, sign, state.day_of_year)
        d_sfc += ns - os
        d_low += nl - ol
        d_upp += nu - ou

    if not changed:
        return state

    changes = {}
    for height, key, raw_delta in (("surface", "sfc", d_sfc), ("lower", "low", d_low), ("upper", "upp", d_upp)):
        delta = fade * smooth_spherical(raw_delta, 3.0, lat, cfg.grid_deg)
        field = f"p_{key}_rel_hpa"
        pressure = getattr(state, field) + delta
        changes[field] = pressure
        changes[height] = solve_damped_wind(
            *spherical_gradient(pressure, lat, cfg.grid_deg),
            lat,
            getattr(state, f"r_{key}_eff"),
            cfg,
        )
    return replace(state, **changes)


def apply_equator_pressure(
    grid: PreparedGrid,
    state: AtmosphereDateField,
    annual: np.ndarray,
    opt: EquatorOption,
    exposure=1.,
) -> AtmosphereDateField:
    """Flatten P3's shifted planetary belt pressure near the equator (surface only, |lat| < 20)."""
    if opt.c_shift == 0.0 and opt.c_flat == 0.0:
        return state
    cfg, lat = grid.config, grid.lat_centers
    cos_lat = np.cos(np.radians(lat))[:, None]
    w_p = _eq_bump(lat, opt.l_p)[:, None]

    beta_orig = np.clip(grid.belt_lat_grid - state.belt_shift_deg * cos_lat, -90.0, 90.0)
    shift_eff = state.belt_shift_deg * cos_lat * (1.0 - opt.c_shift * w_p)
    beta_eff = np.clip(grid.belt_lat_grid - shift_eff, -90.0, 90.0) * (1.0 - opt.c_flat * w_p)

    p_belt_orig = _geography_aware_belt(grid, beta_orig, state.phi_nh_belt, state.t_sl_c, annual, cfg)
    p_belt_flat = _geography_aware_belt(grid, beta_eff, state.phi_nh_belt, state.t_sl_c, annual, cfg)

    gate = 1.0 - _ramp(np.abs(lat)[:, None], EQ_GATE_START_DEG, EQ_CUTOFF_DEG)
    dp_eq = gate * smooth_spherical(p_belt_flat - p_belt_orig, cfg.p_sfc_sigma_deg, lat, cfg.grid_deg)
    if opt.shelter_pressure:
        dp_eq *= exposure
    # Enforce exact zero outside cutoff (floating-point safety).
    dp_eq = np.where((np.abs(lat) < EQ_CUTOFF_DEG)[:, None], dp_eq, 0.0)
    p_sfc_new = state.p_sfc_rel_hpa + dp_eq
    sfc_new = solve_damped_wind(*spherical_gradient(p_sfc_new, lat, cfg.grid_deg), lat, state.r_sfc_eff, cfg)
    eq_mask = (np.abs(lat) < EQ_CUTOFF_DEG)[:, None]
    u_s = np.where(eq_mask, sfc_new.u, state.surface.u)
    v_s = np.where(eq_mask, sfc_new.v, state.surface.v)
    sfc = LayerWindField(u_s, v_s, np.hypot(u_s, v_s), vec_to_bearing_from(u_s, v_s, cfg.calm_threshold))
    return replace(state, p_sfc_rel_hpa=p_sfc_new, surface=sfc)


def _high_ground_terms(grid: PreparedGrid, state: AtmosphereDateField) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Reconstruct e5's land-only high-ground pressure gradient and base drag (without tropics term)."""
    cfg, lat = grid.config, grid.lat_centers
    lf = grid.land_frac
    z = grid.land_elev_m
    e5 = ice_1t5.E5

    gx_s, gy_s = spherical_gradient(state.p_sfc_rel_hpa, lat, cfg.grid_deg)
    gx_l, gy_l = spherical_gradient(state.p_low_rel_hpa, lat, cfg.grid_deg)
    gx_u, gy_u = spherical_gradient(state.p_upp_rel_hpa, lat, cfg.grid_deg)

    w_low = lf * np.clip((z - e5.z0_m) / (e5.z_low_m - e5.z0_m), 0.0, 1.0)
    w_upp = lf * np.clip((z - e5.z_low_m) / (Z_UPP_M - e5.z_low_m), 0.0, 1.0)
    gx_hg = gx_s + w_low * (gx_l - gx_s) + w_upp * (gx_u - gx_l)
    gy_hg = gy_s + w_low * (gy_l - gy_s) + w_upp * (gy_u - gy_l)

    tropics = R_EQ_SFC * np.exp(-((lat / cfg.eq_damping_width_deg) ** 2))[:, None]
    elev_norm = np.clip(z / cfg.r_sfc_elev_norm_m, 0.0, 1.0)
    extra_elev = smooth_spherical(cfg.r_sfc_elev_coeff * elev_norm, DRAG_SMOOTH_DEG, lat, cfg.grid_deg)
    r_base = np.sqrt(np.maximum(state.r_sfc_eff**2 - tropics**2, 0.0))
    land_mask = lf * np.clip((z - e5.z0_m) / 500.0, 0.0, 1.0)
    r_base_hg = np.where(
        land_mask > 0.0,
        np.maximum(r_base - e5.elev_drag_removed * land_mask * extra_elev, R_SFC_OCEAN),
        r_base,
    )
    return gx_hg, gy_hg, r_base_hg


def _apply_equator_drag_and_momentum(
    grid: PreparedGrid,
    state: AtmosphereDateField,
    ice_state: AtmosphereDateField,
    opt: EquatorOption,
    *,
    ice: np.ndarray | None = None,
    exposure=1.,
) -> AtmosphereDateField:
    """Apply equatorial drag relief and 2-pass zonal momentum carry-over strictly inside |lat| < 20."""
    if opt.c_r == 0.0 and opt.lam0 == 0.0:
        return ice_state

    cfg, lat = grid.config, grid.lat_centers
    gx_hg, gy_hg, r_base_hg = _high_ground_terms(grid, state)

    t_old = R_EQ_SFC * np.exp(-((lat / cfg.eq_damping_width_deg) ** 2))[:, None]
    t_new = t_old * (1.0 - opt.c_r * _eq_bump(lat, opt.l_r)[:, None])
    r_eff = np.sqrt(r_base_hg**2 + t_new**2)

    w0 = solve_damped_wind(gx_hg, gy_hg, lat, r_eff, cfg)
    u, v = w0.u, w0.v

    if opt.lam0 > 0.0:
        cos_k = np.cos(np.radians(lat))  # (n_lat,)
        lat_up = np.clip(lat[:, None] - opt.l_adv * np.tanh(v / V_REF), -88.75, 88.75)  # (n_lat, n_lon)
        # Meridional Gaussian weights along each longitude column: shape (n_lat_q, n_lat_k, n_lon)
        diff = (lat[None, :, None] - lat_up[:, None, :]) / opt.sigma_m
        wk = cos_k[None, :, None] * np.exp(-0.5 * diff * diff)
        wk /= np.maximum(wk.sum(axis=1, keepdims=True), 1e-30)

        lam = opt.lam0 * _eq_bump(lat, opt.l_m)[:, None]
        if opt.shelter_momentum:
            lam = lam * exposure
        f = np.sin(np.radians(lat))[:, None]
        r_u = r_eff + lam
        r_v = r_eff
        det = r_u * r_v + f * f

        for _ in range(N_PASSES):
            u_carry = np.einsum("qkl,kl->ql", wk, u)
            rx = -cfg.wind_scale * gx_hg + lam * u_carry
            ry = -cfg.wind_scale * gy_hg
            u = (r_v * rx + f * ry) / det
            v = (-f * rx + r_u * ry) / det

    # Add ice_1t5's katabatic drainage on any frozen cell inside |lat| < 20.
    ice_w = ice_1t5.ice_weight(grid) if ice is None else ice
    eq_mask = (np.abs(lat) < EQ_CUTOFF_DEG)[:, None]
    if np.any((ice_w > 0.0) & eq_mask):
        deficit = np.clip(-0.4 * (state.t_sl_c - ice_1t5.lapse(grid)), 0.0, 25.0)
        ground = smooth_spherical(grid.land_elev_m * grid.land_frac, DRAG_SMOOTH_DEG, lat, cfg.grid_deg)
        push = ice_w * ice_1t5.DRAIN_PER_K * deficit
        gx_g, gy_g = spherical_gradient(ground, lat, cfg.grid_deg)
        drain = solve_damped_wind(push * gx_g, push * gy_g, lat, state.r_sfc_eff, cfg)
        u = np.where(ice_w > 0.0, u + drain.u, u)
        v = np.where(ice_w > 0.0, v + drain.v, v)

    u_out = np.where(eq_mask, u, ice_state.surface.u)
    v_out = np.where(eq_mask, v, ice_state.surface.v)
    return replace(
        ice_state,
        surface=LayerWindField(u_out, v_out, np.hypot(u_out, v_out), vec_to_bearing_from(u_out, v_out, cfg.calm_threshold)),
    )


def apply(
    grid: PreparedGrid,
    o3_state: AtmosphereDateField,
    annual: np.ndarray,
    eq_opt: EquatorOption | None = None,
    mon_opt: MonsoonOption | None = None,
    *,
    ice: np.ndarray | None = None,
    ref_grid: PreparedGrid | None = None,
) -> AtmosphereDateField:
    """Compose 1T-6 on top of an O3_soft state: monsoon -> eq pressure -> ice_1t5 -> eq drag/momentum."""
    exposure = 1.
    if eq_opt and (eq_opt.shelter_pressure or eq_opt.shelter_momentum):
        exposure = open_ocean_weight(grid if ref_grid is None else ref_grid)
    state = o3_state
    if mon_opt is not None:
        state = apply_monsoon_timing(grid, state, annual, mon_opt, ref_grid=ref_grid)
    before_equator = state
    if eq_opt is not None:
        state = apply_equator_pressure(grid, state, annual, eq_opt, exposure)
    ice_state = ice_1t5.apply(grid, state, ice_1t5.OPTIONS[3], ice=ice)
    if eq_opt is not None:
        ice_state = _apply_equator_drag_and_momentum(grid, state, ice_state, eq_opt, ice=ice, exposure=exposure)
        # Ensure land high-ground gradient stencil outside |lat| < 20 cannot leak from dp_eq.
        # The centered pressure derivative reaches one row beyond the cutoff.
        orig_ice = ice_1t5.apply(grid, before_equator, ice_1t5.OPTIONS[3], ice=ice)
        eq_mask = (np.abs(grid.lat_centers) < EQ_CUTOFF_DEG)[:, None]
        u_f = np.where(eq_mask, ice_state.surface.u, orig_ice.surface.u)
        v_f = np.where(eq_mask, ice_state.surface.v, orig_ice.surface.v)
        ice_state = replace(
            ice_state,
            surface=LayerWindField(
                u_f, v_f, np.hypot(u_f, v_f), vec_to_bearing_from(u_f, v_f, grid.config.calm_threshold)
            ),
        )
    if mon_opt and mon_opt.inland:
        # Local surface coupling only. Above 20 degrees the equator term is zero.
        base = ice_1t5.apply(grid, o3_state, ice_1t5.OPTIONS[3], ice=ice).surface
        land = smooth_spherical(grid.land_frac, 5., grid.lat_centers, grid.config.grid_deg)
        blend = _ramp(np.abs(grid.lat_centers[:, None]), 20., 31.) * _ramp(land, .25, .8)
        wind = ice_state.surface
        u = wind.u + blend * (base.u - wind.u)
        v = wind.v + blend * (base.v - wind.v)
        ice_state = replace(ice_state, surface=LayerWindField(
            u, v, np.hypot(u, v), vec_to_bearing_from(u, v, grid.config.calm_threshold)))
    return ice_state
