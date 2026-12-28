# SPDX-License-Identifier: GPL-3.0-or-later
"""Score the registered taper comparison from saved tracks."""
import csv
from datetime import datetime
from shutil import copyfile

from .trial_3c6 import ARMS, DOC, OUT, b, prev, metrics, panel, INK, _font, Image, ImageDraw


def maps(groups, mask):
    w, h = 1080, 432
    img = Image.new("RGB", (w+32, 3*(h+56)+80), "white")
    draw = ImageDraw.Draw(img)
    draw.text((16, 10), "Earth  /  Game year 40  /  Births from 8° to below 25°", font=_font(23), fill=INK)
    draw.text((16, 47), "Dots mark births. Colours separate tracks. Dashed lines mark 12° north and south.",
              font=_font(16), fill=INK)
    labels = ["Regional winds only", "Full added wobble", "Tapered wobble"]
    for i, (arm, label) in enumerate(zip(ARMS, labels)):
        tracks = list(prev.cohort(groups[arm], "game", 40).values())
        im = panel(mask, tracks, (-180, 180, -72, 72), (w, h))
        pen = ImageDraw.Draw(im, "RGBA")
        for y in (h//2-36, h//2+36):
            for x in range(0, w, 12):
                pen.line((x, y, x+5, y), fill=(170, 80, 10, 130))
        top = 80+i*(h+56)
        draw.text((16, top), f"{label}   /   {len(tracks)} births", font=_font(19), fill=INK)
        img.paste(im, (16, top+30))
    img.save(DOC/"tracks.png")
    copyfile(DOC/"tracks.png", OUT/"tracks.png")


def main():
    env = b.environment()
    chances = prev.read(OUT/"pools.pkl")
    observed = metrics(b.truth(25), None, chances)
    original = b.seasons([((datetime.fromisoformat(p[0]["date"]).timetuple().tm_yday-1)/365.25,
                             p[0]["lat"]) for p in b.truth().values()])
    saved = prev.read(b.OUT/"births-4c-corrected.pkl")
    rows = [dict(calendar="observed", arm="IBTrACS", **observed)]
    marks, events = [], []
    for kind, length in prev.LENGTH.items():
        gap = abs(b.seasons(b.dated(saved[kind], length))["busy_n"]-original["busy_n"])
        base = dict(births=63.7, busy_n=observed["busy_n"]-gap)
        groups = {}
        for arm in ARMS:
            paths, log = prev.read(OUT/f"{kind}-{arm}.pkl")
            groups[arm] = paths
            r = metrics(paths, kind, chances)
            rows.append(dict(calendar=kind, arm=arm, **r))
            checks = prev.measures(kind, r, observed, base, log, paths, env.surface, True)
            for key, bound in (("high", 8), ("turn", 2), ("sharp", 5)):
                diff = r[key]-observed[key]
                checks.append([kind, key+" gap", diff, -bound, bound, abs(diff) <= bound])
            marks.extend([[arm, *m] for m in checks if m[1] != "repeat"])
        if kind == "game":
            maps(groups, env.grid.land_frac)
        for arm in ("full", "taper"):
            other = groups["full" if arm == "taper" else "taper"]
            for sid, path in groups[arm].items():
                first = next((q for q in path if q["lat"]*path[0]["lat"] < 0), None)
                if first:
                    paired = other.get(sid, [])
                    closest = min((abs(q["lat"]) for q in paired), default=None)
                    events.append([kind, arm, sid, first["age"], first["v_max"], closest])
    with (DOC/"results.csv").open("x") as f:
        writer = csv.DictWriter(f, fieldnames=list(rows[0]), lineterminator="\n")
        writer.writeheader()
        writer.writerows(rows)
    for name, header, data in (
        ("marks", ["arm", "calendar", "measure", "value", "minimum", "maximum", "passed"], marks),
        ("crossings", ["calendar", "arm", "id", "age_h", "wind_ms", "other_min_abs_lat"], events),
    ):
        with (DOC/f"{name}.csv").open("x") as f:
            writer = csv.writer(f, lineterminator="\n")
            writer.writerow(header)
            writer.writerows(data)


if __name__ == "__main__":
    main()
