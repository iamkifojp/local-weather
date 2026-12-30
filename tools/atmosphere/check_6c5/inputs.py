# SPDX-License-Identifier: GPL-3.0-or-later
"""Prepare the registered 6C-5 comparison without changing any provider data."""
import json
import struct
from pathlib import Path

import numpy as np

from ..earth_6c1 import load_earth_era5
from ..readers.planetsmith_tsv import read_planetsmith_tsv
from ..readers.real_earth import read_real_earth

OUT = Path(".local/atmosphere/6c5")


def ease(value, centre, width):
    distance = value - centre
    excess = abs(distance) - width
    if excess <= 0:
        return value
    return centre + np.sign(distance) * (width + excess / (1 + excess / width))


def export(name, world, reference=None, rain=None, missing=None):
    lat = np.abs(world.lat_deg)
    tropics = world.is_ocean & (lat <= 25)
    cold, warm = world.winter_temp_c, world.summer_temp_c
    annual = (warm + cold) / 2
    span = warm - cold
    x = (lat / 20) ** 2
    centre = x[tropics].mean()
    mean = annual[tropics].mean()
    drop = -np.polyfit(x[tropics], annual[tropics], 1)[0]
    season = span[tropics].mean()
    if not np.isfinite([mean, drop, season]).all() or season <= 0:
        raise ValueError(f"{name}: cannot infer tropical ocean pattern")
    metrics = (mean, drop, season)
    target = metrics
    if reference is not None:
        m, d, s = reference
        target = (ease(mean, m, 1), ease(drop, d, 1), ease(season, s, s))
    dm, dd, ds = np.subtract(target, metrics)
    fade = np.clip((40 - lat) / 15, 0, 1)
    weight = world.is_ocean * fade**2 * (3 - 2 * fade)
    offset = weight * (dm - dd * (x - centre))
    half = weight * span * (ds / season / 2)
    winter, summer = cold + offset - half, warm + offset + half
    changed = (winter != cold) | (summer != warm)
    bands = []
    for i in range(80):
        mask = world.is_ocean & (lat >= i / 2) & (lat < (i + 1) / 2)
        if mask.any():
            bands.append([i / 2, (winter - cold)[mask].mean(), (summer - warm)[mask].mean()])
    np.savetxt(OUT / f"{name}-bands.csv", bands, delimiter=",", header="abs_lat,winter_delta,summer_delta")
    if rain is None:
        rain = world.annual_rainfall_mm
    data = dict(sha256=world.input_sha256, seed=world.seed, tiles=world.tile_count,
                land_share=float(world.is_land.mean()), max_elevation=float(world.elevation_m.max()),
                land_rain_mm=None if rain is None else float(rain[world.is_land].mean()),
                fallback_tiles=None if missing is None else int(missing.sum()),
                mean_drop_span=list(map(float, metrics)), adjusted=list(map(float, target)),
                changed_tiles=int(changed.sum()), changed_values=int((winter != cold).sum() + (summer != warm).sum()),
                max_band_step=float(np.abs(np.diff(np.array(bands)[:, 1:], axis=0)).max()))
    (OUT / f"{name}.json").write_text(json.dumps(data, indent=2, allow_nan=False))
    print(name, data, flush=True)
    with (OUT / f"{name}.bin").open("wb") as f:
        f.write(struct.pack("<ii", world.tile_count, world.seed if world.seed is not None else -1401110502))
        for field in (world.lon_deg, world.lat_deg, world.is_land, world.is_ocean, world.elevation_m,
                      cold, warm, world.storm_track_north, world.storm_track_south, winter, summer):
            np.asarray(field, dtype="<f8").tofile(f)
    return metrics


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    ref = export("era5", load_earth_era5())
    earth, _, fields = read_real_earth()
    export("real", earth, ref, fields["rainfall_mm"], fields["estimated_amplitude"])
    for name in ("11-dev", "parity-beta"):
        world, _ = read_planetsmith_tsv(f".local/11g-typhoon/full-local-weather-{name}.tsv")
        export(name, world, ref)


if __name__ == "__main__":
    main()
