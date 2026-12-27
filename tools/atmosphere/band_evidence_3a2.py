# SPDX-License-Identifier: GPL-3.0-or-later
"""Summarize saved band trials and draw paired track charts without rerunning the model."""
from collections import Counter, defaultdict
import csv
import gzip
from itertools import groupby
from math import hypot

import numpy as np

from .band_3a2 import OUT, trial

rev, t = trial.rev, trial.t


def cases(key, path, fastest):
    scale = rev.SPEEDS[key["speed"]]*t.PHYSICAL
    slow = []
    for i, (start, end) in enumerate(zip(path, path[4:])):
        arc = t.distance(start, end)
        if arc >= 2.5:
            continue
        steps = path[i:i+4]
        def travel(x, y):
            return sum(hypot(r[x], r[y])*scale*6 for r in steps)
        travelled = travel("u", "v")
        forcing = travel("target_u", "target_v")
        gross = travel("band_u", "band_v")+travel("du", "dv")
        slow.append(dict(**key, start_h=i*6, displacement=arc, travelled=travelled,
                         target_distance=forcing, separate_distance=gross,
                         cause=("weak target" if forcing < 2.5 else
                                "direction change" if travelled >= 2.5 else "velocity lag")))
    fast = []
    for i, r in enumerate(path[:-1]):
        rate = hypot(r["u"], r["v"])*scale
        limit = fastest.get(rev.band(r["lat"]), np.inf)
        if rate > limit+1e-8:
            fast.append(dict(**key, hour=i*6, lat=r["lat"], rate=rate, reference=limit, excess=rate-limit))
    return slow, max(fast, key=lambda r: r["excess"]) if fast else None


def land(grid):
    # Merge adjoining land cells into runs for the map backdrop.
    commands = []
    for y, row in zip(grid.lat_centers, grid.land_frac):
        edges = np.flatnonzero(np.diff(np.r_[False, row > .5, False]))
        for i, j in edges.reshape(-1, 2):
            step = grid.config.grid_deg
            commands.append(f"M{i*step} {-y-step/2}h{(j-i)*step}v{step}h{-((j-i)*step)}Z")
    return '<path id="land" fill="#cad6c6" d="'+"".join(commands)+'"/>'


def draw(world, grid, paths, sources, starts, out=OUT):
    colors = ["#007770", "#c64825", "#664eb2", "#1371ac", "#b37a07", "#933561"]
    ids = sorted((s for s in starts if starts[s] >= 0), key=starts.get)
    source, n = Counter(sources[s] for s in ids).most_common(1)[0]
    cohort = [s for s in ids if sources[s] == source]
    year = [s for s in ids if starts[s] < t.YEAR]
    def points(p):
        x = np.degrees(np.unwrap(np.radians([r[0] for r in p])))+180
        return list(zip(x, [-r[1] for r in p]))
    xy = [pt for tracks in paths.values() for s in cohort for pt in points(tracks[s])]
    low, high = np.min(xy, axis=0), np.max(xy, axis=0)
    center = (low+high)/2
    half = max(20, (high[0]-low[0])/2+6, (high[1]-low[1])+10)
    body = ['<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 1240 920" width="1240" height="920">',
            '<style>text{font-family:Arial,sans-serif;fill:#153442}</style>',
            '<rect width="100%" height="100%" fill="#faf9f5"/>', '<defs>'+land(grid)+'</defs>']
    def label(x, y, text, size=16, bold=400):
        body.append(f'<text x="{x}" y="{y}" font-size="{size}" font-weight="{bold}">{text}</text>')
    label(34, 42, f"Typhoon tracks   /   {world}", 28, 700)
    label(34, 73, "Each dot marks formation. Colours match the same births across columns. The dashed line marks the equator.")
    for col, (title, tracks) in enumerate(paths.items()):
        left = 34+col*596
        label(left, 118, title, 21, 700)
        for ix, members in enumerate([cohort, year]):
            top = 168+ix*369
            label(left, top-14, f"Source {source}   ·   all {n} births over three years" if ix == 0 else
                  f"Year 0   ·   {len(year)} births, including their tails", 16, 600)
            x, y, width = (center[0]-half, center[1]-half/2, 2*half) if ix == 0 else (0, -90, 360)
            body.append(f'<svg x="{left}" y="{top}" width="575" height="287.5" viewBox="{x} {y} {width} {width/2}" overflow="hidden">')
            body.append(f'<rect x="{x}" y="{y}" width="{width}" height="{width/2}" fill="#e4eff2"/>')
            for shift in (-360, 0, 360):
                body.append(f'<use href="#land" x="{shift}"/>')
            unit = width/575
            for lat in range(-80, 90, 10 if not ix else 20):
                dash = f'stroke-dasharray="{5*unit} {4*unit}"' if lat == 0 else ''
                body.append(f'<path d="M{x} {lat}h{width}" stroke="#537688" opacity="{.75 if lat==0 else .16}" stroke-width="{unit*(1.5 if lat==0 else .6)}" {dash}/>')
            for j, sid in enumerate(members):
                pts = points(tracks[sid])
                colour = colors[j % len(colors)]
                for shift in (-360, 0, 360):
                    if max(p[0] for p in pts)+shift < x or min(p[0] for p in pts)+shift > x+width:
                        continue
                    coords = " ".join(f"{u+shift:.4f},{v:.4f}" for u, v in pts)
                    body.append(f'<g><title>Storm {sid}</title><polyline points="{coords}" stroke="{colour}" fill="none" stroke-width="{unit*(1.45 if ix else 2.4)}" stroke-linejoin="round" opacity=".86"/>')
                    body.append(f'<circle cx="{pts[0][0]+shift}" cy="{pts[0][1]}" r="{unit*(2.3 if ix else 4)}" fill="{colour}"/></g>')
            body.append('</svg>')
    label(34, 872, "Physical speed   /   Six-hour centres through the lifetime marker   /   Land shown where grid cells are majority land", 15)
    label(34, 898, "Top panels share a local scale. Bottom panels show the whole world. Colours repeat in the annual view.", 15)
    body.append('</svg>')
    (out/(world+".svg")).write_text("\n".join(body))


def main():
    controls = t.calendar()
    sources, starts = defaultdict(dict), defaultdict(dict)
    for r in rev.read(t.a.OUT/"calendar.csv"):
        sources[r["world"]][r["id"]] = r["source"]
        starts[r["world"]][r["id"]] = int(r["start"])
    slow, fast, physical = [], [], defaultdict(dict)
    speeds = {name: rev.reference_speed(c) for name, c in controls.items()}
    with gzip.open(OUT/"tracks.csv.gz", "rt") as f:
        for (name, speed, sid), g in groupby(csv.DictReader(f), lambda r: (r["world"], r["speed"], r["id"])):
            path = [{k: float(r[k]) for k in ("lon","lat","u","v","band_u","band_v","du","dv","target_u","target_v")}
                    for r in g if r["active"] == "True"]
            if speed == "physical":
                physical[name][sid] = [(r["lon"], r["lat"]) for r in path]
            key = dict(world=name, speed=speed, id=sid, prior=starts[name][sid] < 0)
            windows, peak = cases(key, path, speeds[name])
            slow.extend(windows)
            if peak:
                fast.append(peak)
    trial.save("slow", slow, OUT)
    trial.save("fast", fast, OUT)
    for path in t.a.r.DEV:
        name = path.stem.removeprefix("full-local-weather-")
        _, grid, _ = t.a.e.load_world(path)
        draw(name, grid, {"1.1 calendar": controls[name], "Typhoon band": physical[name]},
             sources[name], starts[name])


if __name__ == "__main__":
    main()
