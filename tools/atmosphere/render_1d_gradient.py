# SPDX-License-Identifier: GPL-3.0-or-later
"""Plot the archived cell bearings without recalculating the experiment."""
import csv
from math import cos, radians, sin
from pathlib import Path

from PIL import Image, ImageDraw

from .render import _load_font

OUT = Path(".local/atmosphere/1d-gradient")


def main():
    with (OUT / "cells.csv").open() as f:
        rows = list(csv.DictReader(f))
    ink, muted, model, ref = "#183348", "#456072", "#be4921", "#126a9c"
    img = Image.new("RGB", (1270, 620), "#fafaf6")
    draw = ImageDraw.Draw(img)

    def label(x, y, text, size=16, color=ink, anchor="la"):
        draw.text((x, y), text, fill=color, font=_load_font(size), anchor=anchor)

    def arrow(x, y, angle, color):
        a = radians(float(angle))
        u, v = sin(a), -cos(a)
        tip = x+18*u, y+18*v
        draw.line((x-16*u, y-16*v, *tip), fill=color, width=3)
        draw.polygon([tip, (x+8*u-5*v, y+8*v+5*u), (x+8*u+5*v, y+8*v-5*u)], fill=color)

    label(32, 19, "Arabian Sea   /   June–August   /   850 hPa", 30)
    label(32, 63, "Arrows point toward flow or lower pressure. Lengths show direction only.", 18, muted)
    label(977, 32, "M5", 21, model)
    label(1040, 32, "ERA5", 21, ref)
    label(32, 118, "°N", 16, muted)
    for i, (title, key, target) in enumerate([
        ("Pressure force", "lower", "era_lower"), ("Wind", "M5", "ERA5"),
        ("Wind with ERA5 force direction", "direction_only", "ERA5"),
    ]):
        left = 69 + 396*i
        label(left, 111, title, 22)
        for j in range(6):
            y = 144 + j*61
            draw.rectangle((left, y, left+371, y+60), "#eaf1f3" if j < 3 else "#f9ede0")
            if not i:
                label(left-10, y+30, f"{21.25-j*2.5:g}", 15, muted, "rm")
        for j in range(7):
            label(left+26+j*53, 526, f"{56.25+2.5*j:g}", 14, muted, "mm")
        label(left+185, 551, "Longitude (°E)", 15, muted, "mm")
        for row in rows:
            x = left + 26 + round((float(row["lon"])-56.25)/2.5)*53
            y = 174 + round((21.25-float(row["lat"]))/2.5)*61
            arrow(x-7, y-7, row[key+"_to"], model)
            arrow(x+7, y+7, row[target+"_to"], ref)
    label(32, 580, "Peach shading marks 8–15°N. The right panel uses M5 force magnitudes and damping, for diagnosis only.", 17)
    img.save(OUT / "bearings.png")


if __name__ == "__main__":
    main()
