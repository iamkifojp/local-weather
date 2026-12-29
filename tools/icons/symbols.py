# SPDX-License-Identifier: GPL-3.0-or-later
"""Symbols and corner marks for the icon frames, one family at a time.

python3 tools/icons/symbols.py OUT_DIR   writes the finished icons and the preview sheets
"""
import math
import sys
from pathlib import Path

from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont

from frames import BACK, BIG, BLACK, RIM, SIZE, SS, arc, canvas, circle, edge, filled, light, moisture, paint, sky, wind, hazard

INK = 3.6
PALE, SHADE = (236, 241, 244), (188, 201, 210)
AMBER, STEEL, ICE = (244, 184, 72), (176, 184, 192), (206, 236, 248)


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

def ribbon(points, widths, grow=0):
    """A line that swells and tapers. Widths are spread evenly along it."""
    mask = Image.new('L', (BIG, BIG))
    draw, last = ImageDraw.Draw(mask), len(points) - 1
    for i in range(last):
        for k in range(6):
            t = (i + k / 6) / last
            (x0, y0), (x1, y1) = points[i], points[i + 1]
            x, y = x0 + (x1 - x0) * k / 6, y0 + (y1 - y0) * k / 6
            at = t * (len(widths) - 1)
            n = min(int(at), len(widths) - 2)
            r = ((widths[n] + (widths[n + 1] - widths[n]) * (at - n)) / 2 + grow) * SS
            draw.ellipse((x * SS - r, y * SS - r, x * SS + r, y * SS + r), fill=255)
    return mask


def stream(x0, x1, y, sway, curl=0):
    """A wavy line of air from left to right, rolling up into a curl of the given radius."""
    n = 60
    points = [(x0 + (x1 - x0) * i / n, y + sway * math.sin(2 * math.pi * i / n) * (1 - i / n)) for i in range(n + 1)]
    if curl:
        for i in range(1, 71):
            a, r = math.radians(90 - 290 * i / 70), curl * (1 - .42 * i / 70)
            points.append((x1 + r * math.cos(a), y - curl + r * math.sin(a)))
    return points


# Drawn as lines 30 high, so no font is needed. Width, then strokes.
LETTERS = dict(
    N=(19, [[(0, 30), (0, 0), (19, 30), (19, 0)]]),
    E=(15, [[(15, 0), (0, 0), (0, 30), (15, 30)], [(0, 15), (12, 15)]]),
    S=(17, [arc(8.5, 7.5, 7.5, -25, -270, 40) + arc(8.5, 22.5, 7.5, -90, 155, 40)]),
    W=(29, [[(0, 0), (7, 30), (14.5, 6), (22, 30), (29, 0)]]),
)


def written(out, word, x, y, scale, width):
    """A word centred on a point."""
    gap = 10.5
    total = sum(LETTERS[c][0] for c in word) + gap * (len(word) - 1)
    left, parts = -total / 2, []
    for c in word:
        wide, strokes = LETTERS[c]
        parts += [([(x + (left + px) * scale, y + (py - 15) * scale) for px, py in points], PALE) for points in strokes]
        left += wide + gap
    lines(out, width, *parts)


def gust(out, scale=1, x=0, y=0):
    """Three streams of air. It never turns: the label says where the wind comes from."""
    streams = ((stream(37, 58, 49, 2, 10), (2.5, 6, 7, 4.5), PALE), (stream(38, 97, 79, 4.5), (2, 7, 7.5, 6, 1.5), SHADE),
               (stream(25, 85, 65, 4.5, 15), (2.5, 7, 9, 8.5, 5), PALE))
    streams = [(moved(points, scale, x, y), [w * scale for w in widths], colour) for points, widths, colour in streams]
    for points, widths, _ in streams:
        paint(out, ribbon(points, widths, INK), BLACK)
    for points, widths, colour in streams:
        paint(out, ribbon(points, widths), colour)
    return out


def blowing(word):
    """The label sits bottom left. Strength goes bottom right and the padlock top right, so all three can show."""
    out = gust(canvas(), 1.08, 1, -4)
    wide = sum(LETTERS[c][0] for c in word) + 10.5 * (len(word) - 1)
    written(out, word, 8 + wide * .475, 107, .95, 7.5)
    return out


def none(out, y=64, reach=30):
    """The one sign for none: a red slash from top left to bottom right, clear of the padlock's corner."""
    lines(out, 7.5, ([(64 - reach, y - reach), (64 + reach, y + reach)], BAD))
    return out


def small_sun(out, x, y, r=11):
    rays = [[(x + math.cos(a) * d, y + math.sin(a) * d) for d in (r + 4, r + 9)] for a in (math.pi * i / 4 for i in range(8))]
    lines(out, 3.5, *((ray, AMBER) for ray in rays))
    shapes(out, (circle(r, x, y), AMBER))
    return out


