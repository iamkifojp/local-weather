# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1D offline perturbations. No reference fields or regional switches."""
from dataclasses import replace

import numpy as np

from .contract import vec_to_bearing_from
from .model import LayerWindField, smooth_spherical, spherical_gradient


def slope(grid):
    lat, step = grid.lat_centers, grid.config.grid_deg
    relief = smooth_spherical(grid.land_frac * grid.land_elev_m, 1.5, lat, step)
    x, y = spherical_gradient(relief, lat, step)
    strength = np.hypot(x, y)
    norm = np.maximum(strength, 1e-9)
    taper = np.minimum(1, np.cos(np.radians(lat[:, None])) / 0.4)
    return x / norm, y / norm, strength, taper * strength / (strength + 100)


def shelter(state, geometry, calm):
    nx, ny, _, weight = geometry

    def layer(wind, block, shelter_factor):
        normal = nx * wind.u + ny * wind.v
        loss = block * weight * np.maximum(normal, 0)
        lee = np.maximum(-normal, 0) / np.maximum(wind.speed, 1e-9)
        scale = 1 - shelter_factor * weight * lee
        u = (wind.u - loss * nx) * scale
        v = (wind.v - loss * ny) * scale
        return LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, calm))

    return replace(state, surface=layer(state.surface, .45, .20), lower=layer(state.lower, .22, .10))


def offshore(grid, states):
    """Return an SST anomaly, positive along western ocean boundaries."""
    ocean = grid.ocean_frac >= .5
    lat = grid.lat_centers[:, None]
    band = np.clip((abs(lat) - 12) / 10, 0, 1) * np.clip((55 - abs(lat)) / 13, 0, 1)

    def coast(step):
        # A headland terminates the search. Do not sum land through a barrier.
        path = ocean.copy()
        exposure = np.zeros_like(grid.land_frac)
        for n in range(1, 5):
            exposure += path * np.roll(grid.land_frac, step*n, axis=1) * .72**(n-1)
            path &= np.roll(ocean, step*n, axis=1)
        return np.minimum(exposure, 1)

    source = 3 * band * (coast(1) - coast(-1))
    u = np.mean([s.surface.u for s in states.values()], axis=0)
    v = np.mean([s.surface.v for s in states.values()], axis=0)
    east = .5 + .5 * np.tanh(u)
    north = .5 + .5 * np.tanh(v)
    temp = source.copy()
    for _ in range(12):
        west, eastward = np.roll(temp, 1, 1), np.roll(temp, -1, 1)
        south, northern = np.roll(temp, 1, 0), np.roll(temp, -1, 0)
        south[0] = 0
        northern[-1] = 0
        # WEST coast of basin carries warmth poleward, cool return heads equatorward.
        pole = np.where(lat > 0, south.clip(min=0) + northern.clip(max=0),
                        northern.clip(min=0) + south.clip(max=0))
        drift = .6 * (east * west + (1-east) * eastward) + .4 * (north * south + (1-north) * northern)
        temp = ocean * (.35 * source + .55 * (.5 * pole + .5 * drift))
    return temp


def ocean_grid(grid, anomaly):
    water = 1 - grid.land_frac
    fraction = np.divide(grid.ocean_frac, water, where=water > 0, out=np.zeros_like(water))
    delta = .5 * anomaly * fraction
    return replace(grid, t_sl_water_winter=grid.t_sl_water_winter + delta,
                   t_sl_water_summer=grid.t_sl_water_summer + delta)
