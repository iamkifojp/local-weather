# SPDX-License-Identifier: GPL-3.0-or-later
"""3C-2 parallel track generation. Score separately with score_3c2."""
from concurrent.futures import ProcessPoolExecutor, as_completed
import csv
from datetime import datetime
import gzip
import hashlib
import json
from pathlib import Path
import pickle
import sys
from time import perf_counter

import numpy as np

from . import calendar_3a2 as cal, lifecycle_3c2 as f, run_3c as old, structure_3b as s, tracks_3a2 as t
from .trades_3a2 import OWN, Trade, rev

OUT, DOC = Path(".local/atmosphere/3c2"), Path("docs/atmosphere/3c2")
BIRTHS = Path(".local/atmosphere/3c1b/handoff_3c2.csv")
DIGEST = "a1278841c676672d093eebba0588655990ac517f86d1539b3d2473ab6d1ce9ff"
REHEARSE = "rehearse" in sys.argv  # Control arms only, kept apart from the registered run.
ARMS = [(r, w) for r in (f.CONTROL, f.FULL) for w in (False, True)]+[(r, True) for r in f.SINGLES]
if REHEARSE:
    ARMS, OUT, DOC = ARMS[:2], OUT/"rehearsal", OUT/"rehearsal"/"tables"
RULES = (f.CONTROL,) if REHEARSE else (f.CONTROL, *f.SINGLES, f.FULL)
JOBS = [*((w, None) for w in old.WORLDS), ("Earth", False), ("Earth", True)]


def label(rules, trail):
    return rules.name+("_both" if trail else "_none")


def earth_clock(date):
    first = datetime(date.year, 1, 1)
    frac = (date-first)/(datetime(date.year+1, 1, 1)-first)
    season = round((date.year-1990+frac+.8)*t.YEAR)
    wake = round((date-datetime(1990, 1, 1)).total_seconds()/3600*t.HOUR)
    return f.Clock(season, season, wake, f.REAL)


def generated(world):
    env = s.WorldEnvironment(old.WORLDS[world], hours=(-2880-337, 3*1440+337))
    with BIRTHS.open() as g:
        births = {r["id"]: (float(r["lon"]), float(r["lat"]), int(r["start_tick"]))
                  for r in csv.DictReader(g) if r["world"] == world}
    band = Trade(env.winds, "UV", OWN)
    data = dict(world=world, births=births, surface=env.surface, mask=env.grid.land_frac, full={}, tracks={}, passes={}, matched={})
    for rules, trail in ARMS:
        k = label(rules, trail)
        data["full"][k], data["tracks"][k], data["passes"][k] = f.cohort(env, births, band, rules, trail)
    base = {k: p for k, p in data["full"]["control_none"].items() if births[k][2] >= 0}
    for rules in RULES:
        data["matched"][rules.name] = {k: f.matched(env, k, p, rules) for k, p in base.items()}
    for k, p in base.items():  # The matched control must be the coupled no-trail control.
        assert all(abs(x["v_max"]-y["v_max"]) < 1e-9 for x, y in zip(p, data["matched"]["control"][k]))
    release = {}
    for k, p in base.items():
        power, rows = .18, []
        for r in p:
            wind = power*min(1, (336-r["age"])/24)
            rows.append(dict(r, strength=wind, reason="limit" if r["age"] == 336 else
                             "weak" if wind < .05 and r["age"] <= 312 else ""))
            power = t.advance(power, r["land"], r["sea"], 6, rev.PACE, env.surface.tile)
        for r in rows:  # 1.1 strength is a fraction, with no wind calibration.
            del r["v_max"]
        release[k] = rows
    data["matched"]["1.1 rule"] = release
    # Rebuild in reverse with a fresh wind band. Missing water compares equal to missing water.
    cold = Trade(env.winds, "UV", OWN)
    for sid in list(births)[-1:-11:-1]:
        x, y, tick = births[sid]
        again = f.integrate(env, sid, x, y, f.same(tick), cold, RULES[-1])
        assert all(p[k] == q[k] or p[k] != p[k] and q[k] != q[k]
                   for p, q in zip(again, data["full"][label(RULES[-1], False)][sid], strict=True) for k in p)
    return data


def earth(trail):
    env, obs = old.earth_environment(), old.observed()
    band = Trade(env.winds, "UV", OWN)
    births = {k: (r[0]["lon"], r[0]["lat"], earth_clock(datetime.fromisoformat(r[0]["date"]))) for k, r in obs.items()}
    data = dict(world="Earth", births=births, obs=obs, mask=env.grid.land_frac, tracks={}, full={}, passes={}, matched={})
    if not trail:  # The fused clock must reproduce the frozen 3C control exactly.
        saved = old.load("Earth")["tracks"]["none"]
        for sid in list(obs)[::150]:
            x, y, clock = births[sid]
            again = cal.active(f.integrate(env, sid, x, y, f.same(clock.season0), band, f.CONTROL))
            assert len(again) == len(saved[sid])
            assert max(abs(p[k]-q[k]) for p, q in zip(again, saved[sid]) for k in ("lon", "lat", "v_max")) < 1e-9
    order = sorted(births, key=lambda k: (births[k][2].wake0, k))
    for rules in ((f.CONTROL,) if REHEARSE else (f.CONTROL, f.FULL)):
        ledger, full = f.Ledger() if trail else None, {}
        for sid in order:
            x, y, clock = births[sid]
            if trail:
                ledger.prune(clock.wake0)
            full[sid] = f.integrate(env, sid, x, y, clock, band, rules, ledger)
            if trail:
                ledger.add(sid, cal.active(full[sid]))
        k = label(rules, trail)
        data["full"][k] = full
        data["tracks"][k] = {sid: cal.active(p) for sid, p in full.items()}
    return data


def name(job):
    return job[0]+("" if job[1] is None else "-both" if job[1] else "-none")


def go(job):
    start = perf_counter()
    data = generated(job[0]) if job[1] is None else earth(job[1])
    data["seconds"] = perf_counter()-start
    with gzip.open(OUT/(name(job)+".pkl.gz"), "wb", compresslevel=1) as g:
        pickle.dump(data, g)
    return name(job), data["seconds"], data["passes"]


def main():
    start = perf_counter()
    OUT.mkdir(parents=True, exist_ok=True)
    pins = dict(json.loads((old.DOC/"inputs.json").read_text()), **{str(BIRTHS): DIGEST})
    for path, digest in pins.items():
        assert hashlib.sha256(Path(path).read_bytes()).hexdigest() == digest, path
    jobs = JOBS
    log = {}
    with ProcessPoolExecutor(5) as pool:
        for done in as_completed([pool.submit(go, j) for j in jobs]):
            k, seconds, passes = done.result()
            log[k] = dict(seconds=seconds, passes=passes)
            print(k, round(seconds), "s", flush=True)
    (OUT/"manifest.json").write_text(json.dumps(dict(inputs=pins, jobs=log, seconds=perf_counter()-start), indent=2))


if __name__ == "__main__":
    main()
