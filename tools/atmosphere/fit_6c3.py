# SPDX-License-Identifier: GPL-3.0-or-later
"""Fit the drifting background's wave sizes, drift and fading to ERA5's correlations in space and time, not to city scores.

Space comes from 6c2/layers/results.txt (2018 grid), 6 to 48 h from the same file, 1 and 3 h from the calibration cities.
"""
import itertools
import numpy as np

EAST = np.array([5.625, 11.25, 16.875, 28.125])
BANDS = {"storm belts": (47, [.76, .38, .09, -.13], [.88, .69, .39, .13]), "tropics": (10, [.69, .34, .15, .01], [.85, .73, .67, .38])}
HOURS = np.array([1, 3, 6, 12, 24, 48])
# RMS vector change over 1 and 3 h over the RMS departure, middle of the ten cities, as a correlation: 1 - change^2 / 2.
QUICK = [1 - .21 ** 2 / 2, 1 - .48 ** 2 / 2]


def waves(n=6000):
    rng = np.random.default_rng(63)
    v = rng.normal(size=(n, 3))
    return v / np.linalg.norm(v, axis=1)[:, None], rng.random(n), rng.random(n)


def curves(lat, least, most, drift, fade, w=waves()):
    v, a, b = w
    k = v * (least + (most - least) * a)[:, None]
    y = np.radians(lat)
    site = lambda lon: np.stack([np.cos(y) * np.cos(np.radians(lon)), np.cos(y) * np.sin(np.radians(lon)), np.full(np.shape(lon), np.sin(y))], -1)
    here = site(0.)
    size = (k ** 2).sum(1) - (k @ here) ** 2
    rate = fade * np.tan(np.pi * (b - .5) * .98)
    space = (size[:, None] * np.cos(k @ (site(EAST) - here).T)).sum(0) / size.sum()
    moved = site(-drift * HOURS / 24)
    time = (size[:, None] * np.cos(k @ (moved - here).T - rate[:, None] * HOURS / 24)).sum(0) / size.sum()
    return space, time


def main():
    for name, (lat, space, time) in BANDS.items():
        want = np.r_[space, QUICK, time]
        weight = np.r_[1, 1, 1, 1, 3, 2, 1, 1, 1, 1]
        best = []
        for least, most, drift, fade in itertools.product((2, 4, 6, 8), (8, 11, 14, 17, 20), (-4, -2, 0) if lat < 20 else (8, 10, 12), (.2, .3, .4, .5, .65)):
            if most <= least:
                continue
            got = np.concatenate(curves(lat, least, most, drift, fade))
            best.append((float((weight * (got - want) ** 2).sum()), least, most, drift, fade, got))
        best.sort(key=lambda b: b[0])
        print(name, "ERA5", np.round(want, 2))
        for b in best[:4]:
            print("  error %.3f least %g most %g drift %g fade %g" % b[:5], b[5].round(2))
        print("  first try", np.concatenate(curves(lat, 5, 15, 11.5 if lat > 20 else -2, .5)).round(2))


if __name__ == "__main__":
    main()
