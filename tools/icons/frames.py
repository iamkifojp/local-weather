# SPDX-License-Identifier: GPL-3.0-or-later
"""The five icon frames for the Sky HUD and Weather tab, in RimWorld's own window colours.

python3 tools/icons/frames.py OUT_DIR   writes the frames and preview.png
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont

SIZE, SS = 128, 8
# Verse.Widgets: WindowBGFillColor and WindowBGBorderColor. Hazards alone get a red rim.
FILL, RIM, HAZARD = (21, 25, 29), (97, 108, 122), (176, 58, 52)
WEIGHT = 5.5


def arc(cx, cy, r, a, b, n=90):
    """Points clockwise on screen from angle a to b, in degrees, 0 to the right and 90 down."""
    return [(cx + r * math.cos(math.radians(a + (b - a) * i / n)), cy + r * math.sin(math.radians(a + (b - a) * i / n))) for i in range(n + 1)]


def rounded(corners, r):
    """A convex shape through circles of radius r centred on clockwise corners."""
    points = []
    for i, (x, y) in enumerate(corners):
        px, py = corners[i - 1]
        nx, ny = corners[(i + 1) % len(corners)]
        a = math.degrees(math.atan2(y - py, x - px)) - 90
        b = math.degrees(math.atan2(ny - y, nx - x)) - 90
        points += arc(x, y, r, a, a + (b - a) % 360, 24)
    return points


def shape(points, rim):
    big = SIZE * SS
    scaled = [(x * SS, y * SS) for x, y in points]
    mask = Image.new('L', (big, big))
    ImageDraw.Draw(mask).polygon(scaled, fill=255)
    line = Image.new('L', (big, big))
    ImageDraw.Draw(line).line(scaled + scaled[:2], fill=255, width=round(2 * WEIGHT * SS), joint='curve')
    out = Image.new('RGBA', (big, big), rim + (0,))
    out.paste(FILL + (255,), mask=mask)
    out.paste(rim + (255,), mask=ImageChops.multiply(mask, line))
    return out


def spikes(count, inner, outer, half):
    """Solid points round a disc."""
    big = SIZE * SS
    out = Image.new('RGBA', (big, big), RIM + (0,))
    draw = ImageDraw.Draw(out)
    for i in range(count):
        a = 2 * math.pi * i / count - math.pi / 2
        c, s = math.cos(a), math.sin(a)
        draw.polygon([((64 + c * r - s * w) * SS, (64 + s * r + c * w) * SS) for r, w in ((inner, -half), (outer, 0), (inner, half))], fill=RIM + (255,))
    return out


def sky():
    # An arched sky over the curve of the planet.
    return shape(arc(64, 66, 58, 180, 360) + [(122, 108)] + arc(64, 220, math.hypot(58, 112), -math.degrees(math.atan2(112, 58)), -180 + math.degrees(math.atan2(112, 58))), RIM)


def wind():
    out = spikes(4, 44, 62, 13)
    out.alpha_composite(shape(arc(64, 64, 49, 0, 360, 180), RIM))
    return out


def moisture():
    r, cy, top = 47, 77, 3
    lean = math.degrees(math.asin(r / (cy - top)))
    return shape([(64, top)] + arc(64, cy, r, -lean, 180 + lean, 180), RIM)


def light():
    out = spikes(16, 46, 61, 7)
    out.alpha_composite(shape(arc(64, 64, 50, 0, 360, 180), RIM))
    return out


def hazard():
    return shape(rounded([(64, 17), (111, 104), (17, 104)], 13), HAZARD)


FRAMES = dict(sky=sky, wind=wind, moisture=moisture, light=light, hazard=hazard)
# Where a symbol sits in each frame: centre and the largest square that fits.
ROOM = dict(sky=(64, 61, 74), wind=(64, 64, 62), moisture=(64, 78, 58), light=(64, 64, 62), hazard=(64, 80, 50))


def preview(frames, old):
    stand_in = dict(sky='rain', wind='breeze', moisture='snow', light='sun', hazard='storm')
    names = list(frames)

    def icon(name, glyph, framed):
        art = Image.open(old / f'{stand_in[name]}.png').convert('RGBA') if glyph else None
        if not framed:
            return art
        out = frames[name].copy()
        if art:
            x, y, room = ROOM[name]
            art = art.resize((room, room), Image.LANCZOS)
            out.alpha_composite(art, (x - room // 2, y - room // 2))
        return out

    def strip(px, glyph, framed):
        w, h = 8 + len(names) * (px + 8), px + 16
        out = Image.new('RGB', (w, h), FILL)
        ImageDraw.Draw(out).rectangle((0, 0, w - 1, h - 1), outline=RIM)
        for i, name in enumerate(names):
            art = icon(name, glyph, framed).resize((px, px), Image.LANCZOS)
            out.paste(art, (8 + i * (px + 8), 8), art)
        return out

    rows = (('Frames only', False, True), ('Framed, old symbols as stand-ins', True, True), ('No frames, same symbols', True, False))
    font = ImageFont.load_default(16)
    page = Image.new('RGB', (1230, 3 * 210), (104, 98, 82))   # about the colour of soil on the map
    draw = ImageDraw.Draw(page)
    for r, (label, glyph, framed) in enumerate(rows):
        y = 10 + r * 210
        draw.text((14, y), label, font=font, fill='white')
        big, small = strip(56, glyph, framed), strip(40, glyph, framed)
        page.paste(big.resize((big.width * 2, big.height * 2), Image.LANCZOS), (14, y + 26))
        page.paste(big, (700, y + 26))
        page.paste(small, (700, y + 112))
        draw.text((1040, y + 50), 'HUD, 56 px', font=font, fill='white')
        draw.text((1040, y + 130), 'Weather tab, 40 px', font=font, fill='white')
    return page


if __name__ == '__main__':
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    made = {name: draw().resize((SIZE, SIZE), Image.LANCZOS) for name, draw in FRAMES.items()}
    for name, image in made.items():
        image.save(out / f'frame-{name}.png')
    preview(made, Path(__file__).parents[2] / 'Mod/Textures/PlanetsmithLocalWeather/Panel').save(out / 'preview.png')
