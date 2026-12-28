# SPDX-License-Identifier: GPL-3.0-or-later
"""Compare existing trajectories, without rerunning any weather."""
import csv
from shutil import copyfile

import numpy as np
from PIL import Image, ImageDraw

from .trial_3c5 import b, prev, t, DOC, OUT, LIMITS, panel, INK, _font


def metrics(paths, kind, chances):
    r = prev.describe(paths, kind, chances)
    speeds, turns = [], []
    for p in paths.values():
        x, y = np.radians([[q[key] for q in p] for key in ("lon", "lat")])
        dx = np.diff(np.unwrap(x))*np.cos((y[:-1]+y[1:])/2)
        dy = np.diff(y)
        steps = np.diff([q["tick"] for q in p]) == 6*t.HOUR
        speed = np.hypot(dx, dy)*6371000/21600
        speeds.extend(speed[steps])
        ok = steps & (speed > 1e-6)
        angle = np.degrees(np.arctan2(dy, dx))
        turns.extend(abs((np.diff(angle)+180)%360-180)[ok[1:] & ok[:-1]])
    lat = np.array([abs(p[0]["lat"]) for p in paths.values()])
    r.update(high=100*np.mean(lat >= 20), upper=100*np.mean(lat >= 26),
             speed=np.median(speeds), slow=100*np.mean(np.array(speeds) < 2),
             sharp=100*np.mean(np.array(turns) > 45),
             alive120=100*np.mean([p[-1]["tick"]-p[0]["tick"] >= 120*t.HOUR for p in paths.values()]))
    return r


def maps(groups, mask):
    w, h = 900, 360
    img = Image.new("RGB", (2*w+48, 3*(h+56)+96), "#ffffff")
    draw = ImageDraw.Draw(img)
    draw.text((16, 10), "Earth  /  Game year 40", font=_font(26), fill=INK)
    draw.text((16, 51), "Dots mark births. Orange rings mark starts at or beyond 20 degrees. Colours separate tracks.", font=_font(17), fill=INK)
    for row, limit in enumerate(LIMITS):
        for drift in (0, 1):
            paths = groups[limit, drift]
            region = panel(mask, paths, (-180, 180, -72, 72), (w, h))
            d = ImageDraw.Draw(region)
            for p in paths:
                if abs(p[0]["lat"]) >= 20:
                    x = (p[0]["lon"]+180)%360*w/360
                    y = (72-p[0]["lat"])*h/144
                    d.ellipse((x-5, y-5, x+5, y+5), outline="#cc5500", width=2)
            x, y = 16+drift*(w+16), 90+row*(h+56)
            label = "Regional winds + storm drift" if drift else "Regional winds"
            draw.text((x, y), f"8–{limit}°   /   {label}   /   {len(paths)} births", font=_font(19), fill=INK)
            img.paste(region, (x, y+31))
    img.save(DOC/"tracks.png")
    copyfile(DOC/"tracks.png", OUT/"tracks.png")


def main():
    env = b.environment()
    saved = prev.read(b.OUT/"births-4c-corrected.pkl")
    chances = prev.read(OUT/"pools-20.pkl")
    original = prev.describe(b.truth(), None, chances)
    gaps = {k: abs(prev.describe(p, k, chances)["busy_n"]-original["busy_n"]) for k, p in saved.items()}
    rows, marks, groups = [], [], {}
    for limit in LIMITS:
        chances = prev.read(OUT/f"pools-{limit}.pkl")
        obs = metrics(b.truth(limit), None, chances)
        rows.append(dict(limit=limit, calendar="observed", drift="", **obs))
        for kind in prev.LENGTH:
            for drift in (0, 1):
                paths, log = prev.read(OUT/f"{kind}-{limit}-{drift}.pkl")
                if kind == "game":
                    groups[limit, drift] = list(prev.cohort(paths, kind, 40).values())
                r = metrics(paths, kind, chances)
                rows.append(dict(limit=limit, calendar=kind, drift=drift, **r))
                base = dict(births=63.7, busy_n=obs["busy_n"]-gaps[kind])
                checks = prev.measures(kind, r, obs, base, log, paths, env.surface, True)
                for key, bound in (("high", 8), ("turn", 2), ("sharp", 5)):
                    gap = r[key]-obs[key]
                    checks.append([kind, key+" gap", gap, -bound, bound, abs(gap) <= bound])
                marks.extend([[limit, drift, *m] for m in checks if m[1] != "repeat"])
    maps(groups, env.grid.land_frac)
    with (DOC/"results.csv").open("x") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    with (DOC/"marks.csv").open("x") as f:
        writer = csv.writer(f, lineterminator="\n")
        writer.writerow(["limit", "drift", "calendar", "measure", "value", "minimum", "maximum", "passed"])
        writer.writerows(marks)


if __name__ == "__main__":
    main()
