# SPDX-License-Identifier: GPL-3.0-or-later
"""Run the unchanged 2B/2C weather at three real places on the Earth test grid.

Position, temperature and yearly rain are real. Dampness, distance inland and monsoon strength are
game inputs with no Earth record here, so they are the medians of the generated tiles nearest in climate.
"""
import csv
import json
from pathlib import Path
from types import SimpleNamespace

import numpy as np

from . import run_2b as r, run_2c, sky_2c as sky, systems_2a as f, trace_2b as trace, weather_2b as w

OUT = Path(".local/atmosphere/2c/cities")
# 1991-2020 normals, January to December. NEA, JMA (Mishima, 6 km from Numazu) and CMA.
# rain_days thresholds differ: 0.2, 1.0 and 0.1 mm.
CITIES = dict(
    Singapore=dict(lon=103.98, lat=1.37, elev=5, least=.2,
                   temp=(26.8, 27.3, 27.8, 28.2, 28.6, 28.5, 28.2, 28.1, 28.0, 27.9, 27.2, 26.8),
                   rain=(221.6, 105.1, 151.7, 164.3, 164.3, 135.3, 146.6, 146.9, 124.9, 168.3, 252.3, 331.9),
                   days=(13, 9, 12, 15, 15, 13, 14, 14, 13, 15, 19, 19)),
    Numazu=dict(lon=138.86, lat=35.10, elev=10, least=1.,
                temp=(5.9, 6.8, 10.0, 14.6, 19.0, 22.3, 26.0, 27.3, 24.0, 18.5, 13.2, 8.2),
                rain=(73.2, 91.6, 154.9, 152.8, 158.7, 212.7, 223.4, 168.5, 241.8, 215.7, 110.7, 65.1),
                days=(5.8, 6.3, 10.4, 10.0, 9.8, 11.7, 10.5, 8.3, 10.8, 10.1, 7.7, 6.1)),
    Beijing=dict(lon=116.40, lat=39.90, elev=44, least=.1,
                 temp=(-2.7, .6, 7.5, 15.1, 21.3, 25.3, 27.2, 26.1, 21.2, 13.8, 5.2, -1.0),
                 rain=(2.2, 5.8, 8.6, 21.7, 36.1, 72.4, 169.7, 113.4, 53.7, 28.7, 13.5, 2.2),
                 days=(1.6, 2.3, 3.0, 4.7, 6.0, 10.0, 11.9, 10.5, 7.1, 5.2, 2.9, 1.6)))


def month(day):
    """Calendar month of a game day. The model is warmest in the north on day 20, taken as late July."""
    return (6+np.floor((np.asarray(day) % 60-17.5)/5).astype(int)) % 12


def lookalikes(count=60):
    parts = []
    for k in range(3):
        world, _ = r.join(r.e.p.read_planetsmith_tsv(r.DEV[k])[0])
        land = world.is_land
        parts.append(np.stack([v[land] for v in (abs(world.lat_deg), world.winter_temp_c, world.summer_temp_c,
                     world.annual_rainfall_mm, world.aridity_moisture, world.continentality, world.monsoon_strength)]))
    v = np.concatenate(parts, axis=1)
    out = {}
    for name, c in CITIES.items():
        gap = ((v[0]-abs(c['lat']))/5)**2+((v[1]-min(c['temp']))/3)**2+((v[2]-max(c['temp']))/3)**2 \
            + (np.log((v[3]+20)/(sum(c['rain'])+20))/.2)**2
        near = np.argsort(gap)[:count]
        out[name] = dict(zip(('aridity_moisture', 'continentality', 'monsoon_strength'), np.median(v[4:, near], axis=1).tolist()),
                         typical_gap=float(np.sqrt(np.median(gap[near]))),
                         typical=np.median(v[:4, near], axis=1).round(1).tolist())
    return out


