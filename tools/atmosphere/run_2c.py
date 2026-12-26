# SPDX-License-Identifier: GPL-3.0-or-later
"""2C run 2. Clouds, strips, player views and HUD mockup from run 1's weather.

One process per world: python3 -B -m tools.atmosphere.run_2c 0|1|2, then `merge`.
"""
import csv
from dataclasses import asdict
import hashlib
import json
from pathlib import Path
import sys

import numpy as np

from . import run_2b as r, sky_2c as sky, weather_2b as w, words_2c as words
from .render_2c import player_view, strip, visible
from .run_1m import _write_csv
from .sea_2c import OUT as SEA

QUIET = None      # rain_2c sets the third rain correction here
OUT = Path(".local/atmosphere/2c/sky")
WINDOWS = dict(d15_25=(360, 600), d55_65=(1320, 1560))
EDGE = ('lower_slope', 'opposite_slope')
KIND = dict(coast='coast', interior='interior', lower_slope='mountain edge', opposite_slope='mountain edge')


def plain(v):
    return v.item() if isinstance(v, np.generic) else v


def read(path):
    def value(x):
        if x == '':
            return None
        if x in ('True', 'False'):
            return x == 'True'
        try:
            return float(x)
        except ValueError:
            return x
    with open(path) as file:
        return [{k: value(v) for k, v in row.items()} for row in csv.DictReader(file)]


def same(a, b, tol):
    for key in a:
        if a[key].dtype.kind == 'f':
            np.testing.assert_allclose(a[key], b[key], atol=tol, rtol=0)
        else:
            np.testing.assert_array_equal(a[key], b[key])


def notice(s, wet, crossing):
    """Hours of visible warning before the first rain or snow of a wet front, or None if it stayed dry."""
    t = round(crossing)
    hits = [i for i in range(max(0, t-2), min(len(wet), t+3)) if wet[i]]
    if not hits:
        return None
    first = hits[0]
    while first > 0 and wet[max(0, first-2):first].any():
        first -= 1
    seen = [i for i in range(max(0, first-24), first) if s['sign'][i] in ('streaks', 'veil', 'dark_bank')]
    return first-seen[0] if seen else 0


def run_world(k):
    lock = json.loads(r.LOCK.read_text())['sites']
    world, evidence = r.join(r.e.p.read_planetsmith_tsv(r.DEV[k])[0])
    name = evidence['world']
    fv = bool(QUIET and QUIET.get('fronts'))
    scale_upper = bool(QUIET and QUIET.get('scale_upper'))
    bg, seas, systems = r.build(world, fv)
    sites, fronts, spells, masks = [], [], [], []
    for site in [s for s in lock if s['world_id'] == name]:
        cat = site['category']
        meta = dict(world=name, category=cat, tile=site['tile_id'])

        def once(world, bg, systems, seas):
            rows, c, events, _ = w.weather(world, bg, systems, seas, site, True, QUIET)
            return rows, c, events, sky.sky(world, bg, seas, systems, site, rows, c, scale_upper=scale_upper)
        rows, c, events, s = once(world, bg, systems, seas)
        if k == 0 and cat == 'coast':
            other = r.join(r.e.p.read_planetsmith_tsv(r.DEV[1])[0])[0]
            away = next(x for x in lock if x['world_id'] == '11-dev-earth30' and x['category'] == 'coast')
            obg, oseas, osys = r.build(other, fv)
            orows, oc, _, _ = w.weather(other, obg, osys, oseas, away, True, QUIET)
            sky.sky(other, obg, oseas, osys, away, orows, oc, scale_upper=scale_upper)
            same(s, once(world, *r.rebuild(world, fv))[3], 0)        # after a world switch, from cold
            mixed = r.e.reorder(world, np.random.default_rng(7).permutation(world.tile_count))
            same(s, once(mixed, *r.rebuild(mixed, fv))[3], 1e-6)
        saved = read(SEA/f'{name}_{cat}.csv')
        wet = c['mm'] > 0
        checks = dict(
            ledger_kept=np.array_equal([x['mm'] for x in saved], c['mm'])
            and all(x['phase'] == p for x, p in zip(saved, c['phase'])),
            rain_shown=bool(np.array_equal(s['sign'] == 'rain', wet)),
            rain_has_cloud=bool((s['low'][wet] >= .5).all()),
            finite=all(np.isfinite(v).all() for v in s.values() if v.dtype.kind == 'f'),
            bounded=all(((s[q] >= 0) & (s[q] <= 1)).all() for q in ('low', 'mid', 'high', 'dark', 'mist', 'light', 'cover')),
            masked_quiet=bool((s['seen_high'][s['high_withheld']] == 0).all()))
        sites.append(dict(**meta, wet_hours=int(wet.sum()), least_cloud_in_rain=s['low'][wet].min(),
                          withheld_hours=int(s['high_withheld'].sum()), withheld_with_cloud=int((s['high_withheld'] & (s['high'] >= .12)).sum()),
                          **{'sign_'+g: int((s['sign'] == g).sum()) for g in sky.SIGNS}, **checks, passed=all(checks.values())))
        for e in events:
            if e.front_kind and 0 <= e.crossing_hour < w.HOURS.size-1:
                fronts.append(dict(**meta, system=e.system_id, hour=e.crossing_hour, notice_h=notice(s, wet, e.crossing_hour)))
        spells += [dict(**meta, sign=g, hour=i, wet=v) for g, i, v in sky.episodes(s['sign'], c['mm'])]
        for i, row in enumerate(rows):
            row.update(meta, **{q: v[i] for q, v in c.items()}, **{q: v[i] for q, v in s.items()})
        _write_csv(OUT/f'{name}_{cat}.csv', rows)
        _write_csv(OUT/f'{name}_{cat}_events.csv', [asdict(e) for e in events] or [dict(system_id=None)])
    (OUT/f'part_{k}.json').write_text(json.dumps(dict(sites=sites, fronts=fronts, spells=spells), default=plain))
    print(name, 'complete')


