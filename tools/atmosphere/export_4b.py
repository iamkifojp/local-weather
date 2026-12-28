# SPDX-License-Identifier: GPL-3.0-or-later
"""Python reference for the C# local wind at the 52 places of 4A. See docs/atmosphere/4b-local-winds.md.

Earth cities use Real Earth's hills. The development exports hold no hilliness, so theirs is drawn at random from
all five classes. That checks the arithmetic, not whether the wind is right.
"""
import struct
import xml.etree.ElementTree as ET

import numpy as np

from . import local_4b as rule, run_1t as t, terrain_1t3 as terrain
from .export_4a import OUT, save
from .readers.real_earth import DEFAULT_PRESET, _decode

HOURS = np.arange(4320)


def read(path):
    data, at, out = path.read_bytes(), 0, {}
    while at < len(data):
        n, = struct.unpack_from("<i", data, at)
        name = data[at + 4:at + 4 + n].decode()
        count, = struct.unpack_from("<i", data, at + 4 + n)
        out[name] = np.frombuffer(data, "<f8", count, at + 8 + n)
        at += 8 + n + 8 * count
    return out


def export(world, tiles, hill):
    lon, lat, land, height, winter, summer = tiles
    points = terrain.unit(lat, lon)
    near = terrain.neighbours(points)
    for path in sorted(OUT.glob(f"site-{world}-*.bin")):
        name = path.stem[5:]
        if world == "11-dev" and name.startswith("11-dev-earth"):
            continue
        site = read(path)
        p = site["place"].copy()
        gap = (terrain.unit(p[1:2], p[:1]) * points).sum(1)
        i = int(np.where(land, gap, -1).argmax())
        # The rule needs the colony on its tile's centre, as in the game. Its temperatures stay the site's.
        p[:3] = lon[i], lat[i], height[i]
        ids, ring = rule.rings(near, np.array([i]))
        east, north = rule.bearings(points, lat, lon, np.array([i]), ids)
        there = ids >= 0
        ground = rule.Ground(height[[i]], hill[[i]], height[ids], hill[ids], ~land[ids] & there, ring, there, east, north, p[4:5] < 0)
        ms, come, cover = site["hour.wind_ms"], np.radians(site["hour.wind_from"]), site["hour.cover"]
        still = np.isnan(come)
        u, v = np.where(still, 0, -np.sin(come) * ms), np.where(still, 0, -np.cos(come) * ms)
        w = rule.RING[ring] * (~land[ids] & there)
        wet = max(w.sum(), 1e-12)
        warm = .5 + .5 * np.cos(2 * np.pi * (HOURS / 24 - 20) / 60) * np.sign(p[1])
        sea = (winter[ids] * w).sum() / wet * (1 - warm) + (summer[ids] * w).sum() / wet * warm
        a, b = np.zeros((2, len(HOURS)))
        for h in HOURS:
            x, y = ground.terrain(u[h:h + 1], v[h:h + 1], rule.REVISED)
            e, n = ground.breeze(ms[h:h + 1], (h + p[0] / 15) % 24, rule.noon_sun(p[1:2], h / 24), cover[h], site["hour.baseline_c"][h] + 5 - sea[h], rule.REVISED)
            a[h], b[h] = (x + e)[0], (y + n)[0]
        size = np.hypot(a, b)
        k = ids[0][there[0]]
        save(f"local-{name}", {"place": p, "hills": hill[[i]], "near": np.c_[lon[k], lat[k], height[k], hill[k], ~land[k], winter[k], summer[k], ring[0][there[0]] + 1],
                               "local.ms": size, "local.from": np.where(size < .05, np.nan, np.degrees(np.arctan2(-a, -b)) % 360)})
        print(name, "hills", hill[i], "tiles", len(k), "region %.2f local %.2f m/s" % (ms.mean(), size.mean()))


def main():
    for world in ("11-dev", "11-dev-earth30", "11-dev-earth40"):
        x = read(OUT / f"{world}.bin")
        get = lambda k: x[f"tile.{k}"]
        land = get("is_land") > 0
        export(world, (get("lon_deg"), get("lat_deg"), land, get("elevation_m"), get("winter_temp_c"), get("summer_temp_c")),
               np.where(land, np.random.default_rng(4).integers(1, 6, len(land)), 1))
    e, _, _ = t.p.load_verified_1b_cache()
    hill = _decode(ET.parse(DEFAULT_PRESET / "TerrainData.xml").getroot(), "tileHilliness", "u1").astype(int)
    export("earth", (e.lon_deg, e.lat_deg, e.is_land, e.elevation_m, e.winter_temp_c, e.summer_temp_c), hill)


if __name__ == "__main__":
    main()
