# SPDX-License-Identifier: GPL-3.0-or-later
"""Symbols and corner marks for the icon frames, one family at a time.

python3 tools/icons/symbols.py OUT_DIR   writes the finished icons and the preview sheets
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFont

from frames import BACK, BIG, BLACK, RIM, SIZE, SS, arc, canvas, circle, edge, filled, light, moisture, paint, sky, wind, hazard

INK = 3.6
PALE, SHADE = (236, 241, 244), (188, 201, 210)
AMBER, STEEL = (244, 184, 72), (176, 184, 192)
ORANGE, ICE = (222, 124, 62), (206, 236, 248)


def stroke(points, width):
    """A round-ended line."""
    mask = Image.new('L', (BIG, BIG))
    draw, r = ImageDraw.Draw(mask), width * SS / 2
    scaled = [(x * SS, y * SS) for x, y in points]
    draw.line(scaled, fill=255, width=round(width * SS), joint='curve')
    for x, y in (scaled[0], scaled[-1]):
        draw.ellipse((x - r, y - r, x + r, y + r), fill=255)
    return mask


def shapes(out, *parts):
    """Filled shapes with one black outline round them all."""
    for points, _ in parts:
        paint(out, ImageChops.lighter(filled(points), edge(points, INK)), BLACK)
    for points, colour in parts:
        paint(out, filled(points), colour)


def lines(out, width, *parts):
    for points, _ in parts:
        paint(out, stroke(points, width + 2 * INK), BLACK)
    for points, colour in parts:
        paint(out, stroke(points, width), colour)


def turned(points, degrees, x=64, y=64):
    c, s = math.cos(math.radians(degrees)), math.sin(math.radians(degrees))
    return [(x + px * c - py * s, y + px * s + py * c) for px, py in points]


def moved(points, scale, x, y):
    return [(64 + (px - 64) * scale + x, 64 + (py - 64) * scale + y) for px, py in points]


# Wind

def blowing(octant):
    """An arrow the way the air moves, with two streaks trailing towards where it comes from."""
    out = canvas()
    way = octant * 45 + 90      # from north blows down the screen
    for side in (-1, 1):
        lines(out, 6.5, (turned([(-29, 19 * side), (-13, 19 * side)], way), SHADE))
    shapes(out,
           (turned([(-39, -7.5), (5, -7.5), (5, -25), (42, 0), (-39, 0)], way), PALE),
           (turned([(42, 0), (5, 25), (5, 7.5), (-39, 7.5), (-39, 0)], way), SHADE))
    return out


def gust(out, scale=1, x=0, y=0):
    top = [(36, 54)] + arc(64, 43, 11, 90, -150, 40)
    middle = [(29, 68)] + arc(85, 55, 13, 90, -150, 40)
    foot = [(41, 82)] + arc(67, 91, 9, -90, 130, 40)
    lines(out, 7 * scale, *((moved(points, scale, x, y), colour) for points, colour in ((top, PALE), (foot, SHADE), (middle, PALE))))
    return out


def calm():
    """A windsock hanging limp."""
    out = canvas()
    shapes(out, ([(43, 34), (49, 34), (49, 98), (43, 98)], STEEL))
    left = [(50, 38), (56, 53), (59, 68), (61, 81), (62, 92)]
    right = [(74, 37), (77, 53), (77, 68), (76, 81), (74, 92)]
    whole = left + right[::-1]
    paint(out, ImageChops.lighter(filled(whole), edge(whole, INK)), BLACK)
    for i in range(4):
        paint(out, filled([left[i], right[i], right[i + 1], left[i + 1]]), PALE if i % 2 else ORANGE)
    return out


def small_sun(out, x, y, r=10):
    rays = [[(x + math.cos(a) * d, y + math.sin(a) * d) for d in (r + 4, r + 9)] for a in (math.pi * i / 4 for i in range(8))]
    lines(out, 3.5, *((ray, AMBER) for ray in rays))
    shapes(out, (circle(r, x, y), AMBER))


def small_flake(out, x, y, r=17):
    arms = [[(x - math.cos(a) * r, y - math.sin(a) * r), (x + math.cos(a) * r, y + math.sin(a) * r)] for a in (math.pi * i / 3 + math.pi / 2 for i in range(3))]
    lines(out, 5, *((arm, ICE) for arm in arms))


def season(mark):
    out = gust(canvas(), .95, -5, 9)
    mark(out, 87, 38)
    return out


WIND = {name: (lambda i=i: blowing(i)) for i, name in enumerate(('N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW'))}
WIND |= dict(calm=calm, breeze=lambda: gust(canvas(), 1.12, 0, -1), summer_wind=lambda: season(small_sun), winter_wind=lambda: season(small_flake))


# Corner marks: chunky, muted block arrows bottom right, after Biotech's, and the padlock top right so both can show.
# As in Biotech, the direction says more or less and the colour says good or bad for the colony. Its own red and green.
BAD, GOOD, IRON = (124, 60, 60), (85, 136, 79), (142, 148, 154)


def block(colour, up=True):
    points = [(98, 79), (124, 102), (110, 102), (110, 121), (86, 121), (86, 102), (72, 102)]
    out = canvas()
    shapes(out, (points if up else [(x, 200 - y) for x, y in points], colour))
    return out


def double(colour):
    """Two heads on one shaft for extreme, so strength never rests on colour."""
    out = canvas()
    # One solid shape, outlined only on the outside. Swept barbs and deep notches keep the two heads apart.
    right = [(124, 87), (124, 91), (107, 85), (107, 90), (124, 105), (124, 109), (107, 103), (107, 121)]
    shapes(out, ([(98, 64)] + right + [(196 - x, y) for x, y in right[::-1]], colour))
    return out


def locked():
    out = canvas()
    lines(out, 6, ([(94, 26), (94, 17)] + arc(103, 17, 9, 180, 360, 30) + [(112, 26)], STEEL))
    shapes(out, ([(86, 24), (120, 24), (120, 47), (86, 47)], IRON))
    return out


MARKS = dict(more_bad=lambda: block(BAD), extreme_bad=lambda: double(BAD), less_good=lambda: block(GOOD, False),
             more_good=lambda: block(GOOD), less_bad=lambda: block(BAD, False), locked=locked)
FAMILIES = dict(wind=(wind, WIND))


def small(image):
    return image.resize((SIZE, SIZE), Image.LANCZOS)


def finished():
    icons = {}
    for frame, symbols in FAMILIES.values():
        base = frame()
        for name, draw in symbols.items():
            icons[name] = small(Image.alpha_composite(base, draw()))
    return icons, {name: small(draw()) for name, draw in MARKS.items()}


def preview(icons, marks):
    page = Image.new('RGB', (1010, 620), (104, 98, 82))   # about the colour of soil on the map
    draw, font = ImageDraw.Draw(page), ImageFont.load_default(16)

    def strip(images, px, x, y, label=''):
        out = Image.new('RGB', (8 + len(images) * (px + 8), px + 16), BACK)
        ImageDraw.Draw(out).rectangle((0, 0, out.width - 1, out.height - 1), outline=RIM)
        for i, image in enumerate(images):
            art = image.resize((px, px), Image.LANCZOS)
            out.paste(art, (8 + i * (px + 8), 8), art)
        if label:
            draw.text((x, y - 22), label, font=font, fill='white')
        page.paste(out, (x, y))

    def marked(name, mark):
        return Image.alpha_composite(icons[name], marks[mark])

    names = list(icons)
    strip([icons[n] for n in names[:8]], 112, 14, 32, 'Wind from N, NE, E, SE, S, SW, W, NW')
    strip([icons[n] for n in names[8:]], 112, 14, 190, 'Calm, general, summer, winter')
    strip([small(f()) for f in (sky, moisture, light, hazard)], 112, 510, 190, 'Corner marks')
    for i, mark in enumerate(marks[k] for k in ('more_bad', 'extreme_bad', 'less_good', 'locked')):
        page.paste(mark.resize((112, 112), Image.LANCZOS), (518 + i * 120, 198), mark.resize((112, 112), Image.LANCZOS))
    strip([icons[n] for n in names], 56, 14, 350, '56 px')
    strip([icons[n] for n in names], 40, 14, 450, '40 px')
    strip([marked('W', 'less_good'), icons['W'], marked('W', 'more_bad'), marked('W', 'extreme_bad'), icons['calm']], 56, 14, 540, 'Light, moderate, strong, very strong, calm at 56 px')
    return page


def marks_preview(icons, marks):
    """Each mark alone, then on the frames that carry it. The sky has none, and warnings only the padlock."""
    bases = [icons['W'], *(small(f()) for f in (moisture, light, hazard))]
    page = Image.new('RGB', (1190, 480), (104, 98, 82))
    draw, font = ImageDraw.Draw(page), ImageFont.load_default(16)

    def cell(image, px, x, y):
        art = image.resize((px, px), Image.LANCZOS)
        page.paste(art, (x, y), art)

    labels = ('Stronger, bad', 'Extreme, bad', 'Easing, good', 'More, good', 'Less, bad', 'Forced or held')
    for col, (label, mark) in enumerate(zip(labels, marks.values())):
        x = 14 + col * 195
        draw.text((x, 8), label, font=font, fill='white')
        draw.rectangle((x, 30, x + 184, 470), fill=BACK, outline=RIM)
        box = mark.getbbox()
        side = max(box[2] - box[0], box[3] - box[1])
        cell(mark.crop((box[0], box[1], box[0] + side, box[1] + side)), 108, x + 38, 40)
        for row, base in enumerate(bases):
            if row == 3 and label != labels[-1]:
                # No strength on a warning: show the padlock and an arrow together instead.
                base = Image.alpha_composite(bases[col % 2], marks['locked'])
            both, y = Image.alpha_composite(base, mark), 162 + row * 76
            cell(both, 56, x + 30, y + 8)
            cell(both, 40, x + 112, y + 16)
    return page


if __name__ == '__main__':
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    icons, marks = finished()
    for name, image in {**icons, **{f'mark-{k}': v for k, v in marks.items()}}.items():
        image.save(out / f'{name}.png')
    preview(icons, marks).save(out / 'preview.png')
    marks_preview(icons, marks).save(out / 'preview-marks.png')
