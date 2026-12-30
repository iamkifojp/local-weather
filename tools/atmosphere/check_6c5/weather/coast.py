# SPDX-License-Identifier: GPL-3.0-or-later
"""Estimate local rainfall adjustments for the 18 Real Earth trial sites."""
import csv
import numpy as np

from ...terrain_1t3 import neighbours, spread, unit
from ...earth_6c1 import _lookalikes_standalone, load_earth_era5
from ...readers.real_earth import read_real_earth
from .score import OUT, ROOT, read

DEST = OUT / "ocean"


def main():
    DEST.mkdir(exist_ok=True)
    world, _, data = read_real_earth()
    era = load_earth_era5()
    obs = {int(r["tile"]): r["city"] for r in read(ROOT.parent / "6c1/cities_summary.csv")}
    points = unit(world.lat_deg, world.lon_deg)
    near = neighbours(points)
    rain = data["rainfall_mm"].astype(float)
    winter, summer = np.fromfile(OUT / "regional.bin", dtype="<f8").reshape(2, -1)
    # Local ocean exposure and relief above the site. Use the same spatial
    # footprint for each feature and keep ocean depths out of relief.
    height = np.maximum(world.elevation_m, 0.)
    sea, low, square = world.is_ocean.astype(float), height.copy(), height**2
    for _ in range(10):
        sea, low, square = (spread(v, near) for v in (sea, low, square))
    relief = np.sqrt(np.maximum(0., square - low**2))
    eligible = world.is_land.copy()
    for i in obs:
        eligible &= points @ points[i] < np.cos(np.radians(1))
    estimates = {}
    with (DEST / "terrain.csv").open("w") as f:
        writer = csv.writer(f)
        writer.writerow(["city", "elevation", "ocean", "relief", "effective_samples", "original", "terrain"])
        for i, name in obs.items():
            # Nearby sites in the same coastal environment get the most weight.
            # The reliability term shrinks isolated estimates towards the preset.
            distance2 = np.maximum(0, 2 - 2 * (points @ points[i])) / np.radians(2.5)**2
            gap = (distance2 + ((height - height[i])/300)**2 + ((sea - sea[i])/.16)**2
                   + ((relief - relief[i])/200)**2 + (((low - height) - (low[i] - height[i]))/250)**2)
            weights = np.exp(-.5 * gap[eligible])
            total = weights.sum()
            effective = total**2 / (weights @ weights)
            old = np.average(rain[eligible], weights=weights)
            new = np.average(era.annual_rainfall_mm[eligible], weights=weights)
            # Geometric blend of local bias correction and the local climate.
            # Keep the location's own wet/dry contrast and avoid division by zero.
            corrected = (rain[i]+20) * ((new+20)/(old+20))**.85
            estimate = corrected**.7 * (new+20)**.3
            strength = total/(total+12)
            value = max(0., (rain[i]+20)**(1-strength) * estimate**strength - 20)
            if not np.isfinite(value):
                raise ValueError(name)
            writer.writerow([name, height[i], sea[i], relief[i], effective, rain[i], value])
            estimates[i] = dict(lat=world.lat_deg[i], winter=winter[i], summer=summer[i], rain=value)
    aux = _lookalikes_standalone(estimates)
    with (DEST / "coast-sites.csv").open("w") as f:
        for i, v in aux.items():
            print(i, estimates[i]["rain"], v["aridity_moisture"], v["continentality"], v["monsoon_strength"], sep=",", file=f)


if __name__ == "__main__":
    main()
