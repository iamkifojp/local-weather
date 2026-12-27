# SPDX-License-Identifier: GPL-3.0-or-later
"""3A-2 limited-round review. Repeats the registered W1 seed tracks and checks what seeds() left out: the equator."""
from concurrent.futures import ProcessPoolExecutor

import numpy as np

from .limited_3a2 import Trial, a, anomaly, rev, t

SEEDS = (-1401110502, 1, 2, 3, 4, 5)  # The worlds' own seed, then the registered five.


def run(seed):
    worlds, count, peak, found = t.calendar(), 0, 0., []
    for path in a.r.DEV:
        name = path.stem.removeprefix("full-local-weather-")
        band, surface = Trial(t.Winds(name), "W1", None, None), t.Surface(path)
        band.seed = seed
        for sid, control in worlds[name].items():
            x, y, start = control[0]
            if start < 0:
                continue
            for year in range(3):
                track = t.integrate((x, y, start % t.YEAR+year*t.YEAR), band.winds, surface, .25, 2, rev.PACE,
                                    1., 6, unrestricted=True, band=band)
                last = next(i for i, r in enumerate(track) if r["reason"])
                count += 1
                peak = max(peak, max(np.hypot(r["u"], r["v"]) for r in track[:last+1]))
                cross = next((i for i, r in enumerate(track) if r["lat"]*y < 0), None)
                if cross is None:
                    continue
                # Poleward means over the approach, m/s.
                sign = np.sign(y)
                wobble = [sign*anomaly(seed, r["lon"], r["lat"], r["tick"])[1] for r in track[:cross]]
                total = [sign*r["target_v"] for r in track[:cross]]
                found.append(f"  {name} {sid} born {y:.1f}, year {year}, crosses at {6*cross} h,"
                             f" {'alive' if cross <= last else 'after its end'}. Poleward mean: drift"
                             f" {np.mean([sign*r['dv'] for r in track[:cross]]):.2f}, wobble {np.mean(wobble):.2f},"
                             f" total {np.mean(total):.2f}")
    return "\n".join([f"seed {seed}: {count} paths, fastest {peak:.1f} m/s, {len(found)} crossings", *found])


def births():
    """How firmly the band and drift hold each birth in its own hemisphere, before any wobble."""
    rows = []
    for path in a.r.DEV:
        name = path.stem.removeprefix("full-local-weather-")
        winds = t.Winds(name)
        for sid, control in t.calendar()[name].items():
            x, y, tick = control[0]
            if tick < 0 or abs(y) >= 10:
                continue
            flow, sign, w = winds(x, y, tick), np.sign(y), Trial.weights(y)["w_north"]
            rows.append((sign*((1-w)*flow[1]+w*flow[3]+t.drift(y, 2)[1]), name, sid, x, y,
                         tick % t.YEAR/t.DAY, sign*flow[1], sign*flow[3]))
    print(f"weakest poleward push at birth, of {len(rows)} within 10 degrees: push, world, id, lon, lat, day, 850 and 250 hPa")
    for push, name, sid, x, y, day, low, high in sorted(rows)[:8]:
        print(f"  {push:.2f} {name} {sid} {x:.1f} {y:.1f} day {day:.0f} {low:.1f} {high:.1f}")


def earth():
    """Poleward wind at observed storms 5-9 degrees from the equator, model against ERA5."""
    groups = {}
    for r in rev.read(a.OUT/"pairs.csv"):
        y = float(r["lat"])
        if not 5 <= abs(y) < 9:
            continue
        sign, w = np.sign(y), Trial.weights(y)["w_north"]
        season = ("spring", "summer", "autumn", "winter")[(a.e.SEASON.index(r["season"])+2*(y < 0)) % 4]
        low, high = [[sign*float(r[k+level+"_v"]) for k in ("model", "era")] for level in ("850", "250")]
        steer = [(1-w)*p+w*q+sign*t.drift(y, 2)[1] for p, q in zip(low, high)]
        groups.setdefault(season, []).append((*low, *steer, sign*float(r["v"])))
    print("local season: n, 850 hPa model / ERA5, band + drift model / ERA5, observed motion, m/s poleward")
    for season, values in groups.items():
        print(f"  {season}: {len(values)}", *np.mean(values, axis=0).round(2))


if __name__ == "__main__":
    births()
    earth()
    with ProcessPoolExecutor(6) as pool:
        for text in pool.map(run, SEEDS):
            print(text, flush=True)
