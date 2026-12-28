# SPDX-License-Identifier: GPL-3.0-or-later
"""4B-1. Scores nine local wind rules on Earth once. See docs/atmosphere/4b-local-winds.md for the registered marks."""
import json
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

import numpy as np

from . import local_4b as rule, places_4b as places, run_1t as t, terrain_1t3 as terrain
from .local_4b import Option
from .readers.real_earth import DEFAULT_PRESET, _decode
from .run_1m import _write_csv
from .run_1t3 import DAYS, groups

p = t.p
OUT = Path(".local/atmosphere/4b")
COVER = .5
HOURS = np.array([0, 6, 12, 18])
TURN = np.arange(12) * np.pi / 6


def angle(a, b, least_a=.3, least_b=1.):
    """Degrees between two winds, blank where either is too light."""
    ok = (np.hypot(*a) >= least_a) & (np.hypot(*b) >= least_b)
    return np.where(ok, np.degrees(np.abs(np.arctan2(a[0] * b[1] - a[1] * b[0], a[0] * b[0] + a[1] * b[1]))), np.nan)


def load():
    world, _, hashes = p.load_verified_1b_cache()
    lat, lon, land = world.lat_deg, world.lon_deg, world.is_land
    hill = _decode(ET.parse(DEFAULT_PRESET / "TerrainData.xml").getroot(), "tileHilliness", "u1").astype(int)
    points = terrain.unit(lat, lon)
    near, broad = terrain.neighbours(points), terrain.Broad(lat, lon)
    kind = groups(land, hill, near)
    study = land & (lat > -60) & (lat < 70)
    coast = land & (world.is_ocean[near] & (near >= 0)).any(1)
    tiles = np.where(study & (kind["mountain edge"] | kind["hill edge"] | kind["open"] | coast))[0]
    ids, ring = rule.rings(near, tiles)
    there = ids >= 0
    east, north = rule.bearings(points, lat, lon, tiles, ids)
    ground = rule.Ground(world.elevation_m[tiles], hill[tiles], world.elevation_m[ids], hill[ids], ~land[ids] & there,
                         ring, there, east, north, world.summer_temp_c[tiles] < 0)
    era = np.load(OUT / "hourly.npz")
    if p.compute_sha256(OUT / "hourly.npz") != json.loads((OUT / "reference.json").read_text())["output_sha256"]:
        raise ValueError("hourly.npz changed")
    at = lambda name, k, h: p.interpolate(era[name][k, h].astype(float), era["lat"], era["lon"], lat, lon)
    era = {n: era[n] for n in era.files}
    whole = {n: np.array([[at(n, k, h) for h in range(4)] for k in range(4)]) for n in ("u", "v", "speed")}
    region = {n: np.array([broad(x) for x in v.mean(1)])[:, tiles] for n, v in whole.items()}
    truth = {n: v[:, :, tiles] for n, v in whole.items()}
    warm = [.5 + .5 * np.cos(2 * np.pi * (d - 20) / 60) * np.sign(lat) for d in DAYS]
    season = np.array([world.winter_temp_c * (1 - x) + world.summer_temp_c * x for x in warm])
    w = rule.RING[ring] * (~land[ids] & there)
    sea = np.array([(s[ids] * w).sum(1) / np.maximum(w.sum(1), 1e-12) for s in season])
    west = (lon < 60) & ((lat >= 13) | (lon > -30))
    slope = terrain.geometry(lat, lon, land, world.elevation_m, near, points, broad)
    uphill = region["u"] * slope["nx"][tiles] + region["v"] * slope["ny"][tiles]
    size = np.hypot(region["u"], region["v"])
    return dict(ground=ground, truth=truth, region=region, lat=lat[tiles], lon=lon[tiles], tiles=tiles,
                warmer=season[:, tiles] + 5 - sea, west=west[tiles], height=world.elevation_m[tiles],
                inland=broad(land.astype(float))[tiles] > .95,
                windward=uphill > .5 * size, lee=uphill < -.5 * size, hashes=hashes,
                groups=dict(edge=kind["mountain edge"][tiles], hill=kind["hill edge"][tiles],
                            open=(kind["open"] & ~coast)[tiles], coast=coast[tiles]))


