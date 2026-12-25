# SPDX-License-Identifier: GPL-3.0-or-later
"""Compare saved thermal changes with the original global belts and plot their reach."""
import csv
import json
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from .model import smooth_spherical, spherical_gradient
from .readers.planetsmith_tsv import compute_sha256
from .render import _load_font
from .run_1d_heating import CFG, OUT, _write_csv


def belt_table(cells, region):
    original = Path(".local/atmosphere/1c/unchanged_run.npz")
    meta = json.loads((OUT / "manifest.json").read_text())
    if compute_sha256(original) != meta["baseline"]["input_files"][original.name]:
        raise ValueError("1C archive changed")
    table = []
    with np.load(original) as m0:
        for day, sign in (("20", 1), ("50", -1)):
            # The straight 1C belt is uniform at each latitude and the basic
            # thermal anomaly has zero zonal mean. Recover the belt from SLP.
            p = m0["p_sfc_day" + day]
            belt = np.broadcast_to(p.mean(axis=1, keepdims=True), p.shape)
            lower = smooth_spherical(belt, CFG.p_low_sigma_deg, m0["lat"], CFG.grid_deg)
            north = -spherical_gradient(lower, m0["lat"], CFG.grid_deg)[1][:, 0]
            for y, force in zip(m0["lat"], north):
                if not 0 < sign*y <= 23.5:
                    continue
                matches = [float(t["zonal_north"]) for t in cells if
                           t["day"] == day and float(t["lat"]) == y and t["profile"] == "True"]
                np.testing.assert_allclose(matches, matches[0], atol=1e-12)
                if day == "20":
                    for r in region:
                        if r["region"] == str(y) and r["case"] == "M5" and r["axis"] == "north":
                            np.testing.assert_allclose(float(r["planetary"]), force, atol=1e-12)
                table.append(dict(day=day, lat=y, belt_poleward=sign*force,
                                  mean_subtraction_poleward=sign*matches[0],
                                  reinforces=bool(force*matches[0] > 0)))
    return table


def main():
    def read(name):
        with (OUT / (name + ".csv")).open() as f:
            return list(csv.DictReader(f))

    profiles = read("profiles")
    table = belt_table(read("cells"), read("arabian"))
    _write_csv(OUT / "belts.csv", table)
    image = Image.new("RGB", (1320, 850), "#fafaf7")
    draw = ImageDraw.Draw(image)
    ink, grey = "#172f42", "#435d6a"
    colors = ["#14649d", "#ca5625", "#007965", "#84529f"]

    def label(x, y, message, size=16, color=ink, anchor="la"):
        draw.text((x, y), message, font=_load_font(size), fill=color, anchor=anchor)

    label(38, 24, "How far does seasonal land heating reach offshore?", 31)
    label(38, 72, "Change in lower pressure force   /   Mean magnitude in relative hPa per degree of arc", 18, grey)
    for x, color, title in zip([50, 356, 685, 986], colors,
                               ["Direct smoothing", "Extra M5 heating", "Local belt response", "Latitude mean subtraction"]):
        draw.line((x, 125, x+29, 125), fill=color, width=4)
        label(x+38, 115, title, 17, color)
    for n, day in enumerate(("20", "50")):
        left = 90 + 652*n
        data = [t for t in profiles if t["day"] == day]
        xs = [left + i*86 for i in range(len(data))]
        label(left, 160, ["Northern summer", "Southern summer"][n], 21)
        for j in range(4):
            y = 449 - j*79
            draw.line((left, y, xs[-1], y), fill="#d3dadb")
            label(left-12, y, f"{j/10:.1f}", 15, grey, "rm")
        for x, t in zip(xs, data):
            label(x, 471, t["min_km"], 15, grey, "mm")
        label(left+258, 504, "Distance bin start (km)", 16, grey, "mm")
        for key, color in zip(("direct", "extra", "belt", "zonal"), colors):
            points = [(x, 449-790*float(t[key])) for x, t in zip(xs, data)]
            draw.line(points, fill=color, width=4)
            for x, y in points:
                draw.ellipse((x-4, y-4, x+4, y+4), fill=color)

    label(38, 546, "Which way do the global belt and latitude mean push?", 24)
    label(38, 586, "Signed poleward force by absolute latitude. Comparing two terms only. Negative values point toward the equator.", 17, grey)
    for n, day in enumerate(("20", "50")):
        left = 90 + 652*n
        for j, t in enumerate(
                sorted([r for r in table if r["day"] == day], key=lambda r: abs(r["lat"]))):
            x = left + 62*j
            for offset, key, color in ((0, "belt_poleward", ink), (20, "mean_subtraction_poleward", colors[3])):
                y = 672-147*t[key]
                draw.rectangle((x+offset, min(y, 672), x+offset+16, max(y, 672)), fill=color)
            label(x+18, 779, f"{abs(t['lat']):g}°", 14, grey, "mm")
        draw.line((left-6, 672, left+536, 672), fill=grey)
        for v in (0.2, 0, -.2, -.4):
            label(left-12, 672-147*v, f"{v:.1f}", 14, grey, "rm")
    label(38, 807, "Dark bars show the global belt. Purple bars show the effect of subtracting the latitude mean. Last distance bin includes all cells beyond 3,000 km.", 16, grey)
    image.save(OUT / "reach.png")


if __name__ == "__main__":
    main()
