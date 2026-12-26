# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T-5: cold air draining off permanently frozen land, applied after O3 and e5.

No coordinates, region names or biomes. See docs/atmosphere/1t5-ice-sheets.md.
"""
from dataclasses import dataclass, replace

import numpy as np

from .contract import vec_to_bearing_from
from .model import LayerWindField, smooth_spherical, solve_damped_wind, spherical_gradient
from .mountain_1t4 import HighGroundOption, apply_high_ground
from .planetary_1p import DRAG_SMOOTH_DEG

E5 = HighGroundOption("p3d_1000_2500_e5", z0_m=1000., z_low_m=2500., use_upper=True, elev_drag_removed=.5)
# (g / 270 K) per m/degree of slope, over (100 Pa / 1.25 kg m-3) per hPa/degree. Degrees cancel.
DRAIN_PER_K = (9.81 / 270.) / (100. / 1.25)


@dataclass(frozen=True)
class IceOption:
    name: str
    cooling: str = "none"  # none, steady or seasonal
    mountain_on_ice: bool = False


OPTIONS = (
    IceOption("mountain_off"),
    IceOption("steady", "steady"),
    IceOption("seasonal", "seasonal"),
    IceOption("seasonal_with_mountain", "seasonal", mountain_on_ice=True),
)


def lapse(grid):
    c = grid.config
    return np.minimum(c.lapse_max_cooling_c, np.maximum(0., grid.land_elev_m - c.lapse_base_m) * c.lapse_rate_c_per_m)


def ice_weight(grid):
    """1 where summer at ground level stays at or below 0 C, 0 from 5 C, times land share."""
    return grid.land_frac * np.clip((5. - (grid.t_sl_land_summer - lapse(grid))) / 5., 0., 1.)


def apply(grid, state, option, ice=None):
    """Pass `ice` when the grid holds one date's temperature and so has no true summer."""
    cfg, lat = grid.config, grid.lat_centers
    ice = ice_weight(grid) if ice is None else ice
    high = apply_high_ground(grid, state, E5).surface
    u, v = high.u, high.v
    if not option.mountain_on_ice:
        u, v = u + ice * (state.surface.u - u), v + ice * (state.surface.v - v)
    if option.cooling != "none":
        # Potential temperature deficit of the air next to the ice.
        deficit = 20. if option.cooling == "steady" else np.clip(-.4 * (state.t_sl_c - lapse(grid)), 0., 25.)
        ground = smooth_spherical(grid.land_elev_m * grid.land_frac, DRAG_SMOOTH_DEG, lat, cfg.grid_deg)
        push = ice * DRAIN_PER_K * deficit
        gx, gy = spherical_gradient(ground, lat, cfg.grid_deg)
        # The balance is linear, so this adds exactly to the pressure-driven wind at the same drag.
        drain = solve_damped_wind(push * gx, push * gy, lat, state.r_sfc_eff, cfg)
        u, v = u + drain.u, v + drain.v
    u, v = np.where(ice > 0, u, high.u), np.where(ice > 0, v, high.v)
    return replace(state, surface=LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, cfg.calm_threshold)))
