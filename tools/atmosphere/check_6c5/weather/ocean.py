# SPDX-License-Identifier: GPL-3.0-or-later
"""Select on the first 20 years. Report a separate period and the city comparisons."""
import csv
from collections import defaultdict
import sys
import numpy as np
from .score import OUT, ROOT, read, load_3c6_observed, storm_metrics

DEST = OUT / "ocean"
SCREEN = ("regional", "original", "mean", "span", "partial", "shelf", "shelf-partial")


def measure(arm, later):
    path = DEST / (arm + ("-40" if later else "") + ".csv")
    if arm == "regional" and not later:
        path = OUT / "real-regional.csv"
    return measure_file(path)


def measure_file(path):
    paths = defaultdict(list)
    maximum = 0
    for r in read(path):
        maximum = max(maximum, float(r["travel"]))
        paths[r["id"]].append(dict(tick=int(r["tick"]), lon=float(r["lon"]), lat=float(r["lat"]),
                                    v=float(r["wind_ms"]), land=float(r["land"])))
    m = storm_metrics(paths, 20, apart=10)
    m["travel_max"] = maximum
    m["alive48"] = 100*np.mean([len(p) >= 9 for p in paths.values()])
    m["alive120_count"] = sum(len(p) >= 21 for p in paths.values())
    m["over80"] = 100 * np.mean([max(q["v"] for q in p) > 80 for p in paths.values()])
    m["retained"] = 100 * m["alive120"] / m["alive48"] if m["alive48"] else 0
    by_year = defaultdict(list)
    for path in paths.values():
        by_year[path[0]["tick"] // (2500 * 1440)].append(len(path) >= 21)
    m["annual"] = {year: 100 * np.mean(values) for year, values in by_year.items()}
    m["safe"] = m["crossings"] == 0 and maximum < 30 and m["peak_max"] <= 100
    return m


def cities():
    obs = {r["tile"]: r for r in read(ROOT.parent / "6c1/cities_summary.csv")}
    rows = {(r["tile"], r["arm"]): r for f in (OUT, DEST) for r in read(f / "cities.csv")}
    names = list(dict.fromkeys(k for i,k in rows if k != "era5"))
    keys = "rain_mm wet_hours snow_hours mean_ms below_3_pct at_least_5_pct p95_ms".split()
    print("MAE", *keys)
    for group in ("calibration", "check", "all"):
        for name in names:
            diffs = []
            for i, ref in obs.items():
                if group != "all" and group != ref["split"]:
                    continue
                target = {**ref, "rain_mm": ref["era_rain_mm"],
                          **{k: rows[i,"era5"][k] for k in keys[1:3]}}
                diffs.append([float(rows[i,name][k]) - float(target[k]) for k in keys])
            print(group, name, *np.round(np.mean(np.abs(diffs), axis=0), 3))
    print("city ERA5", *names)
    for i, ref in obs.items():
        print(ref["city"], ref["era_rain_mm"], *(round(float(rows[i,n]["rain_mm"]), 1) for n in names))


def main(later):
    chosen = DEST / "selected.txt"
    arms = list(dict.fromkeys(["regional", chosen.read_text().strip(), "shelf-partial"])) if later else SCREEN
    ms = {arm: measure(arm, later) for arm in arms}
    keys = "births_yr alive48 alive120 alive120_count peak_med peak_p90 past30 landfall n_aug_oct s_jan_mar speed_med travel_max peak_max crossings retained spacing_viol n_jan_mar s_jul_sep turn_med turn_gt45 band_20_25 past55 past60 over80".split()
    print("arm", *keys)
    with (DEST / ("later.csv" if later else "screen.csv")).open("w") as f:
        w = csv.writer(f)
        w.writerow(["arm"] + keys)
        for arm, m in ms.items():
            w.writerow([arm] + [m[k] for k in keys])
            print(arm, *(round(float(m[k]), 2) for k in keys))
    if later:
        base = ms["regional"]["annual"]
        for arm, m in ms.items():
            gains = [m["annual"][y] - base[y] for y in base]
            print(arm, "years ahead of control", sum(v > 0 for v in gains), "median gain", round(float(np.median(gains)), 2))
        cities()
        return
    base = ms["regional"]
    obs = load_3c6_observed()
    valid = [a for a,m in ms.items() if m["safe"] and m["births_yr"] >= base["births_yr"]
             and m["peak_med"] >= base["peak_med"]]
    best = min(valid, key=lambda a: tuple(abs(ms[a][k] - obs[k]) for k in ("alive120", "peak_med")))
    chosen.write_text(best + "\n")
    print("Selected", best)


if __name__ == "__main__":
    main("--later" in sys.argv)
