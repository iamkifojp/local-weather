# SPDX-License-Identifier: GPL-3.0-or-later
"""Reduce the 1D WeatherBench 2 geopotential chunk in the 1C numcodecs environment."""
import hashlib
import json
from pathlib import Path

import numpy as np
from numcodecs import Blosc

from .era5_climatology import MONTH_DAYS, SRC

OUT = Path(".local/atmosphere/1d-gradient")


def main():
    meta = json.loads((SRC / "zmetadata.json").read_text())["metadata"]

    def decode(name, raw):
        spec = meta[name + "/.zarray"]
        return np.frombuffer(Blosc().decode(raw), spec["dtype"]).reshape(spec["chunks"])

    raw = (OUT / "geopotential.blosc").read_bytes()
    if hashlib.sha256(raw).hexdigest() != "243fff4cdd83c087a4248c360eec8bdd65ec57428463581c2344b64c68601fc3":
        raise ValueError("Unexpected geopotential chunk")
    axes = ["hour", "dayofyear", "level", "longitude", "latitude"]
    attrs = meta["geopotential/.zattrs"]
    if attrs["_ARRAY_DIMENSIONS"] != axes or attrs["units"] != "m**2 s**-2":
        raise ValueError("Unexpected geopotential metadata")
    hour, days, levels, lon, lat = [decode(k, (SRC / (k + "__0")).read_bytes()) for k in axes]
    field = decode("geopotential", raw)
    chunk, level = divmod(levels.tolist().index(850), field.shape[2])
    if chunk != 3 or hour.tolist() != [0, 6, 12, 18] or not np.array_equal(days, np.arange(1, 367)):
        raise ValueError("Unexpected level chunk or climatology calendar")
    months = np.repeat(np.arange(12), MONTH_DAYS)
    jja = field[:, :, level][:, (months >= 5) & (months <= 7)].mean(axis=(0, 1), dtype=float)
    if not np.isfinite(jja).all():
        raise ValueError("Missing geopotential")
    np.savez_compressed(OUT / "z850.npz", lat=np.sort(lat), lon=np.sort(lon),
                        phi=jja.T[lat.argsort()][:, lon.argsort()])


if __name__ == "__main__":
    main()
