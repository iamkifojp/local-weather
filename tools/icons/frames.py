# SPDX-License-Identifier: GPL-3.0-or-later
"""The six icon frames for the Sky HUD, Weather tab and Weather Tech.

Shaded the way Biotech shades its gene backgrounds: black outline, a flat lighter band and a darker flat centre.
The shapes are our own.

python3 tools/icons/frames.py OUT_DIR   writes the frames and preview.png
"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFont

SIZE, SS = 128, 8
BIG = SIZE * SS
# Biotech's own are 3-4 and 14 on 128 px.
LINE, BAND = 4.5, 13
# Radius of the dark centre in the round frames, so their symbols are all the same size.
CENTRE = 37
BLACK = (0, 0, 0)
# Band, centre.
TONES = dict(
    wind=((142, 157, 170), (86, 100, 112)),
    moisture=((94, 138, 184), (50, 84, 128)),
    light=((208, 168, 92), (148, 102, 46)),
    light_cool=((146, 184, 198), (78, 118, 138)),
    hazard=((184, 86, 78), (112, 42, 42)),
    pressure=((150, 132, 174), (88, 72, 114)),
)
# From the horizon up.
SKIES = dict(
    sky=((190, 212, 220), (104, 154, 190), (46, 84, 136)),
    sky_dusk=((250, 190, 112), (190, 106, 112), (60, 52, 102)),
    sky_night=((72, 92, 132), (34, 46, 84), (14, 18, 42)),
)


def arc(cx, cy, r, a, b, n=120):
    """Points from angle a to b in degrees, 0 to the right and 90 down."""
    return [(cx + r * math.cos(math.radians(a + (b - a) * i / n)), cy + r * math.sin(math.radians(a + (b - a) * i / n))) for i in range(n + 1)]


def circle(r, cx=64, cy=64):
    return arc(cx, cy, r, 0, 360, 240)


def filled(points):
    mask = Image.new('L', (BIG, BIG))
    ImageDraw.Draw(mask).polygon([(x * SS, y * SS) for x, y in points], fill=255)
    return mask


def edge(points, width):
    """A line along the shape's edge, reaching width to either side."""
    mask = Image.new('L', (BIG, BIG))
    draw, scaled = ImageDraw.Draw(mask), [(x * SS, y * SS) for x, y in points]
    draw.line(scaled + scaled[:1], fill=255, width=round(2 * width * SS))
    r = width * SS
    for x, y in scaled:
        draw.ellipse((x - r, y - r, x + r, y + r), fill=255)
    return mask


def canvas():
    return Image.new('RGBA', (BIG, BIG))


def paint(out, mask, colour):
    out.paste(colour if isinstance(colour, Image.Image) else colour + (255,), mask=mask)


def outline(out, *shapes):
    for points in shapes:
        paint(out, ImageChops.lighter(filled(points), edge(points, LINE)), BLACK)


def eased(t):
    """Level at both ends, so a fade settles before it reaches the edge of the shape."""
    t = np.clip(t, 0, 1)
    return t * t * (3 - 2 * t)


def across(left=20, right=108):
    """0 on the left to 1 on the right."""
    return eased((np.mgrid[0:BIG, 0:BIG][1] / SS - left) / (right - left))


def inward(cy=64, r=CENTRE):
    """0 at the rim of the centre to 1 in the middle."""
    y, x = np.mgrid[0:BIG, 0:BIG] / SS
    return eased(1 - np.hypot(x - 64, y - cy) / r)


def shaded(fade, dark, pale):
    dark, pale = np.array(dark, float), np.array(pale, float)
    return Image.fromarray((dark + (pale - dark) * fade[..., None]).astype('uint8')).convert('RGBA')


def mixed(a, b, share):
    return tuple(round(x + (y - x) * share) for x, y in zip(a, b))


