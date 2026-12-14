"""Check the Task 12b gate. Arguments are the four Pickle profile directories."""
import argparse
import json
import math
from itertools import product
from pathlib import Path
from statistics import median

from compare_weather_matrix import SITES as ORIGINAL

SITES = {**ORIGINAL, "wet_900": 79912, "wet_1200": 13726, "wet_1600": 99466,
         "wet_2000": 91324, "mild_1100": 62884}

PRESETS = ("ApiOnly", "Gentle", "Balanced", "Realistic", "Extreme")
SEEDS = range(953100, 953300)
LIMIT = 2.00
QUADRUMS = ("Aprimay", "Jugust", "Septober", "Decembary")


def fails_rain_limits(predicted, actual):
    if abs(predicted - actual) > LIMIT:
        return True
    return max(predicted, actual) >= 1 and (predicted > 1.5 * actual or actual > 1.5 * predicted)


def load(directory, filename, presets, odyssey):
    path = directory / filename
    rows = {}
    measured = filename == "quadrums.json"
    for row in json.loads(path.read_text()):
        key = (row["Preset"], row["Site"])
        if row["Tile"] != SITES[row["Site"]]:
            raise ValueError(f"{path}: wrong tile for {key}")
        if measured:
            key += (row["Seed"],)
            if row["Odyssey"] != odyssey or row["TotalTicks"] != [5 * 900000] * 4:
                raise ValueError(f"{path}: incorrect DLC or duration for {key}")
            for q, total in enumerate(row["TotalTicks"]):
                rain, snow = row["RainTicks"][q], row["SnowTicks"][q]
                if min(rain, snow) < 0 or rain + snow > total:
                    raise ValueError(f"{path}: invalid precipitation for {key}")
        if key in rows:
            raise ValueError(f"{path}: duplicate {key}")
        rows[key] = row
    expected = set(product(presets, SITES, SEEDS) if measured else product(presets, SITES))
    if rows.keys() != expected:
        raise ValueError(f"{path}: incomplete or unexpected matrix")
    return rows


def compare(control, present, odyssey, misses):
    absent = load(control, "quadrums.json", ["Absent"], odyssey)
    trials = load(present, "quadrums.json", PRESETS, odyssey)
    predictions = load(present, "estimates.json", PRESETS, odyssey)
    print("Odyssey" if odyssey else "Core")
    timings = [row["Milliseconds"] for row in predictions.values()]
    if any(not math.isfinite(t) or t <= 0 for t in timings):
        raise ValueError("Missing uncached timing")
    print(f"Uncached n={len(timings)}, median {median(timings):.4f} ms, worst {max(timings):.4f} ms")
    words = set()
    raw_misses = 0
    for site, tile in SITES.items():
        baseline = predictions["ApiOnly", site]["Year"]["Absent"]
        for preset in PRESETS:
            year = predictions[preset, site]["Year"]
            if preset == "ApiOnly" and year["Local"] != baseline:
                raise ValueError(f"{tile}: API-only estimate changed")
            for q in range(4):
                if year["Absent"][q]["Reliable"] != baseline[q]["Reliable"]:
                    raise ValueError(f"{tile}: absent fallback depends on {preset}")
                for kind in ("Rain", "Snow"):
                    if not math.isclose(year["Absent"][q][kind], baseline[q][kind], abs_tol=1e-6):
                        raise ValueError(f"{tile}: absent prediction depends on {preset}")
            for seed in SEEDS:
                row = trials[preset, site, seed]
                reference = absent["Absent", site, seed]
                fields = reference.keys() - {"Preset"} if preset == "ApiOnly" else (
                    "Tile", "Biome", "Longitude", "Latitude", "StartAbsTick")
                if any(row[k] != reference[k] for k in fields):
                    raise ValueError(f"{tile} {preset} {seed}: unmatched control")

        for preset in ("Absent", *PRESETS):
            rows = absent if preset == "Absent" else trials
            estimate = baseline if preset == "Absent" else predictions[preset, site]["Year"]["Local"]
            for q, name in enumerate(QUADRUMS):
                reportable = estimate[q]["TypicalRain"]
                expected = estimate[q]["Rain"] if estimate[q]["Reliable"] else None
                if reportable != expected:
                    raise ValueError(f"{tile}: incompatible rain fallback")
                if reportable is None:
                    words.add((tile, preset, name))
                values = []
                for kind in ("Rain", "Snow"):
                    measured = sum(rows[preset, site, seed][kind + "Ticks"][q] for seed in SEEDS)
                    actual = 100 * measured / (len(SEEDS) * 5 * 900000)
                    predicted = 100 * estimate[q][kind]
                    if not 0 <= predicted <= 100:
                        raise ValueError(f"{tile}: invalid {kind} estimate")
                    values.append(f"{kind} {predicted:.4f}/{actual:.4f}")
                    if kind == "Rain":
                        error = abs(predicted - actual)
                        failed = fails_rain_limits(predicted, actual)
                        raw_misses += failed
                        if failed and reportable is not None:
                            misses.add((odyssey, tile, preset, name))
                print(tile, preset, name, *values, f"error {error:.5f}", "miss" if failed else "pass",
                      "words" if reportable is None else "number")
    print(f"Raw misses {raw_misses}, words only {len(words)}", sorted(words))
    return timings


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for key in ("absent", "core", "odyssey_absent", "odyssey"):
        parser.add_argument(key, type=Path)
    args = parser.parse_args()
    misses = set()
    print("Percent of time, estimate/game. Error in rain percentage points.")
    times = compare(args.absent, args.core, False, misses)
    times += compare(args.odyssey_absent, args.odyssey, True, misses)
    print(f"Combined n={len(times)}, median {median(times):.4f} ms, worst {max(times):.4f} ms")
    print("Out-of-tolerance numbers:", sorted(misses))
    raise SystemExit(bool(misses))
