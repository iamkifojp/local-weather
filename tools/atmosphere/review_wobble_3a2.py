# SPDX-License-Identifier: GPL-3.0-or-later
"""3A-2 wobble review. Arithmetic on saved pairs and tracks. No new tracks, nothing written."""
from collections import defaultdict
import csv
from datetime import datetime
import gzip
from itertools import combinations

import numpy as np

from . import regional_3a2 as regional
from .band_3a2 import TyphoonBand, predictions

v = regional.v
a, t, rev = v.a, v.t, v.rev
SEEDS = range(40)


def anomaly(seed, x, y, tick):
    """Array version of the registered wobble, checked against it in earth()."""
    taper = np.clip(np.minimum(abs(y)/8, (45-abs(y))/15), 0, 1)
    out = []
    for axis, amplitude in (("east", 1.15), ("north", .80)):
        total = 0
        for wave, days in ((4, 10), (7, 6)):
            time = tick/(days*t.DAY)
            i = np.floor(time).astype(int)
            f = .5-.5*np.cos(np.pi*(time-i))

            def sample(knot):
                keys, index = np.unique(np.stack([knot, y >= 0]), axis=1, return_inverse=True)
                phases = np.array([regional.phase(seed, bool(h), axis, wave, int(k)) for k, h in keys.T])
                return np.sin(wave*np.radians(x)+phases[np.ravel(index)])
            total = total+(1-f)*sample(i)+f*sample(i+1)
        out.append(taper*taper*(3-2*taper)*amplitude*total)
    return np.array(out)


def earth():
    """Is the larger IBTrACS error a bias, or one draw of phases on three synthetic years?"""
    data, cache, _ = a.p.load_verified_1b_cache()
    grid = a.p.build_earth_inputs(data, cache, a.p.load_reference())[0]
    moving = v.VariableBand(None, "moving", v.Moving(grid, 0), None)
    pairs = rev.read(a.OUT/"pairs.csv")
    samples = {"original": pairs, "bend": rev.read(t.OUT/"bend.csv"),
               "NW": [r for r in pairs if r["basin"] == "NW Pacific" and float(r["kt"]) >= 64]}
    result = {}
    for name, rows in samples.items():
        x, y = [np.array([float(r[k]) for r in rows]) for k in ("lon", "lat")]
        tick = np.array([rev.weather_tick(r["date"]) for r in rows])
        dates = [datetime.fromisoformat(r["date"]) for r in rows]
        # weather_tick folds thirty years onto three. Unfold the wobble to one synthetic year each.
        spread = tick+np.array([(d.year-(d.month < 3)-1990)//3 for d in dates])*3*t.YEAR
        for i in range(0, len(rows), 997):
            assert np.allclose(regional.anomaly(0, x[i], y[i], int(tick[i])),
                               anomaly(0, x[i:i+1], y[i:i+1], tick[i:i+1])[:, 0], atol=1e-9)
        band = predictions(rows)["model_band"]
        base = band+np.array([moving.perturb(p, q, int(k)) for p, q, k in zip(x, y, tick)]).T
        fields = {"band": band}
        for seed in SEEDS:
            fields["three", seed] = base+anomaly(seed, x, y, tick)
            fields["thirty", seed] = base+anomaly(seed, x, y, spread)
        for r in rev.motion.score(name, rows, drifts=(2,), bands=fields)[2]:
            result[name, r["split"], r["weight"]] = r["vector"]
    for label, parts in (("Combined", ("original", "bend")), ("NW typhoons", ("NW",))):
        for split in ("even", "odd"):
            def error(key):
                return np.mean([result[p, split, key] for p in parts])
            band = error("band")
            print(f"{label} {split} band {band:.3f}")
            for years in ("three", "thirty"):
                e = np.array([error((years, s)) for s in SEEDS])
                print(f"  {years} years: seed 0 {e[0]:.3f}, mean {e.mean():.3f}, range {e.min():.3f}-{e.max():.3f},"
                      f" {np.sum(e < band)} of {len(e)} below band")


def tracks(name, arms, starts):
    with gzip.open(a.OUT/name/"tracks.csv.gz", "rt") as f:
        for r in csv.DictReader(f):
            if r["arm"] in arms and r["active"] == "True" and starts[r["world"], r["id"]] >= 0:
                yield r


def seeds(starts):
    """First-order day-five separation of the wobble alone, summed along saved band paths."""
    alive, paths = defaultdict(list), defaultdict(list)
    for r in rev.read(a.OUT/"regional/repeats.csv"):
        alive[r["world"], r["id"]].append(r["alive"] == "True")
    for r in tracks("regional", ("band",), starts):
        path = paths[r["world"], r["id"]]
        if len(path) < 20:
            path.append((float(r["lon"]), float(r["lat"]), int(r["tick"])))
    x, y, tick = np.array([p for k, p in paths.items() if all(alive[k])]).transpose(2, 0, 1)
    f = np.exp(-.5)
    weight = np.array([sum(f**(n-m)*(1-f if m else 1) for n in range(m, 20)) for m in range(20)])*6*t.PHYSICAL

    def separation(seed):
        ends = [(anomaly(seed, x.ravel(), y.ravel(), (tick % t.YEAR+year*t.YEAR).ravel())
                 .reshape(2, *x.shape)*weight).sum(-1) for year in range(3)]
        return np.median([np.hypot(*(p-q)) for p, q in combinations(ends, 2)])
    values = np.array([separation(s) for s in SEEDS])
    print(f"Wobble alone, first order, {len(x)} templates: trial seed {separation(-1401110502):.2f},"
          f" 40 seeds mean {values.mean():.2f}, range {values.min():.2f}-{values.max():.2f}")


def speeds(starts):
    """Wind added to the band, and storm speed, by birth."""
    for name, arms in (("variety", ("band", "moving", "wobble")), ("regional", ("both", "regional"))):
        added, speed = defaultdict(lambda: defaultdict(float)), defaultdict(lambda: defaultdict(float))
        for r in tracks(name, arms, starts):
            key, flow = (r["world"], r["id"]), [float(r[k]) for k in ("low_u", "low_v", "high_u", "high_v")]
            u, w = TyphoonBand.blend(flow[:2], flow[2:], **TyphoonBand.weights(float(r["lat"])))
            for table, value in ((added, np.hypot(float(r["band_u"])-u, float(r["band_v"])-w)),
                                 (speed, np.hypot(float(r["u"]), float(r["v"])))):
                table[r["arm"]][key] = max(value, table[r["arm"]][key])
        for arm in arms:
            p, s = [np.array(list(d[arm].values())) for d in (added, speed)]
            print(f"{arm:9} births {len(p)}, added wind above 10 / 20 m/s {np.sum(p > 10)} / {np.sum(p > 20)},"
                  f" max {p.max():.1f}, storm speed above 20 m/s {np.sum(s > 20)}, max {s.max():.1f}")


if __name__ == "__main__":
    births = {(r["world"], r["id"]): int(r["start"]) for r in rev.read(regional.DOC/"audit.csv")}
    earth()
    seeds(births)
    speeds(births)
