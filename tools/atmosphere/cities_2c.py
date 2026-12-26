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

OUT = Path(".local/atmosphere/2c/fronts/cities")
# 1991-2020 normals, January to December. Met Office (London Heathrow), NEA, JMA (Mishima, 6 km from Numazu) and CMA.
# rain_days thresholds differ: 1.0, 0.2, 1.0 and 0.1 mm.
CITIES = dict(
    London=dict(lon=-0.13, lat=51.51, elev=11, least=1.,
                temp=(5.2, 5.3, 7.6, 9.9, 13.3, 16.5, 18.7, 18.5, 15.7, 12.0, 8.0, 5.5),
                rain=(55.2, 40.9, 41.6, 43.7, 49.4, 45.1, 44.5, 49.5, 49.1, 68.5, 59.0, 55.2),
                days=(11.1, 8.5, 9.3, 9.1, 8.8, 8.2, 7.7, 7.5, 8.1, 10.8, 10.3, 10.2)),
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

# Used for tuning after a first fit to the three cities above failed at Berlin. Berlin counts 0.1 mm days.
# Mumbai is Colaba, whose published rain days name no threshold. India's usual 2.5 mm is used.
TUNING = dict(
    Berlin=dict(lon=13.50, lat=52.38, elev=46, least=.1,
                temp=(.7, 1.6, 4.6, 9.7, 14.2, 17.6, 19.6, 19.2, 14.7, 9.6, 4.9, 1.8),
                rain=(41.5, 30.0, 35.9, 27.7, 52.8, 60.2, 70.0, 52.4, 43.6, 40.3, 38.8, 39.1),
                days=(15.8, 13.9, 14.0, 10.9, 12.8, 12.4, 13.4, 12.7, 11.6, 13.6, 14.5, 16.4)),
    Mumbai=dict(lon=72.82, lat=18.90, elev=11, least=2.5,
                temp=(24.9, 25.5, 27.3, 29.2, 30.7, 29.3, 27.7, 27.5, 27.9, 29.1, 28.7, 26.7),
                rain=(.6, .4, .7, .2, 15.9, 506.0, 768.5, 471.9, 355.6, 81.7, 8.5, 3.4),
                days=(.1, .1, .1, 0, .6, 14.1, 22.1, 20.2, 14.0, 3.6, .5, .3)))
# First held out. Sapporo then failed and prompted sea-effect snow, so all three count as tuning.
SECOND = {
    'New York': dict(lon=-73.97, lat=40.78, elev=40, least=.25,
                     temp=(.9, 2.2, 6.0, 12.1, 17.3, 22.2, 25.3, 24.5, 20.7, 14.4, 8.9, 3.9),
                     rain=(92.5, 81.0, 109.0, 103.9, 100.6, 115.3, 116.8, 115.8, 109.5, 111.3, 90.9, 111.3),
                     days=(10.8, 10.0, 11.1, 11.4, 11.5, 11.2, 10.5, 10.0, 8.8, 9.5, 9.2, 11.4)),
    'Sapporo': dict(lon=141.33, lat=43.06, elev=17, least=.5,
                    temp=(-3.2, -2.7, 1.1, 7.3, 13.0, 17.0, 21.1, 22.3, 18.6, 12.1, 5.2, -.9),
                    rain=(108.4, 91.9, 77.6, 54.6, 55.5, 60.4, 90.7, 126.8, 142.2, 109.9, 113.8, 114.5),
                    days=(22.1, 19.2, 18.3, 12.3, 10.2, 9.3, 9.4, 10.5, 11.7, 14.0, 18.3, 19.9)),
    'Darwin': dict(lon=130.89, lat=-12.42, elev=30, least=1.,
                   temp=(28.4, 28.3, 28.4, 28.3, 27.0, 25.1, 24.8, 25.6, 27.8, 29.2, 29.4, 29.1),
                   rain=(470.7, 412.4, 313.7, 105.1, 20.7, 2.1, .9, .8, 14.3, 68.9, 143.5, 279.3),
                   days=(19.6, 18.2, 16.8, 7.6, 1.7, .2, .1, .2, 1.5, 5.5, 10.1, 15.0))}
# Held out until the last step, when Vladivostok came out too dry and the storm belt was widened. Vladivostok lists rain and snow days apart, so the larger of the two is a lower bound.
THIRD = dict(
    Halifax=dict(lon=-63.58, lat=44.65, elev=70, least=.2,
                 temp=(-4.1, -3.6, -.2, 4.9, 10.1, 15.2, 18.8, 19.1, 15.5, 9.9, 4.8, -.8),
                 rain=(139.7, 110.1, 132.5, 118.3, 119.1, 111.8, 110.3, 96.4, 108.9, 124.3, 151.4, 145.1),
                 days=(13.8, 11.6, 13.1, 15.2, 15.8, 13.6, 12.1, 11.1, 11.7, 14.1, 15.3, 14.5)),
    Vladivostok=dict(lon=131.93, lat=43.12, elev=183, least=.1,
                     temp=(-11.9, -8.1, -1.5, 5.3, 10.0, 13.8, 18.1, 20.0, 16.3, 9.2, -.7, -9.2),
                     rain=(12, 16, 27, 43, 97, 105, 159, 176, 103, 67, 36, 19),
                     days=(7, 8, 11, 13, 20, 22, 22, 19, 14, 12, 7, 9)))
# ERA5 daily rain and temperature 2001-2020 from Open-Meteo, days of 1 mm or more. Used to tune the fourth correction.
DRY = {
    'Phoenix': dict(lon=-112.0, lat=33.43, elev=343, least=1.,
        temp=(11.7, 13.5, 18.2, 22.6, 27.7, 33.5, 35.2, 34.3, 30.9, 24.2, 17.4, 11.2),
        rain=(29.9, 32.0, 18.6, 6.5, 4.0, 2.0, 17.7, 20.8, 25.7, 19.4, 16.7, 27.8),
        days=(3.4, 3.6, 2.1, 1.2, 0.7, 0.3, 3.9, 3.5, 3.0, 2.0, 1.8, 3.9)),
    'Alice Springs': dict(lon=133.89, lat=-23.8, elev=545, least=1.,
        temp=(30.4, 29.3, 26.6, 22.9, 16.9, 12.6, 12.8, 15.7, 21.0, 24.8, 27.6, 29.2),
        rain=(45.6, 28.6, 22.2, 6.4, 14.4, 6.8, 10.0, 3.5, 7.5, 14.2, 20.8, 38.8),
        days=(4.2, 3.5, 3.0, 0.8, 1.4, 1.4, 1.2, 0.8, 1.4, 1.9, 3.9, 4.7)),
}
# Same source. Looked at once, after the fourth correction's values were fixed.
UNSEEN = {
    'Riyadh': dict(lon=46.73, lat=24.7, elev=613, least=1.,
        temp=(14.0, 17.0, 21.5, 26.7, 32.4, 34.9, 36.3, 36.1, 32.9, 27.7, 20.4, 15.1),
        rain=(6.9, 7.8, 8.8, 17.1, 2.2, 0.0, 0.0, 0.0, 0.0, 0.3, 14.0, 9.4),
        days=(1.3, 1.6, 1.9, 2.9, 0.7, 0.0, 0.0, 0.0, 0.0, 0.1, 2.2, 1.7)),
    'Karachi': dict(lon=67.13, lat=24.9, elev=24, least=1.,
        temp=(19.1, 21.4, 25.0, 28.1, 29.8, 30.4, 29.3, 28.2, 28.2, 28.1, 25.0, 20.6),
        rain=(3.2, 3.3, 2.5, 0.9, 0.3, 10.1, 49.9, 74.0, 20.8, 2.8, 1.7, 3.3),
        days=(0.8, 0.6, 0.6, 0.3, 0.0, 1.6, 4.8, 4.8, 2.0, 0.6, 0.2, 0.5)),
    'Denver': dict(lon=-104.66, lat=39.83, elev=1654, least=1.,
        temp=(-1.9, -1.1, 4.5, 9.0, 14.0, 20.9, 24.3, 22.7, 18.4, 10.3, 3.7, -2.1),
        rain=(13.9, 16.4, 35.5, 52.8, 67.5, 38.0, 33.2, 31.4, 30.0, 31.9, 16.4, 16.0),
        days=(3.8, 4.2, 5.5, 8.2, 9.6, 7.0, 6.3, 5.5, 4.7, 5.0, 4.0, 3.6)),
}
# Same source, for the fifth correction. The first five tuned it. Calgary's look-alike tiles are coastal, so its rain is not comparable.
COLD = {
    'Irkutsk': dict(lon=104.35, lat=52.27, elev=484, least=1.,
        temp=(-19.1, -15.6, -6.1, 3.0, 9.8, 17.0, 19.1, 16.9, 10.5, 1.9, -7.4, -16.2),
        rain=(6.4, 4.9, 11.9, 20.6, 40.2, 66.8, 96.3, 91.1, 57.9, 23.8, 11.2, 10.3),
        days=(2.2, 1.6, 4.0, 5.4, 9.2, 10.7, 12.7, 11.1, 9.9, 5.6, 3.4, 3.8)),
    'Harbin': dict(lon=126.53, lat=45.8, elev=119, least=1.,
        temp=(-18.0, -12.8, -2.5, 7.2, 15.0, 20.9, 23.1, 21.6, 15.9, 7.1, -4.2, -15.0),
        rain=(3.5, 6.1, 14.0, 29.0, 64.1, 96.7, 140.3, 123.8, 63.4, 30.8, 16.9, 7.3),
        days=(1.1, 1.8, 3.4, 5.5, 9.0, 12.6, 14.6, 12.6, 8.4, 5.6, 3.7, 2.0)),
    'Calgary': dict(lon=-114.07, lat=51.05, elev=1049, least=1.,
        temp=(-7.3, -6.9, -2.3, 3.6, 9.6, 13.8, 17.3, 16.2, 11.2, 4.2, -2.6, -7.8),
        rain=(11.9, 13.7, 20.5, 41.3, 66.5, 105.1, 57.3, 61.5, 44.2, 26.3, 19.9, 14.7),
        days=(3.5, 4.3, 6.2, 8.3, 10.6, 13.8, 10.6, 9.7, 7.8, 6.8, 4.9, 4.0)),
    'Odesa': dict(lon=30.73, lat=46.48, elev=63, least=1.,
        temp=(-0.2, 0.8, 4.7, 10.1, 16.8, 21.4, 24.1, 24.0, 18.6, 12.3, 7.0, 2.1),
        rain=(41.7, 29.8, 33.1, 27.7, 37.6, 46.4, 34.4, 30.7, 35.0, 40.0, 29.8, 29.8),
        days=(6.7, 5.7, 7.2, 6.0, 7.3, 7.8, 5.8, 3.9, 5.2, 5.5, 5.4, 5.8)),
    'Yakutsk': dict(lon=129.73, lat=62.03, elev=97, least=1.,
        temp=(-36.3, -32.1, -16.8, -3.5, 8.1, 17.1, 20.1, 16.2, 6.7, -6.2, -24.1, -35.8),
        rain=(2.5, 2.1, 4.9, 11.2, 24.0, 25.0, 44.7, 47.4, 37.5, 15.9, 10.3, 2.3),
        days=(0.8, 0.7, 1.4, 3.4, 7.0, 5.9, 7.3, 8.0, 8.1, 5.0, 3.4, 0.8)),
}
# Looked at once before the last change, which only affects very dry places.
COLD_UNSEEN = {
    'Ulaanbaatar': dict(lon=106.9, lat=47.92, elev=1299, least=1.,
        temp=(-19.2, -15.1, -5.6, 2.8, 9.1, 16.0, 18.6, 16.2, 9.8, 1.0, -8.9, -16.7),
        rain=(1.6, 3.3, 8.3, 13.2, 38.2, 54.1, 64.3, 64.3, 32.1, 14.3, 7.2, 2.1),
        days=(0.6, 1.1, 2.3, 3.8, 7.0, 9.1, 10.3, 9.9, 6.2, 3.9, 2.5, 0.8)),
    'Fairbanks': dict(lon=-147.72, lat=64.84, elev=136, least=1.,
        temp=(-19.7, -14.5, -10.7, 0.6, 10.6, 16.5, 17.5, 14.4, 7.9, -1.2, -12.8, -17.4),
        rain=(10.1, 10.6, 7.9, 12.4, 23.2, 50.6, 68.3, 63.1, 40.0, 19.6, 17.1, 11.4),
        days=(3.5, 3.8, 2.6, 3.5, 6.0, 10.6, 10.8, 11.1, 8.2, 5.1, 4.8, 3.8)),
    'Astana': dict(lon=71.43, lat=51.17, elev=357, least=1.,
        temp=(-14.6, -12.7, -4.3, 6.2, 14.3, 19.4, 20.2, 19.3, 12.9, 4.5, -4.6, -12.0),
        rain=(14.5, 16.2, 24.2, 27.1, 32.4, 45.8, 58.2, 31.7, 22.7, 29.7, 29.1, 20.6),
        days=(4.7, 4.7, 6.7, 7.0, 7.3, 8.9, 11.8, 7.0, 4.8, 6.5, 7.0, 6.5)),
}
EVERY = {**CITIES, **TUNING, **SECOND, **THIRD, **DRY, **UNSEEN, **COLD, **COLD_UNSEEN}
SEASONS = dict(winter=(11, 0, 1), spring=(2, 3, 4), summer=(5, 6, 7), autumn=(8, 9, 10))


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
    for name, c in EVERY.items():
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
        ledger = run_2c.read(OUT/f'{name}.csv')
        for year in range(3):
            rows = ledger[1440*year:1440*(year+1)]
            shown = run_2c.compact(rows, texts)
            when = [names[q] for q in month(np.arange(len(rows))/24)]
            for x, q in zip(shown, when):
                x['month'] = q
            jumps = [(q, when.index(q)) for q in ('April', 'June', 'July', 'October', 'January', 'February')]
            views.append(dict(name=f'{name}, year {year+1}', panes=[dict(rows=shown)], jumps=jumps))
    run_2c.write_page(OUT/'hud_cities.html', texts, views, [],
                      intro='Three game years of 60 days each in three real places. Each month lasts five days. Jump to a month or press Play.')


def main():
    a = trace.a
    data, cache, _ = a.p.load_verified_1b_cache()
    grid, _, _ = a.p.build_earth_inputs(data, cache, a.p.load_reference())
    bg, seas = trace.prepare(grid, 0)
    systems = f.generate_systems(bg, 0, w.HOURS.size, r.MODE, front_variety=True)
    guess = lookalikes()
    OUT.mkdir(parents=True, exist_ok=True)
    summary = {}
    for name, c in EVERY.items():
        one = lambda v: np.array([float(v)])
        g = guess[name]
        world = SimpleNamespace(tile_ids=np.array([0]), lon_deg=one(c['lon']), lat_deg=one(c['lat']), elevation_m=one(c['elev']),
                                winter_temp_c=one(min(c['temp'])), summer_temp_c=one(max(c['temp'])),
                                annual_rainfall_mm=one(sum(c['rain'])), aridity_moisture=one(g['aridity_moisture']),
                                continentality=one(g['continentality']), monsoon_strength=one(g['monsoon_strength']),
                                seed=0, is_land=np.array([True]))
        site = dict(tile_id=0)
        rows, cols, events, _ = w.weather(world, bg, systems, seas, site, True, w.FRONTS)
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
        winter = np.isin(month(np.arange(len(rows))/24), SEASONS['winter']) & (cols['mm'] > 0)
        length = np.array((31, 28.25, 31, 30, 31, 30, 31, 31, 30, 31, 30, 31))
        season = {q: dict(real=round(float((np.array(c['days'])/length)[list(v)].mean()), 2), model=round(float(wet[np.isin(m, v)].mean()), 2),
                          real_rain=round(float(np.array(c['rain'])[list(v)].sum()/sum(c['rain'])), 2),
                          model_rain=round(float(days[np.isin(m, v)].sum()/days.sum()), 2)) for q, v in SEASONS.items()}
        yearly = [days[60*y:60*y+60].sum(axis=1) for y in range(3)]
            fronts_in = [e for e in events if bool(e.front_kind) and 0 <= e.crossing_hour < 4320]
            dry_fronts = sum(not any(cols['mm'][max(0, round(e.crossing_hour)-2):min(len(cols['mm']), round(e.crossing_hour)+3)] > 0) for e in fronts_in)
            summary[name] = dict(
            wettest_day_share=round(float(np.median([v.max()/v.sum() for v in yearly])), 2), wettest_day_mm=round(float(days.sum(axis=1).max())),
            seasons=season, winter_snow=round(float((cols['phase'][winter] == 'snow').mean()), 2) if winter.any() else None,
            inputs=g, real_share=round(sum(c['days'])/365.25, 2), model_share=round(float(wet.mean()), 2),
            real_by_month=[round(float(x), 2) for x in np.array(c['days'])/length], model_by_month=by(wet),
            real_rain_by_month=[round(x/sum(c['rain']), 2) for x in c['rain']],
            model_rain_by_month=[round(float(days[m == q].sum()/days.sum()), 2) for q in range(12)],
            rain_by_3h=[round(float(cols['mm'][(hour >= q) & (hour < q+3)].sum()/cols['mm'].sum()), 2) for q in range(0, 24, 3)],
            starts_10_14=round(float(np.mean([10 <= x < 14 for x in start])), 2), wet_hours_on_wet_day=float(np.median((days[wet] > 0).sum(axis=1))),
            longest_wet_run=max(map(len, ''.join('x' if x else ' ' for x in wet).split())),
            longest_dry_run=max(map(len, ''.join(' ' if x else 'x' for x in wet).split())),
            fronts_per_year=round(len(fronts_in)/3, 1),
            dry_fronts_per_year=round(dry_fronts/3, 1),
            dry_front_share=round(dry_fronts/len(fronts_in), 2) if fronts_in else None,
            share_by_cause={q: round(float(cols['mm'][cols['cause'] == q].sum()/cols['mm'].sum()), 2) for q in np.unique(cols['cause'])})
    page()
    (OUT/'summary.json').write_text(json.dumps(summary, indent=2))
    for name, x in summary.items():
        print(name, json.dumps(x))


if __name__ == '__main__':
    main()
