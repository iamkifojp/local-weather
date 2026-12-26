# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T-6d: smooth basin-fetch shelter, tight coastal drag, and seasonal land heating.

Pure NumPy, zero Earth-specific coordinates or region names. Leaves all earlier
atmosphere modules untouched. See docs/atmosphere/1t6d-shelter-drag-heating.md.
"""
from __future__ import annotations

from dataclasses import dataclass, replace

import numpy as np

from . import equator_1t6 as eq, ice_1t5
from .contract import vec_to_bearing_from
from .model import (
    AtmosphereDateField,
    LayerWindField,
    PreparedGrid,
    smooth_spherical,
    solve_damped_wind,
    spherical_gradient,
)
from .monsoon import _ramp
from .mountain_1t4 import Z_UPP_M, apply_high_ground
from .planetary_1p import DRAG_SMOOTH_DEG, R_EQ_SFC, R_SFC_OCEAN

# Frozen 1T-6d constants (pre-registered before scoring).
SHELTER_SIGMA_LON_DEG = 18.0
TIGHT_DRAG_SMOOTH_DEG = 1.0
C_SEASON_HEAT_FRAC = 0.5
HEAT_FADE_START_DEG = 32.0
HEAT_FADE_END_DEG = 58.0


@dataclass(frozen=True)
class Option1T6D:
    name: str
    eq_opt: eq.EquatorOption | None
    mon_opt: eq.MonsoonOption | None
    smooth_shelter: bool = False
    tight_drag: bool = False
    seasonal_heat: bool = False


E3 = eq.EQUATOR_OPTIONS[2]
M2 = eq.MONSOON_OPTIONS[1]
C_OPT = replace(E3, name="C", shelter_momentum=True)
PC_OPT = replace(E3, name="PC", shelter_pressure=True, shelter_momentum=True)
M2_I = replace(M2, name="M2_inland", foothill_low=False, inland=True)

OPTIONS: dict[str, Option1T6D] = {
    "Final": Option1T6D("Final", None, None),
    "C+M2": Option1T6D("C+M2", C_OPT, M2),
    "PC+M2+I": Option1T6D("PC+M2+I", PC_OPT, M2_I),
    "SC+M2+I": Option1T6D("SC+M2+I", PC_OPT, M2_I, smooth_shelter=True),
    "SC+M2+I+D": Option1T6D("SC+M2+I+D", PC_OPT, M2_I, smooth_shelter=True, tight_drag=True),
    "SC+M2+I+H": Option1T6D("SC+M2+I+H", PC_OPT, M2_I, smooth_shelter=True, seasonal_heat=True),
    "SC+M2+I+DH": Option1T6D("SC+M2+I+DH", PC_OPT, M2_I, smooth_shelter=True, tight_drag=True, seasonal_heat=True),
}


def smooth_lon_periodic(arr: np.ndarray, sigma_deg: float) -> np.ndarray:
    """Periodic FFT Gaussian filter along longitude (last axis), matching model.smooth_spherical."""
    if sigma_deg <= 0.0:
        return np.asarray(arr, dtype=np.float64).copy()
    a = np.asarray(arr, dtype=np.float64)
    n_lon = a.shape[-1]
    k = np.fft.rfftfreq(n_lon, d=1.0 / n_lon)
    eff_sigma = k * np.radians(sigma_deg)
    transfer = np.exp(-0.5 * np.minimum(eff_sigma * eff_sigma, 80.0))
    return np.fft.irfft(np.fft.rfft(a, axis=-1) * transfer, n=n_lon, axis=-1)


def smooth_open_ocean_weight(grid: PreparedGrid) -> np.ndarray:
    """Basin-fetch-smoothed version of equator_1t6.open_ocean_weight."""
    return smooth_lon_periodic(eq.open_ocean_weight(grid), SHELTER_SIGMA_LON_DEG)


def tight_surface_drag(grid: PreparedGrid) -> tuple[np.ndarray, np.ndarray]:
    """Surface drag with land_frac-weighted elevation and tight 1.0 deg smoothing.

    Returns (r_sfc_eff_tight, extra_elev_tight). Low and upper drag are untouched.
    """
    cfg, lat = grid.config, grid.lat_centers
    lf = grid.land_frac
    eq_gauss = np.exp(-((lat / cfg.eq_damping_width_deg) ** 2))[:, None]
    elev_norm = np.clip(grid.land_elev_m / cfg.r_sfc_elev_norm_m, 0.0, 1.0)
    rough_norm = np.clip(grid.elev_std_m / cfg.r_sfc_rough_norm_m, 0.0, 1.0)
    raw = (
        R_SFC_OCEAN * (1.0 - lf)
        + cfg.r_sfc_land * lf
        + cfg.r_sfc_elev_coeff * lf * elev_norm
        + cfg.r_sfc_rough_coeff * lf * rough_norm
    )
    r_base = smooth_spherical(raw, TIGHT_DRAG_SMOOTH_DEG, lat, cfg.grid_deg)
    r_eff = np.sqrt(r_base * r_base + (R_EQ_SFC * eq_gauss) ** 2)
    extra_elev = smooth_spherical(cfg.r_sfc_elev_coeff * lf * elev_norm, TIGHT_DRAG_SMOOTH_DEG, lat, cfg.grid_deg)
    return r_eff, extra_elev


def seasonal_heat_delta(grid: PreparedGrid, t_sl_c: np.ndarray, annual: np.ndarray) -> np.ndarray:
    """Row-mean-preserving surface pressure delta from seasonal land temperature anomaly."""
    cfg, lat = grid.config, grid.lat_centers
    c_h = C_SEASON_HEAT_FRAC * cfg.thermal_pressure_coeff
    raw = smooth_spherical(grid.land_frac * (t_sl_c - annual), cfg.thermal_sigma_deg, lat, cfg.grid_deg)
    anom = raw - raw.mean(axis=1, keepdims=True)
    fade = 1.0 - _ramp(np.abs(lat)[:, None], HEAT_FADE_START_DEG, HEAT_FADE_END_DEG)
    return fade * smooth_spherical(-c_h * anom, cfg.p_sfc_sigma_deg, lat, cfg.grid_deg)


def apply_seasonal_heat(grid: PreparedGrid, state: AtmosphereDateField, annual: np.ndarray) -> AtmosphereDateField:
    """Add row-mean-preserving seasonal land heating to surface pressure and recompute surface wind."""
    cfg, lat = grid.config, grid.lat_centers
    p_sfc = state.p_sfc_rel_hpa + seasonal_heat_delta(grid, state.t_sl_c, annual)
    sfc = solve_damped_wind(*spherical_gradient(p_sfc, lat, cfg.grid_deg), lat, state.r_sfc_eff, cfg)
    return replace(state, p_sfc_rel_hpa=p_sfc, surface=sfc)


def _high_ground_terms(
    grid: PreparedGrid,
    state: AtmosphereDateField,
    *,
    tight_drag: bool = False,
) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """e5's land-only high-ground pressure gradient and base drag without the tropical term."""
    if not tight_drag:
        return eq._high_ground_terms(grid, state)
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
    _, extra_elev = tight_surface_drag(grid)
    r_base = np.sqrt(np.maximum(state.r_sfc_eff**2 - tropics**2, 0.0))
    land_mask = lf * np.clip((z - e5.z0_m) / 500.0, 0.0, 1.0)
    r_base_hg = np.where(
        land_mask > 0.0,
        np.maximum(r_base - e5.elev_drag_removed * land_mask * extra_elev, R_SFC_OCEAN),
        r_base,
    )
    return gx_hg, gy_hg, r_base_hg


