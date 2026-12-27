# SPDX-License-Identifier: GPL-3.0-or-later
"""Final offline 3A-2 comparison. See docs/atmosphere/3a-calendar.md."""
from collections import defaultdict
import csv
import gzip
from itertools import groupby, pairwise
import json
from math import hypot, isfinite
from pathlib import Path
from time import perf_counter
from xml.etree import ElementTree

import numpy as np

from . import sea_2c as ocean
from .band_evidence_3a2 import land
from .trades_3a2 import OWN, Trade, a, rev, save, t

OUT, DOC = a.OUT/'calendar', a.DOC/'3a2/calendar'
STEP = 6*t.HOUR


def replay(rows, surface, grid, seas):
    power, track = .18, []
    for n, r in enumerate(rows):
        i = min(int((r['lat']+90)/grid.config.grid_deg), len(grid.lat_centers)-1)
        j = int((r['lon']+180)%360/grid.config.grid_deg) % len(grid.lon_centers)
        lo, hi, f = ocean.w.fronts._cyclic_bracket(r['tick']/t.DAY)
        sea = float('nan')
        if isfinite(r['sea']) and grid.ocean_frac[i, j] > 0:
            sea = (1-f)*seas[lo, i, j]+f*seas[hi, i, j]
        strength = power*min(1., (56-n)/4)
        reason = 'limit' if n == 56 else 'weak' if strength < .05 and n <= 52 else ''
        track.append(dict(r, sea=sea, strength=strength, reason=reason))
        power = t.advance(power, r['land'], sea, 6, rev.PACE, surface.tile)
    return track


def active(rows):
    return rows[:next(i+1 for i, r in enumerate(rows) if r['reason'])]


def point(track, tick, surface):
    i, left = divmod(tick-track[0]['tick'], STEP)
    r = track[i]
    if not left:
        return r
    f = left/STEP
    x, y, u, v = t.move(r['lon'], r['lat'], r['u'], r['v'], 6*f*t.PHYSICAL)
    strength = r['strength']+f*(track[i+1]['strength']-r['strength'])
    return dict(tick=tick, lon=x, lat=y, u=u, v=v, belt=surface.at(x, y, 0)[0],
                strength=strength, reason='meeting')


def close(r, s, radius):
    return abs(r['belt']-s['belt']) < radius and np.degrees(
        a.displacement(r['lon'], r['belt'], s['lon'], s['belt'])[0]) < radius


