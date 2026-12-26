# SPDX-License-Identifier: GPL-3.0-or-later
"""Check a rain rule on unscored colony tiles in every climate before registering it.

One process per world: python3 -B -m tools.atmosphere.screen_2c 0|1|2 BATCH [FRONTS|CLEAN|SEEDED|COLD|BALANCED|QUIET] [COUNT] [SEED]
SEED replaces the world's own seed, for its fronts as well as its rain spells.
Each batch draws different tiles. The 27 locked sites are never used.
"""
from dataclasses import replace
import json
import sys

import numpy as np

from . import run_2b as r, weather_2b as w


def limits(damp):
    """Wettest day's share of a year's rain: median of three years, then any year. As in rain_2c."""
    return (.60, .92) if damp < .25 else (.35, .55)


def main(k, batch, rule='FRONTS', count=170, seed=None):
    world, _ = r.join(r.e.p.read_planetsmith_tsv(r.DEV[k])[0])
    if seed is not None:
        world = replace(world, seed=seed)
    rule_cfg = getattr(w, rule)
    bg, seas, systems = r.build(world, front_variety=bool(rule_cfg.get('fronts')))
    lock = [s['tile_id'] for s in json.loads(r.LOCK.read_text())['sites']]
    damp = np.minimum(1, world.aridity_moisture/1.2)
    i = np.flatnonzero(world.is_land & (world.annual_rainfall_mm >= 30) & (world.winter_temp_c > -45)
                       & (world.summer_temp_c > 5) & (abs(world.lat_deg) < 65) & ~np.isin(world.tile_ids, lock))
    cell = np.digitize(world.winter_temp_c[i], [-20, -8, 3, 15])*100+np.digitize(damp[i], [.25, .6, .95])*10+(world.continentality[i] > .5)
    rng = np.random.default_rng([11, k, batch])
    groups = [rng.permutation(i[cell == u]) for u in np.unique(cell) if (cell == u).sum() >= 200]
    short = crowded = 0
    picks = [g[j] for j in range(20) for g in groups][:count]
    for t in picks:
        c = w.weather(world, bg, systems, seas, dict(tile_id=int(world.tile_ids[t])), True, rule_cfg)[1]
        days = c['mm'].reshape(3, 60, 24).sum(axis=2)
        total = days.sum(axis=1)
        share = np.where(total > 0, days.max(axis=1)/np.maximum(total, 1e-9), 1)
        middle, single = limits(damp[t])
        expected = c['year_budget'].reshape(3, 1440)[:, 0] if 'year_budget' in c else world.annual_rainfall_mm[t]
        missing = int((abs(total/expected-1) > .01).sum())
        bad = np.median(share) > middle or share.max() > single
        short += missing
        crowded += bad
        if missing or bad:
            print(dict(lat=round(world.lat_deg[t], 1), damp=round(damp[t], 2), winter=round(world.winter_temp_c[t]),
                       rain=round(world.annual_rainfall_mm[t]), missing=missing, median=round(float(np.median(share)), 2), largest=round(float(share.max()), 2)))
    print(f'world {k} seed {world.seed}: {len(picks)} tiles, {short} years short of rain, {crowded} tiles too concentrated')


if __name__ == '__main__':
    main(int(sys.argv[1]), int(sys.argv[2]), *sys.argv[3:4], *map(int, sys.argv[4:6]))