def two_tone(out, points, tone, band=BAND, fade=None, both=False):
    """With a fade, the centre runs from a little darker to part of the way towards the band. both fades the band too."""
    whole, rim, centre = filled(points), tone[0], tone[1]
    if fade is not None:
        centre = shaded(fade, mixed(tone[1], BLACK, .22), mixed(tone[1], tone[0], .34 if both else .42))
        if both:
            rim = shaded(fade, mixed(tone[0], BLACK, .16), mixed(tone[0], (255, 255, 255), .04))
    paint(out, whole, rim)
    paint(out, ImageChops.subtract(whole, edge(points, band)), centre)


def sky(kind='sky'):
    """A square sky over the planet's curve, shaded like the air above it."""
    left, right, top, foot, rise = 6, 122, 6, 121, 25
    half = (right - left) / 2
    r = (half * half + rise * rise) / (2 * rise)
    cy, lean = foot - rise + r, math.degrees(math.asin(half / r))
    points = [(left, top), (right, top)] + arc(64, cy, r, -90 + lean, -90 - lean)
    y, x = np.mgrid[0:BIG, 0:BIG] / SS
    height = np.clip((np.hypot(x - 64, y - cy) - r) / (foot - rise - top), 0, 1)
    colours = np.array(SKIES[kind], float)
    shade = np.stack([np.interp(height, (0, .4, 1), colours[:, c]) for c in range(3)], -1)
    lighter = shade + (255 - shade) * .28
    out, whole = canvas(), filled(points)
    outline(out, points)
    paint(out, whole, Image.fromarray(lighter.astype('uint8')).convert('RGBA'))
    paint(out, ImageChops.subtract(whole, edge(points, 11)), Image.fromarray(shade.astype('uint8')).convert('RGBA'))
    return out


