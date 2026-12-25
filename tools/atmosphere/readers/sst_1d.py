# SPDX-License-Identifier: GPL-3.0-or-later
"""Convert the withheld WeatherBench SST chunk with the existing 1C environment."""
import hashlib
from pathlib import Path

import numpy as np
from numcodecs import Blosc

from .era5_climatology import MONTH_DAYS, SRC


def main():
    out = Path(".local/atmosphere/1d")
    chunk = (out / "sst.blosc").read_bytes()
    if hashlib.sha256(chunk).hexdigest() != "c078974c151b5eea22b3c734fe52bf6abcbfb49aa0f5af721a31648aef69ad49":
        raise ValueError("Unexpected SST chunk")
    # Same [hour, dayofyear, longitude, latitude] and axes as 1C.
    import json
    meta = json.loads((SRC / "zmetadata.json").read_text())["metadata"]
    axes = []
    for name in ("latitude", "longitude"):
        raw = Blosc().decode((SRC / f"{name}__0").read_bytes())
        axes.append(np.frombuffer(raw, meta[name + "/.zarray"]["dtype"]))
    lat, lon = axes
    cube = np.frombuffer(Blosc().decode(chunk), "<f4").reshape(4, 366, 128, 64)
    daily = cube.mean(axis=0, dtype=float) - 273.15
    month = np.repeat(np.arange(12), MONTH_DAYS)
    monthly = np.stack([daily[month == i].mean(axis=0).T for i in range(12)])
    np.savez_compressed(out / "sst.npz", lat=np.sort(lat), lon=np.sort(lon),
                        sst=monthly[:, lat.argsort()][:, :, lon.argsort()])


if __name__ == "__main__":
    main()
