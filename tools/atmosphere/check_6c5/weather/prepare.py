# SPDX-License-Identifier: GPL-3.0-or-later
"""Derive broad Real Earth trial fields and an isolated steering experiment."""
import csv
import struct
from pathlib import Path
import numpy as np

from ...earth_6c1 import load_earth_era5, _lookalikes_standalone, EARTH_BIN
from ...readers.real_earth import read_real_earth
from ..inputs import OUT
from .split_world import main as prepare_split_world

DEST = OUT / "weather"


def regional(world, fields):
    # Gaussian averages on a periodic grid, weighted by equal-area tile counts.
    # Broaden longitude near the poles, then interpolate back to the native grid.
    lat = np.arange(-88.75, 90, 2.5)
    y = np.clip((world.lat_deg + 88.75) / 2.5, 0, 71)
    x = ((world.lon_deg + 178.75) / 2.5) % 144
    cell = np.rint(y).astype(int) * 144 + np.rint(x).astype(int) % 144
    dy = (lat[:, None] - lat) / 5
    ky = np.exp(-0.5 * dy**2)
    dx = np.minimum(np.arange(144), 144 - np.arange(144))
    kx = np.exp(-0.5 * (np.cos(np.radians(lat[:, None])) * dx / 2)**2)
    result = np.zeros_like(fields)
    for mask in (world.is_land, ~world.is_land):
        def smooth(v):
            b = np.bincount(cell[mask], v[mask], minlength=72*144).reshape(72, 144)
            return np.fft.irfft(np.fft.rfft(ky @ b) * np.fft.rfft(kx))
        count = smooth(np.ones(len(x)))
        i, j = y[mask].astype(int), x[mask].astype(int)
        a, b = y[mask] - i, x[mask] - j
        for row, v in zip(result, fields):
            f = smooth(v) / np.maximum(count, 1e-9)
            def at(k):
                return (1-b)*f[k, j] + b*f[k, (j+1) % 144]
            row[mask] = (1-a)*at(i) + a*at(np.minimum(i+1, 71))
    return result


def sites(name, world, cold, warm, rain, ids):
    attrs = _lookalikes_standalone({i: dict(lat=world.lat_deg[i], winter=cold[i],
        summer=warm[i], rain=rain[i]) for i in ids})
    with (DEST / f"{name}-sites.csv").open("w") as file:
        for i, v in attrs.items():
            print(i, rain[i], v["aridity_moisture"], v["continentality"], v["monsoon_strength"], sep=",", file=file)


def storm_variant():
    # Only the offline project compiles this variant. Fail if a hook moves.
    source = Path("src/Climate/AtmosphereStorms.cs").read_text()
    guard = """double wind = s.Wind * Clamp((Longest - h) / 24d, 0, 1)"""
    move = """(lon, lat, oldEast, oldNorth) = AtmosphereStorm.Move(lon, lat, east, north, 6 * AtmosphereStorm.Pace);"""
    for before, after in [
        ("private readonly AtmosphereStormSea sea;", """internal AtmosphereStormSea? Steering;
    // The checker's guards on results, and how often each acted.
    internal bool Guard;
    internal int Turned, Eased, Refused;
    private readonly AtmosphereStormSea sea;"""),
        ("= Steer(lat, flow,", "= Steer(lat, Steering?.Flow(spot, tick) ?? flow,"),
        ("AtmosphereTiles tiles, int seed, WindRules? rules = null)", "AtmosphereTiles tiles, int seed, WindRules? rules = null, AtmosphereWinds? ordinary = null)"),
        ("systems = new(winds, seed, this.rules);", "systems = new(ordinary ?? winds, seed, this.rules);"),
        (guard, guard.replace("double wind = ", "double wind = Peak(") + ")"),
        (move, move + """
            if (Guard && lat * path[0].Latitude < 0)
            {
                for (int n = 1; n <= Min(4, path.Count); n++)
                    path[^n] = path[^n] with { WindMs = path[^n].WindMs * (n - 1) / 4 };
                Turned++;
                break;
            }"""),
        ("        return [.. path];\n    }\n", """        if (Guard && path.Exists(f => f.WindMs > 98)) Eased++;
        return [.. path];
    }

    private double Peak(double wind) => Guard && wind > 98 ? 98 + (wind - 98) / (1 + (wind - 98) / 2) : wind;
"""),
        ("        var storm = new AtmosphereStorm { Id", """        long yearTicks = YearDays * (long)Day;
        if (Guard && tick >= 0 && all.FindAll(s => s.Start >= 0 && s.Start / yearTicks == tick / yearTicks).Count >= 120)
        {
            Refused++;
            return;
        }
        var storm = new AtmosphereStorm { Id"""),
    ]:
        if source.count(before) != 1:
            raise ValueError(before)
        source = source.replace(before, after)
    (DEST / "TrialStorms.cs").write_text(source)


def main():
    DEST.mkdir(exist_ok=True, parents=True)
    prepare_split_world()
    storm_variant()

    world, _, data = read_real_earth()
    era = load_earth_era5()
    if not all(np.array_equal(getattr(world, k), getattr(era, k))
               for k in ("tile_ids", "lon_deg", "lat_deg", "is_land", "elevation_m")):
        raise ValueError("Mismatched geography")
    rain = data["rainfall_mm"].astype(float)
    cold, warm = world.winter_temp_c, world.summer_temp_c
    mean = (cold + warm) / 2
    span = warm - cold
    bias, base, target, old, new = regional(world, np.stack([
        (era.winter_temp_c + era.summer_temp_c) / 2 - mean, span,
        abs(era.summer_temp_c - era.winter_temp_c), rain, era.annual_rainfall_mm]))
    # Interpolate ratios in log space. Missing rainfall over water is not a dry climate.
    adjusted_mean = mean + .85 * bias
    half = .5 * span * ((target + .1) / (base + .1)) ** .85
    wet = rain * ((new + 20) / (old + 20)) ** .85
    wet[~world.is_land] = rain[~world.is_land]
    winter, summer = adjusted_mean - half, adjusted_mean + half
    if not np.isfinite(winter + summer + wet).all() or (wet < 0).any():
        raise ValueError("Invalid weather input")
    with (DEST / "regional.bin").open("wb") as f:
        for v in (winter, summer):
            np.asarray(v, dtype="<f8").tofile(f)
    with (DEST / "coverage.csv").open("w") as f:
        print("field,changed,median_abs_change,p95_abs_change", file=f)
        for label, v in (("mean", adjusted_mean - mean), ("span", 2*half - span), ("rain", wet - rain)):
            print(label, np.count_nonzero(v), *np.percentile(abs(v[v != 0]), [50, 95]), sep=",", file=f)

    with Path(".local/atmosphere/6c1/cities_summary.csv").open() as f:
        ids = [int(r["tile"]) for r in csv.DictReader(f)]
    # Reuse only terrain, not ERA5 climate, from the 6C-1 neighbourhood lists.
    with EARTH_BIN.open("rb") as f, (DEST / "terrain.bin").open("wb") as out:
        f.seek(4 + (7 * world.tile_count + 720)*8)
        remaining = set(ids)
        for _ in ids:
            i, hills, count = struct.unpack("<ii32xi", f.read(44))
            remaining.remove(i)
            out.write(struct.pack("<iii", i, hills, count))
            out.write(f.read(count * 12))
    sites("era5", era, era.winter_temp_c, era.summer_temp_c, era.annual_rainfall_mm, ids)
    sites("raw", world, cold, warm, rain, ids)
    sites("regional", world, winter, summer, wet, ids)


if __name__ == "__main__":
    main()
