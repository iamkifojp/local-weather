# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline track generation. Keep all diagnostics sealed until the anonymous map review."""
import csv
import gzip
import json
import math
import pickle
import subprocess
import sys
from collections import defaultdict
from concurrent.futures import ProcessPoolExecutor
from datetime import datetime
from pathlib import Path
from time import perf_counter

import numpy as np

from . import calendar_3a2 as cal, run_3a as a, run_3b as b, structure_3b as s, trail_3b2 as tr
from .calendar_3c import YEARS, settle
from .inputs_3c import OUT, DOC, DLL
from .trades_3a2 import OWN, Trade, rev, t

WORLDS = {p.stem.removeprefix("full-local-weather-"): p for p in a.r.DEV}
ARMS = ("1.1", "none", "both")
END = YEARS*t.YEAR


class EarthSurface:
    def __init__(self, grid):
        self.grid = grid

    def at(self, x, y, phase):
        g = self.grid
        i = min(len(g.lat_centers)-1, int((90+y)/g.config.grid_deg))
        j = int((180+x) % 360/g.config.grid_deg)
        return y, float(g.land_frac[i,j]), math.nan


def earth_environment():
    data, cache, _ = a.p.load_verified_1b_cache()
    g = a.p.build_earth_inputs(data, cache, a.p.load_reference())[0]
    wind = t.Winds.__new__(t.Winds)
    wind.flow = np.concatenate(a.fields(g), axis=1)
    wind.x0, wind.y0, wind.step = g.lon_centers[0], g.lat_centers[0], g.config.grid_deg
    return s.WorldEnvironment(None, earth=(g, EarthSurface(g), wind), hours=(-337, 31*1440+337))


def observed():
    raw = defaultdict(list)
    with next((a.REF/"ibtracs").glob("*.csv")).open() as f:
        reader = csv.reader(f)
        next(reader)
        next(reader)
        for r in reader:
            if r[13].strip() != "main" or r[6][11:] not in ("00:00:00","06:00:00","12:00:00","18:00:00"):
                continue
            if r[7].strip() != "TS" and r[0] not in raw:
                continue
            raw[r[0]].append(r)
    tracks = {}
    for sid, rows in sorted(raw.items()):
        start = datetime.fromisoformat(rows[0][6])
        yr = start.year
        if not 1990 <= yr <= 2019 or not rows[0][14].strip() or float(rows[0][14]) <= 0:
            continue
        # Day 5 is boreal spring, day 50 is winter. January starts near day 48.
        frac = (start-datetime(yr,1,1))/(datetime(yr+1,1,1)-datetime(yr,1,1))
        tick = round((yr-1990+frac+.8)*t.YEAR)
        track = []
        for r in rows:
            age = (datetime.fromisoformat(r[6])-start).total_seconds()/3600
            track.append(dict(lon=float(r[9]), lat=float(r[8]), tick=tick+round(age*t.HOUR),
                              year=yr, date=r[6], land=int(r[14].strip()=="0"),
                              kt=r[23].strip(), pressure=r[24].strip(), radii=sum(bool(v.strip()) for v in r[26:38])))
        tracks[sid] = track
    return tracks


def earth_reference(env, obs):
    g = env.grid
    with (OUT/"surface.csv").open("w") as f:
        for y in np.arange(-63.5,64):
            for x in np.arange(-179.5,180):
                i,j = int((y+90)/g.config.grid_deg),int((x+180)/g.config.grid_deg)
                if g.land_frac[i,j] >= .5:
                    print(x,y,"L",sep=",",file=f)
                elif g.ocean_frac[i,j] > 0:
                    print(x,y,"O",g.t_sl_water_winter[i,j],g.t_sl_water_summer[i,j],sep=",",file=f)
    ids = sorted(obs)
    with (OUT/"starts.csv").open("w") as f:
        for n,sid in enumerate(ids):
            r = obs[sid][0]
            phase = -math.copysign(1,r["lat"])*math.cos(math.tau*(r["tick"]/t.YEAR-10/12))
            print(n,r["tick"],r["lon"],r["lat"],phase,sep=",",file=f)
    with (OUT/"earth.csv").open("w") as f:
        subprocess.run([a.DOTNET,DLL,"earth",OUT/"surface.csv",OUT/"starts.csv"],stdout=f,check=True)
    ref = defaultdict(list)
    with (OUT/"earth.csv").open() as f:
        for n,tk,x,y,v in csv.reader(f):
            ref[ids[int(n)]].append(dict(tick=int(tk),lon=float(x),lat=float(y),strength=float(v)))
    for sid in ids:
        if not ref[sid]:
            r = obs[sid][0]
            ref[sid].append(dict(tick=r["tick"],lon=r["lon"],lat=r["lat"],strength=.18))
    return ref


