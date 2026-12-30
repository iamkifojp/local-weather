"""Shows the HUD icons at their real sizes in simulated colour blindness and grey, and measures how far apart they are.

Run from the repository root: python3 tools/icons/check.py .local/atmosphere/5b
"""
import itertools
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

ICONS = Path("Mod/Textures/PlanetsmithLocalWeather/Icons")
PANEL = (42, 43, 44)  # Widgets.DrawMenuSection
SIZES = (56, 39, 34)  # 100%, 70% and 60%
# Machado, Oliveira and Fernandes 2009, full severity, applied to linear light.
SIGHT = {
    "normal": np.eye(3),
    "protan": np.array([[.152286, 1.052583, -.204868], [.114503, .786281, .099216], [-.003882, -.048116, 1.051998]]),
    "deutan": np.array([[.367322, .860646, -.227968], [.280085, .672501, .047413], [-.011820, .042940, .968881]]),
    "tritan": np.array([[1.255528, -.076749, -.178779], [-.078411, .930809, .147602], [.004733, .691367, .303900]]),
    "grey": np.tile([.2126, .7152, .0722], (3, 1)),
}

CLOUDS = ["cirrus", "cirrocumulus", "cirrostratus", "cirrostratus-night", "altocumulus", "altostratus", "altostratus-night", "nimbostratus",
          "cumulus", "cumulus-night", "cumulus-rain", "stratocumulus", "stratus", "cumulonimbus"]
ROWS = {
    "wind": [[n, m] for n, m in zip(["N", "NE", "E", "SE", "S", "SW", "W", "NW"], ["mark-less_good", None, "mark-more_bad", "mark-extreme_bad"] * 2)] + [["calm"]],
    "sky": [["clear"], ["clear_night"], ["aurora"]] + [["sky", "cloud-" + c] for c in CLOUDS],
    "falls": [["sky", "fall-" + f, "cloud-" + c] for c in ("nimbostratus", "cumulus-rain") for f in ("light_rain", "rain", "heavy_rain", "light_snow", "heavy_snow")] +
             [["sky", "fall-heavy_rain", "cloud-cumulonimbus"], ["sky", "fall-rain", "cloud-cumulus"]],
    "third": [["rain", "mark-less_good"], ["rain"], ["rain", "mark-more_bad"], ["snow", "mark-less_good"], ["snow"], ["snow", "mark-more_bad"], ["no_rain", "mark-locked"],
              ["fog"], ["freezing"], ["temperature"], ["temperature", "mark-more_bad"], ["temperature", "mark-locked"]],
    "warning": [[n] for n in ("typhoon", "deep_low", "tornado", "monsoon", "thunder", "squall", "blizzard", "dust", "dry_lightning", "flood", "drought", "heat_wave",
                              "cold_snap", "alert", "flashstorm", "solar_flare", "eclipse", "dark_sky", "toxic", "volcano", "blood_rain", "pall")],
}


def draw(layers, size):
    """One icon on the panel at twice its size in units, as a 2x display shows it, then at 1x."""
    out = Image.new("RGBA", (128, 128), PANEL + (255,))
    for name in filter(None, layers):
        out.alpha_composite(Image.open(ICONS / f"{name}.png").convert("RGBA").resize((128, 128), Image.LANCZOS))
    return out.convert("RGB").resize((size, size), Image.LANCZOS)


def see(image, matrix):
    c = np.asarray(image, float) / 255
    light = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4)
    light = np.clip(light @ matrix.T, 0, 1)
    return Image.fromarray((255 * np.where(light <= .0031308, light * 12.92, 1.055 * light ** (1 / 2.4) - .055)).round().astype(np.uint8))


def lightness(image):
    c = np.asarray(image, float) / 255
    light = np.where(c <= .04045, c / 12.92, ((c + .055) / 1.055) ** 2.4) @ [.2126, .7152, .0722]
    return np.where(light > .008856, 116 * np.cbrt(light) - 16, 903.3 * light)


def main(folder):
    folder.mkdir(parents=True, exist_ok=True)
    for family, icons in ROWS.items():
        # Enlarged twice with hard pixels, so the sheet shows what a 1x screen has to work with.
        wide, sheet_y = 90 + sum(2 * s + 8 for s in SIZES[:1]) * len(icons), 0
        sheet = Image.new("RGB", (wide, len(SIGHT) * 120 + (2 * SIZES[1] + 8) + (2 * SIZES[2] + 8)), PANEL)
        pen = ImageDraw.Draw(sheet)
        rows = [(k, SIZES[0], m) for k, m in SIGHT.items()] + [("70%", SIZES[1], SIGHT["normal"]), ("60%", SIZES[2], SIGHT["normal"])]
        for label, size, matrix in rows:
            pen.text((6, sheet_y + size), label, fill="white")
            for i, layers in enumerate(icons):
                sheet.paste(see(draw(layers, size), matrix).resize((2 * size, 2 * size), Image.NEAREST), (90 + i * (2 * SIZES[0] + 8), sheet_y + 4))
            sheet_y += 2 * size + 8
        sheet.save(folder / f"icons-{family}.png")
        # Mean difference in lightness (0-100) over the icon. Small values are pairs to look at by eye.
        for size in SIZES:
            seen = {"+".join(filter(None, l)): lightness(draw(l, size)) for l in icons}
            pairs = sorted((np.abs(seen[a] - seen[b]).mean(), a, b) for a, b in itertools.combinations(seen, 2))
            print(f"{family} {size}px closest without colour: " + "; ".join(f"{a} / {b} {d:.1f}" for d, a, b in pairs[:4]))


if __name__ == "__main__":
    main(Path(sys.argv[1]))
