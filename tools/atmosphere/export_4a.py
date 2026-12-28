# SPDX-License-Identifier: GPL-3.0-or-later
"""Python reference values for the C# version of the weather. See docs/atmosphere/4a-runtime.md.

winds   grid, frozen winds and sea temperatures of three development worlds and Earth, plus random draws
sites   highs, lows, fronts and three years of hourly weather at 27 colonies, the Beijing twin and 24 cities
storms  the corrected Earth's tiles, storm fields and birth chances, the 20 saved C2b years, and C2a/C3 rain at 33 places
tables  the generator's normal-draw tables, copied from the installed numpy into C#
"""
from concurrent.futures import ProcessPoolExecutor
import hashlib
import json
from pathlib import Path
import struct
import sys
from types import SimpleNamespace

import numpy as np

from . import cities_2c, run_2b as r, sky_2c, systems_2a as f, trace_2b as trace, weather_2b as w

OUT = Path(".local/atmosphere/4a")
GRID = ("land_frac ocean_frac elev_mean_m land_elev_m elev_std_m t_sl_winter t_sl_summer t_sl_land_winter "
        "t_sl_land_summer t_sl_water_winter t_sl_water_summer belt_lat_grid").split()
FIELDS = "p_sfc p_low p_upp t_sl u_sfc v_sfc u_low v_low u_upp v_upp r_sfc r_low r_upp".split()


def save(name, arrays):
    """Named blocks of doubles: name length, name, count, values."""
    OUT.mkdir(parents=True, exist_ok=True)
    with open(OUT/f"{name}.bin", "wb") as f:
        for k, v in arrays.items():
            v = np.asarray(v, dtype="<f8").ravel()
            f.write(struct.pack("<i", len(k))+k.encode()+struct.pack("<i", v.size)+v.tobytes())


def grid_arrays(grid):
    return {f"grid.{k}": getattr(grid, k) for k in GRID}


def wind_arrays(grid, seed):
    bg, seas = trace.prepare(grid, seed)
    return {**{f"out.{k}": getattr(bg, f"_{k}") for k in FIELDS}, "out.seas": seas}


def winds():
    for path in r.DEV:
        world = r.e.p.read_planetsmith_tsv(path)[0]
        grid = r.e.p.prepare_grid(world, r.e.CFG)
        name = world.world_id.removeprefix("full-local-weather-")
        tiles = {f"tile.{k}": getattr(world, k) for k in
                 "lon_deg lat_deg is_land is_ocean elevation_m winter_temp_c summer_temp_c".split()}
        tracks = {"track.north": world.storm_track_north, "track.south": world.storm_track_south}
        save(name, {**tiles, **tracks, **grid_arrays(grid), **wind_arrays(grid, world.seed)})
        print(name, grid.metadata["filled_empty_cells"], "cells filled")
    a = trace.a
    data, cache, _ = a.p.load_verified_1b_cache()
    grid = a.p.build_earth_inputs(data, cache, a.p.load_reference())[0]
    save("earth", {**grid_arrays(grid), **wind_arrays(grid, 0)})
    draws = {}
    for i, size in enumerate((8, 8, 16)):
        text = f"-1401110502|{i}|parity"
        digest = hashlib.blake2b(text.encode(), digest_size=size).digest()
        rng = np.random.default_rng(int.from_bytes(digest, "little" if i == 0 else "big"))
        draws[f"uniform.{i}"] = rng.random(1000)
        draws[f"normal.{i}"] = rng.normal(size=300_000)
        draws[f"after.{i}"] = rng.random(10)
    save("random", draws)


PLACE = ("lon_deg lat_deg elevation_m winter_temp_c summer_temp_c annual_rainfall_mm aridity_moisture "
         "continentality monsoon_strength").split()
PHASES = ("none", "rain", "snow")
WEATHER = "moisture combined_lift activity raw mm baseline_c anomaly_c temperature_c".split()
SKY = "low mid high seen_mid seen_high cover dark heaped depth mist sun light".split()


