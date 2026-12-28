# SPDX-License-Identifier: GPL-3.0-or-later
"""Free-moving Earth storms with model or ERA5 climate conditions. See docs/atmosphere/3e-earth.md."""
from concurrent.futures import ProcessPoolExecutor
import csv
from dataclasses import replace
from datetime import datetime
import pickle
import sys

import numpy as np

from . import calendar_3a2 as cal, calibrate_3e as c, lifecycle_3c2 as f, run_3a as a, run_3c as old, tracks_3a2 as t
from . import climate_3e
from .bench_3e import OUT, Climate
from .maps_3c import basin
from .run_3c2 import earth_clock
from .score_3c2 import falls
from .trades_3a2 import OWN, Trade

FIRST = (("model", "3C-2"), ("model", "chosen"), ("era5", "3C-2"), ("era5", "chosen"))
SECOND = (("model", "north"), ("sea", "north"), ("sea+upper", "north"), ("era5", "north"))
THIRD = (("sea+upper+low", "steer"), ("sea+upper+low", "full"), ("era5", "full"))
PATHS = (("era5", "steer"),)  # Long-lived paths on which the life rules are fitted.
FOURTH = (("sea+upper+low", "edge"), ("era5", "edge"))
JOBS = FOURTH if "fourth" in sys.argv else SECOND if "second" in sys.argv else THIRD if "third" in sys.argv else PATHS if "paths" in sys.argv else FIRST
RULES = {"3C-2": f.FULL, "chosen": c.rules([c.CHOSEN[k] for k in c.NAMES], "chosen"),
         "north": c.rules([c.CHOSEN_NORTH[k] for k in c.NAMES+c.NORTH], "north"),
         "steer": replace(c.rules([c.CHOSEN_NORTH[k] for k in c.NAMES+c.NORTH], "steer"), pole=c.POLE)}
RULES["full"], RULES["edge"] = c.full(), c.edge()
BLOCKS = [range(y, y+6) for y in range(1990, 2020, 6)]


class RealWinds:
    def __init__(self, base, climate):
        self.base, self.climate = base, climate

    def __getattr__(self, k):
        if k in ("base", "climate"):
            raise AttributeError(k)
        return getattr(self.base, k)

    def __call__(self, lon, lat, tick):
        return self.climate.year(lon, lat, (tick/t.YEAR-.8) % 1)[:4]


def environment(kind):
    if kind.startswith("sea"):
        return climate_3e.environment("all", level=True, upper="upper" in kind, low="low" in kind)
    env = old.earth_environment()
    if kind == "era5":
        climate, sea = Climate(), env.sea_2c_at
        env.winds = RealWinds(env.winds, climate)
        def real(lon, lat, tick):
            model = sea(lon, lat, tick)
            value = climate.year(lon, lat, (tick/t.YEAR-.8) % 1)[4]
            return float(value) if np.isfinite(model) and np.isfinite(value) else model
        env.sea_2c_at = real
    return env


def job(args):
    """One six-year block. Storms from the 60 days before it only leave their trails."""
    kind, name, years = args
    env, obs = environment(kind), old.observed()
    band, ledger, out = Trade(env.winds, "UV", OWN), f.Ledger(), {}
    clocks = {k: earth_clock(datetime.fromisoformat(r[0]["date"])) for k, r in obs.items()}
    first = min(clocks[k].wake0 for k, r in obs.items() if r[0]["year"] in years)
    inside = [k for k, r in obs.items() if r[0]["year"] in years or 0 <= first-clocks[k].wake0 < 60*t.DAY]
    for sid in sorted(inside, key=lambda k: (clocks[k].wake0, k)):
        ledger.prune(clocks[sid].wake0)
        rows = cal.active(f.integrate(env, sid, obs[sid][0]["lon"], obs[sid][0]["lat"], clocks[sid], band, RULES[name], ledger))
        ledger.add(sid, rows)
        if obs[sid][0]["year"] in years:
            out[sid] = rows
    return kind, name, out


def motion(paths):
    """Median zonal and poleward speed by latitude, m/s."""
    out = {}
    for lo in (10, 15, 20, 25, 30):
        u, v = [], []
        for p in paths:
            for r, q in zip(p, p[1:]):
                if lo <= abs(r["lat"]) < lo+5 and q["tick"]-r["tick"] == 6*t.HOUR:
                    u.append(((q["lon"]-r["lon"]+180) % 360-180)*111195*np.cos(np.radians(r["lat"]))/21600)
                    v.append((abs(q["lat"])-abs(r["lat"]))*111195/21600)
        out[lo] = round(float(np.median(u)), 1), round(float(np.median(v)), 1)
    return out


