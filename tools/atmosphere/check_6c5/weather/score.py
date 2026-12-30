# SPDX-License-Identifier: GPL-3.0-or-later
"""Summarize saved 6C-5 tracks and city weather against existing observations."""
import csv
from collections import defaultdict
from pathlib import Path
import numpy as np
from ...report_6c4 import load_3c6_observed, storm_metrics

ROOT = Path(".local/atmosphere/6c5")
OUT = ROOT / "weather"


def read(path):
    with path.open() as f:
        yield from csv.DictReader(f)


def tracks():
    keys = "births_yr speed_med turn_med alive120 peak_med peak_p90 past30 n_aug_oct s_jan_mar crossings peak_max travel_max west48".split()
    def show(name, data):
        print(name, *(f"{data[k]:.2f}" if k in data else "-" for k in keys))
    print("arm", *keys)
    show("observed", load_3c6_observed())
    prior = {r["world"]: float(r["max_travel_ms"]) for r in read(ROOT / "tracks.csv") if r["arm"] == "raw"}
    for world in ("era5", "real", "11-dev", "parity-beta"):
        arms = {"era5": ["raw"], "real": ["raw", "steer", "regional"]}.get(world, ["raw", "steer"])
        for arm in arms:
            label = f"{world}-{arm}"
            paths = defaultdict(list)
            travel = prior[world] if arm == "raw" else 0.
            for r in read((ROOT if arm == "raw" else OUT) / f"{label}.csv"):
                travel = max(travel, float(r.get("travel", 0)))
                paths[r["id"]].append(dict(tick=int(r["tick"]), lon=float(r["lon"]), lat=float(r["lat"]),
                                            v=float(r["wind_ms"]), land=float(r.get("land", 0))))
            # Earlier raw paths omit land fractions, so omit landfall for every arm.
            metrics = storm_metrics(paths, 20, apart=10)
            metrics["travel_max"] = travel
            metrics["west48"] = 100 * np.mean([(p[8]["lon"] - p[0]["lon"] + 180) % 360 < 180
                                                for p in paths.values() if len(p) > 8])
            show(label, metrics)


def cities():
    obs = {r["tile"]: r for r in read(ROOT.parent / "6c1/cities_summary.csv")}
    rows = {(r["tile"], r["arm"]): r for r in read(OUT / "cities.csv")}
    keys = "mean_ms below_3_pct at_least_5_pct p95_ms rain_mm winter_c summer_c wet_hours snow_hours".split()
    print("split arm MAE", *keys)
    for split in ("calibration", "check", "all"):
        for arm in ("raw", "regional", "era5"):
            differences = []
            for tile, ref in obs.items():
                if split != "all" and ref["split"] != split:
                    continue
                target = {**ref, **{k: ref["era_" + k] for k in keys[4:7]},
                          **{k: rows[tile, "era5"][k] for k in keys[7:]}}
                differences.append([float(rows[tile, arm][k]) - float(target[k]) for k in keys])
            print(split, arm, *(f"{v:.3f}" for v in np.abs(differences).mean(0)))
    for tile, ref in obs.items():
        def report(key, target):
            return " ".join(f"{float(v):.2f}" for v in [ref[target], rows[tile, "raw"][key], rows[tile, "regional"][key]])
        print(ref["city"], report("mean_ms", "mean_ms"), report("rain_mm", "era_rain_mm"))


if __name__ == "__main__":
    tracks()
    cities()