def generated_inputs(world, env):
    ref, births, sources = defaultdict(list), {}, {}
    with (OUT/"reference.csv").open() as f:
        for r in csv.DictReader(f):
            if r["world"] == world:
                assert r["flag"] == "False"
                ref[r["id"]].append(dict(tick=int(r["tick"]), **{k:float(r[k]) for k in ("lon","lat","strength","belt")}))
    with (OUT/"rolls.csv").open() as f:
        for r in csv.DictReader(f):
            if r["world"] == world:
                births[r["id"]] = float(r["lon"]),float(r["lat"]),int(r["start"])
                sources[r["id"]] = r["source"]
    return ref, b._warm_births(env,births), sources


def prune(ledger, tick):
    cutoff = tick-tr.LOOKBACK_H*t.HOUR
    ledger.segments = [r for r in ledger.segments if r.tick >= cutoff]


def run_arm(env, births, cfg, initial, earth):
    band = Trade(env.winds, "UV", OWN)
    ordered = sorted(births, key=lambda k:(births[k][2],k if earth else int(k)))
    blocked, deaths = initial
    for iteration in range(1,17):
        ledger = tr.WakeLedger()
        live, flags = {}, []
        for sid in ordered:
            birth = births[sid]
            if cfg.name == "none":
                rows = s.integrate_coupled(env,sid,birth,OWN,band=band)
            else:
                prune(ledger,birth[2])
                ok,rows = tr.integrate_coupled_with_trail(env,sid,birth,OWN,ledger,cfg,band,force_birth=earth)
                if not ok:
                    continue
            act = live[sid] = cal.active(rows)
            if earth or 0 <= birth[2] < END:
                if any(r["lat"]*birth[1] < 0 for r in rows):
                    flags.append((sid,"free_crossing"))
            if cfg.name == "both" and sid not in blocked and birth[2] >= -t.YEAR:
                end = deaths.get(sid,(act[-1]["tick"],))[0]
                ledger.add_storm_rows(sid,[r for r in act if r["tick"] <= end])
        new = ({},{}) if earth else settle(live,env.surface)
        if cfg.name == "none" or new == (blocked,deaths):
            break
        blocked,deaths = new
    else:
        raise ValueError("Settlement did not stabilize")
    blocked,deaths = new
    paths = {}
    for sid,track in live.items():
        if sid in blocked or (not earth and not -t.YEAR <= births[sid][2] < END):
            continue
        rows = cal.clipped(track,deaths.get(sid),env.surface)
        if rows[-1]["tick"] < -tr.LOOKBACK_H*t.HOUR:
            continue
        paths[sid] = rows
    return paths, new, flags, iteration


def repeats(env, paths, births, sources, cfg):
    band = Trade(env.winds,"UV",OWN)
    chosen = {}
    for k in sorted(births,key=lambda k:(births[k][2],int(k))):
        if 0 <= births[k][2] < END:
            chosen.setdefault(sources[k],k)
    prior = iter(sorted(paths,key=lambda k:(births[k][2],int(k))))
    other = next(prior,None)
    ledger = tr.WakeLedger()
    results = defaultdict(list)
    for year in range(YEARS):
        for source,sid in sorted(chosen.items(),key=lambda p:births[p[1]][2]%t.YEAR):
            x,y,tk = births[sid]
            tk = year*t.YEAR+tk%t.YEAR
            if cfg.name == "both":
                while other and births[other][2] < tk:
                    ledger.add_storm_rows(other,[r for r in paths[other] if "v_max" in r])
                    other = next(prior,None)
                prune(ledger,tk)
            ok,rows = tr.integrate_coupled_with_trail(env,sid,(x,y,tk),OWN,ledger,cfg,band)
            if ok and len(cal.active(rows)) > 20:
                results[source].append((year,rows[20]["lon"],rows[20]["lat"]))
    return dict(results)


