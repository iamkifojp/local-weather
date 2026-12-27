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


if __name__ == "__main__":
    with ProcessPoolExecutor(6) as pool:
        for text in pool.map(run, SEEDS):
            print(text, flush=True)
