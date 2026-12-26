# SPDX-License-Identifier: GPL-3.0-or-later
"""Rerun 2C's ledger and clouds with an opt-in rain correction, in new folders.

One process per world: python3 -B -m tools.atmosphere.rain_2c 0|1|2 [rule], then `merge [rule]`.
The Gate B upper-cloud adjustment (fronts_v2) is the default. `fronts` is the first Gate B run,
`clean` is the 2C review-fix rule, `seeded` the fifth correction with seeded spells,
`quiet` the third, `balanced` the fourth and `cold` the fifth before seeding.
"""
import csv
import json
from pathlib import Path
import sys

import numpy as np

from . import run_2c, sea_2c, weather_2b as w

FOLDER, RULE = dict(quiet=('rain', w.QUIET), balanced=('balanced', w.BALANCED),
                    cold=('cold', w.COLD), seeded=('seeded', w.SEEDED),
                    clean=('clean', w.CLEAN), fronts=('fronts', dict(w.FRONTS, scale_upper=True)),
                    fronts_v2=('fronts_v2', w.FRONTS))[(sys.argv[2:] or ['fronts_v2'])[0]]
ROOT = Path(".local/atmosphere/2c")/FOLDER
sea_2c.OUT = run_2c.SEA = ROOT/'ledger'
run_2c.OUT = ROOT/'sky'
sea_2c.QUIET = run_2c.QUIET = RULE
# Share of a year's rain on its wettest day: median of the three years, then any single year.
LIMIT = dict(desert=(.60, .92), other=(.35, .55))


def concentration():
    out = []
    for path in sorted(sea_2c.OUT.glob('11-dev*_*.csv')):
        world, category = path.stem.split('_', 1)
        with open(path) as file:
            days = np.array([float(x['mm']) for x in csv.DictReader(file)]).reshape(3, 60, 24).sum(axis=2)
        share = days.max(axis=1)/days.sum(axis=1)
        middle, single = LIMIT['desert' if category == 'desert' else 'other']
        out.append(dict(world=world, category=category, median=float(np.median(share)), largest=float(share.max()),
                        passed=bool(np.median(share) <= middle and share.max() <= single)))
    return out


if __name__ == '__main__':
    arg = sys.argv[1]
    if arg == 'merge':
        sea_2c.merge(('0', '1', '2'))
        rows = concentration()
        (ROOT/'concentration.json').write_text(json.dumps(rows, indent=1))
        print('concentration', sum(x['passed'] for x in rows), 'of', len(rows), [x for x in rows if not x['passed']])
        run_2c.merge()
    else:
        for folder in (sea_2c.OUT, run_2c.OUT):
            folder.mkdir(parents=True, exist_ok=True)
            assert not (folder/f'part_{arg}.json').exists(), 'scored once already'
        part = sea_2c.run_world(int(arg))
        (sea_2c.OUT/f'part_{arg}.json').write_text(json.dumps(part, default=lambda v: v.item()))
        run_2c.run_world(int(arg))
