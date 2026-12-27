# SPDX-License-Identifier: GPL-3.0-or-later
"""One registered tropical temperature round. See docs/atmosphere/3a-tropics-trial.md."""
from collections import Counter, defaultdict
from concurrent.futures import ProcessPoolExecutor
from itertools import combinations, pairwise
import json
from math import hypot
import os
from pathlib import Path
import subprocess
import sys
from time import perf_counter
from xml.etree import ElementTree

import numpy as np

from . import review_trades_3a2 as review
from .band_evidence_3a2 import land
from .diagnose_tropics_3a import winds as ocean_winds
from .model import smooth_spherical, solve_damped_wind, spherical_gradient
from .review_3a2 import gap
from .review_calendar_3a2 import east, observed
from .trades_3a2 import OWN, SEEDS, Trade, Trial, a, lower, rev, t, v

OUT, DOC = a.OUT/'tropics', a.DOC/'3a2/tropics'
LEVELS = ('T0', 'T1', 'T2')
ARMS = {f'{k}{"+UV" if uv == "UV" else ""}': (k, uv) for k in LEVELS for uv in ('W1', 'UV')}
CURRENT = 'T0+UV'
ORDER = ('T1', 'T1+UV', 'T2', 'T2+UV')
WORKERS = max(2, (os.cpu_count() or 4)-2)
SAVED = {'T0': 'W1', 'T0+UV': 'UV'}
PROTECTED = ('Australia 110-<155E', 'SW Indian', 'NW ≥64 kt')
save = v.trial.save


def world_name(path):
    return path.stem.removeprefix('full-local-weather-')


def versions(grid):
    """Lower and upper wind for each version, season by component, from the frozen fields."""
    states, _, annual, _ = a.e.ladder(grid)
    frozen, lat, cfg = states[a.e.FROZEN], grid.lat_centers, grid.config
    full = a.fields(grid)

    def term(temperature, alpha, sigma, drag, scale):
        row = np.repeat(temperature.mean(axis=1, keepdims=True), temperature.shape[1], axis=1)
        slope = spherical_gradient(alpha*smooth_spherical(row, sigma, lat, cfg.grid_deg), lat, cfg.grid_deg)[1]
        w = solve_damped_wind(np.zeros_like(slope), slope, lat, drag, cfg)
        return np.array([w.u, w.v])*scale

    low, high = [], []
    for day in a.e.DAYS:
        s = frozen[day]
        column = annual+a.p.p1p.C_SEASON_UPP*(s.t_sl_c-annual)
        low.append(term(s.t_sl_c, cfg.alpha_low_hpa_per_c, cfg.p_low_temp_sigma_deg, s.r_low_eff, a.r.SCALES['lower']))
        high.append(term(column, cfg.alpha_upp_hpa_per_c, cfg.p_upp_temp_sigma_deg, s.r_upp_eff, a.r.SCALES['upper']))
    low, high = np.array(low), np.array(high)
    s = np.minimum(1., abs(np.sin(np.radians(lat)))/np.sin(np.radians(30)))[:, None]
    out = {'T0': full,
           'T1': np.array([full[0]-(1-s)*low, full[1]]),
           'T2': np.array([full[0]-(1-s*s)*low, full[1]-(s-s*s)*high])}
    poleward = abs(lat) >= 30
    assert poleward.any() and all(np.array_equal(f[..., poleward, :], full[..., poleward, :]) for f in out.values())
    return out


def prepare():
    """Cache the three fields per world, after matching the saved lower and upper winds exactly."""
    rows = []
    for path in a.r.DEV:
        world, grid = world_name(path), a.e.load_world(path)[1]
        fields = versions(grid)
        with np.load(t.OUT/(world+'.npz')) as saved:
            assert np.array_equal(fields['T0'][0], saved['lo']) and np.array_equal(fields['T0'][1], saved['hi'])
        np.savez(OUT/(world+'.npz'), **fields)
        for arm, (level, uv) in ARMS.items():
            f = fields[level].copy()
            if uv == 'UV':
                for season in f[0]:
                    for i, y in enumerate(grid.lat_centers):
                        season[:, i] = lower('UV', y, *season[:, i].copy())
            w = ocean_winds(grid, f)
            rows.append(dict(world=world, arm=arm, lower=w[0].mean(), upper=w[1].mean(),
                             lower_max=w[0].max(), upper_max=w[1].max()))
    return rows


