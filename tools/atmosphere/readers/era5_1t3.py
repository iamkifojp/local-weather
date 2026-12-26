# SPDX-License-Identifier: GPL-3.0-or-later
"""Reduce the 1T-3 ERA5 samples. Run in the 1C numcodecs environment.

See docs/atmosphere/1t3-mountain-edges.md for the sample and source.
"""
import hashlib
import json
from pathlib import Path

import numpy as np
from numcodecs import Blosc

from .era5_climatology import MONTH_DAYS, SRC as COARSE

ROOT = Path(".local/atmosphere/1t3")
SRC = ROOT / "era5_025"
BLOCKS = {5: (23, 29, 35, 41, 47), 20: (53, 59, 65, 71, 77), 35: (84, 90, 96, 102, 108), 50: (114, 120, 4, 10, 16)}
MONTHS = {5: (2, 3, 4), 20: (5, 6, 7), 35: (8, 9, 10), 50: (11, 0, 1)}
LEVELS = (700, 850, 925)


def fine():
    def read(name, chunk="0"):
        spec = json.loads((SRC / f"{name}.zarray").read_text())
        sep = "__" if "component" in name else "."
        raw = np.frombuffer(Blosc().decode((SRC / f"{name}{sep}{chunk}").read_bytes()), spec["dtype"])
        return raw.reshape(spec["chunks"])

    lat, lon, hour, day = (read(n) for n in ("latitude", "longitude", "hour", "dayofyear"))
    if hour[:4].tolist() != [0, 6, 12, 18] or not np.array_equal(day, np.arange(1, 367)):
        raise ValueError("Unexpected time axes")
    out = dict(lat=np.sort(lat), lon=np.sort(lon))
    for short, name in (("u10", "10m_u_component_of_wind"), ("v10", "10m_v_component_of_wind")):
        dims = json.loads((SRC / f"{name}.zattrs").read_text())["_ARRAY_DIMENSIONS"]
        if dims != ["hour", "dayofyear", "latitude", "longitude"]:
            raise ValueError(f"Unexpected axes {dims}")
        seasons = []
        for blocks in BLOCKS.values():
            # Chunk 0 holds 00, 06 and 12 UTC. Chunk 1 holds 18 UTC and padding.
            total = sum(read(name, f"0.{b}").sum(axis=0, dtype=float)
                        + read(name, f"1.{b}")[0].astype(float) for b in blocks)
            seasons.append(total.mean(axis=0) / (4 * len(blocks)))
        field = np.array(seasons)[:, lat.argsort()][:, :, lon.argsort()]
        if not np.isfinite(field).all():
            raise ValueError("Missing winds")
        out[short] = field
    return out


def coarse():
    meta = json.loads((COARSE / "zmetadata.json").read_text())["metadata"]

    def read(name, chunk="0"):
        spec = meta[name + "/.zarray"]
        return np.frombuffer(Blosc().decode((COARSE / f"{name}__{chunk}").read_bytes()),
                             spec["dtype"]).reshape(spec["chunks"])

    lat, lon, levels = (read(n) for n in ("latitude", "longitude", "level"))
    month = np.repeat(np.arange(12), MONTH_DAYS)
    out = dict(lat=np.sort(lat), lon=np.sort(lon))
    for c in "uv":
        name = f"{c}_component_of_wind"
        data = read(name, "0.0.3.0.0")
        if meta[name + "/.zattrs"]["_ARRAY_DIMENSIONS"] != ["hour", "dayofyear", "level", "longitude", "latitude"]:
            raise ValueError("Unexpected axes")
        for hpa in LEVELS:
            k = levels.tolist().index(hpa) - 9
            field = np.array([data[:, np.isin(month, m), k].mean(axis=(0, 1), dtype=float) for m in MONTHS.values()])
            out[f"{c}{hpa}"] = field[:, lon.argsort()][:, :, lat.argsort()].transpose(0, 2, 1)
    return out


def main():
    hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(SRC.iterdir())}
    outputs = {}
    for name, data in (("fine", fine()), ("levels", coarse())):
        path = ROOT / f"{name}.npz"
        np.savez_compressed(path, **data)
        outputs[path.name] = hashlib.sha256(path.read_bytes()).hexdigest()
    (ROOT / "reference.json").write_text(json.dumps(dict(
        source="gs://weatherbench2/datasets/era5-hourly-climatology/1990-2019_6h_1440x721.zarr",
        blocks=BLOCKS, days_per_block=3, source_sha256=hashes, output_sha256=outputs), indent=2) + "\n")
    print(outputs)


if __name__ == "__main__":
    main()