def page():
    names = 'January February March April May June July August September October November December'.split()
    texts, views = {}, []
    for name in CITIES:
        rows = run_2c.read(OUT/f'{name}.csv')[:1440]
        shown = run_2c.compact(rows, texts)
        when = [names[q] for q in month(np.arange(len(rows))/24)]
        for x, q in zip(shown, when):
            x['month'] = q
        jumps = [(q, when.index(q)) for q in ('April', 'July', 'October', 'January')]
        views.append(dict(name=name, panes=[dict(rows=shown)], jumps=jumps))
    run_2c.write_page(OUT/'hud_cities.html', texts, views, [],
                      intro='One game year of 60 days in three real places. Each month lasts five days. Jump to a month or press Play.')


def main():
    a = trace.a
    data, cache, _ = a.p.load_verified_1b_cache()
    grid, _, _ = a.p.build_earth_inputs(data, cache, a.p.load_reference())
    bg, seas = trace.prepare(grid, 0)
    systems = f.generate_systems(bg, 0, w.HOURS.size, r.MODE)
    guess = lookalikes()
    OUT.mkdir(parents=True, exist_ok=True)
    summary = {}
    for name, c in CITIES.items():
        one = lambda v: np.array([float(v)])
        g = guess[name]
        world = SimpleNamespace(tile_ids=np.array([0]), lon_deg=one(c['lon']), lat_deg=one(c['lat']), elevation_m=one(c['elev']),
                                winter_temp_c=one(min(c['temp'])), summer_temp_c=one(max(c['temp'])),
                                annual_rainfall_mm=one(sum(c['rain'])), aridity_moisture=one(g['aridity_moisture']),
                                continentality=one(g['continentality']), monsoon_strength=one(g['monsoon_strength']),
                                seed=0, is_land=np.array([True]))
        site = dict(tile_id=0)
        rows, cols, events, _ = w.weather(world, bg, systems, seas, site, True)
        s = sky.sky(world, bg, seas, systems, site, rows, cols)
        for i, row in enumerate(rows):
            row.update({q: v[i] for q, v in cols.items()}, **{q: v[i] for q, v in s.items()})
        with open(OUT/f'{name}.csv', 'w', newline='') as file:
            out = csv.DictWriter(file, rows[0].keys())
            out.writeheader()
            out.writerows(rows)
        hour = np.array([x['local_solar_hour'] for x in rows])
        first = int(np.argmin(hour[:24]))
        n = (len(rows)-first)//24
        days = cols['mm'][first:first+24*n].reshape(n, 24)
        m = month((np.arange(n)*24+first+12)/24)
        wet = days.sum(axis=1) >= c['least']
        start = [int(hour[i]) for i in range(1, len(rows)) if cols['mm'][i] > 0 and cols['mm'][i-1] == 0]
        length = np.array((31, 28.25, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31))
        by = lambda v: [round(float(v[m == q].mean()), 2) for q in range(12)]
        summary[name] = dict(
            inputs=g, real_share=round(sum(c['days'])/365.25, 2), model_share=round(float(wet.mean()), 2),
            real_by_month=[round(float(x), 2) for x in np.array(c['days'])/length], model_by_month=by(wet),
            real_rain_by_month=[round(x/sum(c['rain']), 2) for x in c['rain']],
            model_rain_by_month=[round(float(days[m == q].sum()/days.sum()), 2) for q in range(12)],
            rain_by_3h=[round(float(cols['mm'][(hour >= q) & (hour < q+3)].sum()/cols['mm'].sum()), 2) for q in range(0, 24, 3)],
            starts_10_14=round(float(np.mean([10 <= x < 14 for x in start])), 2), wet_hours_on_wet_day=float(np.median((days[wet] > 0).sum(axis=1))),
            longest_wet_run=max(map(len, ''.join('x' if x else ' ' for x in wet).split())),
            longest_dry_run=max(map(len, ''.join(' ' if x else 'x' for x in wet).split())),
            fronts_per_year=round(sum(bool(e.front_kind) and 0 <= e.crossing_hour < 4320 for e in events)/3, 1),
            share_by_cause={q: round(float(cols['mm'][cols['cause'] == q].sum()/cols['mm'].sum()), 2) for q in np.unique(cols['cause'])})
    page()
    (OUT/'summary.json').write_text(json.dumps(summary, indent=2))
    for name, x in summary.items():
        print(name, json.dumps(x))


if __name__ == '__main__':
    main()
