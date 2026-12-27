# SPDX-License-Identifier: GPL-3.0-or-later
"""Why tropical winds differ between the Earth input and generated worlds. Read-only.

Reproduces docs/atmosphere/3a-tropics.md. No track, tuning or change to a frozen model.
"""
from dataclasses import replace

import numpy as np

from . import run_3a as a, tracks_3a2 as t
from .calendar_3a2 import OWN
from .trades_3a2 import Trade

TEMPS = [f't_sl_{k}{s}' for k in ('', 'land_', 'water_') for s in ('winter', 'summer')]
BANDS = (0, 5), (5, 10), (10, 15), (15, 20), (20, 30), (30, 40)


def bands(grid, low=5, high=20):
    """Ocean area weights for the north and south tropics."""
    lat = grid.lat_centers
    area = np.cos(np.radians(lat))[:, None]*(grid.ocean_frac > .5)
    return [area*((lat*s >= low) & (lat*s < high))[:, None] for s in (1, -1)]


def mean(x, w):
    return float((x*w).sum()/w.sum())


def warm(day, sign):
    """Local spring, summer, autumn, winter index for a sample date."""
    return (a.e.DAYS.index(day)+(0 if sign > 0 else 2)) % 4


def winds(grid, field=None):
    """Lower and upper eastward wind, hemisphere by local season."""
    field = a.fields(grid) if field is None else field
    out = np.empty((2, 2, 4))
    for h, w in enumerate(bands(grid)):
        for k, day in enumerate(a.e.DAYS):
            for level in range(2):
                out[level, h, warm(day, 1-2*h)] = mean(field[level][k][0], w)
    return out


def swap(grid, donor):
    """Give a grid the donor's average temperature at every latitude, keeping its own east-west contrasts."""
    change = {}
    for k in TEMPS:
        season = k.rsplit('_', 1)[1]
        delta = getattr(donor, 't_sl_'+season).mean(axis=1)-getattr(grid, 't_sl_'+season).mean(axis=1)
        change[k] = getattr(grid, k)+delta[:, None]
    return replace(grid, **change)


def straight(grid):
    return replace(grid, belt_lat_grid=np.repeat(grid.lat_centers[:, None], len(grid.lon_centers), axis=1))


def show(label, w):
    text = ' | '.join(f'{n} '+' '.join(f'{v:+5.1f}' for v in w[level].ravel()) for level, n in enumerate(('lower', 'upper')))
    print(f'{label:34s} {text} | mean {w[0].mean():+.1f} / {w[1].mean():+.1f}')


def heading(name, field, births, arm='UV'):
    """First steering direction at the 1.1 births, with wobble and drift. No track is integrated."""
    flow = t.Winds(name)
    assert flow.flow.shape == (4, 4, *field.shape[-2:])
    flow.flow = np.concatenate([field[0], field[1]], axis=1)
    band = Trade(flow, arm, OWN)
    return [band.sample(*b)[1][0]+t.drift(b[1], 2)[0] for b in births]


def main():
    data, cache, _ = a.p.load_verified_1b_cache()
    ref = a.p.load_reference()
    earth, inputs = a.p.build_earth_inputs(data, cache, ref)[:2]
    observed = inputs['observed_temperature'][5][1]
    worlds = {path.stem.removeprefix('full-local-weather-'): a.e.load_world(path)[1] for path in a.r.DEV}
    grids = dict(Earth=earth, **worlds)

    print('Yearly mean sea-level temperature by latitude, C, both hemispheres')
    profile = {}
    for name, g in grids.items():
        yearly = (g.t_sl_winter+g.t_sl_summer)/2
        lat = abs(g.lat_centers)
        profile[name] = [np.average(yearly.mean(axis=1)[(lat >= lo) & (lat < hi)]) for lo, hi in BANDS]
        print(f'{name:16s}', ' '.join(f'{lo}-{hi}: {v:5.1f}' for (lo, hi), v in zip(BANDS, profile[name])))

    lat = abs(earth.lat_centers)
    print('Earth observed  ', ' '.join(f'{lo}-{hi}: {np.average(observed.mean(axis=1)[(lat >= lo) & (lat < hi)]):5.1f}' for lo, hi in BANDS))

    print('\nEastward wind m/s over ocean 5-20, N spring summer autumn winter then S the same')
    show('ERA5', winds(earth, a.reference(earth, ref)))
    for name, g in grids.items():
        show(name, winds(g))
    print('\nOne thing swapped at a time')
    for name, g in worlds.items():
        show(name+' Earth temperature', winds(swap(g, earth)))
        show(name+' straight belts', winds(straight(g)))
        show(name+' both', winds(straight(swap(g, earth))))
    for name, g in worlds.items():
        show('Earth, temperature of '+name, winds(swap(earth, g)))

    print('\nShare of the 425 births first steered east, and mean eastward motion m/s')
    calendar = t.calendar()
    births = {n: [c[0] for c in calendar[n].values() if c[0][2] >= 0] for n in worlds}
    with np.load(t.OUT/'11-dev.npz') as saved:
        assert np.allclose(saved['lo'], a.fields(worlds['11-dev'])[0])
    cases = {'as built': lambda g: g, 'Earth temperature': lambda g: swap(g, earth), 'straight belts': straight,
             'both': lambda g: straight(swap(g, earth))}
    for label, change in cases.items():
        fields = {n: a.fields(change(g)) for n, g in worlds.items()}
        for arm in ('W1', 'UV'):
            u = np.concatenate([heading(n, f, births[n], arm) for n, f in fields.items()])
            print(f'{label:18s} {arm:3s} {np.mean(u >= 0):.0%} {u.mean():+.2f}')

    print('\nLower wind through the model steps, mean of both hemispheres and all seasons')
    for name, g in grids.items():
        steps = a.e.ladder(g)[0]
        w = bands(g)
        print(f'{name:16s}', ' '.join(f'{k} {np.mean([mean(a.wind(s[d], "lower")[0], m) for d in a.e.DAYS for m in w]):+.1f}'
                                      for k, s in steps.items()))


if __name__ == '__main__':
    main()
