# SPDX-License-Identifier: GPL-3.0-or-later
"""Compare poleward fades and everyday climate inputs using saved weather."""
import csv
import sys
from statistics import mean
from .ocean import DEST, measure_file, measure
from .score import ROOT, OUT, read

DATA = OUT / "bands"
FADES = (35, 27, 24, 21)
TRACK = "births_yr alive120 past30 peak_med peak_p90 speed_med travel_max peak_max crossings spacing_viol over80 past55 past60 n_aug_oct s_jan_mar".split()
CITY = "p95_ms mean_ms at_least_5_pct below_3_pct rain_mm".split()


def save(filename, fields, rows):
    with (DATA / filename).open("w") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow(fields)
        writer.writerows(rows)


def tracks(holdout):
    years = (60,) if holdout else (0, 40)
    selection = DATA / "selection.txt"
    fades = (35, int(selection.read_text())) if holdout else FADES
    results = {}
    print("fade start_year", *TRACK)
    rows = []
    for fade in fades:
        for start in years:
            m = (measure("shelf-partial", start == 40) if fade == 35 and not holdout
                 else measure_file(DATA / f"{fade}-{start}.csv"))
            if set(m["annual"]) != set(range(start, start + 20)):
                raise ValueError("Unexpected year coverage")
            results[fade, start] = m
            row = [fade, start, *(round(float(m[k]), 4) for k in TRACK)]
            print(*row)
            rows.append(row)
    save("validation.csv" if holdout else "selection.csv", ["fade", "start", *TRACK], rows)
    if holdout:
        return
    def avg(f, metric):
        return mean(results[f, year][metric] for year in years)
    qualifying = [f for f in fades[1:] if
                  all(results[f,y]["safe"] and 63.7 <= results[f,y]["births_yr"] <= 85.5 and
                      results[f,y]["past30"] < results[35,y]["past30"] for y in years)
                  and avg(f,"alive120") >= max(57.72, avg(35,"alive120") - 2)]
    best = min(qualifying, key=lambda f: (abs(avg(f,"past30") - 27.43), -avg(f,"alive120")), default=None)
    print("Qualifying", qualifying, "selected", best)
    selection.write_text(f"{best}\n")


def cities():
    refs = {r["tile"]: r for r in read(ROOT.parent / "6c1/cities_summary.csv")}
    exposure = {r["city"]: float(r["ocean"]) for r in read(DEST / "terrain.csv")}
    rows = {(r["arm"], r["tile"]): r for r in read(DATA / "cities.csv")}
    for r in read(DEST / "cities.csv"):
        if r["arm"] in ("secondary", "coast"):
            rows["35-shared" if r["arm"] == "secondary" else "regional", r["tile"]] = r
    output, details = [], []
    print("arm group n", *CITY)
    for arm in ["regional"] + [f"{f}-{mode}" for f in FADES for mode in ("shared","split")]:
        for group in ("coastal", "check", "all"):
            ids = [i for i,r in refs.items() if group == "all" or r["split"] == group or
                   (group == "coastal" and exposure[r["city"]] >= .05)]
            values = [mean(abs(float(rows[arm,i][k]) - float(refs[i]["era_rain_mm" if k == "rain_mm" else k]))
                           for i in ids) for k in CITY]
            output.append([arm, group, len(ids), *(round(x, 4) for x in values)])
            print(*output[-1])
        for i, ref in refs.items():
            r = rows[arm,i]
            details.append([arm, ref["city"], round(exposure[ref["city"]], 4), ref["p95_ms"],
                            round(float(r["p95_ms"]), 3), r.get("ordinary_p95",""), r.get("typhoon_hours","")])
    save("scores.csv", ["arm","group","n",*CITY], output)
    save("sites.csv", ["arm","city","ocean","reference_p95","p95","ordinary_p95","typhoon_hours"], details)


if __name__ == "__main__":
    validation = "--holdout" in sys.argv
    tracks(validation)
    if not validation:
        cities()
