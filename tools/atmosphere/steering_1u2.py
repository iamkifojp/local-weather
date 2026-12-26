# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline 1U-2. Add a tropical circulation to an already corrected FZ state."""
from dataclasses import replace

import numpy as np

from .contract import vec_to_bearing_from
from .model import LayerWindField, smooth_spherical, spherical_gradient
from .monsoon import _ramp
from .upper_1u import UPPER_SCALE_MS

OPTIONS = ("FZ", "water", "water_land")
GAIN = 60.0  # m/s per degree C per degree of arc


def apply(grid, state, option):
    if option == "FZ":
        return state
    if option not in OPTIONS:
        raise ValueError(option)
    lat, step = grid.lat_centers, grid.config.grid_deg
    y = lat[:, None]
    temp = state.t_sl_c
    anomaly = np.clip(temp - temp.mean(axis=1, keepdims=True), 0, 4)
    source = grid.ocean_frac
    if option == "water_land":
        summer = np.maximum(0, np.tanh(y / 5) * state.phi_nh_land)
        source = source + grid.land_frac * summer
    heating = source * anomaly * (1 - _ramp(abs(y), 20, 30))
    heating = smooth_spherical(heating, 6, lat, step)

    # Each hemisphere receives some cross-equatorial heating. Move the
    # response poleward, then turn the gradient clockwise in the north.
    delta = np.zeros((2, *temp.shape))
    for sign in (-1, 1):
        distance = y - (sign * 16 + 0.55 * lat[None, :])
        kernel = np.exp(-0.5 * (distance / 10)**2) * step / (10 * np.sqrt(2 * np.pi))
        share = 0.5 * (1 + np.tanh(sign * y / 6))
        high = kernel @ (share * heating)
        gx, gy = spherical_gradient(high, lat, step)
        delta += sign * np.array([-gy, gx])
    delta *= GAIN * (1 - _ramp(abs(y), 30, 45))
    delta -= delta.mean(axis=-1, keepdims=True)
    du, dv = delta / UPPER_SCALE_MS
    u, v = state.upper.u + du, state.upper.v + dv
    bearing = vec_to_bearing_from(u, v, grid.config.calm_threshold)
    return replace(state, upper=LayerWindField(u, v, np.hypot(u, v), bearing))
