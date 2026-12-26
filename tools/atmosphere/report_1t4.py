# SPDX-License-Identifier: GPL-3.0-or-later
"""Print the 1T-4 review tables from cached Earth inputs without changing scored files."""
import json

import numpy as np

from . import run_1t4 as trial


def main():
    manifest = json.loads((trial.OUT / "manifest.json").read_text())
    for name, digest in manifest["outputs"].items():
        if trial.p.compute_sha256(trial.OUT / name) != digest:
            raise ValueError(name)
    results = json.loads((trial.OUT / "results.json").read_text())
    option = trial.m1t4.HighGroundOption(**results["best_diagnostic"]["option"])
    if option.name != "p3d_1000_2500_e5":
        raise ValueError(option.name)
    data = trial.one.load()
    states = {day: trial.m1t4.apply_high_ground(data["grid"], data["o3"][day], option)
              for day in trial.DAYS}
    e5 = trial.wind_from_states(data["broad"], data["scales"]["surface"], states)
    edge = data["groups"]["mountain edge"]
    geo, parent = data["geo"], data["parent"]
    normal = parent[:, 0] * geo["nx"] + parent[:, 1] * geo["ny"]
    half = 0.5 * np.hypot(parent[:, 0], parent[:, 1])
    inland = data["broad"](geo["land"]) > 0.95
    coefficients = json.loads((trial.one.OUT / "results.json").read_text())["splits"]

    def row(label, mask, ref, winds):
        angles = [trial.dir_matrix(w, ref) for w in winds]
        moving = mask & np.logical_and.reduce([np.isfinite(a) for a in angles])
        calm_ref = mask & (np.hypot(ref[:, 0], ref[:, 1]) < 1)
        calm_model = mask & ~calm_ref & ~moving
        cells = trial.distinct_cell_dates(data, mask.any(axis=0), moving)
        medians = " / ".join(f"{np.median(a[moving]):.2f}°" for a in angles)
        print(f"| {label} | {mask.any(axis=0).sum():,} | {mask.sum():,} | {calm_ref.sum():,} "
              f"| {calm_model.sum():,} | {moving.sum():,} | {cells:,} | {medians} |")

    def dates(tiles):
        return np.broadcast_to(tiles, normal.shape)

    pair = [data["model"], e5]
    row("Broad pooled", dates(edge & data["study"]), data["season"], pair)
    for split, key in (("registered", "test"), ("reverse", "fit")):
        mask = dates(edge & data[key])
        row(f"Fine {split}", mask, data["truth"], pair)
        coef = np.array(list(coefficients[split]["coefficients"]["surface"].values()))
        local = trial.one.apply(data, e5, trial.terrain.LADDER["surface"], coef, data["aloft_model"])
        for name, subset in (("all", True), ("inland", inland), ("coastal", ~inland),
                             ("windward", normal > half), ("lee", normal < -half),
                             ("along", np.abs(normal) <= half)):
            row(f"{split} {name}", mask & subset, data["truth"], [*pair, local])


if __name__ == "__main__":
    main()