def small_flake(out, x, y, r=19):
    arms = [[(x - math.cos(a) * r, y - math.sin(a) * r), (x + math.cos(a) * r, y + math.sin(a) * r)] for a in (math.pi * i / 3 + math.pi / 2 for i in range(3))]
    lines(out, 5, *((arm, ICE) for arm in arms))
    return out


def season(mark):
    out = gust(canvas(), 1.08, 1, -4)
    mark(out, 97, 98)
    return out


WIND = {name: (lambda name=name: blowing(name)) for name in ('N', 'NE', 'E', 'SE', 'S', 'SW', 'W', 'NW')}
WIND |= dict(calm=lambda: none(gust(canvas(), 1.12, 1, 2)), breeze=lambda: gust(canvas(), 1.12, 1, 2), summer_wind=lambda: season(small_sun), winter_wind=lambda: season(small_flake))


# Temperature and light

GOLD, NIGHT = (250, 206, 92), (226, 232, 240)
# The liquid is Biotech's slate blue, so it never reads as a verdict.
FLUID, GLASS = (100, 124, 172), (236, 241, 244)


def blot(out, masks, colour):
    """Fill masks given as a function of how far to grow them, with one outline round them all."""
    paint(out, masks(INK), BLACK)
    paint(out, masks(0), colour)


def disc(x, y, r):
    return filled(circle(r, x, y))


def sunny(out, x=64, y=64, r=18, ray=9, colour=GOLD):
    rays = [[(x + math.cos(a) * d, y + math.sin(a) * d) for d in (r + 8, r + 8 + ray)] for a in (math.pi * i / 4 for i in range(8))]
    lines(out, max(4, r * .4), *((line, colour) for line in rays))
    shapes(out, (circle(r, x, y), colour))
    return out


def crescent(out, x=64, y=64, r=26):
    def masks(grow):
        return ImageChops.subtract(disc(x, y, r + grow), disc(x + r * .52, y - r * .30, r * .80 - grow))
    blot(out, masks, NIGHT)
    return out


def star(out, x, y, r):
    points = [(x + math.cos(math.pi * i / 4 - math.pi / 2) * (r if i % 2 == 0 else r * .36), y + math.sin(math.pi * i / 4 - math.pi / 2) * (r if i % 2 == 0 else r * .36)) for i in range(8)]
    shapes(out, (points, GOLD))
    return out


def cloud(out, x, y, scale=1, top=PALE, foot=SHADE):
    def masks(grow):
        mask = Image.new('L', (BIG, BIG))
        for cx, cy, r in ((-17, 3, 11), (-1, -6, 16), (17, 2, 12)):
            mask = ImageChops.lighter(mask, disc(x + cx * scale, y + cy * scale, r * scale + grow))
        return ImageChops.lighter(mask, stroke([(x - 17 * scale, y + 8 * scale), (x + 17 * scale, y + 8 * scale)], 12 * scale + 2 * grow))
    blot(out, masks, top)
    low = Image.new('L', (BIG, BIG))
    ImageDraw.Draw(low).rectangle((0, (y + 5 * scale) * SS, BIG, BIG), fill=255)
    paint(out, ImageChops.multiply(masks(0), low), foot)
    return out


def thermometer(out, x, colour, level, top=33, bulb=88, scale=1):
    """level is where the liquid stops, from 0 at the bulb to 1 at the top."""
    def masks(grow):
        return ImageChops.lighter(stroke([(x, top), (x, bulb)], 15 * scale + 2 * grow), disc(x, bulb, 13 * scale + grow))
    blot(out, masks, GLASS)
    paint(out, disc(x, bulb, 9 * scale), colour)
    paint(out, stroke([(x, bulb), (x, bulb + (top - bulb) * level)], 7 * scale), colour)
    return out


def flake(out, x=64, y=64, r=31):
    arms = []
    for i in range(6):
        a = math.pi * i / 3 + math.pi / 2
        arms.append([(x, y), (x + math.cos(a) * r, y + math.sin(a) * r)])
        fork = (x + math.cos(a) * r * .56, y + math.sin(a) * r * .56)
        for side in (-.85, .85):
            arms.append([fork, (fork[0] + math.cos(a + side) * r * .36, fork[1] + math.sin(a + side) * r * .36)])
    lines(out, 5.5, *((arm, ICE) for arm in arms))
    return out


# One frame colour and one neutral thermometer. Hot and cold are the arrow's job. Clear skies belong to the Sky family.
LIGHT = dict(
    temperature=lambda: thermometer(canvas(), 57, FLUID, .5),
    freezing=lambda: small_flake(thermometer(canvas(), 48, FLUID, .15), 82, 62, 17),
    cool_nights=lambda: crescent(thermometer(canvas(), 45, FLUID, .3), 80, 60, 18),
)


