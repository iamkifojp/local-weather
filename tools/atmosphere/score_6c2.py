# SPDX-License-Identifier: GPL-3.0-or-later
"""Score the saved 6C-2 formation cases against the proposed targets. Calibration cities, ordinary weather only."""
import csv
import json
from pathlib import Path
import numpy as np
from .report_6c2 import spells

ROOT = Path(".local/atmosphere")


def measures(s):
    return np.array([s.mean(), 100 * (s < 3).mean(), 100 * (s >= 5).mean(), np.percentile(s, 95), spells(s < 3), spells(s >= 5)])


def main():
    with (ROOT / "6c1/cities_summary.csv").open() as f:
        names = {r["tile"]: r["city"] for r in csv.DictReader(f) if r["split"] == "calibration"}
    era = json.loads((ROOT / "6c1/cities_era5.json").read_text())
    ref = {n: measures(np.array(era[n]["hourly"]["wind_speed_10m"])) for n in names.values()}
    cases = {}
    for prefix in ("", "combined-"):
        data = np.memmap(ROOT / f"6c2/formation/{prefix}hourly.bin", "<f8", mode="r").reshape(-1, 14400, 5)
        with (ROOT / f"6c2/formation/{prefix}keys.csv").open() as f:
            for key, x in zip(csv.DictReader(f), data, strict=True):
                cases.setdefault(key["arm"], []).append(measures(np.array(x[:, 2])) - ref[names[key["tile"]]])
    print("case | bias | mean abs error: mean, calm points, strong points, P95 | median abs spell error: calm h, strong h")
    print("limits | 0.3 | 0.6 10 8 1.5 | 3 3")
    for case, d in cases.items():
        d = np.array(d)
        print(case, "|", round(d[:, 0].mean(), 2), "|", *np.round(abs(d[:, :4]).mean(0), 2), "|", *np.round(np.nanmedian(abs(d[:, 4:]), 0), 2))


if __name__ == "__main__":
    main()