def _apply_high_ground_and_ice(
    grid: PreparedGrid,
    state: AtmosphereDateField,
    *,
    ice: np.ndarray | None = None,
    tight_drag: bool = False,
) -> AtmosphereDateField:
    """Apply e5 high-ground adjustment and ice_1t5 seasonal drainage consistently with drag choice."""
    if not tight_drag:
        return ice_1t5.apply(grid, state, ice_1t5.OPTIONS[3], ice=ice)
    cfg, lat = grid.config, grid.lat_centers
    lf = grid.land_frac
    ice_w = ice_1t5.ice_weight(grid) if ice is None else ice

    gx_hg, gy_hg, r_base_hg = _high_ground_terms(grid, state, tight_drag=True)
    tropics = R_EQ_SFC * np.exp(-((lat / cfg.eq_damping_width_deg) ** 2))[:, None]
    r_eff_hg = np.sqrt(r_base_hg * r_base_hg + tropics * tropics)
    w_hg = solve_damped_wind(gx_hg, gy_hg, lat, r_eff_hg, cfg)
    u = np.where(lf > 0.0, w_hg.u, state.surface.u)
    v = np.where(lf > 0.0, w_hg.v, state.surface.v)

    if np.any(ice_w > 0.0):
        deficit = np.clip(-0.4 * (state.t_sl_c - ice_1t5.lapse(grid)), 0.0, 25.0)
        ground = smooth_spherical(grid.land_elev_m * lf, DRAG_SMOOTH_DEG, lat, cfg.grid_deg)
        push = ice_w * ice_1t5.DRAIN_PER_K * deficit
        gx_g, gy_g = spherical_gradient(ground, lat, cfg.grid_deg)
        drain = solve_damped_wind(push * gx_g, push * gy_g, lat, state.r_sfc_eff, cfg)
        u = np.where(ice_w > 0.0, u + drain.u, u)
        v = np.where(ice_w > 0.0, v + drain.v, v)

    return replace(
        state,
        surface=LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, cfg.calm_threshold)),
    )


