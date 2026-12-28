# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline paired trial of wider formation and persistent storm-specific motion."""
from concurrent.futures import ProcessPoolExecutor
import csv
import hashlib
import json
from pathlib import Path
import pickle
import sys
from time import perf_counter

import numpy as np
from PIL import Image, ImageDraw

from . import births_3e as b, check_3c4 as prev, tracks_3a2 as t
from .maps_3c import panel, INK
from .render_2a import _font

OUT = Path(".local/atmosphere/3c5")
DOC = Path("docs/atmosphere/3c5")
LIMITS = (20, 26, 30)


class Drift(b.Trade):
    """Sample once per storm by age so lookups never depend on query order."""
    def __init__(self, band, oid, clock):
        super().__init__(band.winds, band.variant, band.seed)
        self.start = clock.weather0
        seed = hashlib.blake2b(f"{band.seed}|{oid}|drift".encode(), digest_size=16).digest()
        rng = np.random.default_rng(int.from_bytes(seed, "big"))
        self.offset = np.zeros((57, 2))
        for tau, sigma in ((36, 1.2), (9, 2.4)):
            decay = np.exp(-6/tau)
            samples = rng.normal(size=self.offset.shape)
            samples[1:] *= np.sqrt(1-decay**2)
            for i in range(1, len(samples)):
                samples[i] += decay*samples[i-1]
            self.offset += sigma*samples

    def perturb(self, x, y, tick, season=None):
        age, rem = divmod(tick-self.start, 6*t.HOUR)
        if rem or not 0 <= age < len(self.offset):
            raise ValueError("Expected a six-hour storm fix through day 14")
        return super().perturb(x, y, tick, season)+self.offset[age]


def prepare():
    env = b.environment()
    tiles = len(b.a.p.load_verified_1b_cache()[0].lat_deg)
    pools = b.pools(env, 30)
    for limit in LIMITS:
        subset = {i: p for i, p in pools.items() if i < 144 or limit == 30 or
                  (limit == 26 and i % 72 < 36)}
        for i, pool in subset.items():
            for cell in pool.subcells:
                for q in cell.members:
                    assert 8 <= abs(q.lat) < limit and b.fb.pool_region(q.lon, q.lat) == i
        with (OUT/f"pools-{limit}.pkl").open("xb") as f:
            pickle.dump(b.Chances(env, subset, tiles), f)
    band = b.Trade(env.winds, "UV", b.OWN)
    drift = Drift(band, "1", b.f.same(t.YEAR-6*t.HOUR))
    ticks = [drift.start+i*6*t.HOUR for i in range(57)]
    values = [drift.perturb(180, 15, h) for h in ticks]
    np.testing.assert_allclose(values, [drift.perturb(-180, 15, h) for h in reversed(ticks)][::-1], atol=1e-12)


def job(args):
    kind, limit, drift = args
    start = perf_counter()
    env = b.environment()
    chances = prev.read(OUT/f"pools-{limit}.pkl").tune(b.LATE, b.SHARP[kind])
    paths, log = b.season(env, chances, b.Trade(env.winds, "UV", b.OWN), b.c.edge(),
                          b.TRIES[kind], 40, 20, kind, storm_band=Drift if drift else None)
    if limit == 20 and not drift:
        assert repr((paths, log)) == repr(prev.load(kind))
    with (OUT/f"{kind}-{limit}-{drift}.pkl").open("xb") as f:
        pickle.dump((paths, log), f)
    return perf_counter()-start


def run():
    OUT.mkdir()
    prepare()
    jobs = [(k, n, d) for k in ("real", "game") for n in LIMITS for d in (0, 1)]
    with ProcessPoolExecutor(6) as pool:
        timings = dict(zip(map(str, jobs), pool.map(job, jobs)))
    (OUT/"timings.json").write_text(json.dumps(timings, indent=2))


if __name__ == "__main__":
    run()
