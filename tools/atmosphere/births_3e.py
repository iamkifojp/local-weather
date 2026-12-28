# SPDX-License-Identifier: GPL-3.0-or-later
"""Typhoon births on the corrected Earth with the accepted 3C-1b birth rules. See docs/atmosphere/3e-earth.md."""
from collections import Counter
from concurrent.futures import ProcessPoolExecutor
import csv
from datetime import datetime
import hashlib
import heapq
from pathlib import Path
import pickle

import numpy as np

from . import calendar_3a2 as cal, calibrate_3e as c, climate_3e as cl, formation_3c1b as fb, lifecycle_3c2 as f, run_3a as a, run_3c as old, tracks_3a2 as t
from .bench_3e import OUT
from .maps_3c import basin
from .trades_3a2 import OWN, Trade

TABLE = OUT/"earth.tsv"


def environment():
    """The corrected Earth, cached until the climate corrections change."""
    key = hashlib.sha256(Path(cl.__file__).read_bytes()).hexdigest()[:12]
    path = OUT/f"earth-env-{key}.pkl"
    if path.exists():
        with path.open("rb") as f:
            return pickle.load(f)
    env = cl.environment("all", level=True, upper=True, low=True)
    with path.open("wb") as f:
        pickle.dump(env, f)
    return env


def write_table():
    """Earth tiles in the world file format the birth pools read. Belts equal latitude."""
    world, _, _ = a.p.load_verified_1b_cache()
    winter, summer = cl.temperatures(world, a.p.load_reference(), "all")
    span = np.sqrt(4*np.pi/len(world.lat_deg)/.866)  # Radians between neighbouring tiles.
    with TABLE.open("w") as g:
        g.write(f"# earth tiles span {span*100:.6f}\n")
        for side in "NS":
            g.write(side+" "+" ".join(["0"]*360)+"\n")
        g.write("header\n")
        for i in range(len(world.lat_deg)):
            lat = world.lat_deg[i]
            if abs(lat) < 64:
                kind = "L" if world.is_land[i] else "O" if world.is_ocean[i] else "W"
                row = [i, world.lon_deg[i], lat, lat, kind, winter[i], summer[i], 0, 0, 0, 0, world.elevation_m[i]]
                g.write("\t".join(map(str, row))+"\n")


def pools(env, limit=20):
    if not TABLE.exists():
        write_table()
    earth, env.surface = env.surface, t.Surface(TABLE)
    try:
        return fb.build_full_region_pools(TABLE, env, limit=limit)
    finally:
        env.surface = earth


# Fitted on real births by region and month, even years: warmth, shear, spin and moisture.
WARM, SHEAR, SPIN, MOIST = .57, .92, .58, .97
# Fitted the same way: spin of the planet grows from 8 to 17 degrees, and a region counts by its open sea.
LOW, HIGH, RISE, OPEN = 8., 17., .7, .41
# Season: days of delay in the 60-day year, and how fast chances fade away from the best days.
# Crowding removes most peak-season births on the short game year, so it needs a sharper season.
LATE, SHARP = 2, dict(game=1., real=.5)
APART, MEET = 13.5, 9.
TRIES = dict(game=200, real=82)  # Yearly births tried on Earth before trails and cancelling.
YEARS = range(6, 26, 4)


def favour(openness, sst, shear, spin, q):
    """How readily a stretch of sea starts a storm. Cooled water below 26 °C fades instead of forbidding."""
    clip = np.clip
    warm = np.where(sst >= 26, 3*WARM*clip((sst-26)/6, 0, 1), -.55*(26-sst))
    return openness*np.exp(warm-SHEAR*shear/10+SPIN*clip(spin/.06, -3, 4)+3*MOIST*(q-.7))


def planet_spin(lat):
    """Share of the chance left at this latitude. Real latitude, not climate belt, because rotation sets it."""
    return np.clip((np.abs(lat)-LOW)/(HIGH-LOW), .02, 1)**RISE


