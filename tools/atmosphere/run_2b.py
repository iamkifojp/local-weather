# SPDX-License-Identifier: GPL-3.0-or-later
"""Registered 2B second correction. Never retune or overwrite a scored year."""
import json
import platform
import time
from dataclasses import asdict

import numpy as np

from . import trace_2b as trace, systems_2a as f
from .budget_2b import OUT, LOCK, DEV, digest, e, join
from .run_1m import _write_csv
from .weather_2b import weather, allocate, YEAR, HOURS

DEST = OUT / "pass3"
MODE = f.TRANSPORT_MODES['blend_bounded']


def timing(weights, warm):
    wet = np.flatnonzero(weights > 0)
    if not len(wet):
        return dict(wet=0, dry=YEAR, warm=None, onset=None, retreat=None)
    # Calendar days at 10% and 90% cumulative weight in a local summer-centred year.
    start = (5 if warm[20*24] else 35)
    rotated = np.roll(weights, -(start-15)*24)
    dates = (np.searchsorted(rotated.cumsum(), weights.sum()*np.array([.1,.9]))/24+start-15)%60
    return dict(wet=len(wet), dry=max(np.diff(np.r_[-1,wet,YEAR]))-1,
                warm=weights[warm].sum()/weights.sum(), onset=dates[0], retreat=dates[1])


def audit(meta, c, budget, year):
    sl = slice(year*YEAR, (year+1)*YEAR)
    raw, mm = c['raw'][sl], c['mm'][sl]
    warm = (HOURS[sl] % YEAR >= 120) & (HOURS[sl] % YEAR < 840)
    if c["season"][sl][480] < 0:
        warm = ~warm
    drift = abs(c['anomaly_c'][sl].reshape(4,360).mean(axis=1)).max()
    target = float(c['year_budget'][sl][0]) if 'year_budget' in c else budget
    residual = mm.sum()-target
    capacity = np.count_nonzero(raw) * min(100., .10*target)
    result = dict(**meta, capacity=capacity, capped=c['capped'][sl].sum(),
                  wet_days=np.count_nonzero(mm.reshape(60,24).sum(axis=1)), year=year+1, budget=target, raw=raw.sum(), scale=c['scale'][sl][0],
                  final=mm.sum(), residual=residual, peak=mm.max(), drift=drift,
                  cold_range=c['solar_range_c'][sl][~warm].mean(),
                  warm_range=c['solar_range_c'][sl][warm].mean())
    for k, weights in [('raw',raw), ('final',mm)]:
        result.update({k+'_'+key:v for key,v in timing(weights,warm).items()})
    ok = (capacity+1e-10>=target and np.isfinite(mm).all() and abs(residual)<=.01*target and drift<=.1
          and mm.max()<=min(100,.10*target) and not mm[raw==0].any()
          and (target==0 or (raw.sum()>0 and np.array_equal(raw>0,mm>0))))
    if 'year_factor' in c:
        yf = float(c['year_factor'][sl][0])
        result.update(world_budget=budget, year_factor=yf)
        ok = ok and abs(yf - 1.0) <= 0.18 + 1e-9
    if meta['category'].startswith('monsoon'):
        ok = ok and min(result['raw_warm'], result['final_warm'])>.5
    result['passed'] = bool(ok)
    return result


def build(world, front_variety=False):
    grid = e.p.prepare_grid(world, e.CFG)
    bg, seas = trace.prepare(grid, world.seed)
    systems = f.generate_systems(bg, 0, HOURS.size, MODE, front_variety=front_variety)
    return bg, seas, systems


def compare(base, replay, tol):
    rows, c, events, _ = base
    other, d, check, _ = replay
    assert len(events)==len(check)>0 and len(rows)==len(other)
    for a,b in zip(events,check):
        for k,v in asdict(a).items():
            x = getattr(b,k)
            assert abs(v-x)<=tol if isinstance(v,float) else v==x, k
    for a,b in zip(rows,other):
        for key in ('primary_system_id','primary_front_id','crossing_phase'):
            assert a[key]==b[key]
    for key,v in c.items():
        if v.dtype.kind=='f':
            np.testing.assert_allclose(v,d[key],atol=tol,rtol=0)
        else:
            np.testing.assert_array_equal(v,d[key])