def effects(env, births, paths):
    band = Trade(env.winds,"UV",OWN)
    ledger = tr.WakeLedger()
    out = []
    for sid in sorted(paths,key=lambda k:(births[k][2],int(k))):
        x,y,tk = births[sid]
        prune(ledger,tk)
        rows = paths[sid]
        ok,evo,_,_ = tr.evolve_matched_with_trail(env,sid,rows,ledger,tr.ARMS[-1])
        if ok:
            ledger.add_storm_rows(sid,evo)
        if tk < 0:
            continue
        raw = t.integrate((x,y,tk),env.winds,env.surface,.25,2,rev.PACE,1.,6,unrestricted=True,band=band)
        wet = cal.active(cal.replay(raw,env.surface,env.grid,env.seas))
        length = min(20,len(rows)-1,len(wet)-1)
        out.append(dict(id=sid,year=tk//t.YEAR,seasonal_h=6*(len(cal.active(raw))-1),
                        water_h=6*(len(wet)-1),coupled_h=(rows[-1]["tick"]-tk)/t.HOUR,
                        steering_gap=t.distance(raw[length],rows[length]),age_h=length*6,
                        kept=ok,matched_dv=max(r["v_max"] for r in evo)-max(r.get("v_max",0) for r in rows) if ok else None))
    return out


def generate(world):
    start = perf_counter()
    earth = world == "Earth"
    if earth:
        env = earth_environment()
        obs = observed()
        ref = earth_reference(env,obs)
        births = {k:(r[0]["lon"],r[0]["lat"],r[0]["tick"]) for k,r in obs.items()}
        sources = {k:k for k in obs}
    else:
        env = s.WorldEnvironment(WORLDS[world],hours=(-2880,21*1440+337))
        ref,births,sources = generated_inputs(world,env)
        obs = {}
    data = dict(world=world,obs=obs,sources=sources,tracks={"1.1":ref},flags={},repeats={},iterations={})
    grid = env.grid
    np.save(OUT/(world+".npy"),grid.land_frac)
    band = Trade(env.winds,"UV",OWN)
    for tk in (-1,0,t.YEAR,END):
        for lat in (-20,0,20):
            assert np.max(np.abs(np.subtract(*[band.sample(x,lat,tk)[1] for x in (-180,180)]))) < 1e-8
    decisions = {},{}
    for cfg in (tr.ARMS[0],tr.ARMS[-1]):
        arm = cfg.name
        paths,decisions,flags,n = run_arm(env,births,cfg,decisions,earth)
        data["iterations"][arm] = n
        data["tracks"][arm] = paths
        data["flags"][arm] = flags
        if not earth:
            data["repeats"][arm] = repeats(env,paths,births,sources,cfg)
            if arm == "none":
                data["effects"] = effects(env,births,paths)
        for sid,rows in paths.items():
            for r in rows:
                if "v_max" not in r:
                    continue
                e = env.sample(r["lon"],r["lat"],r["tick"])
                prof = s.build_profile(r["v_max"],r["r_outer"],r["lat"],r["front_phase"],r["land"],r["q_env"],e.p_env_hpa)
                r.update(dp=prof.dp_centre_hpa,eye=prof.r_eye,rmw=prof.r_max,gale=prof.r_gale,
                         destructive=prof.r_destructive,rain=prof.r_rain,p=e.p_env_hpa)
    for rows in ref.values():
        for r in rows:
            r["land"] = env.surface.at(r["lon"],r["lat"],0)[1]
    ids = list(births)[:10]
    cold = Trade(env.winds,"UV",OWN)
    for sid in reversed(ids):
        left = s.integrate_coupled(env,sid,births[sid],OWN,band=band)
        right = s.integrate_coupled(env,sid,births[sid],OWN,band=cold)
        assert all(p[k]==q[k] or (k=="sea" and np.isnan(p[k]) and np.isnan(q[k]))
                   for p,q in zip(left,right,strict=True) for k in p)
    data["seconds"] = perf_counter()-start
    with gzip.open(OUT/(world+".pkl.gz"),"wb",compresslevel=1) as f:
        pickle.dump(data,f)
    return world


def load(world):
    with gzip.open(OUT/(world+".pkl.gz"),"rb") as f:
        return pickle.load(f)


if __name__ == "__main__":
    for path,digest in json.loads((DOC/"inputs.json").read_text()).items():
        assert a.p.compute_sha256(Path(path)) == digest, path
    worlds = sys.argv[1:] or [*WORLDS,"Earth"]
    with ProcessPoolExecutor(max_workers=4) as pool:
        for name in pool.map(generate,worlds):
            print(name,"sealed",flush=True)
    if all((OUT/(w+".pkl.gz")).exists() for w in [*WORLDS,"Earth"]):
        from .maps_3c import blind
        blind()