def factors(d, o):
    n = len(d["lat"])
    return np.array([np.hypot(*d["ground"].terrain(np.full(n, np.cos(a)), np.full(n, np.sin(a)), o)) for a in TURN])


def predict(d, o):
    """Seasonal wind, its change from night to day, and average speed. The region has no daily rhythm, as in the game."""
    g, r = d["ground"], d["region"]
    mean = factors(d, o).mean(0)
    hour = (HOURS[:, None] + d["lon"] / 15) % 24
    out = dict(wind=[], change=[], speed=[])
    day = np.abs((hour - 15 + 12) % 24 - 12).argmin(0)
    pick = lambda x: np.take_along_axis(x, day[None], 0)[0] - np.take_along_axis(x, (day[None] + 2) % 4, 0)[0]
    for k in range(4):
        u, v = g.terrain(r["u"][k], r["v"][k], o)
        blow = np.array([g.breeze(r["speed"][k], h, rule.noon_sun(d["lat"], DAYS[k]), COVER, d["warmer"][k], o) for h in hour])
        size = np.hypot(r["u"][k], r["v"][k])
        steady = np.clip(size / np.maximum(r["speed"][k], 1e-9), 0, 1)
        factor = steady * np.hypot(u, v) / np.maximum(size, 1e-9) + (1 - steady) * mean
        out["wind"].append((u + blow[:, 0].mean(0), v + blow[:, 1].mean(0)))
        out["change"].append((pick(blow[:, 0]), pick(blow[:, 1])))
        out["speed"].append(np.hypot(r["speed"][k] * factor, np.hypot(blow[:, 0], blow[:, 1])).mean(0))
    return {k: np.array(v) for k, v in out.items()}, day


def score(d, o, half):
    """All registered Earth numbers for one rule on one half. Direction uses samples where every wind is strong enough."""
    new, day = predict(d, o)
    tr, r, g = d["truth"], d["region"], d["groups"]
    pick = lambda x: np.array([np.take_along_axis(y, day[None], 0)[0] - np.take_along_axis(y, (day[None] + 2) % 4, 0)[0] for y in x])
    change = np.array([pick(tr["u"]), pick(tr["v"])])
    mean = np.array([tr["u"].mean(1), tr["v"].mean(1)])
    old_angle, new_angle = angle((r["u"], r["v"]), mean), angle(new["wind"].transpose(1, 0, 2), mean)
    both = np.isfinite(old_angle) & np.isfinite(new_angle)
    row = {}
    low = d["height"] < 1500
    for name, m in dict(edge=g["edge"], lee=g["edge"] & d["lee"], windward=g["edge"] & d["windward"], low=g["edge"] & low,
                        edge_inland=g["edge"] & d["inland"], hill=g["hill"], open=g["open"], coast=g["coast"]).items():
        m = np.broadcast_to(m & half, both.shape) & both
        row[f"dir_{name}_n"], row[f"dir_{name}_old"], row[f"dir_{name}"] = int(m.sum()), np.median(old_angle[m]), np.median(new_angle[m])
    swing = angle(new["change"].transpose(1, 0, 2), change, .3, .5)
    strong = np.hypot(*change) >= .5
    off = np.hypot(*(new["change"].transpose(1, 0, 2) - change))
    for name in ("edge", "coast"):
        m = np.broadcast_to(g[name] & half, strong.shape)
        ok = m & np.isfinite(swing)
        row[f"swing_{name}_n"], row[f"swing_{name}_share"] = int(ok.sum()), ok.sum() / (m & strong).sum()
        row[f"swing_{name}"] = np.median(swing[ok]) if ok.any() else None
        row[f"swing_{name}_rms"], row[f"swing_{name}_still"] = np.sqrt((off[m]**2).mean()), np.sqrt((np.hypot(*change)[m]**2).mean())
        row[f"swing_{name}_size"] = np.median(np.hypot(*new["change"].transpose(1, 0, 2))[m]) / np.median(np.hypot(*change)[m])
    speed = tr["speed"].mean(1)
    for name, m in dict(edge=g["edge"], edge_inland=g["edge"] & d["inland"], hill=g["hill"], open=g["open"], coast=g["coast"]).items():
        m = m & half
        row[f"speed_{name}_true"], row[f"speed_{name}_region"], row[f"speed_{name}_new"] = (x[:, m].mean() for x in (speed, r["speed"], new["speed"]))
        row[f"speed_{name}_old"], row[f"speed_{name}"] = np.abs(r["speed"] - speed)[:, m].mean(), np.abs(new["speed"] - speed)[:, m].mean()
    return row


