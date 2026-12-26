# SPDX-License-Identifier: GPL-3.0-or-later
"""2C run 1. Replay 2B with sea temperature interpolated through the year.

Run one world per process: python3 -B -m tools.atmosphere.sea_2c 0|1|2|earth, then `merge`.
"""
import csv
import json
from pathlib import Path
import sys

import numpy as np

from . import run_2b as r, trace_2b as trace, weather_2b as w
from .run_1m import _write_csv

OUT = Path(".local/atmosphere/2c/sea")
PASS3 = Path(".local/atmosphere/2b/pass3")
RUN1 = OUT
QUIET = None      # rain_2c sets the third rain correction here


def equator(name, grid, seas, observed=None):
    """West and east thirds of each equatorial ocean at least 40 degrees wide."""
    band = np.abs(grid.lat_centers) <= 5
    wet = grid.ocean_frac[band].mean(axis=0) > .8
    n, dlon = len(wet), grid.config.grid_deg
    if wet.all():
        starts = [0]
    else:
        starts = [j for j in range(n) if wet[j] and not wet[j-1]]
    rows = []
    for s in starts:
        length = next((k for k in range(1, n) if not wet[(s+k) % n]), n)
        if length*dlon < 40:
            continue
        third = length//3
        west = (s+np.arange(third)) % n
        east = (s+length-third+np.arange(third)) % n
        for d, day in enumerate(w.fronts.SAMPLE_DAYS):
            def contrast(field):
                a = np.where(grid.ocean_frac[band] > .5, field[band], np.nan)
                return np.nanmean(a[:, west]), np.nanmean(a[:, east])
            a, b = contrast(seas[d])
            row = dict(world=name, day=day, west_edge=grid.lon_centers[s], width=length*dlon,
                       west_c=a, east_c=b, contrast_c=a-b, observed_contrast_c=None)
            if observed is not None:
                x, y = contrast(observed[d])
                row['observed_contrast_c'] = x-y
            rows.append(row)
    return rows


def noise(name, grid, states, anomaly, seas):
    """How much isolated sea temperature noise 2B's neighbour rule removes, in deg C."""
    wet = grid.ocean_frac
    hemi = np.tanh(grid.lat_centers[:, None]/grid.config.equatorial_blend_width_deg)
    rows = []
    for k, d in enumerate(w.fronts.SAMPLE_DAYS):
        fraction = (1+hemi*states[k].phi_nh_ocean)/2
        raw = (1-fraction)*grid.t_sl_water_winter + fraction*grid.t_sl_water_summer + anomaly[d]
        m = wet > .9
        rows.append(dict(world=name, day=d, cells=int(m.sum()), trimmed=int((np.abs(raw-seas[k])[m] > 1e-9).sum()),
                         largest_trim_c=np.abs(raw-seas[k])[m].max()))
    return rows


def continuity(seas):
    """Sampled values are kept and the year end is as smooth as any other hour."""
    day = np.arange(60*24+1)/24
    k0, k1, x = w.sea_weights(day)
    wet = seas.reshape(4, -1)
    series = wet[k0]*(1-x[:, None]) + wet[k1]*x[:, None]
    exact = max(np.abs(series[int(d*24)]-wet[k]).max() for k, d in enumerate(w.fronts.SAMPLE_DAYS))
    step = np.abs(np.diff(series, axis=0)).max(axis=1)
    return dict(sample_error=exact, wrap_error=np.abs(series[-1]-series[0]).max(),
                last_step=step[-1], first_step=step[0], largest_step=step.max())


def anomalies(grid):
    return trace.a.e.ladder(grid)[1]