def flow(world, level):
    wind = t.Winds(world)
    with np.load(OUT/(world+'.npz')) as data:
        field = np.concatenate([data[level][0], data[level][1]], axis=1)
    assert field.shape == wind.flow.shape
    wind.flow = field
    return wind


def kind(track):
    u = [r['u'] for r in track]
    if any(p < 0 <= q for p, q in pairwise(u)):
        return 'west then east'
    return 'always east' if min(u) >= 0 else 'always west' if max(u) < 0 else 'east then west'


def simulate(job):
    seed, arms = job
    worlds = t.calendar()
    rows, audits = [], []
    values, paths = defaultdict(list), defaultdict(dict)
    for path in a.r.DEV:
        world = world_name(path)
        controls, surface = worlds[world], t.Surface(path)
        fastest, ends = rev.reference_speed(controls), defaultdict(dict)
        for arm in arms:
            level, uv = ARMS[arm]
            band = Trade(flow(world, level), uv, seed)
            if seed == OWN:
                for y in (-20, -12, 0, 12, 20):
                    for tick in (-1, t.YEAR):
                        assert np.max(abs(np.subtract(*[band.sample(x, y, tick)[1] for x in (-180, 180)]))) < 1e-8

            def run(birth, band=band):
                return t.integrate(birth, band.winds, surface, .25, 2, rev.PACE, 1., 6, unrestricted=True, band=band)

            replay = {}
            for sid, control in controls.items():
                x, y, start = control[0]
                key = dict(seed=seed, world=world, arm=arm, id=sid)
                for tick in [start] if start < 0 else [start % t.YEAR+i*t.YEAR for i in range(3)]:
                    track = run((x, y, tick))
                    last = next(i for i, r in enumerate(track) if r['reason'])
                    cross = next((i for i, r in enumerate(track) if y*r['lat'] < 0), None)
                    point = track[20]['lon'], track[20]['lat']
                    rows.append(dict(**key, tick=tick, year=tick//t.YEAR, hours=6*last,
                                     peak=max(hypot(r['u'], r['v']) for r in track[:last+1]),
                                     cross='' if cross is None else 6*cross, alive=last >= 20,
                                     lon=point[0], lat=point[1], actual=tick == start,
                                     east48=east(x, track[8]['lon']) if last >= 8 else '',
                                     east120=east(x, point[0]) if last >= 20 else '',
                                     kind=kind(track[:last]) if last >= 20 else ''))
                    if tick >= 0 and last >= 20:
                        ends[sid][arm, tick//t.YEAR] = point
                    if tick == start:
                        audits.append(rev.inspect(dict(**key, weight='band', speed='physical'), track, control, 1., fastest))
                        if seed == OWN:
                            replay[sid] = track
                            paths[world][arm, sid] = [(r['lon'], r['lat']) for r in track[:last+1]]
            if seed == OWN:
                cold = Trade(flow(world, level), uv, seed)
                for sid in reversed(replay):
                    for r, s in zip(replay[sid], run(controls[sid][0], cold), strict=True):
                        assert all(r[k] == s[k] or (k == 'sea' and np.isnan(r[k]) and np.isnan(s[k])) for k in r)
        for points in ends.values():
            if len(points) == 3*len(arms):
                for arm in arms:
                    values[arm].extend(gap(points[arm, i], points[arm, j]) for i, j in combinations(range(3), 2))
    assert len(rows) == 1291*len(arms) and len(audits) == 441*len(arms)
    match(seed, rows)
    turns = [dict(seed=seed, **r) for r in rev.summarize(audits)]
    results = []
    for arm in arms:
        group = [r for r in rows if r['arm'] == arm]
        crossed = [r for r in group if r['cross'] != '']
        pooled = [r for r in turns if r['arm'] == arm and r['hemisphere'] == 'all' and r['world'] != 'all']
        assert len(pooled) == 3
        missed = [r['world'] for r in pooled if not r['variety'] == True]
        excused = arm == CURRENT and seed == 17 and missed == ['11-dev']
        peak, separation = max(r['peak'] for r in group), float(np.median(values[arm]))
        west = {w: np.mean([r['east48'] < 0 for r in group if r['world'] == w and r['actual'] and r['tick'] >= 0
                            and r['east48'] != '']) for w in worlds}
        results.append(dict(seed=seed, arm=arm, paths=len(group), crossings=len(crossed),
                            live=sum(r['cross'] <= r['hours'] for r in crossed), peak=peak, pairs=len(values[arm]),
                            median=separation, turn_misses=' '.join(missed), min_spread=min(r['spread'] for r in pooled),
                            west48_min=min(west.values()),
                            passed=not crossed and peak < 30-1e-9 and separation >= 4 and (not missed or excused)))
    return rows, audits, results, turns, {w: [[arm, sid, p] for (arm, sid), p in d.items()] for w, d in paths.items()}


def match(seed, rows):
    """T0 must reproduce Path A's saved W1 and UV rows exactly."""
    saved = {(r['world'], r['arm'], r['id'], r['tick']): r for r in rev.read(a.OUT/f'trades/paths-{seed}.csv')}
    n = 0
    for r in rows:
        if r['arm'] in SAVED:
            old = saved[r['world'], SAVED[r['arm']], r['id'], str(r['tick'])]
            assert all(str(r[k]) == old[k] for k in ('hours', 'peak', 'cross', 'alive', 'lon', 'lat')), (seed, r, old)
            n += 1
    assert n == 1291*2


def earth():
    data, cache, _ = a.p.load_verified_1b_cache()
    grid = a.p.build_earth_inputs(data, cache, a.p.load_reference())[0]
    fields = versions(grid)
    groups, scores = [], []
    for sample, path in (('original', a.OUT/'pairs.csv'), ('bend', t.OUT/'bend.csv')):
        rows = rev.read(path)
        y, x = [np.array([float(r[k]) for r in rows]) for k in ('lat', 'lon')]
        season = np.array([a.e.SEASON.index(r['season']) for r in rows])
        north = np.array([Trial.weights(q)['w_north'] for q in y])

        def column(prefix):
            return np.array([[float(r[prefix+c]) for r in rows] for c in 'uv'])

        obs, wind = column(''), {}
        for level, f in fields.items():
            at = np.empty((2, 2, len(rows)))
            for i in range(4):
                pick = season == i
                for j, c in np.ndindex(2, 2):
                    at[j, c, pick] = a.interpolate(f[j][i, c], grid.lat_centers, grid.lon_centers, y[pick], x[pick])
            wind[level] = at
        assert max(abs(wind['T0'][0]-column('model850_')).max(), abs(wind['T0'][1]-column('model250_')).max()) < 1e-9
        errors = {arm: np.array(Trial.blend(lower(uv, y, *wind[level][0]), wind[level][1], .25, north))+2*a.drift(y)-obs
                  for arm, (level, uv) in ARMS.items()}
        bins = defaultdict(list)
        for i, r in enumerate(rows):
            labels = {r['basin'], review.split_basin(r)}
            if r['basin'] == 'NW Pacific' and float(r['kt']) >= 64:
                labels.add('NW ≥64 kt')
            for label in sorted(labels):
                bins[label, *(r[k] for k in review.KEYS)].append(i)
        pools = defaultdict(list)
        for (basin, split, when, lat, strength), ids in bins.items():
            storms = len({rows[i]['sid'] for i in ids})
            if len(ids) < 10 or storms < 3:
                continue
            group = dict(sample=sample, basin=basin, split=split, season=when, lat=lat, strength=strength, n=len(ids),
                         storms=storms, **{k: hypot(*q[:, ids].mean(axis=1)) for k, q in errors.items()})
            groups.append(group)
            for period in ('all', when):
                pools[split, basin, period].append(group)
        for (split, basin, when), pool in sorted(pools.items()):
            n = sum(r['n'] for r in pool)
            values = {k: sum(r[k]*r['n'] for r in pool)/n for k in ARMS}
            scores.append(dict(sample=sample, split=split, basin=basin, season=when, n=n, **values,
                               protected=sample == 'original' and basin in PROTECTED and when == 'all',
                               **{k+'_delta': values[k]-values[CURRENT] for k in ARMS if k != CURRENT}))
    assert sum(r['protected'] for r in scores) == 6
    old = {(r['sample'], r['split'], r['basin'], r['season']): r for r in rev.read(a.DOC/'3a2/trades/scores.csv')}
    assert len(old) == len(scores)
    for r in scores:
        q = old[r['sample'], r['split'], r['basin'], r['season']]
        assert all(abs(r[k]-float(q[s])) < 1e-9 for k, s in SAVED.items())
    combined = [dict(split=split, **{k: np.mean([r[k] for r in scores if r['split'] == split and r['season'] == 'all'
                                                and r['basin'] in a.BASINS]) for k in ARMS}) for split in ('even', 'odd')]
    save('groups', groups, OUT)
    save('scores', scores, DOC)
    save('combined', combined, DOC)
    return scores


def verdict(rows, seeds, scores):
    own = [r for r in rows if r['seed'] == OWN and r['actual'] and r['tick'] >= 0]
    direction, marks = [], []
    for arm in ARMS:
        for w in dict.fromkeys(r['world'] for r in own):
            g = [r for r in own if (r['arm'], r['world']) == (arm, w)]
            two, five = [[r[k] for r in g if r[k] != ''] for k in ('east48', 'east120')]
            kinds = Counter(r['kind'] for r in g if r['kind'])
            direction.append(dict(arm=arm, world=w, births=len(g), alive48=len(two), west48=np.mean(np.array(two) < 0),
                                  median48=np.median(two), alive120=len(five), west120=np.mean(np.array(five) < 0),
                                  median120=np.median(five),
                                  **{k: kinds[k] for k in ('west then east', 'always east', 'always west', 'east then west')}))
        first = all(r['west48'] >= .5 for r in direction if r['arm'] == arm)
        second = arm == CURRENT or all(r[arm+'_delta'] <= .10 for r in scores if r['protected'])
        third = all(r['passed'] for r in seeds if r['arm'] == arm)
        marks.append(dict(arm=arm, direction=first, earth=second, movement=third, passed=first and second and third))
    save('direction', direction, DOC)
    save('marks', marks, DOC)
    by = {r['arm']: r for r in marks}
    chosen = next((k for k in ORDER if by[k]['passed']), None)
    shown = chosen or max(ORDER, key=lambda k: sum(by[k][m] for m in ('direction', 'earth', 'movement')))
    return chosen, shown


def benchmarks():
    """Net east-west movement of 1.1 births and observed storms at the same ages."""
    rows = []
    births = [[p[0] for p in c] for w in t.calendar().values() for c in w.values() if c[0][2] >= 0]
    for label, tracks in (('1.1', births), ('IBTrACS 5-20', [x for _, x in observed()])):
        row = dict(source=label)
        for hours, i in ((48, 8), (120, 20)):
            net = np.array([east(x[0], x[i]) for x in tracks if len(x) > i])
            row.update({f'n{hours}': len(net), f'west{hours}': np.mean(net < 0), f'median{hours}': np.median(net)})
        rows.append(row)
    save('benchmarks', rows, DOC)


def births():
    """Run the 1.1 schedule with only the birthplace selection replaced, outside the tracked exporter."""
    folder = OUT/'reference'
    folder.mkdir(exist_ok=True)
    source = Path('tools/atmosphere/reference_3a/Program.cs').read_text()
    old = '.GroupBy(t => t.Source).OrderByDescending(g => g.Count()).ThenBy(g => g.Key).First()'
    new = ('.GroupBy(t => t.Source).Where(g => g.Count() >= 20)'
           '.OrderByDescending(g => g.OrderBy(t => t.Start).ThenBy(t => t.Id).Take(20).Count(t => t.EndTick - t.Start >= 5 * Day))'
           '.ThenByDescending(g => g.Count()).ThenBy(g => g.Key).First()')
    assert source.count(old) == 1
    (folder/'Program.cs').write_text(source.replace(old, new))
    project = Path('tools/atmosphere/reference_3a/Reference.csproj').read_text()
    link = '../../../src/Climate/*.cs'
    assert project.count(link) == 1
    (folder/'Reference.csproj').write_text(project.replace(link, str(Path('src/Climate').resolve()/'*.cs')))
    subprocess.run([a.DOTNET, 'build', folder/'Reference.csproj', '-c', 'Release', '-v', 'q'], check=True)
    with (OUT/'births.csv').open('w') as f:
        subprocess.run([a.DOTNET, folder/'bin/Release/net10.0/Reference.dll', '--calendar', *a.r.DEV], stdout=f, check=True)
    lines = (OUT/'births.csv').read_text().splitlines()
    rolls = (a.OUT/'calendar/rolls.csv').read_text().splitlines()

    def early(text):
        return [r for r in text[1:] if int(r.split(',')[3]) < 20*t.YEAR]
    assert early(lines) == early(rolls)
    samples, tiles = {world_name(p): defaultdict(list) for p in a.r.DEV}, {}
    for r in rev.read(OUT/'births.csv'):
        if int(r['start']) >= 20*t.YEAR:
            samples[r['world']][r['id']].append((float(r['lon']), float(r['lat']), int(r['tick'])))
            tiles[r['world']] = r['source']
    assert len(samples) == 3 and all(len(s) == 20 for s in samples.values())
    return {w: dict(s) for w, s in samples.items()}, tiles


def maps(chosen, shown, paths, samples, tiles):
    note = '' if chosen else ' (not recommended)'
    table = []
    for path in a.r.DEV:
        world, grid = world_name(path), a.e.load_world(path)[1]
        surface, control = t.Surface(path), t.calendar()[world]
        top = [{k: [p[:2] for p in c] for k, c in samples[world].items()}]
        for arm in (CURRENT, shown):
            level, uv = ARMS[arm]
            band, tracks = Trade(flow(world, level), uv, OWN), {}
            for k, c in samples[world].items():
                track = t.integrate(c[0], band.winds, surface, .25, 2, rev.PACE, 1., 6, unrestricted=True, band=band)
                last = next(i for i, r in enumerate(track) if r['reason'])
                tracks[k] = [(r['lon'], r['lat']) for r in track[:last+1]]
            top.append(tracks)
        year = [k for k, c in control.items() if 0 <= c[0][2] < t.YEAR]
        saved = {(arm, sid): p for arm, sid, p in paths[world]}
        bottom = [{k: [p[:2] for p in control[k]] for k in year}]+[{k: saved[arm, k] for k in year} for arm in (CURRENT, shown)]
        for title, tracks in zip(('1.1', CURRENT, shown), top):
            table.append(dict(world=world, tile=tiles[world], version=title, births=20,
                              five_days=sum(len(p) > 20 for p in tracks.values()),
                              west48=sum(east(p[0][0], p[8][0]) < 0 for p in tracks.values() if len(p) > 8),
                              alive48=sum(len(p) > 8 for p in tracks.values())))
        draw(world, grid, top, bottom, ('1.1', 'Current band', shown.replace('+UV', ' with UV')+note), tiles[world])
    save('births', table, DOC)


def draw(world, grid, top, bottom, titles, tile):
    lon0 = next(iter(top[0].values()))[0][0]

    def line(p):
        xs = np.degrees(np.unwrap(np.radians([q[0] for q in p])))
        return xs+360*round((lon0-xs[0])/360)+180, [-q[1] for q in p]
    drawn = [line(p) for panel in top for p in panel.values()]
    x0, x1 = min(min(x) for x, _ in drawn)-4, max(max(x) for x, _ in drawn)+4
    y0, y1 = min(min(y) for _, y in drawn)-4, max(max(y) for _, y in drawn)+4
    if x1-x0 < (y1-y0)*1.25:
        pad = ((y1-y0)*1.25-(x1-x0))/2
        x0, x1 = x0-pad, x1+pad
    width, unit = 590, (x1-x0)/590
    high = round(width*(y1-y0)/(x1-x0))
    below = 130+high+58
    svg = [f'<svg xmlns="http://www.w3.org/2000/svg" width="1860" height="{below+330}" viewBox="0 0 1860 {below+330}">',
           '<rect width="100%" height="100%" fill="#fbf9f4"/>',
           '<style>text{font:18px Helvetica,Arial,sans-serif;fill:#173e4c}</style>', f'<defs>{land(grid)}</defs>',
           f'<text x="28" y="40" style="font-size:28px;font-weight:bold">{world}   /   Tropical temperature trial</text>',
           f'<text x="28" y="74">Top row follows the same 20 births at tile {tile}, matched by colour. Bottom row shows every year 0 birth. Dots mark starts. No spacing or meetings.</text>']
    for n, panel in enumerate((*top, *bottom)):
        x, y, first = 28+610*(n % 3), 130 if n < 3 else below, n < 3
        box, h = (f'{x0} {y0} {x1-x0} {y1-y0}', high) if first else ('0 -90 360 180', 295)
        stroke, dot = (1.6*unit, 3.2*unit) if first else (.9, 1.5)
        svg += [f'<text x="{x}" y="{y-12}" style="font-weight:bold">{titles[n % 3]}   ·   {len(panel)} {"births" if first else "in year 0"}</text>',
                f'<svg x="{x}" y="{y}" width="{width}" height="{h}" viewBox="{box}" overflow="hidden">',
                '<rect x="-720" y="-90" width="1800" height="180" fill="#deedf3"/>',
                *(f'<use href="#land" x="{s}"/>' for s in (-360, 0, 360)),
                f'<path d="M-720 0H1080" stroke="#53707e" stroke-dasharray="3 3" stroke-width="{.5 if not first else unit}"/>']
        for i, (k, p) in enumerate(panel.items()):
            xs, ys = line(p)
            color = f'hsl({i*137 % 360},72%,35%)' if first else '#087578'
            for shift in (0,) if first else (-360, 0, 360):
                if min(xs)+shift > 360 or max(xs)+shift < 0:
                    continue
                pts = ' '.join(f'{q+shift:.2f},{r:.2f}' for q, r in zip(xs, ys))
                svg.append(f'<g opacity=".82"><title>{k}</title><polyline points="{pts}" stroke="{color}" stroke-width="{stroke:.3f}" fill="none"/>'
                           f'<circle cx="{xs[0]+shift:.2f}" cy="{ys[0]:.2f}" r="{dot:.3f}" fill="{color}"/></g>')
        svg.append('</svg>')
    content = '\n'.join(svg+['</svg>'])
    assert len(ElementTree.fromstring(content).findall('{*}svg')) == 6
    (DOC/(world+'.svg')).write_text(content)


def check():
    """T0 versions only, against Path A's saved rows. Computes no trial track."""
    rev.inputs()
    OUT.mkdir(exist_ok=True)
    prepare()
    with ProcessPoolExecutor(WORKERS) as pool:
        for rows, *_ in pool.map(simulate, [(s, tuple(SAVED)) for s in SEEDS]):
            print(rows[0]['seed'], 'matched', len(rows), flush=True)


def main():
    start = perf_counter()
    hashes = rev.inputs()
    OUT.mkdir(exist_ok=True)
    DOC.mkdir(exist_ok=True, parents=True)
    save('wind', prepare(), DOC)
    with ProcessPoolExecutor(WORKERS) as pool:
        # Independent parts share the pool. None reads another's output.
        tracks = [pool.submit(simulate, (s, tuple(ARMS))) for s in SEEDS]
        others = [pool.submit(f) for f in (earth, benchmarks, births)]
        rows, audits, seeds, turns, paths = zip(*(f.result() for f in tracks))
        scores, _, natural = [f.result() for f in others]
    rows, seeds = sum(rows, []), sum(seeds, [])
    save('paths', rows, OUT)
    save('audit', sum(audits, []), OUT)
    save('seeds', seeds, DOC)
    save('turns', sum(turns, []), DOC)
    crossings = [r for r in rows if r['cross'] != '']
    if crossings:
        save('crossings', crossings, DOC)
    (OUT/'paths.json').write_text(json.dumps(paths[SEEDS.index(OWN)]))
    chosen, shown = verdict(rows, seeds, scores)
    maps(chosen, shown, paths[SEEDS.index(OWN)], *natural)
    (OUT/'manifest.json').write_text(json.dumps(dict(hashes=hashes, seeds=SEEDS, arms=list(ARMS), chosen=chosen,
                                                     shown=shown, seconds=perf_counter()-start), indent=2))
    print('chosen', chosen, 'shown', shown)


if __name__ == '__main__':
    check() if sys.argv[1:] == ['--check'] else main()
