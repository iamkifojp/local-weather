#!/usr/bin/env python3
# SPDX-License-Identifier: GPL-3.0-or-later
"""Build the compact 2.5-degree measured sea table for Real Earth from era5.bin.

Bins ocean tiles (sea > 0) onto the 72 x 144 grid matching AtmosphereGrid.Build,
fills empty/land cells from the nearest populated sea cell on the unit sphere so
coasts never mix in land or missing values, and writes a 41,484-byte binary table
with header "LWSEA001" + uint16 rows + uint16 cols + int16 winter/summer (0.01 C).
Set LW_ERA5_BIN when running from another worktree without ignored .local data.
"""
from __future__ import annotations

import hashlib
import os
from pathlib import Path
import struct
import sys

import numpy as np

ROWS = 72
COLS = 144
CELLS = ROWS * COLS
CELL_DEG = 2.5
MAGIC = b"LWSEA001"
REPO_ROOT = Path(__file__).resolve().parents[2]
DEFAULT_SRC = Path(os.environ.get("LW_ERA5_BIN", "").strip() or (REPO_ROOT / ".local" / "atmosphere" / "6c5" / "era5.bin"))
DEFAULT_OUT = REPO_ROOT / "src" / "Climate" / "real-earth-sea.bin"


def read_era5_bin(path: Path):
    with path.open("rb") as f:
        n, seed = struct.unpack("<ii", f.read(8))
        lon = np.frombuffer(f.read(n * 8), dtype="<f8")
        lat = np.frombuffer(f.read(n * 8), dtype="<f8")
        _land = np.frombuffer(f.read(n * 8), dtype="<f8")
        sea = np.frombuffer(f.read(n * 8), dtype="<f8") > 0
        _el = np.frombuffer(f.read(n * 8), dtype="<f8")
        wi = np.frombuffer(f.read(n * 8), dtype="<f8")
        su = np.frombuffer(f.read(n * 8), dtype="<f8")
    return seed, lon, lat, sea, wi, su


def build_table(src: Path, out: Path) -> None:
    _seed, lon, lat, sea, wi, su = read_era5_bin(src)
    ocean_idx = np.flatnonzero(sea & np.isfinite(lon) & np.isfinite(lat) & np.isfinite(wi) & np.isfinite(su))

    wrapped = (lon[ocean_idx] + 180.0) % 360.0
    rows = np.clip(np.floor((lat[ocean_idx] + 90.0) / CELL_DEG).astype(np.int64), 0, ROWS - 1)
    cols = np.clip(np.floor(wrapped / CELL_DEG).astype(np.int64), 0, COLS - 1)
    cells = rows * COLS + cols

    counts = np.bincount(cells, minlength=CELLS)
    wi_sum = np.bincount(cells, weights=wi[ocean_idx], minlength=CELLS)
    su_sum = np.bincount(cells, weights=su[ocean_idx], minlength=CELLS)

    populated = counts > 0
    winter = np.zeros(CELLS, dtype=np.float64)
    summer = np.zeros(CELLS, dtype=np.float64)
    winter[populated] = wi_sum[populated] / counts[populated]
    summer[populated] = su_sum[populated] / counts[populated]

    # Unit vectors for every cell center (matching AtmosphereGrid.Nearest).
    lat_centers = np.radians(-90.0 + CELL_DEG * (np.arange(ROWS) + 0.5))
    lon_centers = np.radians(-180.0 + CELL_DEG * (np.arange(COLS) + 0.5))
    lat_grid = np.repeat(lat_centers, COLS)
    lon_grid = np.tile(lon_centers, ROWS)
    cos_lat = np.cos(lat_grid)
    ux = cos_lat * np.cos(lon_grid)
    uy = cos_lat * np.sin(lon_grid)
    uz = np.sin(lat_grid)

    pop_idx = np.flatnonzero(populated)
    empty_idx = np.flatnonzero(~populated)
    pop_vecs = np.stack([ux[pop_idx], uy[pop_idx], uz[pop_idx]], axis=0)  # (3, P)
    for k in empty_idx:
        dots = ux[k] * pop_vecs[0] + uy[k] * pop_vecs[1] + uz[k] * pop_vecs[2]
        # Keep the first cell on ties within 1e-12, matching AtmosphereGrid.Nearest.
        best_dot = float(dots.max())
        nearest_pos = int(np.flatnonzero(dots > best_dot - 1e-12)[0])
        nearest = pop_idx[nearest_pos]
        winter[k] = winter[nearest]
        summer[k] = summer[nearest]

    wi_i16 = np.clip(np.rint(winter * 100.0), -32768, 32767).astype("<i2")
    su_i16 = np.clip(np.rint(summer * 100.0), -32768, 32767).astype("<i2")

    out.parent.mkdir(parents=True, exist_ok=True)
    header = MAGIC + struct.pack("<HH", ROWS, COLS)
    payload = wi_i16.tobytes() + su_i16.tobytes()
    data = header + payload
    out.write_bytes(data)

    sha256 = hashlib.sha256(data).hexdigest()
    print(f"source: {src}")
    print(f"output: {out} ({len(data)} bytes)")
    print(f"ocean tiles: {len(ocean_idx)}, populated cells: {len(pop_idx)}, filled land cells: {len(empty_idx)}")
    print(f"winter C: min={wi_i16.min()/100.0:.2f}, max={wi_i16.max()/100.0:.2f}")
    print(f"summer C: min={su_i16.min()/100.0:.2f}, max={su_i16.max()/100.0:.2f}")
    print(f"sha256: {sha256}")


def main(argv: list[str]) -> int:
    src = Path(argv[1]) if len(argv) > 1 else DEFAULT_SRC
    out = Path(argv[2]) if len(argv) > 2 else DEFAULT_OUT
    build_table(src, out)
    return 0


if __name__ == "__main__":
    raise SystemExit(main(sys.argv))
