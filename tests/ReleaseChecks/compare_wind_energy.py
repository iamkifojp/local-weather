"""Score the 10d Pickle CSVs. Exit 1 for a usefulness miss, error on incomplete evidence."""
import csv
import math
import sys
from collections import defaultdict
from pathlib import Path

WORLDS = {
    "local-weather-parity-beta": [180, 87962, 62899, 110861, 5457, 91525, 24663, 38364, 54185, 37100, 28975, 95363],
    "local-weather-wind-10a-north": [3898, 46133, 42272, 10241, 84678, 99344, 23357, 12004, 112068, 90976, 54807],
    "local-weather-wind-10a-south": [3898, 112514, 15061, 46450, 79029, 105506, 108491, 1262, 2523, 56995, 42578],
}
SITES = "doldrums trade_winds horse_latitudes westerlies_stormtrack polar_easterlies sea_facing_coast leeward_coast strong_monsoon strong_contrast inland_plain mountain southern_control".split()
MODES = ("fixed_clear", "live_weather")
ARMS = "neutral belt_low belt_high exposed belt pair full live".split()
LIMITS = {"0.10": 3, "0.30": 8}
CONTROL = ("vanilla", "0.00")


def histories(folder, seed, expected, arms=ARMS):
    groups = defaultdict(dict)
    with (folder / f"paired-{seed}.csv").open() as stream:
        for row in csv.DictReader(stream):
            site = row["archetype"]
            group = groups[site, row["weatherMode"]]
            key = row["arm"], row["strength"]
            if row["seed"] != seed or key in group or row["phaseOffset"] != "0" or row["noiseVariant"] != "0":
                raise ValueError(f"Unexpected trial {row}")
            group[key] = row
    if set(groups) != {(site, mode) for site in expected for mode in MODES}:
        raise ValueError(f"Unexpected sites or modes for {seed}")
    for (site, mode), rows in groups.items():
        label = f"{seed}/{site}/{mode}"
        if set(rows) != {CONTROL} | {(a, k) for a in arms for k in LIMITS}:
            raise ValueError(f"Incomplete comparison {label}")
        for field in ("tileId", "perlinSeed", "startAbsTick"):
            if len({row[field] for row in rows.values()}) != 1:
                raise ValueError(f"Unmatched {field} at {label}")
        if int(rows[CONTROL]["tileId"]) != expected[site]:
            raise ValueError(f"Fixture changed at {label}")
        energy = {key: tuple(float(row[col]) for col in ("annualWh", "q0Wh", "q1Wh", "q2Wh", "q3Wh"))
                  for key, row in rows.items()}
        if not all(math.isfinite(v) and v > 0 for values in energy.values() for v in values):
            raise ValueError(f"Invalid energy at {label}")
        yield site, mode, label, energy, rows


def evaluate(folder):
    results = defaultdict(list)
    failed = False
    for seed, tiles in WORLDS.items():
        for site, mode, label, energy, _ in histories(folder, seed, dict(zip(SITES, tiles))):
            vanilla = energy[CONTROL]
            for k, limit in LIMITS.items():
                def delta(high, low, i=0):
                    return 100 * (energy[high, k][i] - energy[low, k][i]) / vanilla[i]

                if energy["neutral", k] != vanilla or energy["full", k] != energy["live", k]:
                    raise ValueError(f"Control mismatch {label} {k}")
                for arm in ARMS:
                    change = delta(arm, "neutral")
                    if abs(change) > 100 * float(k):
                        raise ValueError(f"Ceiling breach {label} {k} {arm}")
                    results[mode, k, "all arms"].append((change, None))
                if k == "0.10":
                    if delta("exposed", "neutral") < 3:
                        print(f"Exposure miss {label} tile {WORLDS[seed][SITES.index(site)]}")
                    results[mode, k, "Belt"].append((delta("belt_high", "belt_low"), 3))
                    results[mode, k, "Exposure"].append((delta("exposed", "neutral"), 3))
                    if site == "sea_facing_coast":
                        print(f"{label} annual {delta('pair', 'belt'):.3f}")
                        results[mode, k, "Coast"].append((delta("pair", "belt"), 3))
                if site == "strong_monsoon":
                    # Subtract within each quadrum before taking the range.
                    increments = [delta("full", "pair", i) for i in range(1, 5)]
                    spread = max(increments) - min(increments)
                    results[mode, k, "Monsoon"].append((spread, limit))
                    print(f"{label} {k} annual {delta('full', 'pair'):.3f} spread {spread:.3f}")
    for key, pairs in sorted(results.items()):
        values = [v for v, _ in pairs]
        misses = sum(limit is not None and v < limit for v, limit in pairs)
        failed |= misses > 0
        print(*key, f"{min(values):.3f} to {max(values):.3f}, {misses}/{len(values)} misses")
    return int(failed)


if __name__ == "__main__":
    try:
        sys.exit(evaluate(Path(sys.argv[1])))
    except (OSError, ValueError, KeyError, IndexError) as exc:
        print(f"Invalid wind evidence: {exc}", file=sys.stderr)
        sys.exit(2)