def compact(rows, texts, held=None):
    """Visible rows for the mockup. The page receives no ledger field."""
    out, day, last = [], 1, None
    for i, row in enumerate(rows):
        row = visible(row)
        hold = held is not None and held[i] and row['mm'] > 0
        if hold:
            row['mm'] = 0.
        hour = int(row['local_solar_hour'])
        if last is not None and hour < last:
            day += 1
        last = hour
        text = words.describe(row, hold)
        key = json.dumps(text)
        texts.setdefault(key, len(texts))
        angle = np.radians(row['high_toward'] if row['low'] < .06 else row['low_toward'])
        out.append(dict(day=day, hour=hour, text=texts[key], snow=row['phase'] == 'snow',
                        **{q: round(float(row[q]), 3) for q in ('sun', 'light', 'low', 'heaped', 'depth', 'dark', 'mist', 'cover', 'mm')},
                        high=round(row['seen_high'], 3), veil=round(max(row['seen_high'], row['seen_mid']), 3),
                        du=round(float(np.sin(angle)), 3), dv=round(float(np.cos(angle)), 3)))
    return out


def scenes(data):
    """First match in time order for each registered situation, over the nine main sites."""
    found = {}
    order = sorted(data)

    def earliest(options):
        return min(options, key=lambda o: o[0]) if (options := list(options)) else None
    fair, shift, clear, pair, twins, apart = [], [], [], [], [], []
    for key in order:
        rows, events = data[key]
        mm = np.array([x['mm'] for x in rows])
        cover = np.array([x['cover'] for x in rows])
        sign = [x['sign'] for x in rows]
        dry = np.concatenate([[0], np.cumsum(mm > 0)])
        total = np.concatenate([[0], np.cumsum(cover)])
        i = next((i for i in range(len(rows)-96) if dry[i+96] == dry[i] and total[i+96]-total[i] < .2*96), None)
        if i is not None:
            fair.append((i, key))
        for e in events:
            a, b, t = (int(round(e[q])) for q in ('approach_hour', 'clearing_hour', 'crossing_hour'))
            if a < 48 or b > len(rows)-60:
                continue
            if not mm[a:b+1].any() and any(rows[q]['turned'] and rows[q]['sun'] > .02 for q in range(a, b+1)):
                shift.append(((not e['front_kind'], t), key, e['system_id']))
            if e['front_kind'] and mm[max(0, t-2):t+3].any():
                after = next((q for q in range(t, min(t+24, len(rows)-4)) if all(s == 'clearing' for s in sign[q:q+4])
                              and all(rows[z]['sun'] > .02 for z in range(q, q+4))), None)
                if after is not None:
                    clear.append((after, key, e['system_id']))
        if key[1] == 'coast':
            inland = data[(key[0], 'interior')]
            for e in events:
                for g in inland[1]:
                    if e['system_id'] == g['system_id'] and e['front_kind'] and g['front_kind'] and g['crossing_hour'] > e['crossing_hour']:
                        a, b = int(round(e['crossing_hour'])), int(round(g['crossing_hour']))
                        if a >= 48 and b < len(rows)-60 and mm[a-2:a+3].any() and any(inland[0][q]['mm'] > 0 for q in range(b-2, b+3)):
                            pair.append((a, key, e['system_id'], b))
        later = [(g, i, wet) for g, i, wet in sky.episodes(np.array(sign), mm) if g in ('streaks', 'veil') and i >= 24
                 and (wet or dry[min(i+37, len(rows))] == dry[i])]
        apart += [(max(i, j), key, g, i, j) for g, i, a in later for q, j, b in later if a and not b and q == g and abs(i-j) >= 120]
        seen = {}
        for g, i, wet in sky.episodes(np.array(sign), mm):
            if g in ('streaks', 'veil') and i >= 24:
                seen.setdefault((g, wet), i)
        for g in ('streaks', 'veil'):
            if (g, True) in seen and (g, False) in seen:
                twins.append((max(seen[g, True], seen[g, False]), key, g, seen[g, True], seen[g, False]))
    found['fair'], found['dry_shift'], found['clearing'] = earliest(fair), earliest(shift), earliest(clear)
    found['two_colonies'], found['same_sign'] = earliest(pair), earliest(twins)
    found['same_sign_apart'] = earliest(apart)       # added after the run, not a mark
    return found


