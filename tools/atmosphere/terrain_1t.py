# SPDX-License-Identifier: GPL-3.0-or-later
"""Regional terrain response to the incoming wind on a prepared grid."""
from dataclasses import replace

import numpy as np

from .contract import vec_to_bearing_from
from .model import LayerWindField

ARMS = ("off", "deflect", "shelter", "both")


def apply(state, geometry, arm, calm):
    if arm == "off":
        return state
    if arm not in ARMS:
        raise ValueError(arm)
    nx, ny, _, weight = geometry

    def layer(wind, block, shelter):
        normal = wind.u * nx + wind.v * ny
        u, v = wind.u, wind.v
        if arm in ("deflect", "both"):
            # Turn uphill flow along contours without imposing another drag.
            loss = block * weight * np.maximum(normal, 0)
            u, v = u - loss * nx, v - loss * ny
            speed = np.hypot(u, v)
            factor = np.divide(wind.speed, speed, out=np.ones_like(speed), where=speed > 0)
            u, v = u * factor, v * factor
        if arm in ("shelter", "both"):
            lee = np.maximum(-normal, 0) / np.maximum(wind.speed, 1e-9)
            factor = 1 - shelter * weight * lee
            u, v = u * factor, v * factor
        return LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, calm))

    return replace(state, surface=layer(state.surface, .45, .20),
                   lower=layer(state.lower, .22, .10))
