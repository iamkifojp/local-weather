# SPDX-License-Identifier: GPL-3.0-or-later
"""Third rain correction. Rerun 2C's ledger and clouds with weather_2b.QUIET, in new folders.

One process per world: python3 -B -m tools.atmosphere.rain_2c 0|1|2, then `merge`.
"""
import json
from pathlib import Path
import sys

from . import run_2c, sea_2c, weather_2b as w

ROOT = Path(".local/atmosphere/2c/rain")
sea_2c.OUT = run_2c.SEA = ROOT/'ledger'
run_2c.OUT = ROOT/'sky'
sea_2c.QUIET = run_2c.QUIET = w.QUIET

if __name__ == '__main__':
    arg = sys.argv[1]
    if arg == 'merge':
        sea_2c.merge(('0', '1', '2'))
        run_2c.merge()
    else:
        for folder in (sea_2c.OUT, run_2c.OUT):
            folder.mkdir(parents=True, exist_ok=True)
            assert not (folder/f'part_{arg}.json').exists(), 'scored once already'
        part = sea_2c.run_world(int(arg))
        (sea_2c.OUT/f'part_{arg}.json').write_text(json.dumps(part, default=lambda v: v.item()))
        run_2c.run_world(int(arg))