def write_page(path, texts, colonies, shown, **extra):
    names = dict(rain='Rain or snow', **{q: v[0] for q, v in words.GUIDE.items() if q != 'rain'})
    page = dict(text=[json.loads(q) for q in texts], colonies=colonies, scenes=shown, **extra,
                guide=[(names[q], *words.GUIDE[q][1:]) for q in sky.SIGNS if q != 'clear'] + [words.PALE, words.FEW])
    html = (Path(__file__).parent/'hud_2c.html').read_text().replace('/*DATA*/', json.dumps(page, separators=(',', ':'), default=plain))
    path.write_text(html)


def merge():
    parts = [json.loads((OUT/f'part_{k}.json').read_text()) for k in range(3)]
    sites, fronts, spells = ([row for p in parts for row in p[q]] for q in ('sites', 'fronts', 'spells'))
    for label, rows in (('sites', sites), ('fronts', fronts), ('spells', spells)):
        _write_csv(OUT/(label+'.csv'), rows)
    main = [s for s in json.loads(r.LOCK.read_text())['sites'] if s['role'] == 'primary']
    main.sort(key=lambda s: hashlib.sha256(f"{s['world_id']}{s['tile_id']}".encode()).hexdigest())
    data, number = {}, {}
    for i, s in enumerate(main):
        key = s['world_id'], s['category']
        stem = OUT/f'{key[0]}_{key[1]}'
        data[key] = read(stem.with_suffix('.csv')), [e for e in read(f'{stem}_events.csv') if e['system_id']]
        number[key] = i+1
    texts, colonies, key_file = {}, [], {}
    for key, n in number.items():
        rows, events = data[key]
        key_file[f'colony_{n}'] = dict(world=key[0], site=key[1])
        colonies.append(dict(name=f'Colony {n}', panes=[dict(rows=compact(rows[360:600], texts))]))
        spans = dict(WINDOWS)
        if not any(e['front_kind'] and 360 <= e['crossing_hour'] < 600 for e in events):
            first = next(e for e in events if e['front_kind'] and e['crossing_hour'] >= 120)
            at = int(first['crossing_hour'])-120
            spans['supplement'] = at, at+240
        for label, (a, b) in spans.items():
            player_view(rows[a:b], f'Colony {n}', OUT/'player'/f'colony_{n}_{label}.png')
            strip(rows[a:b], events, f'2C | {key[0]} | {key[1]} | {label}', OUT/'diagnostic'/f'{key[0]}_{key[1]}_{label}.png')
    found = scenes(data)
    shown, scene_key = [], {}

    def picture(tag, key, a, b, held=None, name=''):
        rows, events = data[key]
        a, b = max(0, a), min(len(rows), b)
        cut = None if held is None else held[a:b]
        player_view(rows[a:b], name, OUT/'scenes'/f'{tag}_player.png', cut)
        strip(rows[a:b], events, f'2C scene | {key[0]} | {key[1]} | {tag}', OUT/'scenes'/f'{tag}_diagnostic.png', cut)
        return dict(name=name, rows=compact(rows[a:b], texts, cut))
    veto = None
    if found['fair']:
        a, key = found['fair']
        shown.append(dict(name='Fair weather', panes=[picture('fair', key, a, a+96, name=f'Colony {number[key]}')]))
    if found['dry_shift']:
        (_, t), key, _ = found['dry_shift']
        shown.append(dict(name='Dry change of wind', panes=[picture('dry_shift', key, t-48, t+48, name=f'Colony {number[key]}')]))
    if found['two_colonies']:
        t, key, _, _ = found['two_colonies']
        inland = key[0], 'interior'
        shown.append(dict(name='One front, two colonies', note='The same front reaches the first colony, then the second.',
                          panes=[picture('two_colonies_first', key, t-48, t+72, name=f'Colony {number[key]}'),
                                 picture('two_colonies_second', inland, t-48, t+72, name=f'Colony {number[inland]}')]))
        rows = data[key][0]
        start = next(q for q in range(max(0, t-24), t+3) if rows[q]['mm'] > 0)-3
        held = np.zeros(len(rows), bool)
        held[start:start+36] = True
        lost = [dict(hour=q, mm=rows[q]['mm'], phase=rows[q]['phase'], reason='storyteller event forces dry weather')
                for q in range(start, start+36) if rows[q]['mm'] > 0]
        veto = dict(colony=number[key], start=start, hours=36, blocked_hours=len(lost), blocked_mm=sum(x['mm'] for x in lost))
        _write_csv(OUT/'veto.csv', lost)
        shown.append(dict(name='Interrupted by an event', note='Left: the weather as planned. Right: a storyteller event keeps it dry.',
                          panes=[picture('interruption_planned', key, start-24, start+72, name='As planned'),
                                 picture('interruption_blocked', key, start-24, start+72, held, 'Event keeps it dry')]))
    if found['clearing']:
        t, key, _ = found['clearing']
        shown.append(dict(name='Clearing', panes=[picture('clearing', key, t-36, t+36, name=f'Colony {number[key]}')]))
    for tag, title in (('same_sign_apart', 'Same sign, two endings'), ('same_sign', 'Same sign, same day')):
        if found[tag]:
            _, key, sign, a, b = found[tag]
            shown.append(dict(name=title, note='Both begin with the same sign. Move forward to see what follows.',
                              panes=[picture(tag+'_first', key, a-12, a+36, name='First time'),
                                     picture(tag+'_second', key, b-12, b+36, name='Second time')]))
    write_page(OUT/'hud.html', texts, colonies, shown)
    warned = {}
    fv_summary = {}
    for f in fronts:
        if f['category'] in KIND:
            k = KIND[f['category']]
            d = fv_summary.setdefault(k, dict(total_fronts=0, wet_fronts=0, dry_fronts=0))
            d['total_fronts'] += 1
            if f['notice_h'] is not None:
                d['wet_fronts'] += 1
                warned.setdefault(k, []).append(f['notice_h'])
            else:
                d['dry_fronts'] += 1
    for d in fv_summary.values():
        d['dry_share'] = round(d['dry_fronts'] / max(1, d['total_fronts']), 3)
    outcome = {}
    for q in spells:
        if q['category'] in KIND:
            outcome.setdefault(q['sign'], []).append(q['wet'])
    result = dict(
        sites_passed=sum(s['passed'] for s in sites), sites=len(sites),
        notice={k: dict(wet_fronts=len(v), warned_3h=sum(h >= 3 for h in v), median_h=float(np.median(v))) for k, v in warned.items()},
        front_variety=fv_summary,
        outcomes={k: dict(times=len(v), wet=sum(v)) for k, v in outcome.items()},
        scenes={k: v is not None for k, v in found.items() if k != 'same_sign_apart'}, veto=veto, withheld={f"{s['world']} {s['category']}": s['withheld_hours'] for s in sites})
    result['marks'] = dict(
        ledger_and_rain=result['sites_passed'] == len(sites) == 27,
        notice=set(warned) == {'coast', 'interior', 'mountain edge'} and all(v['warned_3h'] >= v['wet_fronts']/2 for v in result['notice'].values()),
        both_endings=set(outcome) == set(sky.UNCERTAIN) and all(.1 <= v['wet']/v['times'] <= .9 for v in result['outcomes'].values()),
        masks_used=any(s['withheld_with_cloud'] for s in sites), scenes=all(result['scenes'].values()))
    (OUT/'key.json').write_text(json.dumps(dict(colonies=key_file, scenes={k: v for k, v in found.items()}), indent=2, default=plain))
    (OUT/'result.json').write_text(json.dumps(result, indent=2, default=plain))
    print(json.dumps(result, indent=1, default=plain))


if __name__ == '__main__':
    if sys.argv[1] == 'merge':
        merge()
    else:
        OUT.mkdir(parents=True, exist_ok=True)
        assert not (OUT/f'part_{sys.argv[1]}.json').exists(), 'scored once already'
        run_world(int(sys.argv[1]))
