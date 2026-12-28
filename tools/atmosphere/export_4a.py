# SPDX-License-Identifier: GPL-3.0-or-later
"""Python reference values for the C# version of the weather. See docs/atmosphere/4a-runtime.md.

winds   grid, frozen winds and sea temperatures of three development worlds and Earth, plus random draws
tables  the generator's normal-draw tables, copied from the installed numpy into C#
"""
import hashlib
from pathlib import Path
import struct
import sys

import numpy as np

from . import run_2b as r, trace_2b as trace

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
    dict(winds=winds, tables=tables)[sys.argv[1]]()
