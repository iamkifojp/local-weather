# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline spherical trajectory experiment. Input calendar supplies births only."""
import csv
from itertools import groupby, pairwise
import json
from math import (asin, atan2, cos, degrees, exp, floor, hypot, isfinite,
                  pi, radians, sin, tanh, tau)
from statistics import median
from time import perf_counter

import numpy as np

from .motion_3a2 import OUT, WEIGHTS, a, save

HOUR = 2500
DAY = 24*HOUR
YEAR = 60*DAY
PHYSICAL = .0324


def move(x, y, u, v, factor):
    """Great circle step with endpoint tangent. Fractional factors interpolate."""
    speed = hypot(u, v)
    if not speed:
        return x, y, u, v
    arc, lat = radians(speed*factor), radians(y)
    s, c = sin(arc), cos(arc)
    e, n = u/speed, v/speed
    z = sin(lat)*c + cos(lat)*s*n
    dx = atan2(e*s, cos(lat)*c - sin(lat)*s*n)
    heading = atan2(e*cos(lat), n*cos(lat)*c - sin(lat)*s)
    return ((x+degrees(dx)+180) % 360-180, degrees(asin(max(-1, min(z, 1)))),
            speed*sin(heading), speed*cos(heading))


def relax(old, target, dt):
    f = exp(-dt/12) if old is not None else 0
    u, v = target if old is None else tuple(f*x+(1-f)*y for x, y in zip(old, target))
    scale = 30/max(30, hypot(u, v))
    return u*scale, v*scale


def drift(lat, d):
    return -0.6*d*tanh(abs(lat)/5), .8*d*tanh(lat/5)


def advance(power, land, sea, dt, pace, tile):
    distance = pace*dt
    if land < 1 and isfinite(sea):
        limit = .825*(.4+.6*min(1, max(0, (sea-26)/6)))
        if sea < 26:
            power *= exp(-.006*(26-sea)*distance*(1-land))
        elif power < limit:
            power = limit-(limit-power)*exp(-2*dt/24*(1-land))
    return power*.93**(distance*land/tile)


def fixtures():
    rows = []
    for dt in (6, 12):
        for transition, d, sign in [(20, 2, 1), (20, 0, 1), (24, 2, 1), (20, 2, -1)]:
            x, y, old = -179., 12.*sign, None
            turn = None
            for h in range(0, 336, dt):
                du, dv = drift(y, d)
                u, v = relax(old, (min(6, max(-6, abs(y)-transition))+du, dv), dt)
                if u >= 0 and turn is None:
                    turn = h, y
                x, y, *old = move(x, y, u, v, dt*PHYSICAL)
            rows.append(dict(hours=dt, transition=transition, drift=d, sign=sign,
                             turn=turn[0] if turn else "", latitude=turn[1] if turn else "", x=x, y=y))
        first, still, late, south = rows[-4:]
        assert first["turn"] and not still["turn"] and late["turn"] > first["turn"]
        assert late["latitude"] > first["latitude"] and first["turn"] == south["turn"]
        assert abs(first["latitude"]+south["latitude"]) < 1e-8
        assert abs(first["x"]-south["x"])+abs(first["y"]+south["y"]) < 1e-8
    save("fixtures", rows)


class Winds:
    def __init__(self, name):
        with np.load(OUT/(name+".npz")) as data:
            self.flow = np.concatenate([data["lo"], data["hi"]], axis=1)
            self.x0, self.y0 = data["lon"][0], data["lat"][0]
            self.step = 360/len(data["lon"])
        assert tuple(a.e.DAYS) == (5, 20, 35, 50)

    def __call__(self, x, y, tick):
        t = (tick % YEAR/DAY-5)/15
        i = floor(t)
        b = t-i
        col = (x-self.x0)/self.step
        row = np.clip((y-self.y0)/self.step, 0, self.flow.shape[2]-1)
        j, k = floor(col), min(floor(row), self.flow.shape[2]-2)
        fx, fy = col-j, row-k
        def sample(index):
            field = self.flow[index % 4]
            left, right = j % field.shape[2], (j+1) % field.shape[2]
            return ((1-fy)*((1-fx)*field[:, k, left]+fx*field[:, k, right]) +
                    fy*((1-fx)*field[:, k+1, left]+fx*field[:, k+1, right]))
        return (1-b)*sample(i)+b*sample(i+1)


