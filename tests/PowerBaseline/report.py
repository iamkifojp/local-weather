# SPDX-License-Identifier: GPL-3.0-or-later
"""Summarize complete 4F-1 power traces and replay the same load on each station."""
import csv
from itertools import groupby
import json
from math import isfinite
from pathlib import Path
import sys

ROOT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(".local/atmosphere/4f")
STEP = 250
HOURS = STEP / 2500
DAYS = STEP / 60000
SAMPLES = 60 * 60000 // STEP


def read(profile):
    run = max((ROOT / "reports" / profile).glob("pickle-*"), key=lambda p: p.stat().st_mtime)
    verdict = json.loads((run / "pickle-reports" / "summary.json").read_text())
    if (verdict["exitReason"] != "passed" or verdict["passed"] != 1 or
            any(verdict[k] for k in ("failed", "skipped", "flaky"))):
        raise ValueError(f"{profile}: missing clean verdict for {run}")
    with (ROOT / profile / "power.csv").open() as f:
        rows = list(csv.DictReader(f))
    if len(rows) != SAMPLES:
        raise ValueError(f"{profile}: expected {SAMPLES} samples, found {len(rows)}")
    first = int(rows[0]["tick"])
    for i, row in enumerate(rows):
        if int(row["tick"]) != first + STEP * i:
            raise ValueError(f"{profile}: bad interval {i}")
        for k in ("windW", "solarW", "glow", "wind", "temperature", "storedWd", "noise", "blend"):
            row[k] = float(row[k])
            if not isfinite(row[k]):
                raise ValueError(f"{profile}: invalid {k} at {i}")
        for k in ("windFault", "solarFault", "batteryFault", "roofed"):
            if row[k] not in ("True", "False"):
                raise ValueError(f"{profile}: invalid {k} at {i}")
            row[k] = row[k] == "True"
        previous = rows[i-1]["storedWd"] if i else 300
        if not row["roofed"] or (previous - row["storedWd"] >= .1 and not row["batteryFault"]):
            raise ValueError(f"{profile}: battery exposure or discharge at {i}")
        if not (0 <= row["windW"] <= 3450.01 and 0 <= row["solarW"] <= 1700.01):
            raise ValueError(f"{profile}: invalid output at {i}")
    return rows


def longest(flags):
    return max((sum(1 for _ in group) for low, group in groupby(flags) if low), default=0) * HOURS


def storage(rows, output):
    # Wd in storage. Supply the base load first, then cooling. The live battery
    # measures equipment state only. Never count its charge again in this replay.
    stored = 300
    unmet = hot = cooling_unmet = energy = spill = 0
    short = []
    for row, watts in zip(rows, output):
        cooling = row["temperature"] > 30
        load = 1000 + 200 * cooling
        hot += cooling
        stored = max(0, stored - 5 * DAYS)
        net = watts - load
        deficit = max(0, -net - stored / DAYS)
        if net > 0:
            spill += max(0, net - (600 - stored) / (0.5 * DAYS)) * HOURS
        stored = min(600, max(0, stored + net * DAYS * (0.5 if net > 0 else 1)))
        short.append(deficit > 1e-6)
        unmet += short[-1]
        cooling_unmet += cooling and short[-1]
        energy += deficit * HOURS
    return dict(unmet_h=unmet * HOURS, longest_shortfall_h=longest(short),
                hot_h=hot * HOURS, cooling_short_h=cooling_unmet * HOURS,
                unmet_kWh=energy / 1000, curtailed_kWh=spill / 1000, end_Wd=stored)


def output_stats(values, cap):
    low = [w < cap * .1 for w in values]
    return dict(mean_W=sum(values) / len(values), peak_W=max(values),
                energy_kWh=sum(values) * HOURS / 1000,
                cap_pct=100 * sum(w >= cap - .01 for w in values) / len(values),
                below10_h=sum(low) * HOURS, longest_low_h=longest(low),
                zero_h=sum(w == 0 for w in values) * HOURS)