CLEAR = dict(clear=lambda: sunny(canvas(), 64, 52), clear_night=lambda: star(crescent(canvas(), 60, 55, 25), 86, 36, 11), aurora=lambda: aurora(canvas()))


# Moisture

# Rain is grey in every family. Blue is for standing water.
WATER, RAIN = (142, 196, 236), (196, 204, 211)


def raining(out, x=64, y=61, scale=.95):
    drops = [[(x + (dx + 3) * scale, y + 25 * scale), (x + (dx - 4) * scale, y + 40 * scale)] for dx in (-17, 0, 17)]
    lines(out, 6.5 * scale, *((drop, RAIN) for drop in drops))
    return cloud(out, x, y, scale)


def fog(out):
    streams = [(stream(34 + d, 94 - e, y, 4), colour) for y, d, e, colour in ((61, 9, 7, PALE), (76, 0, 0, SHADE), (91, 7, 9, PALE))]
    widths = (3, 7, 7.5, 7, 3)
    for points, _ in streams:
        paint(out, ribbon(points, widths, INK), BLACK)
    for points, colour in streams:
        paint(out, ribbon(points, widths), colour)
    return out


MOISTURE = dict(
    rain=lambda: raining(canvas()),
    snow=lambda: flake(canvas(), 64, 76, 28),
    fog=lambda: fog(canvas()),
    no_rain=lambda: none(raining(canvas()), 74, 29),
    wet_summer=lambda: small_sun(raining(canvas(), 60, 58), 97, 100),
)


# Hazards. The frame is widest low down, so symbols centre near (64, 72).

SAND, EMBER, EARTH = (222, 184, 124), (236, 134, 58), (190, 146, 98)


def ribbons(out, *parts):
    for points, widths, _ in parts:
        paint(out, ribbon(points, widths, INK), BLACK)
    for points, widths, colour in parts:
        paint(out, ribbon(points, widths), colour)
    return out


def bolt(out, x, y, scale=1, colour=GOLD):
    points = [(4, -27), (-15, 4), (-3, 4), (-9, 27), (15, -7), (3, -7), (13, -27)]
    shapes(out, ([(x + px * scale, y + py * scale) for px, py in points], colour))
    return out


def typhoon(out, x=64, y=73):
    def arm(turn):
        return [(x + (15 + 19 * t / 40) * math.cos(math.radians(turn - 4.6 * t)), y + (15 + 19 * t / 40) * math.sin(math.radians(turn - 4.6 * t))) for t in range(41)]
    ribbons(out, *((arm(turn), (15, 12, 8, 2), PALE) for turn in (20, 200)))
    paint(out, disc(x, y, 18), PALE)
    paint(out, disc(x, y, 7), BLACK)
    return out


def tornado(out):
    rows = ((66, 45, 27, PALE), (62, 58, 21, SHADE), (66, 71, 15, PALE), (70, 84, 9, SHADE), (66, 96, 4, PALE))
    lines(out, 7, *(([(x - half, y), (x + half, y)], colour) for x, y, half, colour in rows))
    return out


def wave(out, y, colour=WATER, x0=34, x1=94, width=7):
    points = [(x0 + (x1 - x0) * i / 60, y + 3.4 * math.sin(4 * math.pi * i / 60)) for i in range(61)]
    lines(out, width, (points, colour))
    return out


def monsoon(out):
    drops = [[(64 + dx + 3, y), (64 + dx - 4, y + 13)] for dx, y in ((-22, 76), (-7, 76), (8, 76), (23, 76), (-15, 95), (0, 95), (15, 95))]
    lines(out, 6, *((drop, RAIN) for drop in drops))
    return cloud(out, 64, 58, 1.02)


def flood(out):
    shapes(out, ([(47, 62), (81, 62), (81, 92), (47, 92)], SHADE), ([(64, 40), (90, 64), (38, 64)], PALE))
    paint(out, filled([(59, 70), (69, 70), (69, 92), (59, 92)]), (70, 60, 60))
    return wave(wave(out, 86), 99, x0=38, x1=90)


def flame(out, x, y, scale=1):
    points = [(0, -17), (8, -6), (11, 4), (7, 13), (0, 16), (-7, 13), (-11, 4), (-6, -4), (-3, -2)]
    shapes(out, ([(x + px * scale, y + py * scale) for px, py in points], EMBER))
    return out


def dust(out):
    streams = [(moved(stream(37, 58, 49, 2, 10), 1.02, 0, 9), (2.5, 6, 7, 4.5), SAND), (moved(stream(38, 97, 79, 4.5), 1.02, 0, 9), (2, 7, 7.5, 6, 1.5), EARTH),
               (moved(stream(25, 85, 65, 4.5, 15), 1.02, 0, 9), (2.5, 7, 9, 8.5, 5), SAND)]
    ribbons(out, *streams)
    shapes(out, *((circle(r, x, y), SAND) for x, y, r in ((52, 103, 3.5), (68, 105, 3), (84, 101, 3.5))))
    return out


