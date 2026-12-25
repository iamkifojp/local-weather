# SPDX-License-Identifier: GPL-3.0-or-later
"""Reduce downloaded ERA5 climatology chunks to monthly means. Needs numcodecs.

Run in the 1C virtual environment. See docs/atmosphere/1c-earth-comparison.md.
"""
from __future__ import annotations

import hashlib
import json
from pathlib import Path

import numpy as np

SRC = Path(".local/atmosphere/1c/era5")
OUT = Path(".local/atmosphere/1c/era5_monthly.npz")
MONTH_DAYS = (31, 29, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31)  # 366-day climatology


def main():
    from numcodecs import Blosc

    meta = json.loads((SRC / "zmetadata.json").read_text())["metadata"]

    def read(name, chunk):
        info = meta[f"{name}/.zarray"]
        if info["order"] != "C" or info["filters"]:
            raise ValueError(f"Unsupported layout for {name}")
        raw = Blosc().decode((SRC / f"{name}__{chunk}").read_bytes())
        return np.frombuffer(raw, info["dtype"]).reshape(info["chunks"])

    coords = {n: read(n, "0") for n in ("latitude", "longitude", "level", "dayofyear", "hour")}
    if not np.array_equal(coords["dayofyear"], np.arange(1, 367)) or coords["hour"].tolist() != [0, 6, 12, 18]:
        raise ValueError("Unexpected time axes")
    month = np.repeat(np.arange(12), MONTH_DAYS)
    lat_order, lon_order = coords["latitude"].argsort(), coords["longitude"].argsort()

    def monthly(name, chunk, level=None):
        data = read(name, chunk)
        dims = meta[f"{name}/.zattrs"]["_ARRAY_DIMENSIONS"]
        expected = ["hour", "dayofyear", *(["level"] if level is not None else []), "longitude", "latitude"]
        if dims != expected:
            raise ValueError(f"{name}: unexpected axes {dims}")
        if level is not None:
            data = data[:, :, level]
        daily = data.mean(axis=0, dtype=np.float64)
        if not np.isfinite(daily).all():
            raise ValueError(f"Missing values in {name}")
        out = np.stack([daily[month == m].mean(axis=0) for m in range(12)])
        return out[:, lon_order][:, :, lat_order].transpose(0, 2, 1)  # month, lat, lon

    out = {"lat": coords["latitude"][lat_order], "lon": coords["longitude"][lon_order],
           "month_days": np.array(MONTH_DAYS)}
    for short, name in (("u10", "10m_u_component_of_wind"), ("v10", "10m_v_component_of_wind"),
                        ("msl", "mean_sea_level_pressure"), ("t2m", "2m_temperature")):
        out[short] = monthly(name, "0.0.0.0")
    levels = coords["level"].tolist()
    for hpa in (850, 250):
        chunk, inner = divmod(levels.index(hpa), 3)
        for c in "uv":
            out[f"{c}{hpa}"] = monthly(f"{c}_component_of_wind", f"0.0.{chunk}.0.0", inner)
    out["msl"] /= 100
    out["t2m"] -= 273.15
    np.savez_compressed(OUT, **out)
    hashes = {p.name: hashlib.sha256(p.read_bytes()).hexdigest() for p in sorted(SRC.iterdir())}
    OUT.with_suffix(".json").write_text(json.dumps(dict(
        source="gs://weatherbench2/datasets/era5-hourly-climatology/"
               "1990-2019_6h_128x64_equiangular_with_poles_conservative.zarr",
        levels=levels, source_sha256=hashes,
        output_sha256=hashlib.sha256(OUT.read_bytes()).hexdigest()), indent=2) + "\n")
    print(f"Wrote {OUT}: {out['u10'].shape}, lat {out['lat'][0]}..{out['lat'][-1]}, "
          f"lon {out['lon'][0]}..{out['lon'][-1]}, levels {levels}")


if __name__ == "__main__":
    main()
