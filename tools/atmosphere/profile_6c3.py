# SPDX-License-Identifier: GPL-3.0-or-later
"""What the drifting background must supply at each latitude: ERA5's departures less what highs and lows already give.

Needs the slow2 arm of study_6c3 with layers.
"""
import numpy as np
from .layers_6c2 import STEPS, describe, era, points, seasonal
from .score_6c3 import OUT


def ease(x, a, b):
    t = np.clip((x - a) / (b - a), 0, 1)
    return t * t * (3 - 2 * t)


def main():
    field, lat, _ = era()
    s = field[0]
    dev = s - seasonal(s.reshape(1, STEPS, -1), STEPS).reshape(s.shape)
    power = (abs(dev) ** 2).mean((0, 2))
    pts = points()[11:]
    z = np.fromfile(OUT / "slow2-layers.bin").reshape(611, -1, 3, 2)[11:]
    z = (z[..., 0] + 1j * z[..., 1]).transpose(2, 1, 0)
    own = describe(z, z - seasonal(z, 240))["departure"][0] ** 2
    print("latitude | ERA5 both hemispheres | highs and lows | left over | rule")
    for y in range(0, 80, 6):
        a = (abs(lat) >= y) & (abs(lat) < y + 6)
        b = (abs(pts[:, 1]) >= y) & (abs(pts[:, 1]) < y + 6)
        if a.any() and b.any():
            e, o, x = power[a].mean(), own[b].mean(), y + 3
            print(f"{x:3} | {e ** .5:.2f} | {o ** .5:.2f} | {max(e - o, 0) ** .5:.2f} | {1.3 + 5 * ease(x, 5, 50) - 1.5 * ease(x, 54, 76):.2f}")


if __name__ == "__main__":
    main()
