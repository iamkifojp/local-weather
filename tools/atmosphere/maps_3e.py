# SPDX-License-Identifier: GPL-3.0-or-later
"""Observed and free-moving Earth storms on one plate. Every sixth storm, same births in each panel."""
import pickle
import sys

from PIL import Image, ImageDraw

from . import calibrate_3e as c, run_3c as old
from .maps_3c import INK, panel
from .render_2a import _font
from .run_3e import OUT


def main():
    mask, obs = old.earth_environment().grid.land_frac, old.observed()
    truth = {}
    for k, r in obs.items():
        n = max((i for i, q in enumerate(r) if q["kt"] and float(q["kt"]) >= 20), default=None)
        if n is not None:
            truth[k] = r[:n+1]
    sets = [("Observed typhoons", truth)]
    second = "second" in sys.argv
    third = "third" in sys.argv
    fourth = "fourth" in sys.argv
    plates = ((("Our wind model, previous round", "free-sea+upper+low-full"), ("Our wind model, this round", "free-sea+upper+low-edge"),
               ("Real conditions, this round", "free-era5-edge")) if fourth else
              (("Our wind model, before this step", "free-sea+upper-north"), ("Our wind model, after this step", "free-sea+upper+low-full"),
               ("Real conditions, after this step", "free-era5-full")) if third else
              (("Our wind model, real temperatures, all corrections", "free-sea+upper-north"), ("Our Earth model before, mod temperatures", "free-model-chosen"),
               ("Real conditions, with mid-latitude change", "free-era5-north")) if second else
              (("Real conditions, new strength rules", "free-era5-chosen"), ("Our Earth model, new strength rules", "free-model-chosen"),
               ("Our Earth model, 3C-2 rules", "free-model-3C-2")))
    for title, name in plates:
        with (OUT/(name+".pkl")).open("rb") as g:
            sets.append((title, pickle.load(g)))
    ids = sorted(truth)[::6]
    im = Image.new("RGB", (2*760+36, 2*340+40), "white")
    d = ImageDraw.Draw(im)
    for n, (title, p) in enumerate(sets):
        x, y = 12+772*(n % 2), 8+350*(n//2)
        d.text((x, y), title, font=_font(17), fill=INK)
        im.paste(panel(mask, [p[k] for k in ids], (-180, 180, -70, 70), (760, 296)), (x, y+26))
        for lat in (30, -30):
            line = y+26+round((70-lat)/140*296)
            for left in range(x, x+760, 14):
                d.line((left, line, left+6, line), fill="#c0392b")
    c.DOC.mkdir(parents=True, exist_ok=True)
    im.save(c.DOC/("earth-fourth.png" if fourth else "earth-third.png" if third else "earth-second.png" if second else "earth.png"))


if __name__ == "__main__":
    main()