def score(parity=None):
    """All years, or only even (0) or odd (1) years."""
    obs, truth = old.observed(), {}
    for k, r in obs.items():
        n = max((i for i, q in enumerate(r) if q["kt"] and float(q["kt"]) >= 20), default=None)
        if n is not None and parity in (None, r[0]["year"] % 2):
            truth[k] = [q for q in r[:n+1] if q["tick"]-r[0]["tick"] <= 336*t.HOUR]
    hours = lambda p: (p[-1]["tick"]-p[0]["tick"])/t.HOUR
    reach = lambda p: any(abs(q["lat"]) >= 30 for q in p)
    sets = {"observed": truth}
    for kind, name in JOBS:
        with (OUT/f"free-{kind}-{name}.pkl").open("rb") as g:
            full = pickle.load(g)
        sets[f"{kind} climate, {name}"] = {k: full[k] for k in truth}
    rows, areas = [], {k: basin(r[0]["lon"], r[0]["lat"]) for k, r in truth.items()}
    for name, p in sets.items():
        wind = (lambda q: float(q["kt"])*.514444 if q["kt"] else 0) if name == "observed" else lambda q: q["v_max"]
        life, top = np.array([hours(x) for x in p.values()]), [max(map(wind, x)) for x in p.values()]
        row = dict(set=name, past30=100*np.mean([reach(x) for x in p.values()]), life=np.median(life),
                   alive120=100*np.mean(life >= 120), limit=100*np.mean(life >= 336), peak=np.median(top), p90=np.percentile(top, 90),
                   landfall=100*np.mean([len(falls(x)) > 0 for x in p.values()]),
                   crossings=sum(any(q["lat"]*x[0]["lat"] < 0 for q in x) for x in p.values()))
        for h in (72, 120):
            d = [np.degrees(a.displacement(x[h//6]["lon"], x[h//6]["lat"], o["lon"], o["lat"])[0]) for k, x in p.items() if len(x) > h//6
                 for o in truth[k] if o["tick"]-truth[k][0]["tick"] == h*t.HOUR]
            row[f"error{h}"] = float(np.median(d))
        row["alive240"] = 100*np.mean(life >= 240)
        row["max"], row["over80"] = max(top), 100*np.mean(np.array(top) > 80)
        row["equator"] = np.median([wind(q) for x in p.values() for q in x if abs(q["lat"]) < 5 and wind(q)])
        for lat in (40, 45, 50, 55, 60):
            row[f"past{lat}"] = 100*np.mean([any(abs(q["lat"]) >= lat for q in x) for x in p.values()])
        for area in ("NW Pacific", "NE Pacific", "N Atlantic", "N Indian", "SW Indian", "Australia", "SW Pacific", "Other"):
            row["past30 "+area] = 100*np.mean([reach(x) for k, x in p.items() if areas[k] == area])
        rows.append({k: v if isinstance(v, str) else round(float(v), 1) for k, v in row.items()})
        print(rows[-1])
        print("   zonal, poleward m/s by latitude", motion(p.values()))
    if parity is not None:
        return {r["set"]: r for r in rows}
    c.DOC.mkdir(parents=True, exist_ok=True)
    with (c.DOC/({SECOND: "free-second.csv", THIRD: "free-third.csv", FOURTH: "free-fourth.csv", PATHS: "free-paths.csv"}.get(JOBS, "free.csv"))).open("w") as g:
        w = csv.DictWriter(g, rows[0], lineterminator="\n")
        w.writeheader()
        w.writerows(rows)
    return {r["set"]: r for r in rows}



def marks():
    """Registered for the third round. Odd years, except crossings, which use every year."""
    every, odd, out = score(), score(1), []
    seen = odd["observed"]
    rule = JOBS[-1][1]
    ours = f"sea+upper+low climate, {rule}"
    for name, slack in ((f"era5 climate, {rule}", 5), (ours, 7)):
        got = odd[name]
        for k, room in (("alive120", slack), ("alive240", slack), ("limit", slack), ("past30", slack), ("past45", 3)):
            out.append((f"{name}: {k} within {room} points", got[k]-seen[k], abs(got[k]-seen[k]) <= room))
        for k in ("peak", "p90"):
            out.append((f"{name}: {k} within 20%", got[k]/seen[k], abs(got[k]/seen[k]-1) <= .2))
        if JOBS is FOURTH:
            out.append((f"{name}: past55 within 2 points", got["past55"]-seen["past55"], abs(got["past55"]-seen["past55"]) <= 2))
            out.append((f"{name}: some past 60, at most 2.5%", got["past60"], 0 < got["past60"] <= 2.5))
            out.append((f"{name}: strongest at most 100 m/s", got["max"], got["max"] <= 100))
            out.append((f"{name}: over 80 m/s at most 1.5%", got["over80"], got["over80"] <= 1.5))
            out.append((f"{name}: typical wind within 5 degrees of the equator at most 20 m/s", got["equator"], got["equator"] <= 20))
    cross = every[ours]["crossings"]
    out.append((f"{ours}: at most 10 crossings, all years", cross, cross <= 10))
    with (c.DOC/("edge-marks.csv" if JOBS is FOURTH else "life-marks.csv")).open("w") as g:
        w = csv.writer(g, lineterminator="\n")
        w.writerow(("mark", "value", "passed"))
        for k, v, ok in out:
            w.writerow((k, round(float(v), 3), bool(ok)))
            print("PASS" if ok else "MISS", k, round(float(v), 2))


if __name__ == "__main__":
    if "score" not in sys.argv:
        with ProcessPoolExecutor(8) as pool:
            done = list(pool.map(job, [(*j, y) for j in JOBS for y in BLOCKS]))
        for kind, name in JOBS:
            full = {k: v for a, b, d in done if (a, b) == (kind, name) for k, v in d.items()}
            with (OUT/f"free-{kind}-{name}.pkl").open("wb") as g:
                pickle.dump(full, g)
    (marks if JOBS in (THIRD, FOURTH) else score)()
