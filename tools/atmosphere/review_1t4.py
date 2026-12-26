# SPDX-License-Identifier: GPL-3.0-or-later
"""Print the Claude Code 1T-4 review checks. Written after scoring. Selects nothing and writes nothing."""
import numpy as np

from . import run_1t4 as trial

HIMALAYA, ROCKIES = "Himalaya and Tibet", "Rockies"


def main():
    data = trial.one.load()
    ref, o3, edge = data["season"], data["model"], data["groups"]["mountain edge"]
    options = {o.name: o for family in trial.m1t4.HIGH_GROUND_FAMILIES.values() for o in family}

    def wind(name):
        states = {d: trial.m1t4.apply_high_ground(data["grid"], data["o3"][d], options[name]) for d in trial.DAYS}
        return trial.wind_from_states(data["broad"], data["scales"]["surface"], states)

    e5, p3, slow = wind("p3d_1000_2500_e5"), wind("p3_1000_2500"), wind("slow_only")
    boxes = {k: trial.p.region_mask(data["lat"], data["lon"], b) for k, b in trial.one.RANGES.items()}
    named = [k for k, b in boxes.items() if (b & edge & data["study"]).sum() >= 50]
    halves = dict(East="test", West="fit", pooled="study")
    d_o3, d_e5 = trial.dir_matrix(o3, ref), trial.dir_matrix(e5, ref)

    def compare(label, base, new, mask):
        low, high = trial.block_sim_ci(data, ref, base, new, mask)[0]
        print(f"{label}: tiles {mask.sum():,}, similarity {trial.sim_score(base, ref, mask):.4f} -> "
              f"{trial.sim_score(new, ref, mask):.4f}, interval {low:+.4f}..{high:+.4f}")

    def direction(label, mask, ks=range(4)):
        new, base, n = trial.pairwise_dir(d_e5, d_o3, mask, ks)
        print(f"{label}: direction O3 {base:.2f} -> e5 {new:.2f}, pairs {n:,}")

    print("e5 against O3 on each half")
    for name, key in halves.items():
        mask = edge & data[key]
        compare(name, o3, e5, mask)
        direction(f"{name} Day 20", mask, [1])
        verdict = trial.evaluate_hg_checks(data, ref, o3, slow, e5, data[key], boxes, named)
        print(f"{name}: ranges {verdict['wins']}/{verdict['of']}, checks {verdict['checks']}")

    print("e5 against O3 with ranges left out")
    for drop in ((ROCKIES,), (HIMALAYA,), (ROCKIES, HIMALAYA)):
        for name, key in halves.items():
            mask = edge & data[key] & ~np.logical_or.reduce([boxes[k] for k in drop])
            compare(f"{name} without {', '.join(drop)}", o3, e5, mask)
            direction(f"{name} without {', '.join(drop)}", mask)

    print("e5 against O3 by ground height")
    study = edge & data["study"]
    for low, high in ((-1000, 1000), (1000, 1500), (1500, 2500), (2500, 9000)):
        mask = study & (data["ground"] >= low) & (data["ground"] < high)
        print(f"share {mask.sum() / study.sum():.1%}")
        compare(f"{low} to {high} m", o3, e5, mask)
        direction(f"{low} to {high} m", mask)

    print("Half drag relief against the same rule without it")
    for name, key in halves.items():
        compare(name, p3, e5, edge & data[key])

    print("e5 direction at slow-only speed against slow only")
    speed = lambda w: np.hypot(w[:, 0], w[:, 1])[:, None]
    turned = e5 / np.maximum(speed(e5), 1e-9) * speed(slow)
    for name, key in halves.items():
        compare(name, slow, turned, edge & data[key])


if __name__ == "__main__":
    main()