class Surface:
    """1.1 hemisphere-specific one-degree cells and displacement tables."""
    def __init__(self, path):
        with path.open() as f:
            self.tile = float(f.readline().split()[4]) / 100 * 180 / pi
            self.shifts = [list(map(float, f.readline().split()[1:])) for _ in range(2)]
            next(f)
            self.cells = {}
            for line in f:
                _, x, _, belt, kind, lo, hi, *_ = line.split('\t')
                key = self.key(float(x), float(belt))
                if key is None:
                    continue
                cell = self.cells.setdefault(key, [0, 0, 0., 0.])
                if kind == "L":
                    cell[0] += 1
                elif kind == "O" and -999 < float(lo) <= float(hi) < 999:
                    cell[1] += 1
                    cell[2] += float(lo)
                    cell[3] += float(hi)

    @staticmethod
    def key(x, belt):
        if abs(belt) < 64:
            return floor(x+180) % 360, int(abs(belt)), belt < 0

    def at(self, x, y, phase):
        table = self.shifts[y < 0]
        pos = (x+180) % 360
        i = floor(pos)
        shift = table[i]+(table[(i+1) % 360]-table[i])*(pos-i)
        belt = y-shift*sin(radians(2*y))
        land, wet, lo, hi = self.cells.get(self.key(x, belt), (0, 0, 0, 0))
        sea = (lo+(hi-lo)*(phase+1)/2)/wet if wet else float("nan")
        return belt, land/max(land+wet, 1), sea


def calendar():
    worlds = {}
    with (a.OUT/"calendar.csv").open() as f:
        for (world, sid), entries in groupby(csv.DictReader(f), lambda r: (r["world"], r["id"])):
            worlds.setdefault(world, {})[sid] = [(float(r["lon"]), float(r["lat"]), int(r["tick"]))
                                                  for r in entries]
    return worlds


def steering(flow, y, w, d):
    u, v, high_u, high_v = flow
    du, dv = drift(y, d)
    return u+w*(high_u-u)+du, v+w*(high_v-v)+dv


def calibrate(worlds, winds, w, d):
    speeds, model = [], []
    for name, tracks in worlds.items():
        for track in tracks.values():
            for (x, y, t), (xx, yy, tt) in pairwise(track):
                if 0 <= t < 3*YEAR and 10 <= abs(y) < 25:
                    speeds.append(degrees(a.displacement(x, y, xx, yy)[0])*HOUR/(tt-t))
                    model.append(PHYSICAL*hypot(*steering(winds[name](x, y, t), y, w, d)))
    return median(speeds), median(speeds)/median(model)