def drought(out):
    sunny(out, 64, 53, 12, 6)
    shapes(out, ([(33, 82), (48, 79), (64, 82), (80, 79), (95, 82), (91, 105), (64, 108), (37, 105)], EARTH))
    for crack in ([(62, 82), (57, 90), (64, 96), (60, 107)], [(57, 90), (45, 94), (41, 104)], [(64, 96), (78, 92), (84, 98), (82, 105)], [(78, 92), (80, 81)]):
        paint(out, stroke(crack, 2.8), BLACK)
    return out


def alert(out):
    shapes(out, ([(57, 42), (71, 42), (68, 80), (60, 80)], PALE), (circle(6.5, 64, 95), PALE))
    return out


# The game's own events, and the deep lows planned for later

TOXIC, TOXIC_LOW, SMOKE, SMOKE_LOW, BLOOD = (150, 186, 92), (104, 138, 62), (112, 116, 122), (78, 82, 88), (178, 44, 44)
INKY = (30, 32, 38)


def skull(out, x, y, scale=1):
    def masks(grow):
        jaw = [(x - 9 * scale, y + 6 * scale), (x + 9 * scale, y + 6 * scale), (x + 8 * scale, y + 19 * scale), (x - 8 * scale, y + 19 * scale)]
        base = ImageChops.lighter(disc(x, y, 16 * scale + grow), filled(jaw))
        return ImageChops.lighter(base, edge(jaw, grow)) if grow else base
    blot(out, masks, PALE)
    for side in (-1, 1):
        paint(out, disc(x + 6.5 * side * scale, y + 2 * scale, 4.6 * scale), BLACK)
        paint(out, stroke([(x + 3 * side * scale, y + 14 * scale), (x + 3 * side * scale, y + 18 * scale)], 1.8), BLACK)
    paint(out, filled([(x, y + 6 * scale), (x + 2.4 * scale, y + 11 * scale), (x - 2.4 * scale, y + 11 * scale)]), BLACK)
    return out


def eclipse(out):
    sunny(out, 64, 71, 20, 7)
    shapes(out, (circle(16.5, 66, 69), INKY))
    return out


def dark_sky(out):
    return cloud(cloud(sunny(out, 70, 57, 12, 5), 78, 67, .92, SMOKE_LOW, SMOKE_LOW), 58, 80, 1.16, SMOKE, SMOKE_LOW)


def toxic(out):
    shapes(out, *((circle(r, x, y), TOXIC) for x, y, r in ((45, 88, 4.5), (62, 86, 4), (80, 89, 4.5), (54, 101, 4), (72, 102, 4.5))))
    return cloud(out, 64, 61, 1.1, TOXIC, TOXIC_LOW)


def volcano(out):
    shapes(out, ([(54, 70), (74, 70), (96, 107), (32, 107)], (128, 104, 92)))
    shapes(out, ([(54, 70), (74, 70), (77, 82), (71, 79), (68, 91), (62, 80), (55, 88)], EMBER))
    return cloud(out, 65, 53, .92, SMOKE, SMOKE_LOW)


def blood_rain(out):
    drops = [[(64 + dx + 3, 83), (64 + dx - 4, 99)] for dx in (-17, 0, 17)]
    lines(out, 6.5, *((drop, BLOOD) for drop in drops))
    return cloud(out, 64, 61, 1.1, SMOKE, SMOKE_LOW)


def pall(out):
    parts = [([(px, py) for px, py in stream(34, 94, y, 4)], (3, 7, 7.5, 7, 3), colour) for y, colour in ((88, SMOKE), (102, SMOKE_LOW))]
    return ribbons(skull(out, 64, 57, 1.05), *parts)


def deep_low(out):
    """One long spiral arm winding into a cold low. A typhoon has two arms and an open eye."""
    arm = [(61 + (4 + 31 * t / 80) * math.cos(math.radians(200 + 7 * t)), 70 + (4 + 29 * t / 80) * math.sin(math.radians(200 + 7 * t))) for t in range(81)]
    ribbons(out, (arm, (7, 8, 9, 10, 9, 3), PALE))
    return small_flake(out, 90, 96, 14)


def flashstorm(out):
    bolt(out, 44, 77, .72)
    bolt(out, 86, 77, .72)
    return bolt(out, 65, 70, 1.12)


