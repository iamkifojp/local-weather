"""Compare the all-DLC Pickle survey and both level-zero matrices with Odyssey."""
import argparse
import csv
from collections import Counter
from pathlib import Path

from compare_quadrums import PRESETS, compare, load


def survey(directory):
    with (directory / "rain-coverage.csv").open() as stream:
        rows = {}
        for row in csv.DictReader(stream):
            tile = int(row["tile"])
            if tile in rows or row["quarters"] not in ("Windy", "0", "1", "2", "3", "4"):
                raise ValueError(f"Invalid coverage at {tile}")
            rows[tile] = row
        return rows


def check(args):
    control = survey(args.odyssey)
    standard = survey(args.standard)
    weighted = {tile: row for tile, row in standard.items() if row["pall"] == "True"}
    if not weighted or control.keys() != standard.keys():
        raise ValueError("Missing Gray Pall sites or mismatched land tiles")
    different = Counter()
    for tile, row in weighted.items():
        other = control[tile]
        if row["biome"] != other["biome"]:
            raise ValueError(f"{tile}: biome changed")
        if row["weatherMutators"] != other["weatherMutators"]:
            different[row["quarters"], other["quarters"]] += 1
        elif row["quarters"] != other["quarters"]:
            raise ValueError(f"{tile}: reliability changed with identical weather modifiers")
    print("Different weather modifiers (Standard, Odyssey)", different)
    print("Gray Pall sites by number of reliable quadrums", Counter(r["quarters"] for r in weighted.values()))

    def years(directory):
        return {key: row["Year"] for key, row in load(directory, "estimates.json", PRESETS, True).items()}

    baseline = years(args.accepted)
    if years(args.standard) != baseline:
        raise ValueError("Standard estimates differ from accepted Odyssey values")
    for key, year in years(args.ambient).items():
        if year["Local"] == baseline[key]["Local"]:
            raise ValueError(f"No Ambient Horror change at {key}")

    misses = set()
    for mode, absent, present in (("Standard", args.standard_absent, args.standard),
                                  ("Ambient Horror", args.ambient_absent, args.ambient)):
        print(mode)
        compare(absent, present, True, misses)
    if misses:
        raise ValueError(f"Out-of-tolerance numbers: {sorted(misses)}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    for profile in ("odyssey", "accepted", "standard_absent", "standard", "ambient_absent", "ambient"):
        parser.add_argument(profile, type=Path)
    check(parser.parse_args())
