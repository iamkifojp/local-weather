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

# 4F-2 direction-only revision. Both modes use stock generation for the same
# Clear/Rain trace. Assume clear corridors, no forced wind and no downtime.
assert set(live["weather"]) | set(live["previous"]) <= {"Clear", "Rain"}
rain = (live["weather"] == "Rain") * live["blend"] + (live["previous"] == "Rain") * (1 - live["blend"])
native = 2300 * np.minimum(1.5, live["noise"] * (1 + .5 * rain))


def realistic(angle):
    theta = np.radians(2 * np.maximum(0, angle - 45))
    return np.where(np.isfinite(angle), np.maximum(0, np.cos(theta))**3, 1)


print("Direction only, kWh over 60 days and percent loss vs same count with native wind")
print("Vanilla", native.sum() / 10000)
for mode, curve in [("Balanced", balanced), ("Realistic", realistic)]:
    ns, ew = curve(axis), curve(90 - axis)
    for name, factor, count in [("N-S", ns, 1), ("E-W", ew, 1), ("pair", ns + ew, 2)]:
        total = native @ factor
        print(mode, name, total / 10000, 100 * (1 - total / (count * native.sum())))
