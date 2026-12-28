# SPDX-License-Identifier: GPL-3.0-or-later
"""Gate C pictures: 1.1, the new model and real storms on one map. See docs/atmosphere/gate-c.md. Draws saved runs only."""
from collections import defaultdict
import csv
import pickle

import numpy as np
from PIL import Image, ImageDraw

from . import births_3e as b, forecast_3d1 as fc, maps_3c, passage_3d2 as p, run_3a as a, structure_3b as s
from .maps_3c import INK
from .render_2a import _font

DOC = a.Path("docs/atmosphere/gate-c")
OLD = p.OUT/"tracks-1.1-earth.csv"
BIRTH = 164.9, 11.1            # A 1.1 source in the open western Pacific.
YEAR = 10                      # Middle of the 20 saved years. 2010 is drawn beside it.
STORM = "8081943210539561124"  # The strongest storm whose eye crossed a test colony (Taiwan).


def new():
    with (fc.OUT/"actual_y0_19.pkl").open("rb") as g:
        return pickle.load(g)["paths"]


def old():
    out = defaultdict(list)
    with OLD.open() as g:
        for r in csv.DictReader(g):
            out[r["id"]].append(dict(tick=int(r["tick"]), lon=float(r["lon"]), lat=float(r["lat"])))
    return {k: v for k, v in out.items() if v[0]["tick"] >= 0}


def real(first=2000, last=2019):
    """IBTrACS storms under the calibration's own rules: born 8 to 25 degrees, to the last fix of 20 kt."""
    return {k: v for k, v in b.truth(25).items() if first <= v[0]["year"] <= last and len(v) > 1}


def stack(title, note, panels, name, size):
    w, h = size
    img = Image.new("RGB", (w+32, 84+len(panels)*(h+44)), "white")
    d = ImageDraw.Draw(img)
    d.text((16, 10), title, font=_font(23), fill=INK)
    d.text((16, 46), note, font=_font(15), fill=INK)
    for i, (label, im) in enumerate(panels):
        top = 78+i*(h+44)
        d.text((16, top), label, font=_font(18), fill=INK)
        img.paste(im, (16, top+27))
    img.save(DOC/name)


def near(rows):
    r = rows[0]
    return abs((r["lon"]-BIRTH[0]+180) % 360-180) <= 5 and abs(r["lat"]-BIRTH[1]) <= 3


def rings(im, box, rows, i):
    """The 3B footprint at one fix: rain shading, then wind, core and eye."""
    r, (left, right, lo, hi), (w, h) = rows[i], box, im.size
    prof = s.build_profile(r["v_max"], r["r_outer"], r["lat"], r["front_phase"], r["land"], r["q_env"])
    x, y = np.meshgrid(left+(np.arange(w)+.5)*(right-left)/w, hi-(np.arange(h)+.5)*(hi-lo)/h)
    d = p.away(x.ravel(), y.ravel(), r["lon"], r["lat"]).reshape(x.shape)
    grid = np.linspace(0, max(prof.r_rain, .01), 400)
    rate = np.interp(d, grid, [s.rain_rate_at(prof, float(q)) for q in grid])
    rate[d >= prof.r_rain] = 0
    shade = np.minimum(rate/20, 1)[..., None]**.6*.75
    px = np.asarray(im).astype(float)*(1-shade)+np.array([38, 96, 164])*shade
    edge = 1.3*(right-left)/w
    for radius, colour in ((prof.r_outer, (90, 90, 90)), (prof.r_destructive, (200, 60, 40)), (prof.r_eye, (255, 220, 60))):
        if radius > 0:
            px[abs(d-radius) < edge] = colour
    return Image.fromarray(px.astype("uint8"))