def contrast(d, o):
    f = factors(d, o)[:, d["groups"]["edge"]]
    v = dict(mean=f.mean(), half=np.median(f.max(0) / f.min(0)), windier=(f.mean(0) > 1).mean())
    return v, dict(mean=.85 <= v["mean"] <= 1.05, half=v["half"] >= 1.5, windier=v["windier"] >= .1)


def marks(row):
    return dict(edge=row["dir_edge"] < row["dir_edge_old"], lee=row["dir_lee"] < row["dir_lee_old"],
                windward=row["dir_windward"] <= row["dir_windward_old"] + 1, below_1500=row["dir_low"] <= row["dir_low_old"],
                swing_coast=row["swing_coast"] is not None and row["swing_coast"] < 60,
                swing_edge=row["swing_edge"] is not None and row["swing_edge"] < 60, speed=row["speed_edge"] < row["speed_edge_old"])


def choose(d, half, rows):
    """Terrain first, on direction and speed together. Then the breeze, on the day-to-night change."""
    first = []
    for s in rule.SHELTER:
        for a in rule.TURNING:
            o = Option(f"s{s:.2f}_t{a:.1f}", s, a, 0.)
            r = rows(o, half)
            fits = all(contrast(d, o)[1].values()) and r["dir_windward"] <= r["dir_windward_old"] + 1
            first.append((not fits, r["dir_edge"] / r["dir_edge_old"] + r["speed_edge"] / r["speed_edge_old"], o))
    if all(x[0] for x in first):
        return None
    best = min(first, key=lambda x: x[:2])[2]
    second = []
    for b in rule.BREEZE:
        o = Option(f"{best.name}_b{b:.1f}", best.shelter, best.turning, b)
        r = rows(o, half)
        second.append((sum(r[f"swing_{n}_rms"] / r[f"swing_{n}_still"] for n in ("edge", "coast")), o))
    return min(second, key=lambda x: x[0])[1]


def main():
    if (OUT / "results.json").exists():
        raise FileExistsError(OUT / "results.json")
    d = load()
    halves = dict(west=d["west"], east=~d["west"], all=np.ones(len(d["west"]), bool))
    table = {}

    def rows(o, half):
        if (o, half) not in table:
            table[o, half] = score(d, o, halves[half])
        return table[o, half]

    result = dict(tiles={k: int(v.sum()) for k, v in d["groups"].items()}, choices={}, contrast={}, places={})
    for name, fit, tests in (("west_to_east", "west", ["east"]), ("east_to_west", "east", ["west"]), ("both", "all", ["west", "east"])):
        o = choose(d, fit, rows)
        if o is None:
            result["choices"][name] = None
            continue
        ok = {h: marks(rows(o, h)) for h in tests}
        result["choices"][name] = dict(rule=o.name, marks=ok, passed=all(all(x.values()) for x in ok.values()))
        values, good = contrast(d, o)
        result["contrast"][o.name] = dict(values=values, marks=good)
        values, good = places.checks(o)
        result["places"][o.name] = dict(values=values, marks=good)
        print(name, json.dumps(result["choices"][name], default=bool))
    _write_csv(OUT / "scores.csv", [dict(rule=o.name, half=h, **r) for (o, h), r in table.items()])
    plain = lambda x: bool(x) if isinstance(x, np.bool_) else float(x)
    (OUT / "results.json").write_text(json.dumps(result, indent=2, default=plain) + "\n")
    here = Path(__file__).parent
    (OUT / "manifest.json").write_text(json.dumps(dict(
        command="python3 -B -m tools.atmosphere.run_4b", numpy=np.__version__, inputs=d["hashes"],
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        reference=p.compute_sha256(OUT / "hourly.npz"),
        code={n: p.compute_sha256(here / n) for n in ("local_4b.py", "places_4b.py", "run_4b.py", "readers/era5_4b.py")},
        outputs={n: p.compute_sha256(OUT / n) for n in ("scores.csv", "results.json")}), indent=2, default=str) + "\n")


if __name__ == "__main__":
    main()
