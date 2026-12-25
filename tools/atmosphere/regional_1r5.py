# SPDX-License-Identifier: GPL-3.0-or-later
"""Seasonal pressure migration driven by broad land and plateau heating."""
from dataclasses import dataclass, replace

import numpy as np

from .model import smooth_spherical, solve_damped_wind, spherical_gradient
from .monsoon import _ramp


@dataclass(frozen=True)
class Candidate:
    name: str
    plateau: bool = False
    upper: bool = False
    winter: bool = False


LADDER = (
    Candidate("T1_land"),
    Candidate("T2_plateau", plateau=True),
    Candidate("T3_column", plateau=True, upper=True),
    Candidate("T4_winter", plateau=True, upper=True, winter=True),
)


def corrections(grid, base, annual, candidate):
    """Redistribute pressure from the summer continent toward the equator."""
    lat = grid.lat_centers[:, None]
    land = grid.land_frac
    area = np.cos(np.radians(lat))
    cfg = grid.config

    def smooth(field, width):
        return smooth_spherical(field, width, grid.lat_centers, cfg.grid_deg)

    def band(field, distance, center, width):
        weights = area * np.exp(-0.5 * ((distance - center) / width) ** 2)
        return (weights * field).sum(axis=0, keepdims=True) / weights.sum()

    # Sea-level seasonal warming avoids imposing a permanent low on high ground.
    heat = _ramp(base.t_sl_c - annual, 0, 5)
    extent = smooth(land * heat, 9)
    high = smooth(land * heat * _ramp(grid.land_elev_m, 500, 3000), 12)
    cold = smooth(land * _ramp(annual - base.t_sl_c, 0, 8), 10)
    surface, lower, upper = (np.zeros_like(land) for _ in range(3))
    for sign in (-1, 1):
        y = sign * lat
        phase = sign * base.phi_nh_land
        summer = max(phase, 0) ** 2
        winter = max(-phase, 0) ** 2
        footprint = _ramp(band(extent, y, 23, 7), 0.04, 0.55)
        plateau = _ramp(band(high, y, 31, 8), 0.03, 0.28)
        strength = 9 * footprint
        if candidate.plateau:
            strength = 6 * footprint + 10 * plateau
        # A larger heated highland shifts the convergence zone farther inland.
        axis = 17 + 5 * summer + (4 * plateau if candidate.plateau else 0)
        trough = np.exp(-0.5 * ((y - axis) / 9) ** 2)
        equator = np.exp(-0.5 * ((y - 3) / 9) ** 2)
        delta = summer * strength * (0.40 * equator - trough)
        surface += delta
        lower += 0.88 * delta
        if candidate.upper:
            upper += summer * (2 * footprint + 9 * plateau) * np.exp(-0.5 * ((y - 28) / 12) ** 2)
        if candidate.winter:
            source = _ramp(band(cold, y, 30, 9), 0.10, 0.65)
            ridge = winter * source * 6 * np.exp(-0.5 * ((y - 29) / 10) ** 2)
            surface += ridge
            lower += 0.8 * ridge

    # Confine this tropical mechanism before taking gradients.
    taper = 1 - _ramp(np.abs(lat), 29, 40)
    return tuple(taper * smooth(a, 3) for a in (surface, lower, upper))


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