def aurora(out):
    """One hanging curtain, green at the foot and violet at the top."""
    foot = [(28 + 72 * t / 60, 70 + 7 * math.sin(math.pi * t / 20)) for t in range(61)]
    def band(low, high):
        return foot_at(low) + foot_at(high)[::-1]
    def foot_at(rise):
        return [(x, y - rise * (1 + .12 * math.sin(x / 5))) for x, y in foot]
    shapes(out, (band(0, 40), (150, 132, 214)))
    paint(out, filled(band(0, 28)), (92, 178, 196))
    paint(out, filled(band(0, 15)), (122, 226, 164))
    return star(star(out, 34, 88, 7), 92, 90, 5)


HAZARDS = dict(
    typhoon=lambda: typhoon(canvas()),
    tornado=lambda: tornado(canvas()),
    monsoon=lambda: monsoon(canvas()),
    thunder=lambda: bolt(cloud(canvas(), 64, 60, 1.15), 65, 86, .8),
    squall=lambda: bolt(gust(canvas(), .98, -2, 0), 84, 90, .72),
    blizzard=lambda: small_flake(gust(canvas(), 1, 0, 2), 85, 94, 15),
    dust=lambda: dust(canvas()),
    dry_lightning=lambda: flame(bolt(canvas(), 58, 67, 1.12), 84, 91, .95),
    flood=lambda: flood(canvas()),
    heat_wave=lambda: thermometer(sunny(canvas(), 50, 72, 12, 6), 82, FLUID, 1, 45, 94),
    cold_snap=lambda: thermometer(small_flake(canvas(), 48, 76, 18), 80, FLUID, .1, 45, 94),
    drought=lambda: drought(canvas()),
    flashstorm=lambda: flashstorm(canvas()),
    solar_flare=lambda: bolt(sunny(canvas(), 54, 66, 15, 7), 86, 86, .8, PALE),
    eclipse=lambda: eclipse(canvas()),
    dark_sky=lambda: dark_sky(canvas()),
    toxic=lambda: toxic(canvas()),
    volcano=lambda: volcano(canvas()),
    blood_rain=lambda: blood_rain(canvas()),
    pall=lambda: pall(canvas()),
    deep_low=lambda: deep_low(canvas()),
    alert=lambda: alert(canvas()),
)


# Clouds. Three layers, sky then rain or snow then cloud, so any mix works. High clouds sit high in the frame.

# Lit top, shaded foot, dark top, dark foot. Night changes only the sun into a moon.
TINT = ((240, 244, 247), (186, 200, 211), (142, 152, 164), (102, 112, 126))
RIPPLE, HALO = (92, 142, 190), (240, 152, 66)


def mass(out, circles, bars, top, foot, split):
    """One cloud from circles (x, y, r) and flat bars (x0, x1, y, thickness), shaded below split."""
    def masks(grow):
        mask = Image.new('L', (BIG, BIG))
        for x, y, r in circles:
            mask = ImageChops.lighter(mask, disc(x, y, r + grow))
        for x0, x1, y, thick in bars:
            mask = ImageChops.lighter(mask, stroke([(x0, y), (x1, y)], thick + 2 * grow))
        return mask
    blot(out, masks, top)
    low = Image.new('L', (BIG, BIG))
    ImageDraw.Draw(low).rectangle((0, split * SS, BIG, BIG), fill=255)
    paint(out, ImageChops.multiply(masks(0), low), foot)
    return out


def lamp(out, kind, x, y, r, rays=True):
    """The sun by day, the moon by night."""
    if kind == 'night':
        return crescent(out, x, y, r * 1.25)
    if rays:
        return sunny(out, x, y, r, r * .5)
    shapes(out, (circle(r, x, y), GOLD))
    return out


def cirrus(out, kind, top, foot, dark, under):
    parts = []
    for x, y, long in ((24, 41, 60), (38, 57, 62), (22, 73, 52)):
        line = [(x + long * t / 40, y - 5 * math.sin(math.pi * t / 80)) for t in range(41)]
        ex, ey = line[-1]
        line += [(ex + 8 * math.sin(math.radians(a)), ey - 8 + 8 * math.cos(math.radians(a))) for a in range(10, 200, 10)]
        parts.append((line, (1.5, 4, 6, 6, 3), top))
    return ribbons(out, *parts)


def oval(x, y, wide, high, lean=-12):
    c, d = math.cos(math.radians(lean)), math.sin(math.radians(lean))
    return filled([(x + wide * math.cos(a) * c - high * math.sin(a) * d, y + wide * math.cos(a) * d + high * math.sin(a) * c) for a in (math.pi * i / 24 for i in range(48))])


