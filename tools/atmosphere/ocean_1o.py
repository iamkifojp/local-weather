# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1O general gyre-aware ocean currents and Ekman coastal upwelling.

Pure NumPy, zero Earth-specific coordinates or region names. Leaves all earlier
atmosphere modules untouched.
"""

from __future__ import annotations

from dataclasses import dataclass, replace
from typing import Any

import numpy as np

from . import regional_1r5b as u_reg
from .model import (
    AtmosphereDateField,
    ModelConfig,
    PreparedGrid,
    smooth_spherical,
    spherical_gradient,
)
from .monsoon import annual_mean
from .planetary_1p import LADDER as P_LADDER, evaluate_1p_date

OCEAN_FRAC_MIN = 0.5
STRESS_SMOOTH_DEG = 2.5
STOMMEL_EPS = 0.07
STOMMEL_MU = 1e-3

C_GYRE = 0.10
U_ADV_CAP = 0.80
V_ADV_CAP = 0.35
L_DIFF = 0.08

T_FREEZE_C = -1.8
T_BG_SMOOTH_DEG = 7.5

COAST_SMOOTH_DEG = 3.0
COAST_GRAD_REF = 0.08
EKMAN_EQ_WIDTH_DEG = 8.0
THERMO_FLOOR_C = 4.0
THERMO_SPAN_C = 14.0
C_UPWELL = 4.0

SOLVER_TOL = 1e-8
SOLVER_MAXITER = 600

U2 = u_reg.LADDER[1]
P3 = P_LADDER[-1]
SEASON_DAYS = (5, 20, 35, 50)


@dataclass(frozen=True)
class Candidate:
    name: str
    gyre: bool = False
    upwelling: bool = False
    alpha_air: float = 0.0


LADDER: tuple[Candidate, ...] = (
    Candidate("O0_off"),
    Candidate("O1_gyre", gyre=True, alpha_air=0.50),
    Candidate("O2_gyre_upwell", gyre=True, upwelling=True, alpha_air=0.50),
    Candidate("O3_soft", gyre=True, upwelling=True, alpha_air=0.25),
)


def parameters_dict() -> dict[str, Any]:
    """Serialize all Stage 1O physical and solver constants for the manifest."""
    return dict(
        ocean_frac_min=OCEAN_FRAC_MIN,
        stress_smooth_deg=STRESS_SMOOTH_DEG,
        stommel_eps=STOMMEL_EPS,
        stommel_mu=STOMMEL_MU,
        c_gyre=C_GYRE,
        u_adv_cap=U_ADV_CAP,
        v_adv_cap=V_ADV_CAP,
        l_diff=L_DIFF,
        t_freeze_c=T_FREEZE_C,
        t_bg_smooth_deg=T_BG_SMOOTH_DEG,
        coast_smooth_deg=COAST_SMOOTH_DEG,
        coast_grad_ref=COAST_GRAD_REF,
        ekman_eq_width_deg=EKMAN_EQ_WIDTH_DEG,
        thermo_floor_c=THERMO_FLOOR_C,
        thermo_span_c=THERMO_SPAN_C,
        c_upwell=C_UPWELL,
        solver_tol=SOLVER_TOL,
        solver_maxiter=SOLVER_MAXITER,
    )


def bicgstab(matvec, b: np.ndarray, tol: float = SOLVER_TOL, maxiter: int = SOLVER_MAXITER) -> tuple[np.ndarray, int, float]:
    """Jacobi-preconditioned BiCGSTAB returning (solution, iterations, rel_residual)."""
    x = np.zeros_like(b, dtype=np.float64)
    if not np.all(np.isfinite(b)):
        raise RuntimeError("Non-finite RHS in bicgstab")
    bnorm = float(np.linalg.norm(b))
    if bnorm == 0.0:
        return x, 0, 0.0
    r = b - matvec(x)
    r0 = r.copy()
    rho = alpha = omega = 1.0
    v = np.zeros_like(b, dtype=np.float64)
    pvec = np.zeros_like(b, dtype=np.float64)
    iters = maxiter
    rel_res = float(np.linalg.norm(r) / bnorm)
    for it in range(1, maxiter + 1):
        rho_new = float(np.dot(r0, r))
        if abs(rho_new) < 1e-30:
            iters = it
            break
        beta = (rho_new / rho) * (alpha / omega)
        pvec = r + beta * (pvec - omega * v)
        v = matvec(pvec)
        denom = float(np.dot(r0, v))
        if abs(denom) < 1e-30:
            iters = it
            break
        alpha = rho_new / denom
        s = r - alpha * v
        snorm = float(np.linalg.norm(s) / bnorm)
        if snorm < tol:
            x = x + alpha * pvec
            iters = it
            rel_res = snorm
            break
        t = matvec(s)
        tt = float(np.dot(t, t))
        if tt < 1e-30:
            x = x + alpha * pvec
            iters = it
            rel_res = snorm
            break
        omega = float(np.dot(t, s)) / tt
        x = x + alpha * pvec + omega * s
        r = s - omega * t
        rho = rho_new
        rel_res = float(np.linalg.norm(r) / bnorm)
        if rel_res < tol:
            iters = it
            break
    if not np.all(np.isfinite(x)) or not np.isfinite(rel_res):
        raise RuntimeError(f"Non-finite solution in bicgstab (rel_res={rel_res})")
    if rel_res > 1e-6:
        raise RuntimeError(f"bicgstab failed to converge: rel_res={rel_res:.3e} after {iters} iters")
    return x, iters, rel_res


def _grid_metrics(grid: PreparedGrid):
    ocean = grid.ocean_frac >= OCEAN_FRAC_MIN
    lat = np.radians(grid.lat_centers)
    nlat, nlon = ocean.shape
    d = np.radians(grid.config.grid_deg)
    c = np.maximum(np.cos(lat), 0.05)[:, None]
    c_n = np.zeros((nlat, 1), dtype=np.float64)
    c_n[:-1, 0] = np.cos(0.5 * (lat[:-1] + lat[1:]))
    c_s = np.zeros((nlat, 1), dtype=np.float64)
    c_s[1:, 0] = np.cos(0.5 * (lat[1:] + lat[:-1]))
    return ocean, lat, nlat, nlon, d, c, c_n, c_s


def solve_stommel(grid: PreparedGrid, u_ann: np.ndarray, v_ann: np.ndarray) -> tuple[np.ndarray, np.ndarray, np.ndarray, dict[str, Any]]:
    """Solve linear-stress Stommel gyre streamfunction on connected ocean."""
    ocean, lat, nlat, nlon, d, c, c_n, c_s = _grid_metrics(grid)
    tx = smooth_spherical(u_ann, STRESS_SMOOTH_DEG, grid.lat_centers, grid.config.grid_deg)
    ty = smooth_spherical(v_ann, STRESS_SMOOTH_DEG, grid.lat_centers, grid.config.grid_deg)

    dty_dlon = (np.roll(ty, -1, axis=1) - np.roll(ty, 1, axis=1)) / (2.0 * d)
    tx_c = tx * np.cos(lat)[:, None]
    dtxc_dlat = np.zeros_like(tx)
    dtxc_dlat[1:-1] = (tx_c[2:] - tx_c[:-2]) / (2.0 * d)
    dtxc_dlat[0] = (tx_c[1] - tx_c[0]) / d
    dtxc_dlat[-1] = (tx_c[-1] - tx_c[-2]) / d
    curl = (dty_dlon - dtxc_dlat) / c

    ax = STOMMEL_EPS / (c * c * d * d)
    an = STOMMEL_EPS * c_n / (c * d * d)
    as_ = STOMMEL_EPS * c_s / (c * d * d)
    bx = 1.0 / d
    diag = 2.0 * ax + an + as_ + bx + STOMMEL_MU
    inv_diag = np.where(ocean, 1.0 / diag, 0.0)

    def matvec(vec: np.ndarray) -> np.ndarray:
        psi_f = vec.reshape(nlat, nlon) * ocean
        e = np.roll(psi_f, -1, axis=1)
        w = np.roll(psi_f, 1, axis=1)
        n = np.zeros_like(psi_f)
        n[:-1] = psi_f[1:]
        s = np.zeros_like(psi_f)
        s[1:] = psi_f[:-1]
        out = diag * psi_f - (ax + bx) * e - ax * w - an * n - as_ * s
        return (out * inv_diag).ravel()

    rhs = np.where(ocean, -curl * inv_diag, 0.0).ravel()
    sol, iters, rel_res = bicgstab(matvec, rhs)
    psi = sol.reshape(nlat, nlon) * ocean

    u_g = np.zeros_like(psi)
    u_g[1:-1] = -(psi[2:] - psi[:-2]) / (2.0 * d)
    u_g[0] = -(psi[1] - psi[0]) / d
    u_g[-1] = -(psi[-1] - psi[-2]) / d
    v_g = (np.roll(psi, -1, axis=1) - np.roll(psi, 1, axis=1)) / (2.0 * d * c)
    u_g = np.where(ocean, u_g, 0.0)
    v_g = np.where(ocean, v_g, 0.0)

    diag_info = dict(
        iters=iters,
        rel_res=rel_res,
        psi_min=float(psi[ocean].min()) if ocean.any() else 0.0,
        psi_max=float(psi[ocean].max()) if ocean.any() else 0.0,
        u_g_max=float(np.abs(u_g[ocean]).max()) if ocean.any() else 0.0,
        v_g_max=float(np.abs(v_g[ocean]).max()) if ocean.any() else 0.0,
    )
    return psi, u_g, v_g, diag_info


def background_ocean_temp(grid: PreparedGrid) -> tuple[np.ndarray, np.ndarray]:
    """Zonal-mean annual ocean temperature profile and its latitude derivative."""
    ocean = grid.ocean_frac >= OCEAN_FRAC_MIN
    nlat = ocean.shape[0]
    d = np.radians(grid.config.grid_deg)
    t_w = 0.5 * (grid.t_sl_water_winter + grid.t_sl_water_summer)
    valid_row = ocean.any(axis=1)
    if not valid_row.any():
        return np.full(nlat, T_FREEZE_C), np.zeros(nlat)
    t_row = np.array([
        float(np.mean(t_w[i, ocean[i]])) if valid_row[i] else 0.0
        for i in range(nlat)
    ])
    idx = np.arange(nlat)
    t_row = np.maximum(np.interp(idx, idx[valid_row], t_row[valid_row]), T_FREEZE_C)
    diff_lat = (grid.lat_centers[:, None] - grid.lat_centers[None, :]) / T_BG_SMOOTH_DEG
    w_lat = np.exp(-0.5 * diff_lat**2)
    t_bg = (w_lat @ t_row) / w_lat.sum(axis=1)

    dt_dlat = np.zeros(nlat, dtype=np.float64)
    dt_dlat[1:-1] = (t_bg[2:] - t_bg[:-2]) / (2.0 * d)
    dt_dlat[0] = (t_bg[1] - t_bg[0]) / d
    dt_dlat[-1] = (t_bg[-1] - t_bg[-2]) / d
    return t_bg, dt_dlat


def ekman_upwelling_forcing(grid: PreparedGrid, u_w: np.ndarray, v_w: np.ndarray, t_bg: np.ndarray) -> np.ndarray:
    """Coastal Ekman offshore-transport upwelling cooling forcing."""
    ocean = grid.ocean_frac >= OCEAN_FRAC_MIN
    lat = grid.lat_centers[:, None]
    land_s = smooth_spherical(grid.land_frac, COAST_SMOOTH_DEG, grid.lat_centers, grid.config.grid_deg)
    gx, gy = spherical_gradient(land_s, grid.lat_centers, grid.config.grid_deg)
    gmag = np.hypot(gx, gy)
    nx = -gx / np.maximum(gmag, 1e-9)
    ny = -gy / np.maximum(gmag, 1e-9)
    coast_w = np.clip(gmag / COAST_GRAD_REF, 0.0, 1.0) * ocean
    s = np.tanh(lat / EKMAN_EQ_WIDTH_DEG)
    ex = s * v_w
    ey = -s * u_w
    offshore_ek = np.maximum(ex * nx + ey * ny, 0.0)
    thermo = np.clip((t_bg[:, None] - THERMO_FLOOR_C) / THERMO_SPAN_C, 0.0, 1.0)
    return -C_UPWELL * coast_w * offshore_ek * thermo


def solve_sst_anomaly(
    grid: PreparedGrid,
    u_g: np.ndarray,
    v_g: np.ndarray,
    t_bg: np.ndarray,
    dt_dlat: np.ndarray,
    q_extra: np.ndarray | None = None,
) -> tuple[np.ndarray, dict[str, Any]]:
    """Solve upwind advection + zero-flux Neumann diffusion SST anomaly on ocean."""
    ocean, _, nlat, nlon, d, c, c_n, c_s = _grid_metrics(grid)
    u = U_ADV_CAP * np.tanh(C_GYRE * u_g / U_ADV_CAP)
    v = V_ADV_CAP * np.tanh(C_GYRE * v_g / V_ADV_CAP)

    ocn_e = np.roll(ocean, -1, axis=1) & ocean
    ocn_w = np.roll(ocean, 1, axis=1) & ocean
    ocn_n = np.zeros_like(ocean)
    ocn_n[:-1] = ocean[1:] & ocean[:-1]
    ocn_s = np.zeros_like(ocean)
    ocn_s[1:] = ocean[:-1] & ocean[1:]

    kx = (L_DIFF**2) / (c * c * d * d)
    kn = (L_DIFF**2) * c_n / (c * d * d)
    ks = (L_DIFF**2) * c_s / (c * d * d)

    ce = (kx * ocn_e) + np.maximum(-u, 0.0) / (c * d) * ocn_e
    cw = (kx * ocn_w) + np.maximum(u, 0.0) / (c * d) * ocn_w
    cn = (kn * ocn_n) + np.maximum(-v, 0.0) / d * ocn_n
    cs = (ks * ocn_s) + np.maximum(v, 0.0) / d * ocn_s
    diag = 1.0 + ce + cw + cn + cs
    inv_diag = np.where(ocean, 1.0 / diag, 0.0)

    def matvec(vec: np.ndarray) -> np.ndarray:
        t_f = vec.reshape(nlat, nlon) * ocean
        e = np.roll(t_f, -1, axis=1)
        w = np.roll(t_f, 1, axis=1)
        n = np.zeros_like(t_f)
        n[:-1] = t_f[1:]
        s = np.zeros_like(t_f)
        s[1:] = t_f[:-1]
        out = diag * t_f - ce * e - cw * w - cn * n - cs * s
        return (out * inv_diag).ravel()

    forcing = -v * dt_dlat[:, None]
    if q_extra is not None:
        forcing = forcing + q_extra
    rhs = np.where(ocean, forcing * inv_diag, 0.0).ravel()
    sol, iters, rel_res = bicgstab(matvec, rhs)
    temp = sol.reshape(nlat, nlon) * ocean

    diag_info = dict(
        iters=iters,
        rel_res=rel_res,
        min_c=float(temp[ocean].min()) if ocean.any() else 0.0,
        max_c=float(temp[ocean].max()) if ocean.any() else 0.0,
    )
    return temp, diag_info


def compute_ocean_anomalies(
    grid: PreparedGrid,
    u2_states: dict[int, AtmosphereDateField],
    candidate: Candidate,
) -> tuple[dict[int, np.ndarray], dict[str, Any]]:
    """Compute annual (key 0) and seasonal (days 5, 20, 35, 50) SST anomalies."""
    zeros = np.zeros_like(grid.land_frac, dtype=np.float64)
    if not candidate.gyre:
        return {d: zeros.copy() for d in (0, *SEASON_DAYS)}, {}

    u_ann = np.mean([u2_states[d].surface.u for d in SEASON_DAYS], axis=0)
    v_ann = np.mean([u2_states[d].surface.v for d in SEASON_DAYS], axis=0)
    _, u_g, v_g, stommel_diag = solve_stommel(grid, u_ann, v_ann)
    t_bg, dt_dlat = background_ocean_temp(grid)

    if not candidate.upwelling:
        t_gyre, sst_diag = solve_sst_anomaly(grid, u_g, v_g, t_bg, dt_dlat)
        return {d: t_gyre.copy() for d in (0, *SEASON_DAYS)}, dict(stommel=stommel_diag, sst=sst_diag)

    anomalies: dict[int, np.ndarray] = {}
    sst_diags: dict[str, Any] = {}
    for d in SEASON_DAYS:
        q_d = ekman_upwelling_forcing(grid, u2_states[d].surface.u, u2_states[d].surface.v, t_bg)
        t_d, d_info = solve_sst_anomaly(grid, u_g, v_g, t_bg, dt_dlat, q_extra=q_d)
        anomalies[d] = t_d
        sst_diags[f"day{d}"] = d_info
    anomalies[0] = np.mean([anomalies[d] for d in SEASON_DAYS], axis=0)
    return anomalies, dict(stommel=stommel_diag, sst=sst_diags)


def apply_ocean_grid(grid: PreparedGrid, anomaly: np.ndarray, alpha_air: float) -> PreparedGrid:
    """Apply alpha_air * SST anomaly to ocean water air temperatures only (zero land/lake delta)."""
    water = 1.0 - grid.land_frac
    fraction = np.divide(grid.ocean_frac, water, where=water > 0.0, out=np.zeros_like(water))
    delta = alpha_air * anomaly * fraction
    return replace(
        grid,
        t_sl_water_winter=grid.t_sl_water_winter + delta,
        t_sl_water_summer=grid.t_sl_water_summer + delta,
    )


def evaluate_ocean_coupled(
    dates_dict: dict[int, tuple[PreparedGrid, np.ndarray]],
    u2_states: dict[int, AtmosphereDateField],
    candidate: Candidate,
    cfg: ModelConfig,
    *,
    observed_ocean: bool = False,
) -> tuple[dict[int, AtmosphereDateField], dict[int, np.ndarray], dict[str, Any]]:
    """Run one Stage 1O candidate coupled back into P3_belts + U2_broad."""
    anomalies, solver_diag = compute_ocean_anomalies(dates_dict[20][0], u2_states, candidate)
    if observed_ocean or not candidate.gyre or candidate.alpha_air == 0.0:
        return u2_states, anomalies, solver_diag

    ann_mod = annual_mean(apply_ocean_grid(dates_dict[20][0], anomalies[0], candidate.alpha_air))
    out_states: dict[int, AtmosphereDateField] = {}
    for d in SEASON_DAYS:
        g_d = apply_ocean_grid(dates_dict[d][0], anomalies[d], candidate.alpha_air)
        base_d = evaluate_1p_date(g_d, d, cfg, P3, annual=ann_mod)
        out_states[d] = u_reg.apply(g_d, base_d, ann_mod, U2)
    return out_states, anomalies, solver_diag
