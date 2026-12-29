# SPDX-License-Identifier: GPL-3.0-or-later
"""Apply the proposed Balanced multiplier to existing generation, with no game launch."""
import numpy as np
from pathlib import Path

folder = Path(".local/atmosphere/4f")
live = np.genfromtxt(folder / "v12/power.csv", names=True, delimiter=",", dtype=None, encoding="utf8")
local = np.genfromtxt(folder / "wind.csv", names=True, delimiter=",")
vanilla = np.genfromtxt(folder / "vanilla/power.csv", names=True, delimiter=",", dtype=None, encoding="utf8")
assert np.array_equal(live["tick"], local["tick"])
clear = (live["weather"] == "Clear") & (live["blend"] == 1)
base = np.clip(local["ms"] / 4 * (.7 + .3 * live["noise"]), .04, 2)
print("Clear samples, maximum map wind difference", clear.sum(), max(abs(base[clear] - live["wind"][clear])))
axis = abs((local["from"] + 90) % 180 - 90)


def balanced(angle):
    theta = np.radians(2 * np.maximum(0, angle - 45))
    return np.where(np.isfinite(angle), 1 - .5 * np.sin(theta)**2, 1)


watts = live["windW"]
reference = vanilla["windW"].sum()
print("annual kWh, percent loss vs same count without penalty, percent vs same count vanilla")
ns, ew = balanced(axis), balanced(90 - axis)
for name, factor, count in [("N-S", ns, 1), ("E-W", ew, 1), ("pair", ns + ew, 2)]:
    total = watts @ factor
    print(name, total / 10000, 100 * (1 - total / (count * watts.sum())), 100 * total / (count * reference))
