# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T-4: land-only vertical pressure-gradient interpolation, high-ground
elevation-drag relief, and upstream barrier blocking applied after O3_soft.

Pure NumPy, zero Earth-specific coordinates or region names. Leaves O3_soft
and all earlier atmosphere modules untouched.
See docs/atmosphere/1t4-mountain-wind.md for the registered equations.
"""
from __future__ import annotations

from dataclasses import dataclass, replace

import numpy as np

from .contract import vec_to_bearing_from
from .model import LayerWindField, smooth_spherical, solve_damped_wind, spherical_gradient
from .planetary_1p import DRAG_SMOOTH_DEG, R_EQ_SFC, R_SFC_OCEAN

Z_UPP_M = 10000.0


@dataclass(frozen=True)
class HighGroundOption:
    name: str
    z0_m: float = 0.0
    z_low_m: float = 1500.0
    use_upper: bool = False
    elev_drag_removed: float = 0.0
    slowing: float = 0.0


@dataclass(frozen=True)
class BlockingOption:
    name: str
    reach_deg: float
    beta: float
    land_only: bool = True


HIGH_GROUND_FAMILIES: dict[str, list[HighGroundOption]] = {
    "slow_only": [HighGroundOption("slow_only", z0_m=np.inf, slowing=0.75)],
    "pressure_2layer": [
        HighGroundOption(f"p2_{int(z0)}_{int(zl)}", z0_m=z0, z_low_m=zl, use_upper=False)
        for z0, zl in ((300.0, 1500.0), (500.0, 2000.0), (750.0, 2250.0), (1000.0, 2500.0))
    ],
    "pressure_3layer": [
        HighGroundOption(f"p3_{int(z0)}_{int(zl)}", z0_m=z0, z_low_m=zl, use_upper=True)
        for z0, zl in ((300.0, 1500.0), (500.0, 2000.0), (750.0, 2250.0), (1000.0, 2500.0))
    ],
    "pressure_3layer_drag": [
        HighGroundOption(
            f"p3d_{int(z0)}_{int(zl)}_e{int(e * 10)}",
            z0_m=z0,
            z_low_m=zl,
            use_upper=True,
            elev_drag_removed=e,
        )
        for z0, zl in ((500.0, 2000.0), (750.0, 2250.0), (1000.0, 2500.0))
        for e in (0.5, 1.0)
    ],
}

BLOCKING_OPTIONS: list[BlockingOption] = [
    BlockingOption("slope_land_35", reach_deg=0.0, beta=0.35, land_only=True),
    BlockingOption("slope_land_70", reach_deg=0.0, beta=0.70, land_only=True),
    BlockingOption("up25_land_35", reach_deg=2.5, beta=0.35, land_only=True),
    BlockingOption("up25_land_70", reach_deg=2.5, beta=0.70, land_only=True),
    BlockingOption("up50_land_35", reach_deg=5.0, beta=0.35, land_only=True),
    BlockingOption("up50_land_70", reach_deg=5.0, beta=0.70, land_only=True),
    BlockingOption("up25_coast_35", reach_deg=2.5, beta=0.35, land_only=False),
    BlockingOption("up50_coast_35", reach_deg=5.0, beta=0.35, land_only=False),
]


def _bilinear_grid(field: np.ndarray, lat_q: np.ndarray, lon_q: np.ndarray, grid_deg: float) -> np.ndarray:
    """Vectorized periodic-longitude bilinear interpolation on the coarse model grid."""
    n_lat, n_lon = field.shape
    x = ((lon_q + 180.0) / grid_deg - 0.5) % n_lon
    y = np.clip((lat_q + 90.0) / grid_deg - 0.5, 0.0, n_lat - 1.0)
    i0 = np.minimum(np.floor(y).astype(np.int64), n_lat - 2)
    j0 = np.floor(x).astype(np.int64) % n_lon
    j1 = (j0 + 1) % n_lon
    ty = y - i0
    tx = x - np.floor(x)
    a = field[i0, j0] * (1.0 - tx) + field[i0, j1] * tx
    b = field[i0 + 1, j0] * (1.0 - tx) + field[i0 + 1, j1] * tx
    return a * (1.0 - ty) + b * ty


def apply_high_ground(grid, state, option: HighGroundOption):
    """Apply land-only horizontal pressure-gradient interpolation G(z) and/or drag relief.

    Interpolates the horizontal pressure *gradients* (never the scalar pressure
    fields prior to differentiation), avoiding spurious (p_low - p_sfc) * grad(w)
    forces along mountain flanks. Every term vanishes identically on pure ocean
    (land_frac == 0).
    """
    cfg, lat = grid.config, grid.lat_centers
    lf = grid.land_frac
    z = grid.land_elev_m

    do_pressure = np.isfinite(option.z0_m)
    do_drag = option.elev_drag_removed > 0.0

    if do_pressure or do_drag:
        gx_s, gy_s = spherical_gradient(state.p_sfc_rel_hpa, lat, cfg.grid_deg)
        if do_pressure:
            gx_l, gy_l = spherical_gradient(state.p_low_rel_hpa, lat, cfg.grid_deg)
            w_low = lf * np.clip((z - option.z0_m) / (option.z_low_m - option.z0_m), 0.0, 1.0)
            gx = gx_s + w_low * (gx_l - gx_s)
            gy = gy_s + w_low * (gy_l - gy_s)
            if option.use_upper:
                gx_u, gy_u = spherical_gradient(state.p_upp_rel_hpa, lat, cfg.grid_deg)
                w_upp = lf * np.clip((z - option.z_low_m) / (Z_UPP_M - option.z_low_m), 0.0, 1.0)
                gx = gx + w_upp * (gx_u - gx_l)
                gy = gy + w_upp * (gy_u - gy_l)
        else:
            gx, gy = gx_s, gy_s

        if do_drag:
            tropics = R_EQ_SFC * np.exp(-((lat / cfg.eq_damping_width_deg) ** 2))[:, None]
            elev_norm = np.clip(z / cfg.r_sfc_elev_norm_m, 0.0, 1.0)
            extra_elev = smooth_spherical(cfg.r_sfc_elev_coeff * elev_norm, DRAG_SMOOTH_DEG, lat, cfg.grid_deg)
            r_base = np.sqrt(np.maximum(state.r_sfc_eff**2 - tropics**2, 0.0))
            z_gate = option.z0_m if do_pressure else 300.0
            land_mask = lf * np.clip((z - z_gate) / 500.0, 0.0, 1.0)
            r_new_base = np.where(
                land_mask > 0.0,
                np.maximum(r_base - option.elev_drag_removed * land_mask * extra_elev, R_SFC_OCEAN),
                r_base,
            )
            r_eff = np.sqrt(r_new_base**2 + tropics**2)
        else:
            r_eff = state.r_sfc_eff

        wind = solve_damped_wind(gx, gy, lat, r_eff, cfg)
        # Preserve exact O3 values on pure ocean cells (avoid float roundtrip drift).
        u = np.where(lf > 0.0, wind.u, state.surface.u)
        v = np.where(lf > 0.0, wind.v, state.surface.v)
    else:
        u, v = state.surface.u, state.surface.v

    if option.slowing > 0.0:
        elev_norm = np.clip(z / cfg.r_sfc_elev_norm_m, 0.0, 1.0)
        rough_norm = np.clip(grid.elev_std_m / cfg.r_sfc_rough_norm_m, 0.0, 1.0)
        extra = smooth_spherical(
            cfg.r_sfc_elev_coeff * elev_norm + cfg.r_sfc_rough_coeff * lf * rough_norm,
            DRAG_SMOOTH_DEG,
            lat,
            cfg.grid_deg,
        )
        land_mask = lf * np.clip((z - 300.0) / 500.0, 0.0, 1.0)
        m = 1.0 - option.slowing * land_mask * np.clip(extra / 0.38, 0.0, 1.0)
        u, v = u * m, v * m

    return replace(
        state,
        surface=LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, cfg.calm_threshold)),
    )


def apply_blocking(grid, state, option: BlockingOption):
    """Test upstream barrier blocking against a local slope-only control."""
    cfg, lat = grid.config, grid.lat_centers
    lon_2d, lat_2d = np.meshgrid(grid.lon_centers, lat)
    z_bar = smooth_spherical(grid.land_elev_m * grid.land_frac, DRAG_SMOOTH_DEG, lat, cfg.grid_deg)
    gz_x, gz_y = spherical_gradient(z_bar, lat, cfg.grid_deg)

    u, v = state.surface.u, state.surface.v
    s = np.hypot(u, v)

    if option.reach_deg == 0.0:
        gmag = np.hypot(gz_x, gz_y)
        nx = gz_x / np.maximum(gmag, 1e-9)
        ny = gz_y / np.maximum(gmag, 1e-9)
        w = np.clip(gmag / 400.0, 0.0, 1.0)
    else:
        cos_lat = np.maximum(np.cos(np.radians(lat_2d)), 0.1)
        dlat = option.reach_deg * np.divide(v, s, out=np.zeros_like(s), where=s > 1e-9)
        dlon = option.reach_deg * np.divide(u, s, out=np.zeros_like(s), where=s > 1e-9) / cos_lat
        lat_p = np.clip(lat_2d + dlat, -88.75, 88.75)
        lon_p = ((lon_2d + dlon + 180.0) % 360.0) - 180.0
        z_p = _bilinear_grid(z_bar, lat_p, lon_p, cfg.grid_deg)
        gz_xp = _bilinear_grid(gz_x, lat_p, lon_p, cfg.grid_deg)
        gz_yp = _bilinear_grid(gz_y, lat_p, lon_p, cfg.grid_deg)
        dz = np.maximum(z_p - z_bar, 0.0)
        w = np.clip(dz / 1500.0, 0.0, 1.0)
        gmag_p = np.hypot(gz_xp, gz_yp)
        nx = gz_xp / np.maximum(gmag_p, 1e-9)
        ny = gz_yp / np.maximum(gmag_p, 1e-9)

    q = np.maximum(u * nx + v * ny, 0.0)
    mask = grid.land_frac if option.land_only else 1.0
    factor = option.beta * mask * w * q
    u_new = u - factor * nx
    v_new = v - factor * ny
    return replace(
        state,
        surface=LayerWindField(
            u_new, v_new, np.hypot(u_new, v_new), vec_to_bearing_from(u_new, v_new, cfg.calm_threshold)
        ),
    )