def full_region(reg, tiles):
    """Tiles a 10 by 6 degree region would hold if it were all open sea."""
    lo = 8+12*(reg//144)+6*((reg%72)//36)
    return tiles/72*(np.sin(np.radians(lo+6))-np.sin(np.radians(lo)))


class Chances:
    """Favour of every patch of sea on each day of the 60-day year, before trails."""
    def __init__(self, env, regions, tiles):
        self.regions, self.patch = regions, {}
        for reg, pool in regions.items():
            z = np.full((len(pool.subcells), 60, 4), np.nan)
            for i, c in enumerate(pool.subcells):
                for d in range(60):
                    e = env.sample(c.rep.lon, c.rep.lat, d*t.DAY+12*t.HOUR)
                    if np.isfinite(e.sst_c) and e.sst_c >= 26:
                        z[i, d] = e.sst_c, e.shear_ms, e.vort_env+e.conv_env, e.q_env
            size = np.array([len(c.members) for c in pool.subcells])/pool.total_open_tiles
            size = size*(pool.total_open_tiles/full_region(reg, tiles))**OPEN*planet_spin([c.rep.lat for c in pool.subcells])
            self.patch[reg] = z, size, np.array([c.rep.openness for c in pool.subcells])
        self.tune(0, 0.)

    def tune(self, late, sharp):
        """Births follow the sea and air of `late` days ago, and fade faster away from each patch's own best days."""
        self.late, self.sharp, self.season = late, sharp, {}
        for r in self.regions:
            daily = np.stack([self.plain(r, d) for d in range(60)], 1)
            best = daily.max(1, keepdims=True)
            self.season[r] = np.divide(daily, best, out=np.zeros_like(daily), where=best > 0)**sharp
        self.total = sum(self.mass(r, d).sum() for r in self.regions for d in range(60))
        return self

    def mass(self, reg, day, dt=0., dq=0.):
        return self.plain(reg, day, dt, dq)*self.season[reg][:, day]

    def plain(self, reg, day, dt=0., dq=0.):
        z, size, openness = self.patch[reg]
        sst, shear, spin, q = z[:, (day-self.late) % 60].T
        heat = lambda x: np.clip((x-12)/14, .25, 1)  # Cooler water also evaporates less, as in the storm trails.
        damp = np.clip(q*heat(sst-dt)/heat(sst)*(1-dq), .05, 1)
        return np.nan_to_num(size*favour(openness, sst-dt, shear, spin, damp))


def apart(r, q):
    return cal.close(r, q, APART)


def climate_day(day, length):
    """Index the 60-day climate at the start of an absolute calendar day."""
    return (day % length)*60//length


def season(env, chances, band, rules, raw, first, years, calendar="game", warmup=40, *, storm_band=None):
    """Births in time order. `raw` is Earth's yearly chance of birth before trails and cancelling."""
    length = 60 if calendar == "game" else 365
    start_day = first*length-warmup
    if first+years > env.weather_years or start_day*60 < -40*length:
        raise ValueError("Birth window including warm-up exceeds the Earth weather coverage")
    per = raw/chances.total*60/length
    ledger, living, contacts, deaths = f.Ledger(), [], [], {}
    paths, log, surface = {}, Counter(), env.surface
    draws = []
    for day in range(start_day, (first+years)*length):
        for reg in chances.regions:
            oid, tick = fb.make_opportunity(env.world_seed, reg, day)
            draws.append((tick, reg, oid, day))
    for tick, reg, oid, day in sorted(draws):
        index = climate_day(day, length)
        mass = chances.mass(reg, index)
        u = fb.draw_unit(env.world_seed, tick, reg, oid, "opp")
        chance = per*mass.sum()
        if u >= min(.95, chance):
            continue
        counted = day >= first*length
        log["raw"] += counted
        # Settle every meeting up to now, so a storm that has already merged blocks nothing.
        while contacts and contacts[0][0] <= tick:
            when, one, two = heapq.heappop(contacts)
            if one in deaths or two in deaths:
                continue
            r, q = cal.point(paths[one], when, surface), cal.point(paths[two], when, surface)
            loser = one if (r["strength"], -int(one)) < (q["strength"], -int(two)) else two
            deaths[loser] = when
            n = ledger.index[loser] if loser in ledger.index else -1
            ledger.rows = ledger.rows[(ledger.rows[:, 0] != n) | (ledger.rows[:, 1] <= when)]
        living = [k for k in living if k not in deaths and paths[k][-1]["tick"] > tick]
        ledger.prune(tick)
        cells = chances.regions[reg].subcells
        trail = np.array([ledger.wake(c.rep.lon, c.rep.lat, tick, oid) for c in cells])
        cooled = chances.mass(reg, index, trail[:, 0], trail[:, 1])
        if u >= min(.95, per*cooled.sum()):
            log["trail"] += counted
            continue
        pick = np.searchsorted(np.cumsum(cooled), fb.draw_unit(env.world_seed, tick, reg, oid, "loc")*cooled.sum(), side="right")
        cell = cells[min(int(pick), len(cells)-1)]
        tile = cell.members[int(fb.draw_unit(env.world_seed, tick, reg, oid, "tile")*len(cell.members))]
        here = dict(lon=tile.lon, belt=surface.at(tile.lon, tile.lat, 0.)[0])
        if any(apart(cal.point(paths[k], tick, surface), here) for k in living):
            log["cancelled"] += counted
            continue
        clock = f.same(tick) if calendar == "game" else f.Clock(round(tick*60/365), round(tick*60/365), tick, 60/365)
        steering = storm_band(band, oid, clock) if storm_band else band
        path = cal.active(f.integrate(env, oid, tile.lon, tile.lat, clock, steering, rules, ledger))
        ledger.add(oid, path)
        for k in living:
            stop = min(path[-1]["tick"], paths[k][-1]["tick"])
            for when in range((tick//t.HOUR+1)*t.HOUR, stop, t.HOUR):
                if cal.close(cal.point(path, when, surface), cal.point(paths[k], when, surface), MEET):
                    heapq.heappush(contacts, (when, k, oid))
                    break
        paths[oid] = path
        living.append(oid)
        log["born"] += counted
    out = {}
    for k, p in paths.items():
        if p[0]["tick"] >= first*length*t.DAY:
            out[k] = [r for r in p if r["tick"] <= deaths.get(k, p[-1]["tick"])]
    log["merged"] = sum(k in deaths for k in out)
    return out, dict(log)


def prepare(calendar="game"):
    """Earth, its birth chances and storm steering, cached with the climate."""
    env = environment()
    key = hashlib.sha256(Path(cl.__file__).read_bytes()+Path(__file__).read_bytes()).hexdigest()[:12]
    path = OUT/f"earth-chances-{key}.pkl"
    if not path.exists():
        with path.open("wb") as g:
            pickle.dump(Chances(env, pools(env), len(a.p.load_verified_1b_cache()[0].lat_deg)), g)
    with path.open("rb") as g:
        return env, pickle.load(g).tune(LATE, SHARP[calendar]), Trade(env.winds, "UV", OWN)


def job(args):
    calendar, raw, first, years = args
    env, chances, band = prepare(calendar)
    return args, *season(env, chances, band, c.edge(), raw, first, years, calendar)


def crowded(paths, surface):
    """Births that broke the spacing rule, checked again from the finished tracks."""
    order, bad = sorted(paths, key=lambda k: paths[k][0]["tick"]), []
    for i, k in enumerate(order):
        tick = paths[k][0]["tick"]
        for q in order[:i]:
            if paths[q][-1]["tick"] > tick and apart(cal.point(paths[q], tick, surface), paths[k][0]):
                bad.append((k, q))
    return bad


def truth(limit=20):
    """Real storms born from 8 degrees up to the selected limit, to their last fix of 20 kt."""
    out = {}
    for k, r in old.observed().items():
        n = max((i for i, q in enumerate(r) if q["kt"] and float(q["kt"]) >= 20), default=None)
        if n is not None and 8 <= abs(r[0]["lat"]) < limit:
            out[k] = [q for q in r[:n+1] if q["tick"]-r[0]["tick"] <= 336*t.HOUR]
    return out


def places(paths, chances):
    """Shares of births close to the 8 degree edge and in regions less than a quarter as open as the most open one."""
    most = max(p.total_open_tiles for p in chances.regions.values())
    small = {k for k, p in chances.regions.items() if p.total_open_tiles < most/4}
    first = [v[0] for v in paths.values()]
    return dict(edge=100*np.mean([abs(r["lat"]) < 10 for r in first]), pockets=100*np.mean([fb.pool_region(r["lon"], r["lat"]) in small for r in first]))


def months(births):
    """Births per calendar month from (year fraction, latitude), as a share of each hemisphere's births."""
    out = {}
    for name, sign in (("N", 1), ("S", -1)):
        h = np.bincount([min(11, int(f*12)) for f, lat in births if lat*sign > 0], minlength=12)
        out[name] = 100*h/h.sum()
    return out


def seasons(births):
    """Share in Earth's quietest months (Jan-Mar north, Jul-Sep south) and busiest three (Aug-Oct, Jan-Mar)."""
    h = months(births)
    return dict(quiet_n=h["N"][:3].sum(), quiet_s=h["S"][6:9].sum(), busy_n=h["N"][7:10].sum(), busy_s=h["S"][:3].sum())


def dated(paths, length):
    return [((v[0]["tick"]/t.DAY/length-.8) % 1, v[0]["lat"]) for v in paths.values()]


def summary(paths, years, wind):
    p, tops = list(paths.values()), [max(map(wind, v)) for v in paths.values()]
    row = dict(births=len(p)/years, life=np.median([(v[-1]["tick"]-v[0]["tick"])/t.HOUR for v in p]),
               past30=100*np.mean([any(abs(q["lat"]) >= 30 for q in v) for v in p]), peak=np.median(tops), p90=np.percentile(tops, 90),
               crossings=sum(any(q["lat"]*v[0]["lat"] < 0 for q in v) for v in p), north=100*np.mean([v[0]["lat"] > 0 for v in p]))
    where = Counter(basin(v[0]["lon"], v[0]["lat"]) for v in p)
    return row | {"born "+k: 100*where[k]/len(p) for k in ("NW Pacific", "NE Pacific", "N Atlantic", "N Indian", "SW Indian", "Australia", "SW Pacific", "Other")}


def main():
    env, chances, _ = prepare()
    jobs = [(k, n, y, 4) for k, n in TRIES.items() for y in YEARS]
    with ProcessPoolExecutor(8) as pool:
        done = list(pool.map(job, jobs+[jobs[0]]))
    same = repr(done[0][1]) == repr(done[-1][1])  # Text form, because blank sea temperatures over land never equal themselves.
    seen, dates = truth(), old.observed()
    when = [((datetime.fromisoformat(dates[k][0]["date"]).timetuple().tm_yday-1)/365.25, v[0]["lat"]) for k, v in seen.items()]
    rows, marks, tracks = [dict(set="real storms", tried="", cancelled="", trail="", merged="", **summary(seen, 30, lambda q: float(q["kt"] or 0)*.514444), **places(seen, chances), **seasons(when))], [], {}
    for kind in TRIES:
        got = [d for d in done[:-1] if d[0][0] == kind]
        tracks[kind] = {(d[0][2], k): v for d in got for k, v in d[1].items()}
        log = sum((Counter(d[2]) for d in got), Counter())
        r = dict(set=f"ours, {kind} calendar", **{n: log[k]/20 for n, k in (("tried", "raw"), ("cancelled", "cancelled"), ("trail", "trail"), ("merged", "merged"))},
                 **summary(tracks[kind], 20, lambda q: q["v_max"]), **places(tracks[kind], chances), **seasons(dated(tracks[kind], 60 if kind == "game" else 365)))
        rows.append(r)
        o = rows[0]
        marks += [(f"{kind}: births within 10% of real", r["births"]/o["births"], abs(r["births"]/o["births"]-1) <= .1),
                  (f"{kind}: no birth within 13.5 degrees of a living storm", sum(len(crowded(d[1], env.surface)) for d in got), not any(crowded(d[1], env.surface) for d in got)),
                  (f"{kind}: no equator crossing", r["crossings"], r["crossings"] == 0)]
        marks += [(f"{kind}: {k} within 20%", r[k]/o[k], abs(r[k]/o[k]-1) <= .2) for k in ("peak", "p90")]
        marks += [(f"{kind}: past 30 within 5 points", r["past30"]-o["past30"], abs(r["past30"]-o["past30"]) <= 5),
                  (f"{kind}: births at 8-10 degrees within 8 points", r["edge"]-o["edge"], abs(r["edge"]-o["edge"]) <= 8),
                  (f"{kind}: births in small sea pockets within 6 points", r["pockets"]-o["pockets"], abs(r["pockets"]-o["pockets"]) <= 6)]
        marks += [(f"{kind}: {n} births in quiet months at most 5%", r[k], r[k] <= 5) for n, k in (("northern", "quiet_n"), ("southern", "quiet_s"))]
        far = 15 if kind == "game" else 10
        marks += [(f"{kind}: {n} births in busy months within {far} points", r[k]-o[k], abs(r[k]-o[k]) <= far) for n, k in (("northern", "busy_n"), ("southern", "busy_s"))]
        marks += [("real: at most 15% cancelled", 100*r["cancelled"]/r["tried"], r["cancelled"]/r["tried"] <= .15)] if kind == "real" else [
                  ("game: repeat run is identical", int(same), same)]
    with (OUT/"births-4c-corrected.pkl").open("wb") as g:
        pickle.dump(tracks, g)
    for name, table in (("births-4c-corrected", rows), ("births-4c-corrected-marks", [dict(mark=a, value=float(b), passed=bool(c)) for a, b, c in marks])):
        with (c.DOC/(name+".csv")).open("w") as g:
            w = csv.DictWriter(g, table[0], lineterminator="\n")
            w.writeheader()
            w.writerows({k: v if isinstance(v, (str, bool)) else round(float(v), 3) for k, v in r.items()} for r in table)
        for r in table:
            print({k: v if isinstance(v, (str, bool)) else round(float(v), 1 if name == "births-4c-corrected" else 3) for k, v in r.items()})


if __name__ == "__main__":
    # Cache Chances under its importable module name, even when run with -m.
    from .births_3e import main as run
    run()
