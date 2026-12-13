"""Verify paired survival inputs and report treatment-minus-absent results."""

import argparse
from collections import Counter
import json
from pathlib import Path
from statistics import mean


WINDOWS = ("Midsummer", "AutumnShoulder")
SITES = {"temperate coast": 13527, "temperate interior": 43654, "frost margin": 25676, "desert interior": 50893}
QUERIES = "v1 active=TileClimate, Seasons, Conditions, Modifiers"
MODES = ("Absent", QUERIES, QUERIES + ", SeasonalRain, CoastalFog, DailyTemperature")
INPUTS = ("Site", "Tile", "Slot", "Def", "Cell", "ColdThresholdC")


def read(path):
    return json.loads(path.read_text(encoding="utf-8"))


def load(profile, mode, local_weather_loaded):
    report = read(profile / "survival-report.json")
    if report["Mode"] != mode or report["LocalWeatherLoaded"] != local_weather_loaded:
        raise ValueError(f"{profile}: unexpected Local Weather capabilities {report['Mode']}")
    windows = {entry["Window"]: entry for entry in report["Windows"]}
    if set(windows) != set(WINDOWS):
        raise ValueError(f"{profile}: wrong survival windows")
    crops = {}
    for window in WINDOWS:
        entries = read(profile / f"survival-crops-{window}.json")
        for crop in entries:
            key = (window, crop["Site"], crop["Slot"])
            if key in crops or crop["ColdThresholdC"] != crop["AssignedThresholdC"]:
                raise ValueError(f"{profile}: duplicate crop or wrong threshold {key}")
            crops[key] = crop
        summaries = {site["Site"]: site for site in windows[window]["Sites"]}
        for site, tile in SITES.items():
            group = [crop for crop in entries if crop["Site"] == site]
            if ({crop["Slot"] for crop in group} != set(range(100))
                    or any(crop["Tile"] != tile for crop in group)
                    or sum(crop["Final"] is not None for crop in group) != summaries[site]["AliveCrops"]):
                raise ValueError(f"{profile}: wrong crop cohort at {window} {site}")
    if len(crops) != len(WINDOWS) * len(SITES) * 100:
        raise ValueError(f"{profile}: extra crops in reports")
    fixture = (report["World"], report["WorldgenSeed"], report["AwayTile"], report["LocalTile"], tuple(
        tuple(windows[w][field] for field in ("StartGameTick", "StartAbsTick", "WeatherSeed")) for w in WINDOWS
    ))
    return fixture, crops


def causes(crops):
    return ", ".join(f"{cause}={count}" for cause, count in sorted(
        Counter(crop["Loss"]["Cause"] for crop in crops if crop["Loss"]).items())) or "none"


def compare(control, trial, label):
    if control[0] != trial[0]:
        raise ValueError(f"{label}: survival world, season or RNG inputs do not pair")
    for key, absent_crop in control[1].items():
        if any(absent_crop[field] != trial[1][key][field] for field in INPUTS):
            raise ValueError(f"{label}: unpaired crop {key}")
    print(f"{label} minus absent (100 paired crops per site and window)")
    for window in WINDOWS:
        for site in SITES:
            pairs = [(control[1][window, site, slot], trial[1][window, site, slot]) for slot in range(100)]
            only_trial = sum(a["Final"] is not None and b["Final"] is None for a, b in pairs)
            only_absent = sum(a["Final"] is None and b["Final"] is not None for a, b in pairs)
            growth_deltas = [b["Final"]["Growth"] - a["Final"]["Growth"] for a, b in pairs
                             if a["Final"] is not None and b["Final"] is not None]
            growth = f"{mean(growth_deltas):+.3f} (n={len(growth_deltas)})" if growth_deltas else "unavailable"
            print(f"{window} {site}: crop loss {only_trial - only_absent:+d}, "
                  f"lost only in {label} {only_trial}, lost only in absent {only_absent} "
                  f"(absent {causes(a for a, _ in pairs)}; {label} {causes(b for _, b in pairs)}); "
                  f"mean final growth difference among joint survivors {growth}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    for label in ("absent", "apionly", "balanced"):
        parser.add_argument(label, type=Path)
    args = parser.parse_args()
    absent, apionly, balanced = [load(profile, mode, index != 0) for index, (profile, mode) in enumerate(
        zip((args.absent, args.apionly, args.balanced), MODES, strict=True)
    )]
    compare(absent, apionly, "API-only")
    compare(absent, balanced, "Balanced")


if __name__ == "__main__":
    main()