def system_arrays(systems):
    middle = [len(s.hours)//2 for s in systems]
    return {"system.index": [(s.slot_idx, s.cell_idx, s.kind == "low") for s in systems],
            "system.birth": [(s.birth_hour, s.lifetime_h, s.radius_deg, s.peak_dp_hpa, s.front_strength) for s in systems],
            "system.track": [(s.lon_deg[k], s.lat_deg[k], s.motion_u[k], s.motion_v[k], s.amp[k], s.air_contrast_scale_c[k])
                             for s, m in zip(systems, middle) for k in (0, m, -1)]}


def site_arrays(world, bg, seas, systems, tile):
    i, = np.flatnonzero(world.tile_ids == tile)
    site = dict(tile_id=tile, category="parity")
    rows, c, events, _ = w.weather(world, bg, systems, seas, site, True, w.FRONTS)
    s = sky_2c.sky(world, bg, seas, systems, site, rows, c)
    shade = 1-(1-.75*s["low"]*(.4+.6*s["dark"]))*(1-.45*s["mid"])*(1-.2*s["high"])*(1-.3*s["mist"])   # as trial_t2
    get = lambda k: [np.nan if q[k] is None else q[k] for q in rows]
    none = lambda v: np.nan if v is None else v
    return {"place": [getattr(world, k)[i] for k in PLACE],
            **{f"hour.{k}": c[k] for k in WEATHER}, **{f"hour.{k}": s[k] for k in SKY}, "hour.shade": shade,
            "hour.phase": [PHASES.index(q) for q in c["phase"]], "hour.sign": [sky_2c.SIGNS.index(q) for q in s["sign"]],
            "hour.wind_ms": get("total_sfc_ms"), "hour.wind_from": get("total_sfc_from_deg"),
            "hour.pressure": get("total_p_sfc"), "hour.lift": get("lift"),
            "front": [(e.crossing_hour, none(e.warm_front_hour), none(e.cold_front_hour), e.air_contrast_jump_c,
                       e.approach_hour, e.clearing_hour) for e in events]}


def dev_sites(k):
    world, evidence = r.join(r.e.p.read_planetsmith_tsv(r.DEV[k])[0])
    name = evidence["world"]
    bg, seas, systems = r.build(world, True)
    save(f"systems-{name}", dict(seed=[world.seed], **system_arrays(systems)))
    sites = [(q["category"], q["tile_id"], q["role"]) for q in json.loads(r.LOCK.read_text())["sites"] if q["world_id"] == name]
    if name == "11-dev-earth30":
        sites.append(("beijing_twin", 314338, "primary"))
    for label, tile, role in sites:
        save(f"site-{name}-{label}-{role}", site_arrays(world, bg, seas, systems, tile))
    return name, len(systems), len(sites)


def city_sites():
    a = trace.a
    data, cache, _ = a.p.load_verified_1b_cache()
    grid = a.p.build_earth_inputs(data, cache, a.p.load_reference())[0]
    bg, seas = trace.prepare(grid, 0)
    systems = f.generate_systems(bg, 0, w.HOURS.size, r.MODE, front_variety=True)
    save("systems-earth", dict(seed=[0], **system_arrays(systems)))
    inputs = json.loads((cities_2c.OUT/"summary.json").read_text())
    for name, c in cities_2c.EVERY.items():
        values = [c["lon"], c["lat"], c["elev"], min(c["temp"]), max(c["temp"]), sum(c["rain"]),
                  *(inputs[name]["inputs"][k] for k in PLACE[-3:])]
        world = SimpleNamespace(tile_ids=np.array([0]), seed=0, **{k: np.array([float(v)]) for k, v in zip(PLACE, values)})
        role = "primary" if name in cities_2c.CITIES else "extra"
        save(f"site-earth-{name}-{role}", site_arrays(world, bg, seas, systems, 0))
    return "earth", len(systems), len(cities_2c.EVERY)


def sites():
    with ProcessPoolExecutor(4) as pool:
        jobs = [pool.submit(dev_sites, k) for k in range(3)]+[pool.submit(city_sites)]
        for job in jobs:
            print(*job.result())


def storm_place(job):
    """Storm rain and wind by the hour, and the split of ordinary rain where there is any."""
    from . import split_c3 as c3, width_c2 as w2
    name, lon, lat, whole = job
    _, expected, series, _ = c3.place((name, lon, lat, True))
    blown = np.zeros(len(series))
    for sid, rows in c3._paths.items():   # also storms that bring wind without rain
        if not w2.close(rows, lon, lat):
            continue
        h = w2.hourly(rows, sid, lon, lat)
        ok = (h["hours"] >= 0) & (h["hours"] < len(series))
        np.maximum.at(blown, h["hours"][ok], h["wind"][ok])
    out = {"place": (lon, lat), "expected": [expected], "storm.mm": series, "storm.wind": blown}
    if whole:
        led, years = c3.old.ledger(name), np.arange(c3.Y) % 3
        base = led["mm"].reshape(3, c3.H)[years].ravel()
        budgets = led["year_budget"][::c3.H][years]
        total, share, _ = c3.split(base, series, float(budgets.mean()), expected, budgets)
        out |= {"base": base, "budgets": budgets, "share": [share], "split.mm": total}
    save(f"storm-{'city' if whole else 'mark'}-{name}", out)
    return name


def storms():
    from . import births_3e as b, climate_3e as cl, forecast_3d1 as fc, split_c3 as c3, start_c2b as c2b, width_c2 as w2
    env, chances, band, _ = fc.load_frozen_inputs()
    world, _, _ = cl.a.p.load_verified_1b_cache()
    winter, summer = cl.temperatures(world, cl.a.p.load_reference(), "all")
    regions = list(chances.regions)
    cells = [(r, c) for r in regions for c in chances.regions[r].subcells]
    save("storms-earth", {
        "seed": [env.world_seed],
        **{f"tile.{k}": getattr(world, k) for k in "lon_deg lat_deg is_land is_ocean elevation_m".split()},
        "tile.winter_temp_c": winter, "tile.summer_temp_c": summer,
        "track.north": world.storm_track_north, "track.south": world.storm_track_south,
        **grid_arrays(env.grid), "flow": env.winds.flow, "seas": env.seas, "vort": env._vort, "conv": env._conv,
        "pring": env._pring, "land5": env.land_5deg,
        "cell.region": [r for r, _ in cells], "cell.rep": [c.rep.tile_id for _, c in cells], "cell.count": [len(c.members) for _, c in cells],
        "cell.openness": [c.rep.openness for _, c in cells], "mass": [[chances.mass(r, d).sum() for d in range(60)] for r in regions],
        "rate": [b.TRIES["game"]/chances.total]})
    paths = c2b.load(c2b.OUT)
    import pickle
    with (c2b.OUT/"actual_y0_19.pkl").open("rb") as g:
        meta = pickle.load(g)["meta"]
    order = sorted(paths, key=lambda k: paths[k][0]["tick"])
    halves = [(int(k) >> 32, int(k) & 0xffffffff) for k in order]
    save("storms-paths", {
        "id": halves, "length": [len(paths[k]) for k in order], "merged": [meta[k]["merged"] for k in order],
        "death": [meta[k]["death_tick"] for k in order], "own": [w2.own(k) for k in order], "luck": [w2.c1.luck(k) for k in order],
        "row": [(r["tick"], r["lon"], r["lat"], r["u"], r["v"], r["v_max"], r["r_outer"], r["q_env"], r["front_phase"]) for k in order for r in paths[k]]})
    print(len(order), "storms", len(cells), "birth cells")
    jobs = [(n, c["lon"], c["lat"], True) for n, c in cities_2c.EVERY.items()]+[(n, q[0], q[1], False) for n, q in w2.PLACES.items()]
    with ProcessPoolExecutor(6, initializer=c3.setup) as pool:
        print(len(list(pool.map(storm_place, jobs))), "places")


def tables():
    blob = Path(np.random.__file__).with_name("_generator.cpython-314-darwin.so").read_bytes()
    out = []
    for name, first in (("K", struct.pack("<Q", 0x000EF33D8025EF6A)), ("W", struct.pack("<d", 8.68362706080130616677e-16)),
                        ("F", struct.pack("<dd", 1., .977101701267671596263))):
        at = blob.find(first)
        assert at >= 0 and blob.find(first, at+1) < 0, name
        words = struct.unpack("<256Q", blob[at:at+2048])
        rows = ["        "+", ".join(f"0x{w:X}" for w in words[i:i+6])+"," for i in range(0, 256, 6)]
        out.append(f"    private static readonly ulong[] {name} =\n    [\n"+"\n".join(rows)+"\n    ];\n")
    Path("src/Climate/AtmosphereRandomTables.cs").write_text('''// SPDX-License-Identifier: GPL-3.0-or-later
// Normal-draw tables from NumPy (BSD-3-Clause, Copyright NumPy Developers), stored as raw bits.
// Written by tools/atmosphere/export_4a.py.

namespace PlanetsmithLocalWeather;

internal sealed partial class AtmosphereRandom
{
'''+"\n".join(out)+"}\n")


if __name__ == "__main__":
    dict(winds=winds, sites=sites, storms=storms, tables=tables)[sys.argv[1]]()
