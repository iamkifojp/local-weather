# SPDX-License-Identifier: GPL-3.0-or-later
"""Review of the final 3A-2 calendar. Saved rows only, no track is integrated.

Reproduces the tables in docs/atmosphere/3a-calendar.md#claude-review.
"""
from collections import Counter, defaultdict
import csv
from datetime import datetime, timedelta
import gzip
from itertools import pairwise
import json

import numpy as np

from .calendar_3a2 import DOC, OUT, a, ocean, rev, t
from .trades_3a2 import lower

IBTRACS = '.local/atmosphere/reference/ibtracs/ibtracs.since1980.list.v04r01.csv'


def east(x, xx):
    return (xx-x+180) % 360-180


def early(label, tracks):
    """Net east-west motion from birth. Each track is a list of six-hour longitudes."""
    day2 = [east(x[0], x[8]) for x in tracks if len(x) > 8]
    day5 = [east(x[0], x[20]) for x in tracks if len(x) > 20]
    print(f'{label:18s} 48 h {np.mean(np.array(day2) < 0):.0%} west of {len(day2)}, median {np.median(day2):+.1f}'
          f' | 120 h {np.mean(np.array(day5) < 0):.0%} west of {len(day5)}, median {np.median(day5):+.1f}')


def observed():
    fixes = defaultdict(dict)
    with open(IBTRACS) as f:
        rows = csv.DictReader(f)
        next(rows)
        for r in rows:
            time = r['ISO_TIME']
            if r['TRACK_TYPE'].strip().lower() == 'main' and time[14:] == '00:00' and int(time[11:13]) % 6 == 0:
                fixes[r['SID']][datetime.fromisoformat(time)] = float(r['LON']), float(r['LAT'])
    for p in fixes.values():
        start = min(p)
        if 5 <= abs(p[start][1]) < 20:
            track = []
            while start in p:
                track.append(p[start][0])
                start += timedelta(hours=6)
            yield track


def main():
    decisions = {(r['world'], r['id']): r for r in rev.read(OUT/'decisions.csv') if r['arm'] == '2C'}
    controls = t.calendar()
    motion, births, kinds, seas = defaultdict(list), defaultdict(list), {}, defaultdict(list)
    trades = json.loads((a.OUT/'trades/paths.json').read_text())
    for path in a.r.DEV:
        world = path.stem.removeprefix('full-local-weather-')
        own = {k: c for k, c in controls[world].items() if c[0][2] >= 0}
        motion['1.1'].extend([p[0] for p in c] for c in own.values())
        for arm, k, p in trades[world]:
            if arm in ('W1', 'UV') and k in own:
                motion[arm+' fixed births'].append([q[0] for q in p])
        rows = {'seasonal': defaultdict(list), '2C': defaultdict(list)}
        with gzip.open(OUT/(world+'.csv.gz'), 'rt') as f:
            for r in csv.DictReader(f):
                rows[r['arm']][r['id']].append(r)
        kinds[world] = Counter()
        for k, track in rows['2C'].items():
            d = decisions.get((world, k))
            if not d or d['blocker'] or int(d['year']) < 0:
                continue
            live = [r for r in track if int(r['tick']) <= int(d['end'])]
            motion['UV + 2C settled'].append([float(r['lon']) for r in live])
            births['generated'].append([abs(float(live[0]['lat']))]+[float(live[0][c]) for c in ('low_u', 'high_u', 'u')])
            if int(d['end'])-int(d['start']) >= 5*t.DAY:
                u = [float(r['u']) for r in live[:-1]]
                kinds[world]['west then east' if any(p < 0 <= q for p, q in pairwise(u)) else
                             'always east' if min(u) >= 0 else 'always west' if max(u) < 0 else 'east then west'] += 1
        data, _ = ocean.r.join(a.p.read_planetsmith_tsv(path)[0])
        grid = a.p.prepare_grid(data, ocean.r.e.CFG)
        anomaly = ocean.anomalies(grid)
        warm = [anomaly[d] for d in ocean.w.fronts.SAMPLE_DAYS]
        for k in own:
            for i, (r, q) in enumerate(zip(rows['seasonal'][k], rows['2C'][k])):
                x, y = float(r['sea']), float(q['sea'])
                if np.isfinite(x+y):
                    seas[world, i//4].append(y-x)
                    if i == 0:
                        cell = (min(int((float(r['lat'])+90)/grid.config.grid_deg), len(grid.lat_centers)-1),
                                int((float(r['lon'])+180) % 360/grid.config.grid_deg))
                        lo, hi, f = ocean.w.fronts._cyclic_bracket(int(r['tick'])/t.DAY)
                        seas[world, 'birth'].append((x, y, (1-f)*warm[lo][cell]+f*warm[hi][cell],
                                                     grid.t_sl_water_summer[cell]))
        print(world, 'settled five-day storms', dict(kinds[world]))
        b = np.array(seas[world, 'birth'])
        print(f'  sea at birth {b[:,0].mean():.1f} seasonal, {b[:,1].mean():.1f} 2C, of which anomaly {b[:,2].mean():+.2f}, '
              f'grid summer value {b[:,3].mean():.1f}, 2C below 26 at {(b[:,1] < 26).sum()} of {len(b)} births')
        print('  2C minus seasonal by age', {f'day {n}': round(float(np.mean(seas[world, n])), 1) for n in (0, 5, 13)})
    motion['IBTrACS 5-20'] = list(observed())
    for label, tracks in motion.items():
        early(label, tracks)

    print('\neastward wind m/s and share moving east, same UV band and drift')
    pairs = rev.read(a.OUT/'pairs.csv')
    g = np.array(births['generated'])
    print(f'all births east {np.mean(g[:,3] >= 0):.0%}, with upper wind divided by 1.36 '
          f'{np.mean(g[:,3]-.25*g[:,2]*(1-1/1.36) >= 0):.0%}')
    for lo, hi in ((5, 10), (10, 15), (15, 20)):
        m = g[(g[:, 0] >= lo) & (g[:, 0] < hi)]
        e = []
        for r in pairs:
            y = float(r['lat'])
            if lo <= abs(y) < hi:
                low, high = float(r['model850_u']), float(r['model250_u'])
                u = lower('UV', y, low, float(r['model850_v']))[0]
                e.append((low, high, .75*u+.25*high+t.drift(y, 2)[0], float(r['u'])))
        e = np.array(e)
        print(f'{lo}-{hi} worlds at birth n={len(m)} lower {m[:,1].mean():+.1f} upper {m[:,2].mean():+.1f} east {np.mean(m[:,3] >= 0):.0%}'
              f' | Earth input at real storms n={len(e)} lower {e[:,0].mean():+.1f} upper {e[:,1].mean():+.1f}'
              f' east {np.mean(e[:,2] >= 0):.0%}, observed {np.mean(e[:,3] >= 0):.0%}')
    short = [r for r in rev.read(DOC/'exposure.csv') if r['group'] == 'short_crossing_change']
    print('\nshort crossings', [(r['world'], r['n'], round(float(r['seasonal']), 4), round(float(r['sea2c']), 4)) for r in short])


if __name__ == '__main__':
    main()