def settle(paths, surface):
    """Bound history exactly as the reference does, including prior rejected rolls."""
    by_year = defaultdict(list)
    start = {k: p[0]['tick'] for k, p in paths.items()}
    end = {k: p[-1]['tick'] for k, p in paths.items()}
    def order(k):
        return start[k], int(k)
    for k in sorted(paths, key=order):
        by_year[start[k]//t.YEAR].append(k)
    kept, blocked = defaultdict(list), {}
    for year in range(-1, 4):
        living = list(by_year[year-1])
        for k in by_year[year]:
            living = [s for s in living if end[s] > start[k]]
            blocker = next((s for s in living if close(point(paths[s], start[k], surface),
                                                       paths[k][0], 13.5)), None)
            if blocker:
                blocked[k] = blocker
            else:
                living.append(k)
                kept[year].append(k)

    # Collect first contacts once. Resolve independently for each three-year window.
    contacts = []
    ids = sorted(sum(kept.values(), []), key=order)
    for i, k in enumerate(ids):
        for s in ids[i+1:]:
            if start[s] >= end[k]:
                break
            first = (start[s]//t.HOUR+1)*t.HOUR
            for tick in range(first, min(end[k], end[s]), t.HOUR):
                r, q = point(paths[k], tick, surface), point(paths[s], tick, surface)
                if close(r, q, 9):
                    loser, winner = (k, s) if (r['strength'], -int(k)) < (q['strength'], -int(s)) else (s, k)
                    contacts.append((tick, order(k), order(s), loser, winner))
                    break
    deaths = {}
    for year in range(-1, 3):
        ended = {}
        for tick, _, _, loser, winner in sorted(contacts):
            if any(abs(start[k]//t.YEAR-year) > 1 or k in ended for k in (loser, winner)):
                continue
            ended[loser] = tick, winner
        deaths.update((k, ended[k]) for k in kept[year] if k in ended)
    return blocked, deaths


def clipped(rows, death, surface):
    if not death:
        return rows
    tick = death[0]
    return [r for r in rows if r['tick'] < tick]+[dict(point(rows, tick, surface), reason='meeting')]


def inspect(key, rows, full, fastest, flags):
    first, last = rows[0], rows[-1]
    length = sum(t.distance(r, s) for r, s in pairwise(rows))
    loop = t.distance(first, last) <= .1*length
    stall = fast = False
    for i, r in enumerate(rows[:-1]):
        speed = hypot(r['u'], r['v'])*t.PHYSICAL
        ceiling = fastest.get(rev.band(r['lat']), np.inf)
        fast |= speed > ceiling+1e-8
        window = rows[i:i+5]
        slow = len(window) == 5 and window[-1]['tick']-r['tick'] == t.DAY and t.distance(r, window[-1]) < 2.5
        stall |= slow
        segments = []
        if slow:
            segments.append(('slow', window))
        if loop and i == 0:
            segments.append(('loop', rows))
        if speed > ceiling+1e-8:
            segments.append(('fast', rows[i:i+2]))
        for kind, segment in segments:
            travel = sum(t.distance(p, q) for p, q in pairwise(segment))
            net = t.distance(r, segment[-1])
            wind = np.mean([hypot(p['target_u'], p['target_v']) for p in segment[:-1]])
            flags.append(dict(**key, kind=kind, tick=r['tick'], net=net, travel=travel,
                              mean_target=wind, speed=speed, ceiling=ceiling,
                              cause='above 1.1' if kind == 'fast' else
                              'weak motion' if travel < 2.5 else 'direction change'))
    turn = next((abs(s['belt']) for r, s in pairwise(rows[:-1]) if r['u'] < 0 <= s['u']), '')
    audit = t.audit(rows, [(first['lon'], first['lat'], first['tick'])], 1.)
    return dict(**key, start=first['tick'], hemi='N' if first['lat'] > 0 else 'S',
                weight='UV', speed='physical', hours=(last['tick']-first['tick'])/t.HOUR,
                end=last['reason'], turn=turn, stall=stall, loop=loop, fast=fast,
                peak=max(hypot(r['u'], r['v']) for r in rows[:-1]),
                free_crossing=any(r['lat']*first['lat'] < 0 for r in full), **audit)


def exposures(world, fixed, tracks):
    groups = defaultdict(list)
    for k in fixed:
        old, new = [active(p[k]) for p in tracks.values()]
        groups['lifetime_hours'].append((6*(len(old)-1), 6*(len(new)-1)))
        dry = 0
        for i, (r, q) in enumerate(zip(old[:-1], new[:-1])):
            if isfinite(r['sea']) and isfinite(q['sea']):
                groups['water_C'].append((r['sea'], q['sea']))
                if 36 <= abs(r['lat']) <= 44 and 0 < r['land'] < 1:
                    groups['coast_C'].append((r['sea'], q['sea']))
            delta = old[i+1]['strength']-r['strength'], new[i+1]['strength']-q['strength']
            if r['land'] == 1:
                groups['land_change'].append(delta)
            if r['land'] >= .5:
                dry += 1
            elif dry:
                groups['reentry_change'].append(delta)
                if dry <= 2:
                    groups['short_crossing_change'].append(delta)
                dry = 0
    for group in ('lifetime_hours', 'water_C', 'coast_C', 'land_change', 'reentry_change', 'short_crossing_change'):
        pairs = groups[group]
        x, y = np.array(pairs).T if pairs else ([], [])
        yield dict(world=world, group=group, n=len(pairs), seasonal=np.mean(x) if pairs else '',
                   sea2c=np.mean(y) if pairs else '', mean_abs_delta=np.mean(abs(y-x)) if pairs else '')


def run_world(path, raw, controls, tables):
    world = path.stem.removeprefix('full-local-weather-')
    data, _ = ocean.r.join(a.p.read_planetsmith_tsv(path)[0])
    grid = a.p.prepare_grid(data, ocean.r.e.CFG)
    bg, seas = ocean.trace.prepare(grid, OWN)
    continuity = ocean.continuity(seas)
    assert max(continuity['sample_error'], continuity['wrap_error']) < 1e-8
    tables['continuity'].append(dict(world=world, **continuity))
    tables['pools'].extend(ocean.equator(world, grid, seas))
    tables['noise'].extend(ocean.noise(world, grid, bg._states, ocean.anomalies(grid), seas))
    samples, rolls = defaultdict(list), {}
    for r in raw:
        if r['world'] != world:
            continue
        if int(r['start']) >= 20*t.YEAR:
            assert r['flag'] == 'False'
            samples[r['id']].append((float(r['lon']), float(r['lat']), int(r['tick'])))
            if r['start'] == r['tick']:
                tables['sources'].append({k:r[k] for k in ('world','id','source','start','lon','lat')})
        else:
            rolls[r['id']] = r
    assert len(samples) == 20
    births = {k:(float(r['lon']), float(r['lat']), int(r['start'])) for k, r in rolls.items()}
    assert all(births[k] == c[0] for k, c in controls.items())
    births.update({k:c[0] for k, c in samples.items()})
    surface = t.Surface(path)
    def generate(keys):
        band = Trade(t.Winds(world), 'UV', OWN)
        for tick in (-1, t.YEAR):
            assert np.max(abs(np.subtract(*[band.sample(x, 12, tick)[1] for x in (-180,180)]))) < 1e-8
        for k in keys:
            base = t.integrate(births[k], band.winds, surface, .25, 2, rev.PACE, 1., 6,
                               unrestricted=True, band=band)
            yield k, base, replay(base, surface, grid, seas)

    tracks = {'seasonal':{}, '2C':{}}
    with gzip.open(OUT/(world+'.csv.gz'), 'wt', compresslevel=1) as out:
        writer = None
        for k, old, new in generate(births):
            for arm, rows in zip(tracks, (old, new)):
                tracks[arm][k] = rows
                for row in rows:
                    step = dict(world=world, arm=arm, id=k, **row)
                    if writer is None:
                        writer = csv.DictWriter(out, fieldnames=step)
                        writer.writeheader()
                    writer.writerow(step)
    fixed = [k for k in controls if births[k][2] >= 0]
    tables['exposure'].extend(exposures(world, fixed, tracks))
    fastest = rev.reference_speed(controls)
    panels = [samples, {k:coords(active(tracks['2C'][k])) for k in samples},
              {k:c for k,c in controls.items() if 0 <= c[0][2] < t.YEAR}, {}]
    decisions = {}
    for arm, paths in tracks.items():
        live = {k:active(paths[k]) for k in rolls}
        blocked, deaths = decisions[arm] = settle(live, surface)
        for k, r in rolls.items():
            year = births[k][2]//t.YEAR
            if not -1 <= year <= 2:
                continue
            end = deaths[k][0] if k in deaths else live[k][-1]['tick']
            tables['decisions'].append(dict(world=world, arm=arm, id=k, year=year, start=r['start'],
                old_kept=r['spaced']=='True', old_met=r['spaced']=='True' and int(r['end']) < int(r['naturalEnd']),
                blocker=blocked.get(k,''), winner=deaths[k][1] if k in deaths else '',
                end='' if k in blocked else end, prior_tail=year == -1 and k not in blocked and end > 0))
        for cohort, ids in [('fixed', controls), ('settled', sorted(set(live)-set(blocked)))]:
            for k in ids:
                year = births[k][2]//t.YEAR
                if year < -1 or year > 2:
                    continue
                rows = clipped(live[k], deaths.get(k) if cohort == 'settled' else None, surface)
                if year == -1 and rows[-1]['tick'] <= 0:
                    continue
                key = dict(world=world, arm=arm+'-'+cohort, id=k)
                tables['audit'].append(inspect(key, rows, paths[k], fastest, tables['flags']))
                if arm == '2C' and cohort == 'settled' and year == 0:
                    panels[3][k] = coords(rows)
    reverse = {arm:{} for arm in tracks}
    for k, old, new in generate(reversed(births)):
        for arm, rows in zip(tracks, (old, new)):
            assert all(r[f] == q[f] or (f=='sea' and np.isnan(r[f]) and np.isnan(q[f]))
                       for r,q in zip(rows,tracks[arm][k],strict=True) for f in r)
            if k in rolls:
                reverse[arm][k] = active(rows)
    for arm in tracks:
        assert settle(reverse[arm], surface) == decisions[arm]
    draw(world, grid, panels, tables['sources'][-1]['source'])
    print(world, 'complete', flush=True)


def coords(rows):
    return [(r['lon'],r['lat'],r['tick']) for r in rows]


def draw(world, grid, panels, tile):
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" width="1500" height="940" viewBox="0 0 1500 940">',
           '<rect width="100%" height="100%" fill="#fbf9f4"/>',
           '<style>text{font:18px Helvetica,Arial,sans-serif;fill:#173e4c}</style>',
           f'<defs>{land(grid)}</defs>',
           f'<text x="28" y="40" style="font-size:28px;font-weight:bold">{world}   /   Tropical storm tracks</text>',
           f'<text x="28" y="74">Top row pairs 20 natural births at tile {tile} by colour and ID. Bottom row follows every year 0 birth to its end. Dots mark starts.</text>']
    for n, panel in enumerate(panels):
        title = ['1.1   /   Same source','UV + 2C   /   Same births, fixed',
                 '1.1   /   Year 0','UV + 2C   /   Year 0 after spacing and meetings'][n]
        x, y = 28+733*(n%2), 130+411*(n//2)
        # Shared close-up of the three selected sources. Keep annual panels global.
        bounds, width, radius = ('235 -32 60 30', '.16', '.29') if n < 2 else ('0 -90 360 180', '.8', '1.25')
        svg.extend([f'<text x="{x}" y="{y-12}" style="font-weight:bold">{title}   ·   {len(panel)} storms</text>',
                    f'<svg x="{x}" y="{y}" width="710" height="355" viewBox="{bounds}" overflow="hidden">',
                    '<rect y="-90" width="360" height="180" fill="#deedf3"/><use href="#land"/>',
                    '<path d="M0 0H360" stroke="#53707e" stroke-dasharray="3 3" stroke-width=".6"/>'])
        for i,(k,points) in enumerate(panel.items()):
            xs = np.degrees(np.unwrap(np.radians([p[0] for p in points])))+180
            color = f'hsl({i*137%360},72%,35%)' if n < 2 else '#087578'
            for shift in (-360,0,360):
                if min(xs)+shift > 360 or max(xs)+shift < 0:
                    continue
                pts = ' '.join(f'{v+shift:.2f},{-p[1]:.2f}' for v,p in zip(xs,points))
                svg.append(f'<g opacity=".8" fill="{color}"><title>{k}</title>'
                           f'<polyline points="{pts}" stroke="{color}" stroke-width="{width}" fill="none"/>'
                           f'<circle cx="{xs[0]+shift}" cy="{-points[0][1]}" r="{radius}"/></g>')
        svg.append('</svg>')
    content = '\n'.join(svg+['</svg>'])
    panels_xml = ElementTree.fromstring(content).findall('{*}svg')
    assert len(panels_xml) == 4
    for panel in panels_xml[:2]:
        lines = panel.findall('.//{*}polyline')
        assert len(lines) == 20
        for line in lines:
            for xy in line.get('points').split():
                x,y = map(float, xy.split(','))
                assert 235 <= x <= 295 and -32 <= y <= -2
    for folder in (OUT, DOC):
        (folder/(world+'.svg')).write_text(content)


def publish():
    """Condense saved rows without integrating any new tracks."""
    audits = rev.read(OUT/'audit.csv')
    events = rev.read(OUT/'decisions.csv')
    flags = defaultdict(list)
    for r in rev.read(OUT/'flags.csv'):
        flags[r['world'], r['arm'], r['id']].append(r)
    movement, outcomes, islands = [], [], []
    for r in audits:
        rows = flags[r['world'], r['arm'], r['id']]
        if not rows:
            continue
        slow = [q for q in rows if q['kind']=='slow']
        fast = [q for q in rows if q['kind']=='fast']
        movement.append(dict(world=r['world'], arm=r['arm'], id=r['id'], year=int(r['start'])//t.YEAR,
            slow_windows=len(slow), weak=sum(q['cause']=='weak motion' for q in slow),
            max_target_ms=max((float(q['mean_target']) for q in slow), default=''),
            max_travel_deg=max((float(q['travel']) for q in slow), default=''), loop=r['loop'],
            fast_steps=len(fast), max_excess_ms=max(((float(q['speed'])-float(q['ceiling']))/t.PHYSICAL
                                                    for q in fast), default='')))
    for path in a.r.DEV:
        world = path.stem.removeprefix('full-local-weather-')
        old = {q['id'] for q in events if q['world']==world and int(q['year'])>=0 and q['old_kept']=='True'}
        for arm in ('seasonal','2C'):
            g = [q for q in events if q['world']==world and q['arm']==arm and int(q['year']) >= 0]
            new = {q['id'] for q in g if not q['blocker']}
            outcomes.append(dict(world=world, arm=arm, rolls=len(g), old=len(old), kept=len(new),
                removed=len(old-new), added=len(new-old), old_meetings=sum(q['old_met']=='True' for q in g),
                meetings=sum(bool(q['winner']) for q in g)))
        # Supplement the duration proxy with isolated majority-land components.
        surface = t.Surface(path)
        cells = {(x,-y-1 if south else y) for (x,y,south),(dry,wet,*_) in surface.cells.items() if dry>wet}
        small = set()
        while cells:
            seed = cells.pop()
            region, stack = {seed}, [seed]
            while stack:
                x,y = stack.pop()
                for p in (((x-1)%360,y),((x+1)%360,y),(x,y-1),(x,y+1)):
                    if p in cells:
                        cells.remove(p)
                        region.add(p)
                        stack.append(p)
            if len(region) <= 4:
                small.update(region)
        with gzip.open(OUT/(world+'.csv.gz'),'rt') as f:
            for (k,arm),group in groupby(csv.DictReader(f),lambda q:(q['id'],q['arm'])):
                rows = list(group)
                if k not in old:
                    continue
                for p,q in pairwise(rows):
                    if p['reason']:
                        break
                    cell = surface.key(float(p['lon']),float(p['belt']))
                    if cell:
                        x,y,south = cell
                        if (x,-y-1 if south else y) in small:
                            islands.append(dict(world=world, arm=arm, id=k, tick=p['tick'], land=p['land'],
                                change=float(q['strength'])-float(p['strength'])))
    save('movement', movement, DOC)
    save('outcomes', outcomes, DOC)
    save('islands', islands, DOC)


def main():
    started = perf_counter()
    hashes = rev.inputs()
    for line in (a.DOC/'3a-calendar.md').read_text().split('```text')[1].split('```')[0].strip().splitlines():
        digest, name = line.split()
        assert a.p.compute_sha256(Path(name)) == digest
        hashes[name] = digest
    DOC.mkdir(exist_ok=True, parents=True)
    raw, controls = rev.read(OUT/'rolls.csv'), t.calendar()
    tables = defaultdict(list)
    for path in a.r.DEV:
        run_world(path, raw, controls[path.stem.removeprefix('full-local-weather-')], tables)
    tables['turns'] = rev.summarize(tables['audit'])
    for name, rows in tables.items():
        save(name, rows, OUT)
        if name not in ('flags','audit','decisions'):
            save(name, rows, DOC)
    publish()
    (OUT/'manifest.json').write_text(json.dumps(dict(seed=OWN, hashes=hashes,
        seconds=perf_counter()-started, rows={k:len(v) for k,v in tables.items()}), indent=2))


if __name__ == '__main__':
    main()
