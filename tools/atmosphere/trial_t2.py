# SPDX-License-Identifier: GPL-3.0-or-later
"""Export the accepted fronts_v2 weather at the T1/T2 trial colony. Tunes nothing and draws nothing.

python3 -B -m tools.atmosphere.trial_t2
The full hourly record stays under .local. The game reads the two small files in Mod/Pickle/Trial,
a folder that never ships.
"""
import csv
from dataclasses import asdict
from pathlib import Path

import numpy as np

from . import run_2b as r, sky_2c, weather_2b as w, words_2c as words

TILE = 314338
LOCAL = Path('.local/atmosphere/2c/fronts_v2/trial_beijing')
GAME = Path('Mod/Pickle/Trial')
RECORDED = (476.1, 533.1, 621.1)      # mm in each year, from the Gate B revision results


def main():
    world, evidence = r.join(r.e.p.read_planetsmith_tsv(r.DEV[1])[0])
    assert evidence['world'] == '11-dev-earth30'
    bg, seas, systems = r.build(world, True)
    site = dict(world_id=evidence['world'], category='trial', tile_id=TILE)
    rows, c, events, _ = w.weather(world, bg, systems, seas, site, True, w.FRONTS)
    s = sky_2c.sky(world, bg, seas, systems, site, rows, c)
    np.testing.assert_allclose(c['mm'].reshape(3, -1).sum(axis=1), RECORDED, atol=.06)
    # The share of daylight the cloud takes away, by day or night. Same terms as sky_2c's light.
    shade = 1-(1-.75*s['low']*(.4+.6*s['dark']))*(1-.45*s['mid'])*(1-.2*s['high'])*(1-.3*s['mist'])

    texts, hours = {}, []
    for i, row in enumerate(rows):
        assert row['abs_hour'] == i
        row.update({k: v[i] for k, v in c.items()}, **{k: v[i] for k, v in s.items()}, shade=shade[i])
        d = words.describe(row)
        text = texts.setdefault((d['title'], d['wind'], d['above'], d['watch'], d['change']), len(texts))
        calm = d['wind'] == 'Still air'
        numbers = (row['anomaly_c'], row['mm'], row['total_sfc_ms'], -1 if calm else row['total_sfc_from_deg'],
                   *(row[k] for k in ('low', 'seen_mid', 'seen_high', 'cover', 'dark', 'heaped', 'depth', 'sun', 'shade')))
        hours.append([i, row['phase'], row['sign'], text, *(f'{x:.3f}' for x in numbers)])

    LOCAL.mkdir(parents=True, exist_ok=True)
    GAME.mkdir(parents=True, exist_ok=True)
    fronts = [asdict(e) for e in events if e.front_kind and 0 <= e.crossing_hour < len(rows)-1]
    for name, table in (('hourly', rows), ('fronts', fronts)):
        with open(LOCAL/f'{name}.csv', 'w', newline='') as file:
            out = csv.DictWriter(file, list(table[0]))
            out.writeheader()
            out.writerows(table)
    head = 'hour phase sign text anomaly_c mm wind_ms wind_from low mid high cover dark heaped depth sun shade'.split()
    for name, table in (('hours', [head, *hours]), ('texts', [('title', 'wind', 'above', 'watch', 'change'), *texts])):
        (GAME/f'{name}.tsv').write_text('\n'.join('\t'.join(map(str, x)) for x in table)+'\n')
    print(len(hours), 'hours,', len(texts), 'texts,', len(fronts), 'fronts')


if __name__ == '__main__':
    main()
