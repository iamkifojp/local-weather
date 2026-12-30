# SPDX-License-Identifier: GPL-3.0-or-later
"""Prepare and score saved Planetsmith worlds with the settings chosen on Earth."""
import struct
import sys
from collections import defaultdict
from concurrent.futures import ProcessPoolExecutor

import numpy as np

from ...readers.planetsmith_tsv import read_planetsmith_tsv
from .ocean import measure_file
from .score import OUT, ROOT, read
from .taper import save, smooth, trial

DEST = OUT / "planets"
DEFAULTS = ("11-dev", "parity-beta")
VARIANTS = ("11-dev-earth30", "11-dev-earth40", "parity-beta-earth30", "parity-beta-earth40", "parity-beta-earth40-warm4")
SAMPLE = 600
HOUR, YEAR = 2500, 60*24*2500


def tiles(path):
    with path.open("rb") as f:
        n, _ = struct.unpack("<ii", f.read(8))
        names = ("lon", "lat", "land", "ocean", "elevation", "winter", "summer")
        return {k: np.fromfile(f, "<f8", n) for k in names}


def warm_band(lat):
    return smooth((lat-10)/10)*(1-smooth((lat-27)/10))


def earth_ocean():
    """Repeat Ocean("shelf-partial", 27) in Program.cs."""
    raw = tiles(ROOT / "real.bin")
    land = np.fromfile(OUT / "regional.bin", "<f8")
    cold, warm = land[:len(land)//2], land[len(land)//2:]
    sea, lat = raw["ocean"] > 0, abs(raw["lat"])
    mid = (cold+warm)/2 + 1.5*warm_band(lat)
    half = (.25*(raw["summer"]-raw["winter"]) + .75*(warm-cold))/2
    return raw, np.where(sea, mid-half, cold), np.where(sea, mid+half, warm)


def season_ratio():
    raw, cold, warm = earth_ocean()
    sea, lat = raw["ocean"] > 0, abs(raw["lat"])
    row = lat[sea].astype(int)
    def by_row(x):
        return np.bincount(row, x[sea], 90)/np.maximum(np.bincount(row, minlength=90), 1)
    known = np.bincount(row, minlength=90) > 0
    ratio = by_row(warm-cold)/np.maximum(by_row(raw["summer"]-raw["winter"]), 1e-9)
    return np.arange(90)[known]+.5, ratio[known]


def pick(lon, lat, usable):
    ids = np.flatnonzero(usable & (abs(lat) <= 60))
    return np.sort(np.random.default_rng(20261231).choice(ids, SAMPLE, replace=False))


def neighbours(xyz, i):
    """Three rings by the 0.4° rule of earth_6c1.py on the same tile grid."""
    close = np.flatnonzero(xyz @ xyz[i] > np.cos(np.radians(2)))
    seen, edge, found = {i}, [i], []
    for step in (1, 2, 3):
        ring = []
        for k in edge:
            for j in close[xyz[close] @ xyz[k] > np.cos(np.radians(.4))]:
                if int(j) not in seen:
                    seen.add(int(j))
                    ring.append(int(j))
                    found.append((step, int(j)))
        edge = ring
    return found


def write_sites(name, rows):
    with (DEST / f"{name}-sites.csv").open("w") as f:
        print("tile,rain,damp,inland,monsoon,hill,near", file=f)
        for r in rows:
            print(*r, sep=",", file=f)


def prepare(name):
    at, ratio = season_ratio()
    world, _ = read_planetsmith_tsv(f".local/11g-typhoon/full-local-weather-{name}.tsv")
    lat, cold, warm = abs(world.lat_deg), world.winter_temp_c, world.summer_temp_c
    mid = (cold+warm)/2 + 1.5*warm_band(lat)
    half = (warm-cold)/2*np.interp(lat, at, ratio)
    winter, summer = np.where(world.is_ocean, mid-half, cold), np.where(world.is_ocean, mid+half, warm)
    with (DEST / f"{name}.bin").open("wb") as f:
        f.write(struct.pack("<ii", world.tile_count, world.seed))
        for v in (world.lon_deg, world.lat_deg, world.is_land, world.is_ocean, world.elevation_m, cold, warm,
                  world.storm_track_north, world.storm_track_south, winter, summer):
            np.asarray(v, "<f8").tofile(f)
    if name == "parity-beta":
        write_sites(name, [(i, "", "", "", "", "", "") for i in pick(world.lon_deg, world.lat_deg, world.is_land)])
    if name == "11-dev":
        extra = np.genfromtxt(".local/atmosphere/2b/11-dev.tsv", delimiter="\t", names=True)
        for a, b in (("lon", world.lon_deg), ("lat", world.lat_deg), ("elev", world.elevation_m)):
            np.testing.assert_allclose(extra[a], b, atol=.0011 if a != "elev" else 1)
        x, y = np.radians(world.lon_deg), np.radians(world.lat_deg)
        xyz = np.column_stack((np.cos(x)*np.cos(y), np.sin(x)*np.cos(y), np.sin(y)))
        hill = extra["hill"].astype(int)
        rows = []
        for i in pick(world.lon_deg, world.lat_deg, world.is_land & (hill < 5)):
            near = ";".join(f"{s}:{j}:{hill[j]}" for s, j in neighbours(xyz, i))
            rows.append((i, extra["rain_mm"][i], world.aridity_moisture[i], world.continentality[i], extra["monsoon"][i], hill[i], near))
        write_sites(name, rows)


def prepare_all():
    DEST.mkdir(exist_ok=True)
    raw = tiles(ROOT / "real.bin")
    write_sites("earth", [(i, "", "", "", "", "", "") for i in pick(raw["lon"], raw["lat"], raw["land"] > 0)])
    with ProcessPoolExecutor(4) as pool:
        list(pool.map(prepare, DEFAULTS+VARIANTS))


def track_scores(name):
    path = DEST / f"{name}-tracks.csv"
    m = measure_file(path)
    paths = defaultdict(list)
    for r in read(path):
        paths[r["id"]].append((int(r["tick"]), float(r["lon"]), float(r["lat"])))
    counts = np.bincount([p[0][0]//YEAR for p in paths.values()], minlength=80)
    if len(counts) != 80:
        raise ValueError(f"{name}: {len(counts)} years")
    long = [(p[0], p[8]) for p in paths.values() if len(p) > 8]
    if any(b[0]-a[0] != 48*HOUR for a, b in long):
        raise ValueError("Expected six-hour fixes")
    x0, y0, x1, y1 = np.radians([[a[1], a[2], b[1], b[2]] for a, b in long]).T
    dx = np.angle(np.exp(1j*(x1-x0)))
    east = np.sin(dx)*np.cos(y1)
    pole = np.sign(y0)*(np.cos(y0)*np.sin(y1)-np.sin(y0)*np.cos(y1)*np.cos(dx))
    size = np.hypot(east, pole)
    a = tiles(ROOT / "real.bin" if name == "earth" else DEST / f"{name.removesuffix('-season')}.bin")
    lat = abs(a["lat"])
    area = 510.1*np.mean((a["ocean"] > 0) & (lat >= 8) & (lat < 30))    # million km², equal-area tiles
    births = counts.mean()
    return dict(world=name, births_yr=births, fewest=counts.min(), most=counts.max(),
                first20=int(counts[:20].sum()), ocean_mkm2=area, births_per_mkm2=births/area,
                direction_length=np.hypot((east/size).mean(), (pole/size).mean()), west48=100*np.mean(east < 0),
                alive120=m["alive120"], past30=m["past30"], peak_med=m["peak_med"], peak_max=m["peak_max"],
                speed_med=m["speed_med"], travel_max=m["travel_max"], landfall=m["landfall"],
                crossings=m["crossings"], spacing=m["spacing_viol"],
                safe=bool(m["safe"] and m["spacing_viol"] == 0)), counts


def score():
    (DEST / "scores").mkdir(exist_ok=True)
    fade = np.loadtxt(DEST / "earth-darwin.csv")
    _, (_, _, checked) = trial("572593", validate=True)
    np.testing.assert_allclose(fade, checked, atol=1e-6)
    names = ("earth",) + tuple(n+s for n in DEFAULTS for s in ("", "-season")) + VARIANTS
    with ProcessPoolExecutor(5) as pool:
        results = list(pool.map(track_scores, names))
    rows = [r for r, _ in results]
    known = {"11-dev": 1001, "parity-beta": 925}
    by = {r["world"]: r for r in rows}
    for name in DEFAULTS:
        if by[name]["first20"] != known[name]:
            raise ValueError(f"{name}: {by[name]['first20']} storms, expected {known[name]}")
    earth20 = len({r["id"] for r in read(OUT / "bands/27-0.csv")})
    if by["earth"]["first20"] != earth20:
        raise ValueError("Earth catalogue changed")
    save("tracks.csv", rows, DEST / "scores")
    save("years.csv", [dict(year=y, **{n: int(c[y]) for n, (_, c) in zip(names, results)}) for y in range(80)], DEST / "scores")

    winds = {n: np.genfromtxt(DEST / f"{n}-winds.csv", delimiter=",", names=True) for n in ("earth",)+DEFAULTS}
    calm = np.percentile(winds["earth"]["after_mean"], 25)
    volatile = np.percentile(winds["earth"]["after_p95"], 75)
    print("Calm at or below", calm, "Volatile at or above", volatile)
    groups, places = [], []
    for n, w in winds.items():
        lat = abs(w["lat"])
        for zone, ix in (("all", lat < 91), ("0-15", lat < 15), ("15-30", (lat >= 15)&(lat < 30)),
                         ("30-45", (lat >= 30)&(lat < 45)), ("45-60", lat >= 45)):
            v = w[ix]
            q = lambda k: np.percentile(v[k], [10, 50, 90])
            groups.append(dict(world=n, zone=zone, sites=len(v), calm_pct=100*np.mean(v["after_mean"] <= calm),
                               volatile_pct=100*np.mean(v["after_p95"] >= volatile),
                               **{f"mean_p{p}": x for p, x in zip((10,50,90), q("after_mean"))},
                               **{f"p95_p{p}": x for p, x in zip((10,50,90), q("after_p95"))},
                               gale_sites_pct=100*np.mean(v["gale_hours"] > 0), most_gale_hours=v["gale_hours"].max(),
                               mean_change=np.mean(v["after_mean"]-v["before_mean"]), p95_change=np.mean(v["after_p95"]-v["before_p95"])))
    dev = winds["11-dev"]
    for label, ix in (("all", dev["hill"] > 0), ("flat", dev["hill"] == 1), ("small hills", dev["hill"] == 2),
                      ("large hills", dev["hill"] == 3), ("mountains", dev["hill"] == 4)):
        v = dev[ix]
        places.append(dict(ground=label, sites=len(v), **{f"mean_p{p}": np.percentile(v["local_mean"], p) for p in (10,50,90)},
                           **{f"p95_p{p}": np.percentile(v["local_p95"], p) for p in (10,50,90)}, calm_hours_pct=v["local_calm"].mean()))
    # Report only, added after the gates were scored. Earth's regional limits applied to local wind.
    near = {int(r["tile"]): [int(x.split(":")[2]) for x in r["near"].split(";") if x.startswith("1:")]
            for r in read(DEST / "11-dev-sites.csv")}
    beside = np.array([any(h >= 4 for h in near[int(t)]) for t in dev["tile"]])
    low = dev["hill"] <= 2
    edges = []
    for label, ix in (("all", dev["hill"] > 0), ("flat or small hills beside mountains", low & beside),
                      ("flat or small hills elsewhere", low & ~beside), ("large hills", dev["hill"] == 3),
                      ("mountains", dev["hill"] == 4)):
        v = dev[ix]
        edges.append(dict(ground=label, sites=len(v), calm_pct=100*np.mean(v["local_mean"] <= calm),
                          volatile_pct=100*np.mean(v["local_p95"] >= volatile), mean_ms=np.median(v["local_mean"]),
                          p95_ms=np.median(v["local_p95"]), gale_sites_pct=100*np.mean(v["gale_hours"] > 0)))
    save("edges.csv", edges, DEST / "scores")
    # Shared fraction of track density on a 10° grid. 1 means the same map, 0 means no shared cells.
    maps = {}
    for n in ("earth",)+DEFAULTS:
        fixes = np.loadtxt(DEST / f"{n}-tracks.csv", delimiter=",", skiprows=1, usecols=(1, 2, 3))
        for half in (0, 1):
            f = fixes[(fixes[:, 0]//YEAR//40).clip(0, 1) == half]
            h = np.histogram2d(f[:, 1], f[:, 2], [np.linspace(-180, 180, 37), np.linspace(-90, 90, 19)])[0]
            maps[n, half] = h/h.sum()
    pairs = [(a, 0, a, 1) for a in ("earth",)+DEFAULTS]+[(a, 0, b, 0) for a, b in (DEFAULTS, ("earth", "11-dev"), ("earth", "parity-beta"))]
    save("overlap.csv", [dict(first=a, first_years="0-39" if i == 0 else "40-79", second=b, second_years="0-39" if j == 0 else "40-79",
                              shared=np.minimum(maps[a, i], maps[b, j]).sum()) for a, i, b, j in pairs], DEST / "scores")
    save("places.csv", groups, DEST / "scores")
    save("local.csv", places, DEST / "scores")
    whole = {g["world"]: g for g in groups if g["zone"] == "all"}
    gates = []
    for n in DEFAULTS:
        ratio = by[n]["births_per_mkm2"]/by["earth"]["births_per_mkm2"]
        gates.append(dict(world=n, safe=by[n]["safe"], paths_differ=bool(by[n]["direction_length"] <= by["earth"]["direction_length"]),
                          calm=bool(whole[n]["calm_pct"] >= 10), volatile=bool(whole[n]["volatile_pct"] >= 10),
                          birth_density_ratio=ratio, keep_rate=bool(2/3 <= ratio <= 1.5)))
    save("gates.csv", gates, DEST / "scores")
    most = max(by[n]["most"] for n in ("earth",)+DEFAULTS)
    print("Largest year", most, "proposed cap", int(np.ceil(most*1.1/10)*10))


if __name__ == "__main__":
    prepare_all() if "prepare" in sys.argv else score()