def main():
    DOC.mkdir(parents=True, exist_ok=True)
    mask = np.asarray(fc.load_frozen_inputs()[0].grid.land_frac)
    N, O, R = new(), old(), real()
    kinds = ("1.1", O), ("New model", N), ("Real, 2000-2019", R)
    size = 1080, 460
    box = (100, 235, -5, 52.5)
    stack("Storms born in one patch of the western Pacific over 20 years", "Dots mark births, all within 5 degrees east-west and 3 north-south of 165E 11N.",
          [(f"{n}  /  {len(q)} storms", maps_3c.panel(mask, q, box, size)) for n, t in kinds for q in [[r for r in t.values() if near(r)]]], "birthplace.png", size)
    year = lambda t, k: [r for r in t.values() if (r[0]["year"] == 2000+YEAR if k else r[0]["tick"]//p.t.YEAR == YEAR)]
    size = 1080, 432
    stack("One full year of storms", "Game year 10, beside the real 2010 season. Dots mark births.",
          [(f"{n if k < 2 else 'Real, 2010'}  /  {len(q)} storms", maps_3c.panel(mask, q, (-180, 180, -72, 72), size)) for k, (n, t) in enumerate(kinds) for q in [year(t, k == 2)]],
          "year.png", size)

    rows = N[STORM]
    v = [r["v_max"] for r in rows]
    over = min(range(len(rows)), key=lambda i: fc.great_circle_deg(rows[i]["lon"], rows[i]["lat"], 121.5, 24.))
    assert v[over] == max(v)
    picks = [("Growing", next(i for i, q in enumerate(v) if q >= 20)), ("Approaching", over-6), ("Strongest, over Taiwan", over), ("Fading", (over+len(rows)-1)//2+1)]
    w, h = 530, 400
    img = Image.new("RGB", (2*w+48, 100+2*(h+44)), "white")
    d = ImageDraw.Draw(img)
    d.text((16, 10), "Four moments in one storm", font=_font(23), fill=INK)
    d.text((16, 42), "Blue: rain. Grey ring: edge of winds. Red: 50 kt core. Yellow: eye. Red dot: Taiwan.", font=_font(15), fill=INK)
    for k, (label, i) in enumerate(picks):
        r = rows[i]
        half = 16*w/h, 16
        box = (r["lon"]-half[0], r["lon"]+half[0], r["lat"]-half[1], r["lat"]+half[1])
        im = rings(maps_3c.panel(mask, [rows], box, (w, h)), box, rows, i)
        x, y = (121.5-box[0])/(box[1]-box[0])*w, (box[3]-24.)/(box[3]-box[2])*h
        ImageDraw.Draw(im).ellipse((x-4, y-4, x+4, y+4), fill=(220, 40, 40))
        left, up = 16+(k % 2)*(w+16), 72+(k//2)*(h+44)
        d.text((left, up), f"{label}: day {i/4:.1f}, {r['v_max']:.0f} m/s", font=_font(16), fill=INK)
        img.paste(im, (left, up+25))
        print(label, i/4, {q: round(r[q], 2) for q in ("lon", "lat", "v_max", "r_outer", "front_phase", "land")})
    img.save(DOC/"storm.png")

    with (fc.OUT/"issues_extrapolate_systems.pkl").open("rb") as g:
        issues = {tk: q for (k, tk), q in pickle.load(g).items() if k == STORM}
    chosen = sorted(issues)[:8:2]
    w, h, box = 530, 400, (104, 157, 0, 40)
    img = Image.new("RGB", (2*w+48, 100+2*(h+44)), "white")
    d = ImageDraw.Draw(img)
    d.text((16, 10), "The same storm, forecast a day apart", font=_font(23), fill=INK)
    d.text((16, 42), "Blue: what happened. Red: the five-day forecast, with a dot each day.", font=_font(15), fill=INK)
    for k, tk in enumerate(chosen):
        im = maps_3c.panel(mask, [rows, issues[tk]], box, (w, h))
        pen, q = ImageDraw.Draw(im), issues[tk]
        for r in q[4::4]:
            x, y = (r["lon"]-box[0])/(box[1]-box[0])*w, (box[3]-r["lat"])/(box[3]-box[2])*h
            pen.ellipse((x-4, y-4, x+4, y+4), fill=(157, 67, 46))
        i = (tk-rows[0]["tick"])//p.FIX
        n = min(len(q)-1, len(rows)-1-i)
        miss = fc.great_circle_deg(q[n]["lon"], q[n]["lat"], rows[i+n]["lon"], rows[i+n]["lat"])
        left, up = 16+(k % 2)*(w+16), 72+(k//2)*(h+44)
        d.text((left, up), f"Issued day {i/4:.0f}. Off by {miss:.1f} degrees at {n*6} h", font=_font(16), fill=INK)
        img.paste(im, (left, up+25))
    img.save(DOC/"forecasts.png")


if __name__ == "__main__":
    main()
