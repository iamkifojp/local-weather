# SPDX-License-Identifier: GPL-3.0-or-later
"""Convert the installed preset locally and compare inputs only. No wind evaluation."""
from __future__ import annotations

import argparse
import json
from pathlib import Path
import platform
import sys

import numpy as np

from .model import ModelConfig, prepare_grid
from .readers.planetsmith_tsv import compute_sha256, read_planetsmith_tsv
from .readers.real_earth import DEFAULT_PRESET, GRID, read_real_earth


def _describe(values):
    valid = values[np.isfinite(values)]
    return dict(valid=int(valid.size), missing=int(values.size - valid.size),
                minimum=float(valid.min()), median=float(np.median(valid)), maximum=float(valid.max()))


def _compare(world):
    masks = {"land": world.is_land, "ocean": world.is_ocean, "other_water": world.is_other_water}
    return {name: dict(count=int(mask.sum()), elevation_m=_describe(world.elevation_m[mask]),
                       winter_c=_describe(world.winter_temp_c[mask]),
                       summer_c=_describe(world.summer_temp_c[mask]),
                       amplitude_c=_describe((world.summer_temp_c[mask] - world.winter_temp_c[mask]) / 2))
            for name, mask in masks.items()}


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--preset", type=Path, default=DEFAULT_PRESET)
    args = parser.parse_args()
    world, audit, reference = read_real_earth(args.preset)
    baseline, _ = read_planetsmith_tsv(GRID)
    order = baseline.tile_ids.argsort()
    for field in ("tile_ids", "lon_deg", "lat_deg"):
        if not np.array_equal(getattr(world, field), getattr(baseline, field)[order]):
            raise ValueError(f"Coordinate mismatch in {field}")
    cfg = ModelConfig()
    grid = prepare_grid(world, cfg)
    if any(not np.isfinite(v).all() for v in vars(grid).values() if isinstance(v, np.ndarray)):
        raise ValueError("Invalid prepared grid")
    audit.update(
        stage="1B", source=world.source_name, world_id=world.world_id,
        command=["python3", "-m", "tools.atmosphere.run_1b", *sys.argv[1:]],
        environment=dict(python=platform.python_version(), numpy=np.__version__, platform=platform.platform()),
        config=cfg.to_dict(), grid=grid.metadata, preset_path=str(args.preset),
        code_sha256={name: compute_sha256(Path(__file__).parent / name)
                     for name in ("contract.py", "model.py", "readers/real_earth.py", "run_1b.py")},
        input_comparison={"11-dev": _compare(baseline), "real_earth": _compare(world)},
        reference={k: _describe(v) for k, v in reference.items() if v.dtype != bool},
    )
    out = Path(".local/atmosphere/1b")
    out.mkdir(exist_ok=True, parents=True)
    # Keep provenance masks and reference data out of the calculation.
    predictors = {k: v for k, v in vars(world).items() if isinstance(v, np.ndarray)}
    np.savez_compressed(out / "inputs.npz", **predictors, biome_names=np.asarray(world.biome_names))
    np.savez_compressed(out / "reference.npz", tile_ids=world.tile_ids, **reference)
    audit["outputs"] = {f: compute_sha256(out / f) for f in ("inputs.npz", "reference.npz")}
    (out / "manifest.json").write_text(json.dumps(audit, indent=2, allow_nan=False) + "\n")
    print(f"{world.tile_count:,} aligned tiles, {len(audit['spot_checks'])} checks passed, "
          f"{grid.metadata['populated_cells']:,} populated cells. Wrote {out}")


if __name__ == "__main__":
    main()
