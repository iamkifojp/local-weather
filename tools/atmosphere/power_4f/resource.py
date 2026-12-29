# SPDX-License-Identifier: GPL-3.0-or-later
"""4F-2B. Compare saved 4B winds and ERA5 seasonal means, then screen potential yields offline."""
import csv
import hashlib
import json
from pathlib import Path

import numpy as np

from ..export_4b import read
from ..run_1c import interpolate

ROOT = Path(".local/atmosphere")
OUT = ROOT / "4f"
# Aeolos-H generator power samples at 3 through 10 m/s, pages 3–5.
# https://www.windturbinestar.com/uploads/pdf/aeolos-output.pdf
WATTS = {1: [14, 40, 172, 400, 670, 1000, 1070, 1200],
         2: [20, 60, 212, 400, 620, 1000, 1682, 2400],
         3: [110, 210, 400, 720, 1100, 1650, 2300, 2900]}


def power(ms, kw):
    # Screening assumptions outside published samples. Zero at 2.5, hold at 10, cap at nameplate.
    return np.minimum(1000 * kw, np.interp(ms, [2.5, *range(3, 11)], [0, *WATTS[kw]]))


def summary(name, ms):
    row = dict(site=name, mean=ms.mean(), p95=np.percentile(ms, 95), below3=np.mean(ms < 3),
               above10=np.mean(ms > 10))
    for kw in WATTS:
        row[f"kwh{kw}"] = power(ms, kw).mean() * 1.44
    # Sensitivity only. Preserve mean speed when adding within-hour variation.
    for label, sample in [('slower', ms * .9), ('faster', ms * 1.1),
                          ('variable', np.r_[ms * .8, ms * 1.2])]:
        row[label] = power(sample, 3).mean() * 1.44
    return row


def main():
    path = ROOT / "4b/hourly.npz"
    if hashlib.sha256(path.read_bytes()).hexdigest() != json.loads((ROOT / "4b/reference.json").read_text())["output_sha256"]:
        raise ValueError("ERA5 archive changed")
    with np.load(path) as era:
        mean = era["speed"].mean(axis=(0, 1), dtype=float)
        components = [era[k].mean(axis=1, dtype=float) for k in ("u", "v")]
        lat, lon = era["lat"], era["lon"]
    rows = []
    for path in sorted((ROOT / "4a").glob("local-earth-*.bin")):
        data = read(path)
        x, y = data["place"][:2]
        ms = data["local.ms"]
        if len(ms) != 4320 or not np.isfinite(ms).all():
            raise ValueError(path)
        row = summary(path.stem.removeprefix("local-earth-").rsplit("-", 1)[0], ms)
        row["era"] = interpolate(mean, lat, lon, y, x)
        site = read(path.with_name(path.name.replace("local-", "site-", 1)))
        row["region"] = site["hour.wind_ms"].mean()
        vectors = [[interpolate(field, lat, lon, y, x) for field in part] for part in components]
        row["era_vector"] = np.hypot(*vectors).mean()
        # Average the three years in 15-day windows centred on model days 5, 20, 35 and 50.
        days = np.arange(len(ms)) / 24
        seasonal = ((days + 2.5) % 60 // 15).astype(int)
        for prefix, speed, direction in [("region", site["hour.wind_ms"], site["hour.wind_from"]),
                                         ("local", ms, data["local.from"])]:
            vector = np.where(np.isfinite(direction), speed * np.exp(1j * np.radians(direction)), 0)
            row[prefix + "_vector"] = np.mean([abs(vector[seasonal == k].mean()) for k in range(4)])
        rows.append(row)
    model, reference = (np.array([r[key] for r in rows]) for key in ("mean", "era"))
    print("Earth sites, mean m/s, ERA5, MAE, correlation, lower than ERA5",
          len(rows), model.mean(), reference.mean(), abs(model - reference).mean(),
          np.corrcoef(model, reference)[0, 1], sum(model < reference))
    region = np.array([r["region"] for r in rows])
    print("Before local terrain, mean m/s, MAE, lower than ERA5",
          region.mean(), abs(region - reference).mean(), sum(region < reference))
    for key in ("era_vector", "region_vector", "local_vector"):
        print(key, np.mean([r[key] for r in rows]))
    for tile in [34166, 72375]:
        rows.append(summary(str(tile), np.loadtxt(ROOT / f"4a/profile/LocalWind/colony-{tile}.tsv", usecols=6)))
    rows.append(summary("27296", np.loadtxt(OUT / "wind.csv", delimiter=",", skiprows=1, usecols=1)))
    with (OUT / "resource.csv").open("w", newline="") as file:
        writer = csv.DictWriter(file, fieldnames=rows[0].keys())
        writer.writeheader()
        writer.writerows(rows)
    for r in sorted(rows, key=lambda row: row["mean"]):
        print(f"{r['site']:16} {r['mean']:.2f} {r.get('era', float('nan')):.2f} {r['kwh3']:.1f}")


if __name__ == "__main__":
    main()
