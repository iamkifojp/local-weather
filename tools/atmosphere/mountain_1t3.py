# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 2 of 1T-3: surface wind over high ground, applied after O3."""
from dataclasses import dataclass, replace

import numpy as np

from .contract import vec_to_bearing_from
from .model import LayerWindField, smooth_spherical, solve_damped_wind, spherical_gradient
from .planetary_1p import DRAG_SMOOTH_DEG, R_EQ_SFC


@dataclass(frozen=True)
class Mountain:
    drag_removed: float = 0.
    follow_m: float = np.inf
    slowing: float = 0.


FAMILIES = {
    "slow only": [Mountain(0, np.inf, m) for m in (0, .25, .5, .75)],
    "drag only": [Mountain(d, np.inf, m) for d in (.5, 1) for m in (0, .25, .5, .75)],
    "height only": [Mountain(0, h, m) for h in (3000., 2000., 1000.) for m in (0, .25, .5, .75)],
    "both": [Mountain(d, h, m) for d in (.5, 1) for h in (3000., 2000., 1000.) for m in (0, .25, .5, .75)],
}


def apply(grid, state, option):
    cfg, lat = grid.config, grid.lat_centers

    def smooth(field):
        return smooth_spherical(field, DRAG_SMOOTH_DEG, lat, cfg.grid_deg)

    height = np.clip(grid.land_elev_m / cfg.r_sfc_elev_norm_m, 0, 1)
    rough = np.clip(grid.elev_std_m / cfg.r_sfc_rough_norm_m, 0, 1)
    extra = smooth(cfg.r_sfc_elev_coeff * height + cfg.r_sfc_rough_coeff * grid.land_frac * rough)
    u, v = state.surface.u, state.surface.v
    if option.drag_removed:
        tropics = R_EQ_SFC * np.exp(-(lat / cfg.eq_damping_width_deg)**2)[:, None]
        base = np.sqrt(np.maximum(state.r_sfc_eff**2 - tropics**2, 0)) - option.drag_removed * extra
        wind = solve_damped_wind(*spherical_gradient(state.p_sfc_rel_hpa, lat, cfg.grid_deg), lat,
                                 np.sqrt(base**2 + tropics**2), cfg)
        u, v = wind.u, wind.v
    if np.isfinite(option.follow_m):
        h = np.clip(smooth(np.minimum(grid.land_elev_m * grid.land_frac / option.follow_m, 1)), 0, 1)
        u, v = u + h * (state.lower.u - u), v + h * (state.lower.v - v)
    if option.slowing:
        m = 1 - option.slowing * np.clip(extra / .38, 0, 1)
        u, v = u * m, v * m
    return replace(state, surface=LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, cfg.calm_threshold)))