def wind(graded=True):
    out, tone = canvas(), TONES['wind']
    points = []
    for i in range(4):
        a = math.pi / 2 * i - math.pi / 2
        turn = lambda along, side: (64 + math.cos(a) * along - math.sin(a) * side, 64 + math.sin(a) * along + math.cos(a) * side)
        points.append((turn(59, 0), turn(24, 29), turn(24, -29)))
    outline(out, *points, circle(44))
    fade = across() if graded else None
    rim = shaded(fade, mixed(tone[0], BLACK, .16), mixed(tone[0], (255, 255, 255), .04)) if graded else tone[0]
    for tip, right, left in points:
        paint(out, filled((tip, right, left)), rim)
        # Each point is split down the middle like a compass rose.
        paint(out, filled((tip, right, (64, 64))), tuple((a + b) // 2 for a, b in zip(*tone)))
    two_tone(out, circle(44), tone, 44 - CENTRE, fade, True)
    return out


def moisture(graded=True):
    r, cy, top = 45, 77, 5
    lean = math.degrees(math.asin(r / (cy - top)))
    points = [(64, top)] + arc(64, cy, r, -lean, 180 + lean)
    out = canvas()
    outline(out, points)
    two_tone(out, points, TONES['moisture'], fade=inward(cy, 40) if graded else None)
    return out


def light(kind='light', graded=True):
    rays = []
    for i in range(16):
        a = math.pi * i / 8 - math.pi / 2
        rays.append([(64 + math.cos(a) * r - math.sin(a) * w, 64 + math.sin(a) * r + math.cos(a) * w) for r, w in ((42, -8.5), (58.5, 0), (42, 8.5))])
    out = canvas()
    outline(out, *rays, circle(47))
    for ray in rays:
        paint(out, filled(ray), TONES[kind][0])
    two_tone(out, circle(47), TONES[kind], 47 - CENTRE, inward() if graded else None)
    return out


def hazard(graded=True):
    """A Reuleaux triangle: as wide from every side, with softened corners."""
    soft, wide = 9, 116
    side = wide - 2 * soft
    top = (64, 5 + soft)
    right, left = (64 + side / 2, top[1] + side * math.sqrt(3) / 2), (64 - side / 2, top[1] + side * math.sqrt(3) / 2)
    big = side + soft
    points = (arc(*left, big, -60, 0) + arc(*right, soft, 0, 60, 20) + arc(*top, big, 60, 120) +
              arc(*left, soft, 120, 180, 20) + arc(*right, big, 180, 240) + arc(*top, soft, 240, 300, 20))
    out = canvas()
    outline(out, points)
    two_tone(out, points, TONES['hazard'], fade=across() if graded else None, both=True)
    return out


def pressure(graded=True):
    """Arrows pressing in from the four corners."""
    out, tone, arrows = canvas(), TONES['pressure'], []
    for i in range(4):
        a = math.pi / 2 * i + math.pi / 4
        arrows.append([(64 + math.cos(a) * r - math.sin(a) * w, 64 + math.sin(a) * r + math.cos(a) * w)
                       for r, w in ((42, 0), (61, 21), (61, 10), (73, 10), (73, -10), (61, -10), (61, -21))])
    outline(out, circle(45))
    two_tone(out, circle(45), tone, 45 - CENTRE, inward() if graded else None)
    outline(out, *arrows)
    for arrow in arrows:
        paint(out, filled(arrow), tone[0])
    return out


FRAMES = dict(sky=sky, wind=wind, moisture=moisture, light=light, hazard=hazard, pressure=pressure,
              sky_dusk=lambda: sky('sky_dusk'), sky_night=lambda: sky('sky_night'), light_cool=lambda: light('light_cool'),
              **{f'{f.__name__}_flat': (lambda f=f: f(graded=False)) for f in (wind, moisture, light, hazard, pressure)})
MAIN = ('sky', 'wind', 'moisture', 'light', 'hazard', 'pressure')
# Where a symbol sits in each frame: centre and the square it gets.
# Symbols may overlap the band, as Biotech's do.
ROOM = dict(sky=(64, 53, 94), wind=(64, 64, 84), moisture=(64, 76, 80), light=(64, 64, 84), hazard=(64, 70, 90), pressure=(64, 64, 84))
# Verse.Widgets.DrawMenuSection, the owner's choice for the panel.
BACK, RIM = (42, 43, 44), (135, 135, 135)


def preview(frames, old):
    stand_in = dict(sky='rain', wind='breeze', moisture='snow', light='sun', hazard='storm', pressure='moon')

    def icon(name, glyph):
        out, family = frames[name].copy(), name.split('_')[0]
        if glyph:
            x, y, room = ROOM[family]
            art = Image.open(old / f'{stand_in[family]}.png').convert('RGBA').resize((room, room), Image.LANCZOS)
            out.alpha_composite(art, (x - room // 2, y - room // 2))
        return out

    def strip(names, px, glyph):
        out = Image.new('RGB', (8 + len(names) * (px + 8), px + 16), BACK)
        ImageDraw.Draw(out).rectangle((0, 0, out.width - 1, out.height - 1), outline=RIM)
        for i, name in enumerate(names):
            art = icon(name, glyph).resize((px, px), Image.LANCZOS)
            out.paste(art, (8 + i * (px + 8), 8), art)
        return out

    font = ImageFont.load_default(16)
    page = Image.new('RGB', (1200, 3 * 166 + 10), (104, 98, 82))   # about the colour of soil on the map
    draw = ImageDraw.Draw(page)
    flat = ('sky',) + tuple(f'{name}_flat' for name in MAIN[1:])
    for r, (label, names) in enumerate((('1 · Flat', flat), ('2 · Graded', MAIN), ('Later variants', ('sky', 'sky_dusk', 'sky_night', 'light', 'light_cool')))):
        y = 8 + r * 166
        draw.text((14, y), label, font=font, fill='white')
        page.paste(strip(names, 112, False), (14, y + 24))
        if r < 2:
            draw.text((780, y), '56 and 40 px, old symbols', font=font, fill='white')
            page.paste(strip(names, 56, True), (780, y + 24))
            page.paste(strip(names, 40, True), (780, y + 101))
    return page


if __name__ == '__main__':
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    made = {name: draw().resize((SIZE, SIZE), Image.LANCZOS) for name, draw in FRAMES.items()}
    for name, image in made.items():
        image.save(out / f'frame-{name}.png')
    preview(made, Path(__file__).parents[2] / 'Mod/Textures/PlanetsmithLocalWeather/Panel').save(out / 'preview.png')