def ripples(out, top, rows, step, drop, wide, high, gap, centre=64):
    """One uneven sheet: a single black outline outside, with blue sky between its grains."""
    cells = []
    for row, columns in enumerate(rows):
        for column in columns:
            x = centre + (column + (.5 if row % 2 else 0)) * step
            size = 1 + .1 * math.sin(column * 2.3 + row * 1.9)
            cells.append((x, 57 + (row - (len(rows) - 1) / 2) * drop - (x - 64) * .13 + 1.2 * math.sin(column * 1.7 + row), size))
    def grains(grow):
        mask = Image.new('L', (BIG, BIG))
        for x, y, size in cells:
            mask = ImageChops.lighter(mask, oval(x, y, wide * size + grow, high * size + grow))
        return mask
    paint(out, grains(gap + INK), BLACK)
    paint(out, grains(gap), RIPPLE)
    paint(out, grains(0), top)
    return out


def cirrocumulus(out, kind, top, foot, dark, under):
    return ripples(out, top, (range(0, 3), range(-2, 2), range(-2, 3), range(-3, 2), range(-1, 1)), 17.6, 10.8, 7.2, 4, 3.6, 66)


def cirrostratus(out, kind, top, foot, dark, under):
    """Wide sheets of thin cloud, with a small sun or moon and its halo off to one side."""
    sheets = [([(x0 + (x1 - x0) * i / 40, y - (x0 + (x1 - x0) * i / 40 - 64) * .1 + 3.2 * math.sin(math.pi * 2 * i / 40 + turn)) for i in range(41)], (2, 8, 11, 8, 2), colour)
              for x0, x1, y, turn, colour in ((14, 106, 41, .2, top), (24, 116, 61, .6, foot), (12, 100, 81, .3, top))]
    ribbons(out, *sheets)
    x, y = 81, 46
    ring = circle(25, x, y)
    paint(out, stroke(ring + ring[:2], 4 + 2 * INK), BLACK)
    paint(out, stroke(ring + ring[:2], 4), HALO)
    return lamp(out, kind, x, y, 6.5, False)


def altocumulus(out, kind, top, foot, dark, under):
    for x, y in ((36, 34), (66, 30), (94, 37), (32, 58), (62, 54), (92, 61), (48, 77), (78, 78)):
        mass(out, ((x - 5, y, 6), (x + 5, y - 1, 7)), ((x - 7, x + 8, y + 4, 6),), top, foot, y + 3)
    return out


def altostratus(out, kind, top, foot, dark, under):
    lamp(out, kind, 64, 43, 17, False)
    return mass(mass(out, (), ((30, 98, 52, 12),), foot, foot, 99), (), ((24, 90, 68, 13),), foot, dark, 69)


def nimbostratus(out, kind, top, foot, dark, under):
    return mass(out, ((30, 58, 14), (50, 51, 17), (74, 52, 18), (97, 59, 14)), ((26, 102, 69, 18),), dark, under, 67)


def cumulus(out, kind, top, foot, dark, under):
    # Rain hides the sun and moon.
    if kind != 'rain':
        lamp(out, kind, 84, 38, 12)
    mass(out, ((82, 66, 8), (93, 62, 10), (103, 67, 7)), ((80, 104, 70, 8),), top, foot, 68)
    return mass(out, ((33, 64, 11), (49, 55, 16), (66, 64, 11)), ((32, 67, 70, 11),), top, foot, 68)


def stratocumulus(out, kind, top, foot, dark, under):
    for x, y, w in ((42, 45, .92), (86, 47, .92), (26, 68, .8), (64, 66, 1.05), (102, 69, .8)):
        mass(out, ((x - 8 * w, y, 9 * w), (x + 6 * w, y - 2, 11 * w)), ((x - 13 * w, x + 13 * w, y + 5, 10 * w),), top, foot, y + 4)
    return out


def stratus(out, kind, top, foot, dark, under):
    for x0, x1, y, colour in ((36, 104, 45, foot), (22, 92, 60, top), (34, 106, 75, foot)):
        mass(out, (), ((x0, x1, y, 11),), colour, colour, 99)
    return out


def cumulonimbus(out, kind, top, foot, dark, under):
    # One tower that spreads into an anvil, so the outline never cuts the top off.
    tower = ((30, 67, 10), (45, 61, 13), (64, 55, 17), (82, 60, 13), (98, 67, 10), (54, 45, 13), (73, 43, 13), (64, 32, 15), (50, 28, 9), (79, 28, 9))
    return mass(out, tower, ((29, 99, 72, 13), (28, 104, 24, 9)), top, under, 66)


CLOUDS = (cirrus, cirrocumulus, cirrostratus, altocumulus, altostratus, nimbostratus, cumulus, stratocumulus, stratus, cumulonimbus)


# Rain and snow fall out through the curve under the frame, where the dark panel shows them best.
def streaks(out, places):
    lines(out, 6.5, *(([(x + 4, y), (x - 5, y + 27)], RAIN) for x, y in places))
    return out


def snowing(out, places):
    for x, y in places:
        shapes(out, (circle(5.6, x, y), ICE))
    return out


