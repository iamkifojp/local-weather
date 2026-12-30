# SPDX-License-Identifier: GPL-3.0-or-later
"""Draw terrain sites independently of wind. Append city-format records to a private copy."""
import csv
import struct
from pathlib import Path
import numpy as np
from .earth_6c1 import EARTH_BIN, _lookalikes_standalone, load_earth_era5, _interp_periodic
from .run_6c1 import _terrain_groups
from .terrain_1t3 import neighbours, unit

OUT = Path(".local/atmosphere/6c2")


def main():
    OUT.mkdir(exist_ok=True)
    w = load_earth_era5()
    xyz = unit(w.lat_deg, w.lon_deg)
    near = neighbours(xyz)
    groups = _terrain_groups(w.is_land, w.hilliness, near)
    coast = w.is_land & (w.is_ocean[near] & (near >= 0)).any(1)
    study = (w.lat_deg > -60) & (w.lat_deg < 70)
    groups["open"] &= ~coast
    groups["coast"] = coast
    rng = np.random.default_rng(602)
    era = np.load(".local/atmosphere/4b/hourly.npz")
    speed = era["speed"].mean((0, 1), dtype=float)
    with (OUT / "sample.csv").open("w") as f:
        writer = csv.writer(f)
        writer.writerow(["group", "tile", "era"])
        ids = set()
        for group in ["mountain edge", "hill edge", "open", "coast", "mountainous"]:
            chosen = rng.choice(np.flatnonzero(study & groups[group]), 64, replace=False)
            values = _interp_periodic(speed, era["lat"], era["lon"], w.lat_deg[chosen], w.lon_deg[chosen])
            writer.writerows((group, i, x) for i, x in zip(chosen, values))
            ids.update(chosen)
    aux = _lookalikes_standalone({i: dict(lat=w.lat_deg[i], winter=w.winter_temp_c[i],
        summer=w.summer_temp_c[i], rain=w.annual_rainfall_mm[i]) for i in sorted(ids)})
    with (OUT / "sample.bin").open("wb") as f:
        f.write(EARTH_BIN.read_bytes())
        for i, data in aux.items():
            seen = {i}
            ring = {i}
            rows = []
            for step in (1, 2, 3):
                ring = {j for k in ring for j in near[k] if j >= 0} - seen
                seen.update(ring)
                rows.extend((j, step, w.hilliness[j]) for j in sorted(ring))
            f.write(struct.pack("<ii4di", i, w.hilliness[i], w.annual_rainfall_mm[i],
                data["aridity_moisture"], data["continentality"], data["monsoon_strength"], len(rows)))
            for row in rows:
                f.write(struct.pack("<iii", *row))


if __name__ == "__main__":
    main()
