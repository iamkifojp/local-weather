# SPDX-License-Identifier: GPL-3.0-or-later
"""ERA5 10 m wind and average speed by season and time of day. Run in the 1C numcodecs environment.

See docs/atmosphere/4b-local-winds.md for the sample and source.
"""
import hashlib
import json
from pathlib import Path

import numpy as np
from numcodecs import Blosc

from .era5_1t3 import BLOCKS, SRC

ROOT = Path(".local/atmosphere/4b")
SPEED = ROOT / "era5_speed"


def main():
    raw = lambda path, spec: np.frombuffer(Blosc().decode(path.read_bytes()), spec["dtype"]).reshape(spec["chunks"])
    axis = {n: raw(SRC / f"{n}.0", json.loads((SRC / f"{n}.zarray").read_text())) for n in ("latitude", "longitude", "hour")}
    if axis["hour"][:4].tolist() != [0, 6, 12, 18]:
        raise ValueError("Unexpected hours")
    lat, lon = axis["latitude"], axis["longitude"]
    out = dict(lat=np.sort(lat), lon=np.sort(lon))
    for short, name in (("u", "10m_u_component_of_wind"), ("v", "10m_v_component_of_wind"), ("speed", None)):
        spec = json.loads((SRC / f"{name}.zarray" if name else SPEED / "zarray.json").read_text())
        file = (lambda h, b: SRC / f"{name}__{h}.{b}") if name else (lambda h, b: SPEED / f"{h}.{b}")
        dates = []
        for blocks in BLOCKS.values():
            total = np.zeros((4, 721, 1440))
            for b in blocks:
                total[:3] += raw(file(0, b), spec).sum(axis=1, dtype=float)
                total[3] += raw(file(1, b), spec)[0].sum(axis=0, dtype=float)
            dates.append(total / (3 * len(blocks)))
        field = np.array(dates)[:, :, lat.argsort()][:, :, :, lon.argsort()]
        if not np.isfinite(field).all():
            raise ValueError("Missing winds")
        out[short] = field.astype("f4")
    # An average speed can never be below the size of the average vector.
    if (out["speed"] < np.hypot(out["u"], out["v"]) - .01).any():
        raise ValueError("Speeds do not match the vectors")
    np.savez(ROOT / "hourly.npz", **out)
    digest = lambda path: hashlib.sha256(path.read_bytes()).hexdigest()
    (ROOT / "reference.json").write_text(json.dumps(dict(
        source="gs://weatherbench2/datasets/era5-hourly-climatology/1990-2019_6h_1440x721.zarr 10m_wind_speed",
        speed_sha256={p.name: digest(p) for p in sorted(SPEED.iterdir())},
        output_sha256=digest(ROOT / "hourly.npz")), indent=2) + "\n")


if __name__ == "__main__":
    main()