def report(rows):
    w = [r["windW"] for r in rows]
    s = [r["solarW"] for r in rows]
    both = [a + b for a, b in zip(w, s)]
    result = dict(start=int(rows[0]["tick"]) - STEP, end=int(rows[-1]["tick"]),
                  wind=output_stats(w, 3450), solar=output_stats(s, 1700),
                  combined=output_stats(both, 5150), replay=storage(rows, both),
                  max_drop_Wd=max(a["storedWd"]-b["storedWd"] for a,b in zip(rows, rows[1:])),
                  unroofed_samples=sum(not r["roofed"] for r in rows),
                  equipment_flags={k:sum(r[k] for r in rows)
                                   for k in ("windFault","solarFault","batteryFault")},
                  dark_panel_in_light=sum(r["glow"] > .01 and r["solarW"] == 0 for r in rows))
    # A counterfactual using the measured map wind and sky. These are not actual
    # generator readings. They also omit the 250-tick turbine cache lag.
    ideal = [2300 * min(1.5,r["wind"]) + 1700 * min(1,r["glow"]) for r in rows]
    result["idealized_replay"] = storage(rows, ideal)
    result["idealized_mean_W"] = sum(ideal) / len(rows)
    result["by_weather"] = {}
    for name in sorted({r["weather"] for r in rows}):
        subset = [r for r in rows if r["weather"] == name and r["blend"] == 1]
        if subset:
            result["by_weather"][name] = dict(hours=len(subset)*HOURS,
                wind_W=sum(r["windW"] for r in subset)/len(subset),
                capped_pct=100*sum(r["windW"] >= 3449.99 for r in subset)/len(subset))
    return result


def main():
    profiles = {name:read(name) for name in ("vanilla", "v11", "v12")}
    # GenDate.TimeZoneAt rounds longitude / 15. The selected coasts are
    # 21.96736 E and 137.4818 E. The start ticks differ by eight local hours.
    offsets = {"vanilla": 1, "v11": 9, "v12": 9}
    starts = {int(rows[0]["tick"]) + offsets[name] * 2500 for name, rows in profiles.items()}
    # One tick of frame scheduling jitter is 1/250 of a reading and
    # 1/2500 of an in-game hour. Preserve the raw timestamps and quantify it.
    if max(starts) - min(starts) > 1:
        raise ValueError("Local calendar mismatch. Check longitudes and start times.")
    pairs = list(zip(profiles["v11"], profiles["v12"]))
    delta = {int(a["tick"]) - int(b["tick"]) for a, b in pairs}
    max_noise_gap = max(abs(a["noise"] - b["noise"]) for a, b in pairs)
    if len(delta) != 1 or max_noise_gap > .001:
        raise ValueError("Planetsmith samples have drifted or use different wind sequences")
    print("1.1 minus 1.2 ticks", delta.pop(), "max absolute noise difference", max_noise_gap)
    results = {name:report(rows) for name,rows in profiles.items()}
    with (ROOT / "quadrums.csv").open("w") as out:
        writer = csv.writer(out)
        writer.writerow(["profile", "quadrum", "wind_kWh", "solar_kWh", "combined_kWh"])
        for name, rows in profiles.items():
            for i, quarter in enumerate(("Aprimay", "Jugust", "Septober", "Decembary")):
                period = [r for r in rows if (int(r["tick"]) + offsets[name]*2500) // 900000 % 4 == i]
                if len(period) != SAMPLES // 4:
                    raise ValueError("Incomplete quadrum")
                wind, solar = [sum(r[k] for r in period) * HOURS / 1000 for k in ("windW", "solarW")]
                writer.writerow([name, quarter, wind, solar, wind + solar])
    with (ROOT / "results.json").open("w") as out:
        json.dump(results, out, indent=2)
    with (ROOT / "energy.csv").open("w") as out:
        writer = csv.writer(out)
        writer.writerow(["profile","day","wind_kWh","solar_kWh","combined_kWh"])
        for name, rows in profiles.items():
            for day in range(60):
                period = rows[day*240:(day+1)*240]
                wind, solar = [sum(r[k] for r in period)*HOURS/1000 for k in ("windW","solarW")]
                writer.writerow([name,day+1,wind,solar,wind+solar])
    for name, r in results.items():
        print(name, 'mean W', *(round(r[k]["mean_W"], 1) for k in ("wind","solar","combined")),
              'unmet hours', round(r["replay"]["unmet_h"],1))


if __name__ == "__main__":
    main()
