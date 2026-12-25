# SPDX-License-Identifier: GPL-3.0-or-later
"""Export the owner-approved provisional M5 baseline without changing 1M scoring."""

import json
from pathlib import Path

import numpy as np

from .model import ModelConfig, prepare_grid
from .monsoon import CANDIDATE_MAP, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import read_real_earth

SOURCE = Path(".local/atmosphere/1m-m5-m8")
OUT = Path(".local/atmosphere/1m-m5-provisional")
RESULTS_HASH = "827c4f1ba0e95dfcdd9218b143d3cc32a5e3e74434489fdc9ec7771acec3ac1e"


def main():
    results_path = SOURCE / "results.json"
    if compute_sha256(results_path) != RESULTS_HASH:
        raise ValueError("Expected the recorded 1M M5–M8 results from a53e2fd")
    results = json.loads(results_path.read_text())
    manifest = json.loads((SOURCE / "manifest.json").read_text())
    for name, digest in manifest["code_sha256"].items():
        if compute_sha256(Path(__file__).parent / name) != digest:
            raise ValueError(f"Use the 1M source revision for {name}")
    candidate = CANDIDATE_MAP["M5_heat"]
    if candidate.to_dict() not in results["candidates"]:
        raise ValueError("M5 settings differ from the scored candidate")
    world, _, _ = read_real_earth()
    if world.input_sha256 != manifest["input_sha256"]:
        raise ValueError("Real Earth inputs differ from 1M")

    cfg = ModelConfig()
    grid = prepare_grid(world, cfg)
    fields = dict(lat=grid.lat_centers, lon=grid.lon_centers)
    for day in map(int, cfg.sample_days):
        state = evaluate_monsoon_date(grid, day, cfg, candidate)
        for layer in ("surface", "lower", "upper"):
            for component in ("u", "v"):
                fields[f"{layer}_{component}_day{day}"] = getattr(getattr(state, layer), component)
        for key, value in (("p_sfc", state.p_sfc_rel_hpa), ("p_low", state.p_low_rel_hpa),
                           ("p_upp", state.p_upp_rel_hpa), ("t_sl", state.t_sl_c)):
            fields[f"{key}_day{day}"] = value

    OUT.mkdir(parents=True, exist_ok=True)
    archive = OUT / "frozen_run.npz"
    if not archive.exists():
        np.savez_compressed(archive, **fields)
    with np.load(archive) as saved:
        if set(saved.files) != set(fields) or any(
            not np.isfinite(value).all() or not np.array_equal(value, saved[key])
            for key, value in fields.items()
        ):
            raise ValueError("Invalid or different frozen fields. Existing archive preserved.")

    decision = dict(
        status="conditionally accepted for 1D", date="2026-12-25",
        source_revision="a53e2fd9d9a67bbbd293d4ebac6256fee3c78c07",
        command="python3 -m tools.atmosphere.freeze_1m",
        candidate=candidate.to_dict(), model=cfg.to_dict(),
        source_results_sha256=RESULTS_HASH, input_files=manifest["input_files"],
        frozen_run_sha256=compute_sha256(archive),
        all_marks_passed=results["marks"][candidate.name]["all_marks_passed"],
        deferral=dict(metric="Arabian Sea JJA 850 hPa regional direction error on 1B",
                      error_deg=results["marks"][candidate.name]["mark1_south_asia_1b"]["arabian_jja_low"],
                      limit_deg=45.0, reassess="end of 1D before 1E"),
    )
    (OUT / "manifest.json").write_text(json.dumps(decision, indent=2) + "\n")
    print(archive, len(fields), decision["frozen_run_sha256"])


if __name__ == "__main__":
    main()