def run():
    start = time.perf_counter()
    lock = json.loads(LOCK.read_text())['sites']
    manifest = json.loads((OUT/'join.json').read_text())
    assert digest(LOCK)==manifest['sites']
    manifest.update(python=platform.python_version(), numpy=np.__version__, mode=asdict(MODE),
                    lower_ms=f.S_LOW, surface_ms=f.S_SFC, upper_ms=f.S_UPP)
    totals, slopes, crossings, examples = [], [], [], {}
    daily, trade = trace.earth()
    for path, expected in zip(DEV,manifest['worlds']):
        world, evidence = join(e.p.read_planetsmith_tsv(path)[0])
        assert evidence==expected
        name = evidence['world']
        sites = [s for s in lock if s['world_id']==name]
        bg, seas, systems = build(world)
        points = [(s['category'],s['lon_deg'],s['lat_deg']) for s in sites]
        for site in sites:
            if site['category'].startswith('monsoon'):
                for lat in (0, 8, 16, 24):
                    points.append((site['category']+'_transect',site['lon_deg'],lat*np.sign(site['lat_deg'])))
        flow, peaks = trace.diagnose(name,bg,seas,points)
        daily.extend(flow)
        trade.extend(peaks)
        for site in sites:
            cat = site['category']
            meta = dict(world=name, category=cat, tile=site['tile_id'])
            base = weather(world,bg,systems,seas,site)
            rows, c, events, budget = base
            if name=='11-dev' and cat=='coast':
                first = world, site, base
                compare(base,weather(world,*rebuild(world),site),0)
                shuffled = e.reorder(world,np.random.default_rng(7).permutation(world.tile_count))
                compare(base,weather(shuffled,*rebuild(shuffled),site),1e-6)
            if 'slope' in cat:
                detail = trace.slope(world,site,rows,c)
                slopes.append(dict(**meta, **(detail or {})))
            for yr in range(3):
                totals.append(audit(meta,c,budget,yr))
            for i,row in enumerate(rows):
                row.update(meta, **{k:v[i] for k,v in c.items()})
            label = name+'_'+cat
            _write_csv(DEST/(label+'.csv'),rows)
            if site['role']=='primary':
                for a,b in ((15,25),(55,65)):
                    _write_csv(DEST/f'{label}_{a}_{b}.csv',rows[24*a:24*b])
                if events and not any(ev.approach_hour<600 and ev.clearing_hour>=360 for ev in events):
                    left = max(0,int(events[0].crossing_hour)-120)
                    _write_csv(DEST/f'{label}_supplement.csv',rows[left:left+240])
            for ev in events:
                if not 0<=ev.crossing_hour<HOURS.size:
                    continue
                i = round(ev.crossing_hour)
                window = rows[max(i-2,0):i+3]
                wet = any(r['mm']>0 for r in window)
                crossings.append(dict(**meta, **asdict(ev), wet=wet))
                if ev.front_kind and window and all(r['primary_system_id']==ev.system_id for r in window):
                    key = 'wet' if wet else 'dry'
                    if key not in examples or ev.crossing_hour<examples[key][0]:
                        examples[key] = ev.crossing_hour, window
        print(name,'complete',flush=True)
    world, site, base = first
    compare(base,weather(world,*rebuild(world),site),0)
    for row in totals:
        if row['category']=='desert':
            moist = next(t for t in totals if t['world']==row['world'] and
                         t['year']==row['year'] and t['category']=='tropical')
            row['passed'] &= row['final_wet']<moist['final_wet']
    for label,records in [('audit',totals),('trade',trade),('flow',daily),('crossings',crossings),
                          ('slopes',slopes),*((k,v[1]) for k,v in examples.items())]:
        keys = dict.fromkeys(k for row in records for k in row)
        _write_csv(DEST/(label+'.csv'),[keys | row for row in records])
    manifest.update(seconds=time.perf_counter()-start, failures=[(r['world'],r['category'],r['year'])
                    for r in totals if not r['passed']], examples=list(examples))
    (DEST/'manifest.json').write_text(json.dumps(manifest,indent=2))
    print(manifest['failures'], manifest['examples'], manifest['seconds'])


def rebuild(world, front_variety=False):
    bg, seas, systems = build(world, front_variety=front_variety)
    return bg, systems, seas


if __name__=='__main__':
    assert not allocate(np.ones(YEAR),0)[0].any()
    # A single extreme weight cannot create rain in a dry hour or another year.
    weights = np.zeros(2*YEAR)
    weights[:20] = 1
    weights[0] = 100
    weights[YEAR:YEAR+5] = 1
    amounts, _ = allocate(weights, 200)
    assert amounts[0] == 20 and np.isclose(amounts[:YEAR].sum(), 200)
    assert not amounts[weights == 0].any() and amounts[YEAR:].sum() == 100
    DEST.mkdir()
    run()