def run_world(k):
    lock = json.loads(r.LOCK.read_text())['sites']
    world, evidence = r.join(r.e.p.read_planetsmith_tsv(r.DEV[k])[0])
    name = evidence['world']
    sites = [s for s in lock if s['world_id'] == name]
    fv = bool(QUIET and QUIET.get('fronts'))
    bg, seas, systems = r.build(world, fv)
    saved = {}
    with open(PASS3/'crossings.csv') as file:
        for row in csv.DictReader(file):
            if row['world'] == name:
                saved.setdefault(row['category'], []).append((row['system_id'], row['front_kind'], float(row['crossing_hour'])))
    totals, changes, crossings = [], [], []
    for site in sites:
        cat = site['category']
        meta = dict(world=name, category=cat, tile=site['tile_id'])
        base = w.weather(world, bg, systems, seas, site, True, QUIET)
        rows, c, events, budget = base
        if k == 0 and cat == 'coast':
            r.compare(base, w.weather(world, *r.rebuild(world, fv), site, True, QUIET), 0)
            shuffled = r.e.reorder(world, np.random.default_rng(7).permutation(world.tile_count))
            r.compare(base, w.weather(shuffled, *r.rebuild(shuffled, fv), site, True, QUIET), 1e-6)
        totals += [r.audit(meta, c, budget, y) for y in range(3)]
        inside = [e for e in events if 0 <= e.crossing_hour < w.HOURS.size]
        if fv:
            assert all(not e.skipped_boundary for e in inside), (name, cat, 'skipped boundary')
        else:
            now = [(e.system_id, e.front_kind or '', e.crossing_hour) for e in inside]
            assert now == saved.get(cat, []), (name, cat, 'crossings differ from pass 3')
        crossings += [dict(**meta, **r.asdict(e)) for e in inside]
        with open((RUN1 if QUIET else PASS3)/f'{name}_{cat}.csv') as file:
            saved_rows = list(csv.DictReader(file))
        mm = np.array([float(row['mm']) for row in saved_rows])
        if fv:
            old = {key: np.array([float(row[key]) for row in saved_rows]) for key in ('supply', 'moisture', 'mm', 'temperature_c')}
            if k == 0 and cat == 'coast':
                legacy = w.weather(world, *r.rebuild(world, False), site, True, None)[1]
                assert np.array_equal(mm, legacy['mm']), 'the earlier ledger no longer reproduces'
        else:
            old = w.weather(world, bg, systems, seas, site, bool(QUIET))[1]       # the ledger this run starts from
            assert np.array_equal(mm, old['mm']), 'the earlier ledger no longer reproduces'
        changes.append(dict(**meta, supply_max=np.abs(c['supply']-old['supply']).max(),
                            moisture_max=np.abs(c['moisture']-old['moisture']).max(),
                            wet_before=int((old['mm'] > 0).sum()), wet_after=int((c['mm'] > 0).sum()),
                            rain_moved=np.abs(c['mm']-old['mm']).sum()/2/old['mm'].sum(),
                            temperature_max=np.abs(c['temperature_c']-old['temperature_c']).max()))
        for i, row in enumerate(rows):
            row.update(meta, **{key: v[i] for key, v in c.items()})
        _write_csv(OUT/f'{name}_{cat}.csv', rows)
    for row in totals:
        if row['category'] == 'desert':
            moist = next(t for t in totals if t['year'] == row['year'] and t['category'] == 'tropical')
            row['passed'] &= row['final_wet'] < moist['final_wet']
    points = [(s['category'], s['lon_deg'], s['lat_deg']) for s in sites]
    flow = trace.diagnose(name, bg, seas, points, interpolate=True)[0]
    return dict(audit=totals, changes=changes, crossings=crossings, flow=flow, join=[evidence],
                equator=equator(name, bg.grid, seas), noise=noise(name, bg.grid, bg._states, anomalies(bg.grid), seas),
                continuity=[dict(world=name, **continuity(seas))])


def run_earth():
    p = trace.a.p
    data, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, _, _ = p.build_earth_inputs(data, cache, ref)
    bg, seas = trace.prepare(grid, 0)
    _, lat, lon, days = ref
    yy, xx = np.meshgrid(grid.lat_centers, grid.lon_centers, indexing='ij')
    with np.load(".local/atmosphere/1d/sst.npz") as file:
        monthly = file['sst']
    observed = []
    for d in w.fronts.SAMPLE_DAYS:
        field = p.season_mean(monthly, days, p.SEASONS[int(d)])
        mass = p.interpolate(np.isfinite(field).astype(float), lat, lon, yy, xx)
        observed.append(p.interpolate(np.nan_to_num(field), lat, lon, yy, xx)/np.maximum(mass, 1e-9))
    return dict(flow=trace.earth(True)[0], equator=equator('Earth', grid, seas, observed),
                noise=noise('Earth', grid, bg._states, anomalies(grid), seas),
                continuity=[dict(world='Earth', **continuity(seas))])


def merge(names=('0', '1', '2', 'earth')):
    parts = [json.loads((OUT/f'part_{k}.json').read_text()) for k in names]
    for key in ('audit', 'changes', 'crossings', 'flow', 'equator', 'noise', 'continuity'):
        _write_csv(OUT/f'{key}.csv', [row for part in parts for row in part.get(key, [])])
    audit = [row for part in parts for row in part.get('audit', [])]
    smooth = [row for part in parts for row in part['continuity']]
    result = dict(site_years=len(audit), passed=sum(row['passed'] for row in audit),
                  failures=[(row['world'], row['category'], row['year']) for row in audit if not row['passed']],
                  samples_kept=all(row['sample_error'] <= 1e-12 and row['wrap_error'] <= 1e-12 for row in smooth),
                  year_end_smooth=all(max(row['last_step'], row['first_step']) <= row['largest_step'] for row in smooth))
    (OUT/'result.json').write_text(json.dumps(result, indent=2))
    print(result)


if __name__ == '__main__':
    arg = sys.argv[1]
    if arg == 'merge':
        merge()
    else:
        OUT.mkdir(parents=True, exist_ok=True)
        target = OUT/f'part_{arg}.json'
        assert not target.exists(), 'scored once already'
        part = run_earth() if arg == 'earth' else run_world(int(arg))
        target.write_text(json.dumps(part, default=lambda v: v.item()))
        print(arg, 'complete')
