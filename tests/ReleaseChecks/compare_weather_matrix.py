"""Verify the absent/API-only parity and input pairing of the two Pickle reports."""
import argparse
from itertools import product
import json
from pathlib import Path


SITES = {
    "tropical_monsoon": 53393,
    "non_monsoon_control": 39151,
    "southern_monsoon": 65731,
    "cold_coast": 10428,
    "desert_coast": 8689,
    "mixed_snow_rain": 94487,
}
SEEDS = (5122, 5123, 5124)
PRESETS = ("ApiOnly", "Balanced", "Realistic", "Extreme")
FIXTURE_FIELDS = (
    "Tile", "Biome", "Longitude", "Latitude", "World", "WorldgenSeed",
    "StartGameTick", "StartAbsTick", "SummerHours", "WinterHours",
)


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
    expected = set(product(presets, SITES, SEEDS, range(6)))
    if rows.keys() != expected:
        raise ValueError(f"{path}: missing {sorted(expected - rows.keys())}, extra {sorted(rows.keys() - expected)}")
    return rows


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("absent", type=Path)
    parser.add_argument("present", type=Path)
    args = parser.parse_args()
    absent = load_report(args.absent, ("Absent",))
    present = load_report(args.present, PRESETS)

    for (_, site, seed, year), baseline in absent.items():
        for preset in PRESETS:
            trial = present[preset, site, seed, year]
            fields = (baseline.keys() | trial.keys()) - {"Preset"} if preset == "ApiOnly" else FIXTURE_FIELDS
            differences = [field for field in fields if baseline.get(field) != trial.get(field)]
            if differences:
                raise ValueError(f"{preset} {site} seed {seed} year {year}: mismatched {', '.join(sorted(differences))}")

    print(f"Verified {len(absent)} absent/API-only row pairs and {len(present)} paired present rows.")


if __name__ == "__main__":
    main()
