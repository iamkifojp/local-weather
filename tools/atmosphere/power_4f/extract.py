# SPDX-License-Identifier: GPL-3.0-or-later
"""Recover 4F-1's world fields from the game save and the same full-size grid geometry."""
import base64
from pathlib import Path
import struct
import xml.etree.ElementTree as ET
import zlib

import numpy as np

root = Path(".local/atmosphere")
folder = root / "4f"
save = ET.parse(max((folder / "v12/Saves").glob("Autosave-*.rws"), key=lambda p:p.stat().st_mtime))
site = 27296
grid = {}
with (root / "4a/profile/LocalWind/world.bin").open("rb") as f:
    while raw := f.read(4):
        key = f.read(struct.unpack("<i", raw)[0]).decode()
        grid[key] = np.fromfile(f, "<f8", struct.unpack("<i", f.read(4))[0])


def layer(key, dtype="<f2"):
    packed = base64.b64decode(save.find(".//" + key + "Deflate").text)
    return np.frombuffer(zlib.decompress(packed, -15), dtype)


x, y = grid["tile.lon_deg"], grid["tile.lat_deg"]
elevation = layer("tileElevation", "<u2").astype(float) - 8192
hill = layer("tileHilliness", "u1")
biomes = layer("tileBiome", "<u2")
with Path(".local/11g-typhoon/full-local-weather-11-dev.tsv").open() as f:
    seed = int(next(f).split()[2])
    for _ in range(3):
        next(f)
    kind = np.array([line.split("\t")[4] for line in f])
# Recover the save's short hashes for aquatic biomes from the matching export.
aquatic = np.unique(biomes[kind != "L"])
ocean = np.unique(biomes[kind == "O"])
land = ~np.isin(biomes, aquatic)
sea = np.isin(biomes, ocean)
print(seed, len(aquatic), len(ocean), land.sum(), sea.sum())
assert len(aquatic) == 3 and len(ocean) == 1 and np.array_equal(land, kind == "L")
lon, lat = np.radians(x), np.radians(y)
xyz = np.column_stack((np.cos(lon)*np.cos(lat), np.sin(lon)*np.cos(lat), np.sin(lat)))
candidates = np.where(xyz @ xyz[site] > np.cos(np.radians(2)))[0]
with (folder / "climate.bin").open("wb") as f:
    f.write(struct.pack("<iii", len(x), seed, site))
    for a in (x, y, elevation, layer("winterMinimumTemperature"), layer("summerMaximumTemperature"),
              land, sea, layer("stormTrackNorth"), layer("stormTrackSouth")):
        a.astype("<f8").tofile(f)
    f.write(struct.pack("<5d", layer("tileRainfall", "<u2")[site], layer("aridityIndex")[site],
                        layer("continentality")[site], layer("monsoonStrength")[site], hill[site]))
    seen = {site}
    edge = [site]
    for step in (1,2,3):
        ring = []
        for i in edge:
            adjacent = candidates[xyz[candidates] @ xyz[i] > np.cos(np.radians(.4))]
            for j in adjacent:
                if j not in seen:
                    seen.add(j)
                    ring.append(j)
                    f.write(struct.pack("<iii", j, step, hill[j]))
        edge = ring
        print(step, len(ring), x[ring][:3], y[ring][:3])
