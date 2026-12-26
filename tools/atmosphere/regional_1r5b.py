# SPDX-License-Identifier: GPL-3.0-or-later
"""Correct 1R-5's T3 seasonal trough: fade, strength, breadth and reach."""
from dataclasses import dataclass, replace

import numpy as np

from .model import smooth_spherical, solve_damped_wind, spherical_gradient
from .monsoon import _ramp


@dataclass(frozen=True)
class Candidate:
    name: str
    broad: bool = False
    reach: bool = False


LADDER = (
    Candidate("U1_soft"),
    Candidate("U2_broad", broad=True),
    Candidate("U3_reach", broad=True, reach=True),
)


def footprints(grid, base, annual, sign, broad):
    """Continental and plateau heating by longitude for one hemisphere."""
    lat = grid.lat_centers[:, None]
    y = sign * lat

    def smooth(field, width):
        return smooth_spherical(field, width, grid.lat_centers, grid.config.grid_deg)

    def band(field, center, width):
        weights = np.cos(np.radians(lat)) * np.exp(-0.5 * ((y - center) / width) ** 2)
        return (weights * field).sum(axis=0, keepdims=True) / weights.sum()

    heated = grid.land_frac * _ramp(base.t_sl_c - annual, 0, 5)
    high = heated * _ramp(grid.land_elev_m, 500, 3000)
    # Wider smoothing lowers the peak, so the broad form saturates earlier.
    width, low, full = (20, 0.045, 0.155) if broad else (12, 0.03, 0.28)
    return (_ramp(band(smooth(heated, 9), 23, 7), 0.04, 0.55),
            _ramp(band(smooth(high, width), 31, 8), low, full))


def dry_interior(grid):
    """Distance-from-water proxy: 1 only deep inside a large landmass."""
    return _ramp(smooth_spherical(grid.land_frac, 8, grid.lat_centers, grid.config.grid_deg), 0.80, 0.95)


def corrections(grid, base, annual, candidate):
    lat = grid.lat_centers[:, None]
    surface, lower, upper = (np.zeros_like(grid.land_frac) for _ in range(3))
    for sign in (-1, 1):
        y = sign * lat
        summer = max(sign * base.phi_nh_land, 0) ** 2
        land, plateau = footprints(grid, base, annual, sign, candidate.broad)
        strength = 4.5 * land + 7.5 * plateau if candidate.broad else 4.8 * land + 8 * plateau
        axis = 17 + 5 * summer + 4 * plateau
        # The wider poleward flank lets the low decay without a sharp edge.
        trough = np.exp(-0.5 * ((y - axis) / np.where(y > axis, 14, 9)) ** 2)
        equator = 0.40 * np.exp(-0.5 * ((y - 3) / 9) ** 2)
        if candidate.reach:
            equator = 0.25 * np.exp(-0.5 * ((y - 5) / 6) ** 2)
            trough = trough * (1 - 0.5 * dry_interior(grid) * (1 - plateau))
        delta = summer * strength * (equator - trough)
        surface += delta
        lower += 0.88 * delta
        upper += summer * (0.8 * land + 3.6 * plateau) * np.exp(-0.5 * ((y - 28) / 12) ** 2)
    fade = 1 - _ramp(np.abs(lat), 32, 58)
    return tuple(fade * smooth_spherical(a, 3, grid.lat_centers, grid.config.grid_deg)
                 for a in (surface, lower, upper))


def apply(grid, base, annual, candidate):
    cfg, lat = grid.config, grid.lat_centers
    changes = {}
    for height, key, delta in zip(("surface", "lower", "upper"), ("sfc", "low", "upp"),
                                  corrections(grid, base, annual, candidate)):
        field = f"p_{key}_rel_hpa"
        pressure = getattr(base, field) + delta
        changes[field] = pressure
        changes[height] = solve_damped_wind(*spherical_gradient(pressure, lat, cfg.grid_deg),
                                            lat, getattr(base, f"r_{key}_eff"), cfg)
    return replace(base, **changes)
