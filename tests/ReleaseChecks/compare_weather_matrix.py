"""Judge the paired five-year weather matrix against the R1b targets."""
import argparse
from itertools import product
import json
import math
from pathlib import Path
from statistics import mean, stdev


SITES = {
    "tropical_monsoon": 53393,
    "non_monsoon_control": 39151,
    "southern_monsoon": 65731,
    "cold_coast": 10428,
    "desert_coast": 8689,
    "mixed_snow_rain": 94487,
}
WARM_SITES = {"tropical_monsoon", "southern_monsoon"}
SEEDS = {site: range(5122, 5322 if site in WARM_SITES else 5222) for site in SITES}
PRESETS = ("ApiOnly", "Balanced", "Realistic", "Extreme")
FIXTURE_FIELDS = (
    "Tile", "Biome", "Longitude", "Latitude", "World", "WorldgenSeed",
    "StartGameTick", "StartAbsTick", "SummerHours", "WinterHours",
)
METRICS = (
    "RainPct", "SummerRainPct", "WinterRainPct", "SeparationPoints",
    "LongestDryHours", "FogHours", "SnowHours",
)
# Two-sided 95% Student t critical values for the two fixed sample sizes.
T_975 = {100: 1.9842169515086827, 200: 1.9719565442493950}
DRIFT_LIMIT = 2.0
SEPARATION_MINIMUM = 5.0


def load_report(path, presets):
    rows = {}
    for row in json.loads(path.read_text(encoding="utf-8")):
        key = (row["Preset"], row["Site"], row["WeatherSeed"], row["ElapsedYear"])
        if key in rows:
            raise ValueError(f"{path}: duplicate row {key}")
        if (row["Tile"] != SITES[row["Site"]] or row["World"] != "local-weather-parity-beta"
                or row["WorldgenSeed"] != 5122 or row["StartGameTick"] != 600_000):
            raise ValueError(f"{path}: unexpected fixture for {key}")
        expected_hours = 7200 if row["ElapsedYear"] == 0 else 1440
        if abs(row["SummerHours"] + row["WinterHours"] - expected_hours) > 1e-6:
            raise ValueError(f"{path}: wrong duration for {key}")
        rows[key] = row
    expected = {(preset, site, seed, year) for site, seeds in SEEDS.items()
                for preset, seed, year in product(presets, seeds, range(6))}
    if rows.keys() != expected:
        raise ValueError(f"{path}: missing {sorted(expected - rows.keys())}, extra {sorted(rows.keys() - expected)}")
    return rows


def check_pairing(absent, present):
    for (_, site, seed, year), baseline in absent.items():
        for preset in PRESETS:
            trial = present[preset, site, seed, year]
            fields = (baseline.keys() | trial.keys()) - {"Preset"} if preset == "ApiOnly" else FIXTURE_FIELDS
            differences = [field for field in fields if baseline.get(field) != trial.get(field)]
            if differences:
                raise ValueError(f"{preset} {site} seed {seed} year {year}: mismatched {', '.join(sorted(differences))}")

    print(f"Verified {len(absent)} absent/API-only row pairs and {len(present)} paired present rows.")


def interval(values):
    n = len(values)
    center = mean(values)
    radius = T_975[n] * stdev(values) / math.sqrt(n)
    return center, center - radius, center + radius


def paired_interval(pairs, metric):
    if any(control[metric] is None or trial[metric] is None for control, trial in pairs):
        return None
    return interval([trial[metric] - control[metric] for control, trial in pairs])


def report_interval(result):
    if result is None:
        return "unavailable"
    center, low, high = result
    return f"{center:+.3f} [{low:+.3f}, {high:+.3f}]"


def check_balanced(site, pairs, estimates):
    if site in WARM_SITES:
        drift = estimates["RainPct"]
        separation = estimates["SeparationPoints"]
        return {
            "annual rain drift": drift is not None and drift[1] >= -DRIFT_LIMIT and drift[2] <= DRIFT_LIMIT,
            "seasonal separation gain": separation is not None and separation[1] >= SEPARATION_MINIMUM,
        }
    if site == "non_monsoon_control":
        return {"control rain and separation": all(
            abs(trial["RainPct"] - control["RainPct"]) < 0.01
            and abs(trial["SeparationPoints"] - control["SeparationPoints"]) < 0.01
            for control, trial in pairs
        )}
    if site == "cold_coast":
        fog = estimates["FogHours"]
        return {"fog gain": fog is not None and fog[1] > 0.0}
    if site == "desert_coast":
        return {"zero desert fog": all(control["FogHours"] == trial["FogHours"] == 0.0 for control, trial in pairs)}
    return {}  # Mixed-site rain and snow are descriptive.


def evaluate(absent, present):
    failed = []
    print("Five-year paired means and two-sided 95% intervals (preset − absent), one value per weather seed.")
    print("Rain percentages and seasonal separation in points, durations in hours.")
    for site, seeds in SEEDS.items():
        for preset in PRESETS:
            pairs = [(absent["Absent", site, seed, 0], present[preset, site, seed, 0]) for seed in seeds]
            estimates = {metric: paired_interval(pairs, metric) for metric in METRICS}
            print(f"{site} {preset} n={len(pairs)} " + "; ".join(
                f"{metric} {report_interval(result)}" for metric, result in estimates.items()))
            if preset == "Balanced":
                for target, passed in check_balanced(site, pairs, estimates).items():
                    print(f"  {'PASS' if passed else 'FAIL'} {target}")
                    if not passed:
                        failed.append(f"{site}: {target}")
    if failed:
        print("Failed weather targets: " + "; ".join(failed))
    return int(bool(failed))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("absent", type=Path)
    parser.add_argument("present", type=Path)
    args = parser.parse_args()
    absent = load_report(args.absent, ("Absent",))
    present = load_report(args.present, PRESETS)
    check_pairing(absent, present)
    return evaluate(absent, present)


if __name__ == "__main__":
    raise SystemExit(main())