def _apply_equator_drag_and_momentum(
    grid: PreparedGrid,
    state: AtmosphereDateField,
    ice_state: AtmosphereDateField,
    opt: eq.EquatorOption,
    *,
    ice: np.ndarray | None = None,
    exposure: np.ndarray | float = 1.0,
    tight_drag: bool = False,
) -> AtmosphereDateField:
    """Apply equatorial drag relief and 2-pass zonal momentum carry-over inside |lat| < 20."""
    if not tight_drag:
        return eq._apply_equator_drag_and_momentum(grid, state, ice_state, opt, ice=ice, exposure=exposure)
    if opt.c_r == 0.0 and opt.lam0 == 0.0:
        return ice_state

    cfg, lat = grid.config, grid.lat_centers
    gx_hg, gy_hg, r_base_hg = _high_ground_terms(grid, state, tight_drag=True)

    t_old = R_EQ_SFC * np.exp(-((lat / cfg.eq_damping_width_deg) ** 2))[:, None]
    t_new = t_old * (1.0 - opt.c_r * eq._eq_bump(lat, opt.l_r)[:, None])
    r_eff = np.sqrt(r_base_hg**2 + t_new**2)

    w0 = solve_damped_wind(gx_hg, gy_hg, lat, r_eff, cfg)
    u, v = w0.u, w0.v

    if opt.lam0 > 0.0:
        cos_k = np.cos(np.radians(lat))
        lat_up = np.clip(lat[:, None] - opt.l_adv * np.tanh(v / eq.V_REF), -88.75, 88.75)
        diff = (lat[None, :, None] - lat_up[:, None, :]) / opt.sigma_m
        wk = cos_k[None, :, None] * np.exp(-0.5 * diff * diff)
        wk /= np.maximum(wk.sum(axis=1, keepdims=True), 1e-30)

        lam = opt.lam0 * eq._eq_bump(lat, opt.l_m)[:, None]
        if opt.shelter_momentum:
            lam = lam * exposure
        f = np.sin(np.radians(lat))[:, None]
        r_u = r_eff + lam
        r_v = r_eff
        det = r_u * r_v + f * f

        for _ in range(eq.N_PASSES):
            u_carry = np.einsum("qkl,kl->ql", wk, u)
            rx = -cfg.wind_scale * gx_hg + lam * u_carry
            ry = -cfg.wind_scale * gy_hg
            u = (r_v * rx + f * ry) / det
            v = (-f * rx + r_u * ry) / det

    ice_w = ice_1t5.ice_weight(grid) if ice is None else ice
    eq_mask = (np.abs(lat) < eq.EQ_CUTOFF_DEG)[:, None]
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
    opt: Option1T6D,
    *,
    ice: np.ndarray | None = None,
    ref_grid: PreparedGrid | None = None,
) -> AtmosphereDateField:
    """Compose a 1T-6d option on top of an O3_soft state."""
    if not (opt.smooth_shelter or opt.tight_drag or opt.seasonal_heat):
        return eq.apply(grid, o3_state, annual, opt.eq_opt, opt.mon_opt, ice=ice, ref_grid=ref_grid)

    fp_grid = grid if ref_grid is None else ref_grid
    if opt.smooth_shelter:
        exposure: np.ndarray | float = smooth_open_ocean_weight(fp_grid)
    elif opt.eq_opt and (opt.eq_opt.shelter_pressure or opt.eq_opt.shelter_momentum):
        exposure = eq.open_ocean_weight(fp_grid)
    else:
        exposure = 1.0

    state = o3_state
    if opt.tight_drag:
        r_eff_tight, _ = tight_surface_drag(grid)
        sfc_tight = solve_damped_wind(
            *spherical_gradient(state.p_sfc_rel_hpa, grid.lat_centers, grid.config.grid_deg),
            grid.lat_centers,
            r_eff_tight,
            grid.config,
        )
        state = replace(state, r_sfc_eff=r_eff_tight, surface=sfc_tight)

    if opt.seasonal_heat:
        state = apply_seasonal_heat(grid, state, annual)
    pre_monsoon = state
    if opt.mon_opt is not None:
        state = eq.apply_monsoon_timing(grid, state, annual, opt.mon_opt, ref_grid=ref_grid)
    before_equator = state
    if opt.eq_opt is not None:
        state = eq.apply_equator_pressure(grid, state, annual, opt.eq_opt, exposure)

    ice_state = _apply_high_ground_and_ice(grid, state, ice=ice, tight_drag=opt.tight_drag)
    if opt.eq_opt is not None:
        ice_state = _apply_equator_drag_and_momentum(
            grid, state, ice_state, opt.eq_opt, ice=ice, exposure=exposure, tight_drag=opt.tight_drag
        )
        orig_ice = _apply_high_ground_and_ice(grid, before_equator, ice=ice, tight_drag=opt.tight_drag)
        eq_mask = (np.abs(grid.lat_centers) < eq.EQ_CUTOFF_DEG)[:, None]
        u_f = np.where(eq_mask, ice_state.surface.u, orig_ice.surface.u)
        v_f = np.where(eq_mask, ice_state.surface.v, orig_ice.surface.v)
        ice_state = replace(
            ice_state,
            surface=LayerWindField(
                u_f, v_f, np.hypot(u_f, v_f), vec_to_bearing_from(u_f, v_f, grid.config.calm_threshold)
            ),
        )

    if opt.mon_opt and opt.mon_opt.inland:
        base = _apply_high_ground_and_ice(grid, pre_monsoon, ice=ice, tight_drag=opt.tight_drag).surface
        land = smooth_spherical(grid.land_frac, 5.0, grid.lat_centers, grid.config.grid_deg)
        blend = _ramp(np.abs(grid.lat_centers[:, None]), 20.0, 31.0) * _ramp(land, 0.25, 0.8)
        wind = ice_state.surface
        u = wind.u + blend * (base.u - wind.u)
        v = wind.v + blend * (base.v - wind.v)
        ice_state = replace(
            ice_state,
            surface=LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, grid.config.calm_threshold)),
        )
    return ice_state