FALLS = dict(
    light_rain=lambda: streaks(canvas(), ((52, 90), (78, 90))),
    rain=lambda: streaks(canvas(), ((40, 91), (65, 88), (90, 91))),
    heavy_rain=lambda: streaks(canvas(), ((29, 93), (47, 89), (65, 87), (83, 89), (101, 93))),
    light_snow=lambda: snowing(canvas(), ((46, 95), (65, 112), (84, 95))),
    heavy_snow=lambda: snowing(canvas(), ((28, 96), (43, 113), (52, 94), (64, 109), (76, 94), (85, 113), (100, 96))),
)


def cloud_layer(name, kind='day'):
    draw = next(c for c in CLOUDS if c.__name__ == name)
    return draw(canvas(), kind, *TINT)


def sky_icon(kind, name, fall=None):
    out = sky()
    if fall:
        out = Image.alpha_composite(out, FALLS[fall]())
    return small(Image.alpha_composite(out, cloud_layer(name, kind)))


# Corner marks: chunky, muted block arrows bottom right, after Biotech's, and the padlock top right so both can show.
# As in Biotech, the direction says more or less and the colour says good or bad for the colony. Its own red and green.
BAD, GOOD, IRON = (124, 60, 60), (85, 136, 79), (142, 148, 154)
# Biotech's red is too dark for a small arrow on the panel, above all for red-weak sight. This has 3 to 1 or more.
UP = (208, 96, 88)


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


MARKS = dict(more_bad=lambda: block(UP), extreme_bad=lambda: double(UP), less_good=lambda: block(GOOD, False),
             more_good=lambda: block(GOOD), less_bad=lambda: block(UP, False), locked=locked)
FAMILIES = dict(wind=(wind, WIND), light=(light, LIGHT), moisture=(moisture, MOISTURE), hazards=(hazard, HAZARDS), clear=(sky, CLEAR))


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

    names = list(WIND)
    strip([icons[n] for n in names[:8]], 112, 14, 32, 'Wind from N, NE, E, SE, S, SW, W, NW')
    strip([icons[n] for n in names[8:]], 112, 14, 190, 'No wind, general, summer, winter')
    strip([small(f()) for f in (sky, moisture, light, hazard)], 112, 510, 190, 'Corner marks')
    for i, mark in enumerate(marks[k] for k in ('more_bad', 'extreme_bad', 'less_good', 'locked')):
        page.paste(mark.resize((112, 112), Image.LANCZOS), (518 + i * 120, 198), mark.resize((112, 112), Image.LANCZOS))
    strip([icons[n] for n in names], 56, 14, 350, '56 px')
    strip([icons[n] for n in names], 40, 14, 450, '40 px')
    held = Image.alpha_composite(marked('NW', 'extreme_bad'), marks['locked'])
    states = [marked('SW', 'less_good'), icons['SW'], marked('SW', 'more_bad'), marked('SW', 'extreme_bad'), held, icons['calm']]
    strip(states, 56, 14, 540, 'Light, moderate, strong, very strong, very strong and forced, no wind')
    strip(states, 40, 440, 540)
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


def family_preview(icons, rows):
    """Rows of (label, icon names), each at 112, 56 and 40 px."""
    page = Image.new('RGB', (76 + max(len(n) for _, n in rows) * 232, 10 + len(rows) * 160), (104, 98, 82))
    draw, font = ImageDraw.Draw(page), ImageFont.load_default(16)
    for row, (label, names) in enumerate(rows):
        x, y = 14, 8 + row * 160
        draw.text((x, y), label, font=font, fill='white')
        for px in (112, 56, 40):
            wide = 8 + len(names) * (px + 8)
            draw.rectangle((x, y + 24, x + wide - 1, y + 39 + px), fill=BACK, outline=RIM)
            for i, name in enumerate(names):
                art = icons[name].resize((px, px), Image.LANCZOS)
                page.paste(art, (x + 8 + i * (px + 8), y + 32), art)
            x += wide + 12
    return page


