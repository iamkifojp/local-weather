# SPDX-License-Identifier: GPL-3.0-or-later
"""Compare only the storm-specific offset at a fixed 8–25 degree birth mask."""
from concurrent.futures import ProcessPoolExecutor
from pathlib import Path
import json
import pickle
from time import perf_counter

import numpy as np
from PIL import Image, ImageDraw

from .trial_3c5 import Drift, b, prev, t, panel, INK, _font
from .score_3c5 import metrics

OUT = Path(".local/atmosphere/3c6")
DOC = Path("docs/atmosphere/3c6")


def gain(lat):
    x = min(1., max(0., (abs(lat)-4)/8))
    return x*x*(3-2*x)


class Taper(Drift):
    def perturb(self, x, y, tick, season=None):
        regional = np.asarray(b.Trade.perturb(self, x, y, tick, season))
        full = super().perturb(x, y, tick, season)
        return regional + gain(y)*(full-regional)


ARMS = {"regional": None, "full": Drift, "taper": Taper}


def prepare():
    env = b.environment()
    pools = b.pools(env, 25)
    for i, pool in pools.items():
        for cell in pool.subcells:
            for q in cell.members:
                assert 8 <= abs(q.lat) < 25 and b.fb.pool_region(q.lon, q.lat) == i
    chances = b.Chances(env, pools, len(b.a.p.load_verified_1b_cache()[0].lat_deg))
    with (OUT/"pools.pkl").open("xb") as f:
        pickle.dump(chances, f)

    band = b.Trade(env.winds, "UV", b.OWN)
    clock = b.f.same(t.YEAR-6*t.HOUR)
    taper, full = [cls(band, "1", clock) for cls in (Taper, Drift)]
    ticks = [clock.weather0+i*6*t.HOUR for i in range(57)]
    for lat in (0, 4, 6, 8, 10, 12, 25):
        assert gain(lat) == gain(-lat)
        for y in (lat, -lat):
            values = [taper.perturb(180, y, h) for h in ticks]
            reverse = [taper.perturb(-180, y, h) for h in reversed(ticks)]
            np.testing.assert_allclose(values, reverse[::-1], atol=1e-12, rtol=0)
            if lat <= 4 or lat >= 12:
                ref = band if lat <= 4 else full
                np.testing.assert_allclose(values, [ref.perturb(180, y, h) for h in ticks], atol=1e-12, rtol=0)


def job(args):
    kind, arm = args
    start = perf_counter()
    env = b.environment()
    chances = prev.read(OUT/"pools.pkl").tune(b.LATE, b.SHARP[kind])
    paths, log = b.season(env, chances, b.Trade(env.winds, "UV", b.OWN), b.c.edge(),
                          b.TRIES[kind], 40, 20, kind, storm_band=ARMS[arm])
    assert all(8 <= abs(p[0]["lat"]) < 25 for p in paths.values())
    with (OUT/f"{kind}-{arm}.pkl").open("xb") as f:
        pickle.dump((paths, log), f)
    return perf_counter()-start


def run():
    OUT.mkdir()
    prepare()
    jobs = [(kind, arm) for kind in ("real", "game") for arm in ARMS]
    with ProcessPoolExecutor(6) as pool:
        timings = dict(zip(map(str, jobs), pool.map(job, jobs)))
    (OUT/"timings.json").write_text(json.dumps(timings, indent=2))


if __name__ == "__main__":
    run()