def integrate(birth, wind, surface, w, d, pace, multiplier, dt, *, correction=None, unrestricted=False, band=None):
    if band is not None and correction is not None:
        raise ValueError("Choose a dedicated band or a fixed-blend correction")
    x, y, start = birth
    offset = round(x/15)*HOUR
    noon = ((start//DAY-7)*DAY+DAY//2+offset)//DAY*DAY+DAY//2-offset
    phase = float(np.float16(-np.sign(y)*cos(tau*(noon/YEAR-10/12))))
    old, power, rows = None, .18, []
    for h in range(0, 337, dt):
        tick = start+h*HOUR
        if band is None:
            flow = wind(x, y, tick)
            target = steering(flow, y, w, d)
        else:
            flow, (east, north) = band.sample(x, y, tick)
            du, dv = drift(y, d)
            target = east+du, north+dv
        if correction is not None:
            delta = correction(flow, x, y, tick, w)
            target = target[0]+delta[0], target[1]+delta[1]
        u, v = relax(old, target, dt)
        belt, land, sea = surface.at(x, y, phase)
        strength = power*min(1., (336-h)/24)
        reason = "limit" if h == 336 else "weak" if strength < .05 and h <= 312 else ""
        du, dv = drift(y, d)
        rows.append(dict(tick=tick, lon=x, lat=y, belt=belt, u=u, v=v, low_u=flow[0], low_v=flow[1],
                         high_u=flow[2], high_v=flow[3], du=du, dv=dv, strength=strength,
                         land=land, sea=sea, reason=reason))
        if band is not None:
            rows[-1].update(band_u=east, band_v=north, **band.weights(y))
        if unrestricted:
            rows[-1].update(target_u=target[0], target_v=target[1])
        elif reason:
            break
        power = advance(power, land, sea, dt, pace, surface.tile)
        x, y, *old = move(x, y, u, v, dt*PHYSICAL*multiplier)
    return rows


def distance(r, s):
    return degrees(a.displacement(r["lon"], r["lat"], s["lon"], s["lat"])[0])


def audit(track, control, scale):
    crossing = any(r["lat"]*control[0][1] < 0 for r in track)
    original = any(y*control[0][1] < 0 for _, y, _ in control)
    reversals = [i for i, (r, s) in enumerate(pairwise(track[:-1])) if r["u"]*s["u"] < 0]
    return dict(new_crossing=crossing and not original,
                oscillation=any(k-i < 4 for i, k in zip(reversals, reversals[2:])),
                invalid=any(not isfinite(r[k]) for r in track for k in ("lon","lat","u","v","strength")),
                jump=any(distance(r, s) > 30*PHYSICAL*scale*6+1e-8 for r, s in pairwise(track)),
                land_gain=any(r["land"] == 1 and s["strength"] > r["strength"] for r, s in pairwise(track)))


def main():
    start = perf_counter()
    fixtures()
    best = json.loads((OUT/"motion.json").read_text())["best"]
    w, d = WEIGHTS[best["weight"]], best["drift"]
    worlds = calendar()
    winds = {name: Winds(name) for name in worlds}
    pace, ratio = calibrate(worlds, winds, w, d)
    manifest = dict(pace=pace, ratio=ratio, best=best)
    print(manifest, flush=True)
    checks, samples = [], []
    for path in a.r.DEV:
        name = path.stem.removeprefix("full-local-weather-")
        surface, wind = Surface(path), winds[name]
        assert advance(.5, 1, 30, 6, pace, surface.tile) < .5
        assert advance(.5, 0, 20, 6, pace, surface.tile) < .5
        assert np.max(abs(wind(-180, 12, -1)-wind(180, 12, YEAR-1))) < 1e-8
        for variant, scale in (("physical", 1.), ("matched", ratio)):
            paths = {}
            for sid, control in worlds[name].items():
                key = dict(world=name, variant=variant, id=sid)
                args = control[0], wind, surface, w, d, pace, scale
                track = paths[sid] = integrate(*args, 6)
                coarse = integrate(*args, 12)
                samples.extend(dict(**key, **row) for row in track)
                turn = next((s for r, s in pairwise(track[:-1]) if r["u"] < 0 <= s["u"]), None)
                checks.append(dict(**key, start=control[0][2], hemisphere="N" if control[0][1] > 0 else "S",
                                   hours=6*(len(track)-1), end=track[-1]["reason"],
                                   turn=abs(turn["belt"]) if turn else "",
                                   stall=any(distance(r, s) < 2.5 for r, s in zip(track, track[4:])),
                                   coast=any(r["land"] > 0 for r in track),
                                   separation=max(distance(r, s) for r, s in zip(track[::2], coarse)),
                                   **audit(track, control, scale)))
            cold = Winds(name)
            for sid in reversed(paths):
                repeat = integrate(worlds[name][sid][0], cold, surface, w, d, pace, scale, 6)
                assert len(repeat) == len(paths[sid])
                for r, s in zip(repeat, paths[sid]):
                    assert all(r[k] == s[k] or (k == "sea" and np.isnan(r[k]) and np.isnan(s[k])) for k in r)
    save("tracks", samples)
    save("checks", checks)
    manifest["seconds"] = perf_counter()-start
    manifest["failures"] = {k: sum(bool(r[k]) for r in checks)
                            for k in ("new_crossing", "oscillation", "invalid", "jump", "land_gain")}
    (OUT/"integration.json").write_text(json.dumps(manifest, indent=2))
    print(manifest, flush=True)


if __name__ == "__main__":
    main()