if __name__ == '__main__':
    out = Path(sys.argv[1])
    out.mkdir(parents=True, exist_ok=True)
    icons, marks = finished()
    for name, image in {**icons, **{f'mark-{k}': v for k, v in marks.items()}}.items():
        image.save(out / f'{name}.png')
    preview(icons, marks).save(out / 'preview.png')
    hot, cold = (Image.alpha_composite(icons['temperature'], marks[k]) for k in ('more_bad', 'less_bad'))
    sheet = {**icons, 'hot': hot, 'very_hot': Image.alpha_composite(icons['temperature'], marks['extreme_bad']), 'cold': cold}
    family_preview(sheet, (('Temperature, freezing, cool nights', list(LIGHT)),
                           ('Temperature with arrows: hot, very hot, cold', ['hot', 'very_hot', 'cold']))).save(out / 'preview-sun.png')
    sheet = dict(icons)
    for name, base, *put in (('heavy', 'rain', 'more_bad'), ('downpour', 'rain', 'extreme_bad'), ('drizzle', 'rain', 'less_good'),
                             ('held', 'no_rain', 'locked'), ('blizzardy', 'snow', 'more_bad'), ('still_held', 'calm', 'locked')):
        sheet[name] = Image.alpha_composite(icons[base], marks[put[0]])
    family_preview(sheet, (('Rain, snow, fog, no rain, wet summers', list(MOISTURE)), ('Heavy, extreme, light, rain held back, heavy snow', ['heavy', 'downpour', 'drizzle', 'held', 'blizzardy']),
                           ('No rain, no wind, clear day, clear night', ['no_rain', 'calm', 'clear', 'clear_night']))).save(out / 'preview-water.png')
    names = list(HAZARDS)
    icons['held_thunder'] = Image.alpha_composite(icons['thunder'], marks['locked'])
    family_preview(icons, (('Typhoon, tornado, monsoon, thunderstorm, squall', names[:5]), ('Blizzard, dust storm, dry lightning, flood, drought', [*names[5:9], 'drought']),
                           ('Heat wave, cold snap, any other event, forced thunderstorm', ['heat_wave', 'cold_snap', 'alert', 'held_thunder']))).save(out / 'preview-hazards.png')
    family_preview(icons, (('Flashstorm, solar flare, eclipse, darkened sky, toxic', ['flashstorm', 'solar_flare', 'eclipse', 'dark_sky', 'toxic']),
                           ('Volcanic, blood rain, death or gray pall, bomb cyclone, typhoon', ['volcano', 'blood_rain', 'pall', 'deep_low', 'typhoon']),
                           ('Aurora', ['aurora', 'clear_night']))).save(out / 'preview-events.png')
    small(sky()).save(out / 'sky.png')
    every = [c.__name__ for c in CLOUDS]
    moonlit = ['cirrostratus', 'altostratus', 'cumulus']
    skies = {n: icons[n] for n in CLEAR} | {n: sky_icon('day', n) for n in every} | {f'{n}-night': sky_icon('night', n) for n in moonlit}
    for name in every:
        small(cloud_layer(name)).save(out / f'cloud-{name}.png')
    for name in moonlit:
        small(cloud_layer(name, 'night')).save(out / f'cloud-{name}-night.png')
    small(cloud_layer('cumulus', 'rain')).save(out / 'cloud-cumulus-rain.png')
    for name, draw in FALLS.items():
        small(draw()).save(out / f'fall-{name}.png')
    skies |= dict(drizzle=sky_icon('day', 'stratus', 'light_rain'), steady=sky_icon('day', 'nimbostratus', 'rain'), pour=sky_icon('day', 'cumulonimbus', 'heavy_rain'),
                  flurry=sky_icon('day', 'stratocumulus', 'light_snow'), snowfall=sky_icon('day', 'nimbostratus', 'heavy_snow'))
    family_preview(skies, ((', '.join(every[:5]).capitalize(), every[:5]), (', '.join(every[5:]).capitalize(), every[5:]),
                           ('Night: cirrostratus, altostratus, cumulus, clear, aurora', [*(f'{n}-night' for n in moonlit), 'clear_night', 'aurora']),
                           ('Light rain, rain, heavy rain, light snow, heavy snow', ['drizzle', 'steady', 'pour', 'flurry', 'snowfall']))).save(out / 'preview-sky.png')
    marks_preview(icons, marks).save(out / 'preview-marks.png')
    if len(sys.argv) > 2:
        # The set the mod ships. Deep lows, pressure and the good "more" mark have no use yet.
        mod = Path(sys.argv[2])
        mod.mkdir(parents=True, exist_ok=True)
        skip = {'deep_low', 'held_thunder', 'mark-more_good'}
        for file in out.glob('*.png'):
            if not file.stem.startswith('preview') and file.stem not in skip:
                (mod / file.name).write_bytes(file.read_bytes())
        for family, name in (('sky', 'sky'), ('moisture', 'rain'), ('light', 'temperature'), ('wind', 'calm'), ('hazards', 'alert')):
            # A blurred silhouette on a canvas half as wide again, for the HUD's new-icon and warning glows.
            solid = Image.new('L', (192, 192))
            solid.paste(Image.open(out / f'{name}.png').getchannel('A'), (32, 32))
            soft = solid.filter(ImageFilter.MaxFilter(17)).filter(ImageFilter.GaussianBlur(9))
            glow = Image.new('RGBA', soft.size, 'white')
            glow.putalpha(soft)
            glow.save(mod / f'glow-{family}.png')
        lock = marks['locked']
        lock.crop(lock.getbbox()).resize((44, 48), Image.LANCZOS).save(mod / 'padlock.png')
