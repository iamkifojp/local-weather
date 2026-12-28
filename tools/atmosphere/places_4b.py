# SPDX-License-Identifier: GPL-3.0-or-later
"""Idealized places for the 4B rule, on a flat sheet of hexagons 30 km apart. No observed wind is read here."""
import numpy as np

from .local_4b import Ground, Option

A = [(q, r) for q in range(-3, 4) for r in range(-3, 4) if (q, r) != (0, 0) and abs(q + r) <= 3]
XY = np.array([(q + r / 2, r * 3**.5 / 2) for q, r in A])
STEP = np.array([max(abs(q), abs(r), abs(q + r)) - 1 for q, r in A])


def place(hill=lambda x, y: 1, water=lambda x, y: False, own=1):
    one = lambda f, t: np.array([[f(x, y) for x, y in XY]], dtype=t)
    away = np.hypot(*XY.T)
    return Ground(np.zeros(1), np.array([own]), np.zeros((1, len(XY))), one(hill, int), one(water, bool), STEP[None],
                  np.ones((1, len(XY)), bool), (XY[:, 0] / away)[None], (XY[:, 1] / away)[None], np.zeros(1, bool))


# A range runs north to south. The foot has it to the east or west.
PLACES = {
    "flat inland": place(),
    "foot, range to the east": place(lambda x, y: 4 if x > .4 else 1),
    "foot, range to the west": place(lambda x, y: 4 if x < -.4 else 1),
    "pass running north to south": place(lambda x, y: 1 if abs(x) < .6 else 4),
    "closed valley": place(lambda x, y: 4),
    "straight coast, sea to the west": place(water=lambda x, y: x < -.4),
    "small island": place(water=lambda x, y: True),
    "hill among plains": place(own=3),
    "foot, small hills to the east": place(lambda x, y: 2 if x > .4 else 1),
    "foot, large hills to the east": place(lambda x, y: 3 if x > .4 else 1),
}


def ratio(g, toward_e, toward_n, o, speed=8.):
    return float(np.hypot(*g.terrain(np.array([speed * toward_e]), np.array([speed * toward_n]), o))[0] / speed)


def checks(o):
    east, west = PLACES["foot, range to the east"], PLACES["foot, range to the west"]
    lee, windward = ratio(west, 1, 0, o), ratio(west, -1, 0, o)
    swap = max(abs(ratio(east, -1, 0, o) - lee), abs(ratio(east, 1, 0, o) - windward))
    pass_ = ratio(PLACES["pass running north to south"], 0, 1, o)
    flat = PLACES["flat inland"]
    same = max(abs(ratio(flat, np.cos(a), np.sin(a), o) - 1) for a in np.arange(12) * np.pi / 6)
    hours = np.arange(24.)
    blow = lambda g, cover, k: np.array([g.breeze(np.zeros(1), h, .9, cover, 10., o)[k][0] for h in hours])
    slope, dull = blow(east, 0, 0), blow(east, 1, 0)
    turns = int((np.sign(slope) != np.sign(np.roll(slope, 1))).sum())
    flat_breeze = np.abs(blow(flat, 0, 0)).max() + np.abs(blow(flat, 0, 1)).max()
    values = dict(lee=lee, windward=windward, pass_along=pass_, swap=swap, flat=same + flat_breeze, slope_up=slope.max(),
                  slope_down=-slope.min(), turns=turns, overcast=np.abs(dull).max() / np.abs(slope).max(),
                  valley=max(ratio(PLACES["closed valley"], np.cos(a), np.sin(a), o) for a in np.arange(12) * np.pi / 6),
                  island=ratio(PLACES["small island"], 1, 0, o), sea_breeze=blow(PLACES["straight coast, sea to the west"], 0, 0).max())
    ok = dict(lee=lee <= .7, pass_along=pass_ >= 1.1, swap=swap < 1e-9, flat=values["flat"] < 1e-9,
              slope=1 <= slope.max() <= 3 and 1 <= -slope.min() <= 3, turns=turns == 2, overcast=values["overcast"] <= .5)
    return values, ok


if __name__ == "__main__":
    for s in (.55, .62, .7):
        for a in (2.5, 3.5, 4.5):
            v, ok = checks(Option("x", s, .6, a))
            print(s, a, {k: round(float(x), 2) for k, x in v.items()}, "MISS " + str([k for k, x in ok.items() if not x]) if not all(ok.values()) else "ok")
