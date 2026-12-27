# SPDX-License-Identifier: GPL-3.0-or-later
"""3A-1 review. Re-aggregates saved pairs by basin, weight and drift. Diagnostic only, both splits already seen."""
import csv
from pathlib import Path

import numpy as np

BASINS = ("NW Pacific", "NE Pacific", "N Atlantic", "N Indian", "SW Indian", "Australia / SW Pacific")
SEASONS = ("MAM", "JJA", "SON", "DJF")
SPLITS = ("even", "odd")
WEIGHTS = {"1/4": .25, "3/8": .375, "5/12": 5/12}

with Path(".local/atmosphere/3a/pairs.csv").open() as f:
    P = list(csv.DictReader(f))


def field(prefix):
    return np.array([[float(x[prefix + c]) for x in P] for c in "uv"])


KEYS, GROUP = np.unique(["|".join(x[k] for k in ("split", "basin", "season", "lat_bin", "intensity")) for x in P],
                        return_inverse=True)
SPLIT, BASIN, SEASON = np.array([k.split("|")[:3] for k in KEYS]).T
STORMS, STORM = np.unique([x["sid"] for x in P], return_inverse=True)
ENOUGH = np.array([len(set(STORM[GROUP == i])) >= 3 for i in range(len(KEYS))])
LAT = np.array([float(x["lat"]) for x in P])
OBSERVED = field("")
WIND = {s: (field(s + "850_"), field(s + "250_")) for s in ("model", "era")}
DRIFT = np.array([-.6*np.ones_like(LAT), .8*np.sign(LAT)]) * np.tanh(abs(LAT)/5)


def errors(source, w, drift=1, weight=None):
    """Count, vector error and heading error of every group mean, as run_3a scores them."""
    low, high = WIND[source]
    weight = np.ones(len(P)) if weight is None else weight
    n = np.bincount(GROUP, weight, len(KEYS))
    a, b = [np.array([np.bincount(GROUP, weight*c, len(KEYS)) for c in x]) / np.maximum(n, 1e-9)
            for x in ((1-w)*low + w*high + drift*DRIFT, OBSERVED)]
    angle = np.degrees(abs(np.arctan2(a[0]*b[1] - a[1]*b[0], (a*b).sum(axis=0))))
    angle[(np.hypot(*a) < 1) | (np.hypot(*b) < 1)] = np.nan
    return n, np.hypot(*(a-b)), angle


def mean(x, n, pick):
    pick = pick & np.isfinite(x)
    return np.average(x[pick], weights=n[pick]) if pick.any() else np.nan


def basins(split, *args, **kwargs):
    n, vector, _ = errors(*args, **kwargs)
    return np.array([mean(vector, n, ENOUGH & (n >= 10) & (SPLIT == split) & (BASIN == b)) for b in BASINS])


def seasons(split, w, drift=1):
    n, vector, angle = errors("model", w, drift)
    for b in BASINS:
        for s in SEASONS:
            pick = ENOUGH & (n >= 10) & (SPLIT == split) & (BASIN == b) & (SEASON == s)
            if pick.any():
                yield b, s, mean(vector, n, pick), mean(angle, n, pick)


def main():
    for source in WIND:
        for split in SPLITS:
            for label, w in WEIGHTS.items():
                x = basins(split, source, w)
                print(source, split, label, f"mean {x.mean():.2f}", dict(zip(BASINS, x.round(2).tolist())))
    print("\nFlagged above 2 m/s or 45 degrees, model wind, drift 1")
    for split in SPLITS:
        for label, w in WEIGHTS.items():
            print(split, label, [f"{b} {s} {v:.2f}/{a:.0f}" for b, s, v, a in seasons(split, w) if v > 2 or a > 45])
    print("\nEqual-basin error and flag count by drift, m/s")
    for drift in (0, 1, 2, 3):
        for label, w in WEIGHTS.items():
            print(drift, label, [(split, round(float(basins(split, "model", w, drift).mean()), 2),
                                  sum(v > 2 or a > 45 for *_, v, a in seasons(split, w, drift))) for split in SPLITS])
    rng = np.random.default_rng(1)
    gaps = []
    for _ in range(500):
        weight = np.bincount(rng.integers(0, len(STORMS), len(STORMS)), minlength=len(STORMS))[STORM].astype(float)
        gaps.append([basins(s, "model", .25, weight=weight) - basins(s, "model", .375, weight=weight) for s in SPLITS])
    gaps = np.array(gaps)
    print("\n1/4 minus 3/8, 95% range from resampling storms. Negative favours 1/4")
    for i, split in enumerate(SPLITS):
        print(split, "mean", np.percentile(gaps[:, i].mean(axis=1), [2.5, 97.5]).round(2).tolist())
        for j, b in enumerate(BASINS):
            print(split, b, np.percentile(gaps[:, i, j], [2.5, 97.5]).round(2).tolist())


if __name__ == "__main__":
    main()
