# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline verification suite for Stage 6C-1 artifacts."""
from __future__ import annotations

import csv
import json
import struct
import sys

import numpy as np

from .earth_6c1 import CITIES_DIR, EARTH_BIN, EARTH_NPZ, ROOT, load_earth_era5
from .model import ModelConfig, prepare_grid
from .readers.planetsmith_tsv import compute_sha256


def main() -> None:
    checks = 0

    def check(cond: bool, msg: str) -> None:
        nonlocal checks
        if not cond:
            raise AssertionError(msg)
        checks += 1

    # 1. Load canonical Earth input & validate
    world = load_earth_era5()
    check(world.tile_count == 590_492, f"Expected 590,492 tiles, got {world.tile_count}")
    for name in ("winter_temp_c", "summer_temp_c", "annual_rainfall_mm", "elevation_m", "lat_deg", "lon_deg"):
        arr = getattr(world, name)
        check(np.isfinite(arr).all(), f"Non-finite values in {name}")
    check(np.all(world.annual_rainfall_mm >= 0), "Negative annual rainfall")

    # 2. Prepared grid finiteness & no seam jump
    grid = prepare_grid(world, ModelConfig())
    for k, v in vars(grid).items():
        if isinstance(v, np.ndarray):
            check(np.isfinite(v).all(), f"Prepared grid field {k} contains non-finite values")
    # Seam check across longitude wrap (col 0 vs col -1)
    for k in ("t_sl_winter", "t_sl_summer"):
        fld = getattr(grid, k)
        seam_diff = float(np.median(np.abs(fld[:, 0] - fld[:, -1])))
        check(seam_diff < 5.0, f"Large seam jump in {k}: median diff {seam_diff:.2f} C")

    # 3. Tropical ocean SST & hemisphere polarity
    trop = world.is_ocean & (np.abs(world.lat_deg) <= 20.0)
    w_t = np.cos(np.radians(world.lat_deg[trop]))
    trop_sst = float(np.average(0.5 * (world.winter_temp_c[trop] + world.summer_temp_c[trop]), weights=w_t))
    check(25.5 <= trop_sst <= 28.5, f"Tropical ocean mean SST out of expected range: {trop_sst:.2f} C")

    nh_mid = world.is_land & (world.lat_deg >= 30.0) & (world.lat_deg <= 60.0)
    sh_mid = world.is_land & (world.lat_deg <= -30.0) & (world.lat_deg >= -60.0)
    check(float(np.mean(world.summer_temp_c[nh_mid] - world.winter_temp_c[nh_mid])) > 10.0, "NH summer should exceed winter")
    check(float(np.mean(world.summer_temp_c[sh_mid] - world.winter_temp_c[sh_mid])) > 5.0, "SH summer should exceed winter")

    # 4. Precipitation cross-check (0.25 deg 20-block vs 128x64 full year)
    manifest = json.loads((ROOT / "manifest.json").read_text())
    pdiff = abs(manifest["precip_crosscheck"]["fine_vs_coarse_full_pct"])
    check(pdiff <= 5.0, f"0.25 deg vs coarse full-year precip differs by {pdiff:.2f}% (>5%)")

    # 5. Binary parity (earth_era5.bin vs earth_era5.npz)
    with EARTH_BIN.open("rb") as f:
        (n,) = struct.unpack("<i", f.read(4))
        check(n == 590_492, f"earth_era5.bin tile count mismatch: {n}")
        bin_arrays = [np.fromfile(f, dtype="<f8", count=n) for _ in range(7)]
        _ = np.fromfile(f, dtype="<f8", count=360)
        _ = np.fromfile(f, dtype="<f8", count=360)
        for name, arr in zip(
            ("lon_deg", "lat_deg", "elevation_m", "winter_temp_c", "summer_temp_c", "is_land", "is_ocean"),
            bin_arrays,
        ):
            check(np.array_equal(arr, np.asarray(getattr(world, name), dtype="<f8")), f"earth_era5.bin mismatch in {name}")
        city_blocks = 0
        for _ in range(18):
            hdr = f.read(44)
            check(len(hdr) == 44, "Truncated city header in earth_era5.bin")
            tile, hill, rain, ar, co, mo, near_n = struct.unpack("<ii4di", hdr)
            check(bool(world.is_land[tile]), f"City tile {tile} is not land")
            check(hill == int(world.hilliness[tile]), f"City tile {tile} hilliness mismatch")
            check(abs(rain - float(world.annual_rainfall_mm[tile])) < 1e-9, f"City tile {tile} rain mismatch")
            check(near_n > 0, f"City tile {tile} has empty neighbor ring")
            f.read(near_n * 12)
            city_blocks += 1
        check(city_blocks == 18, f"Expected 18 city blocks in earth_era5.bin, got {city_blocks}")
        check(len(f.read(1)) == 0, "Unexpected trailing bytes in earth_era5.bin")

    # 6. City summary CSV checks (11 calibration + 7 check = 18)
    with (ROOT / "cities_summary.csv").open() as f:
        rows = list(csv.DictReader(f))
    check(len(rows) == 18, f"Expected 18 city rows, got {len(rows)}")
    cal = [r for r in rows if r["split"] == "calibration"]
    chk = [r for r in rows if r["split"] == "check"]
    check(len(cal) == 11 and len(chk) == 7, f"Expected 11 cal + 7 check, got {len(cal)} + {len(chk)}")
    for r in rows:
        check(int(r["hours"]) == 87_648, f"{r['city']} hours != 87648")
        check(0.0 <= float(r["vector_ms"]) <= float(r["mean_ms"]) + 1e-6, f"{r['city']} vector > mean")
        check(float(r["mean_ms"]) > 0.0, f"{r['city']} non-positive mean wind")

    # 7. Cold-cyclone pressure checks (5 cities)
    pjson = json.loads((CITIES_DIR / "cold_cyclone_pressure.json").read_text())
    check(set(pjson.keys()) == {"Hamburg", "Halifax", "Sapporo", "Seattle", "New York"}, "Unexpected pressure city keys")
    for name, obj in pjson.items():
        p = np.asarray(obj["hourly"]["pressure_msl"], dtype=np.float64)
        check(len(p) == 87_648 and np.isfinite(p).all() and np.all((p >= 900.0) & (p <= 1080.0)),
              f"{name} pressure series invalid")

    # 8. Output hashes in manifest match disk
    for fname, want in manifest["output_hashes"].items():
        path = (CITIES_DIR / fname) if fname == "cold_cyclone_pressure.json" else (ROOT / fname)
        check(compute_sha256(path) == want, f"SHA-256 mismatch for {fname}")

    print(f"test_6c1: {checks}/{checks} checks passed.")


if __name__ == "__main__":
    try:
        main()
    except Exception as exc:
        print(f"test_6c1 FAILED: {exc}", file=sys.stderr)
        sys.exit(1)
