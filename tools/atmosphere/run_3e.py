# SPDX-License-Identifier: GPL-3.0-or-later
"""Free-moving Earth storms with model or ERA5 climate conditions. See docs/atmosphere/3e-earth.md."""
from concurrent.futures import ProcessPoolExecutor
import csv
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
JOBS = SECOND if "second" in sys.argv else FIRST
RULES = {"3C-2": f.FULL, "chosen": c.rules([c.CHOSEN[k] for k in c.NAMES], "chosen"),
         "north": c.rules([c.CHOSEN_NORTH[k] for k in c.NAMES+c.NORTH], "north")}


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
        return climate_3e.environment("all", level=True, upper=kind == "sea+upper")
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
    kind, name = args
    env, obs = environment(kind), old.observed()
    band, ledger, out = Trade(env.winds, "UV", OWN), f.Ledger(), {}
    clocks = {k: earth_clock(datetime.fromisoformat(r[0]["date"])) for k, r in obs.items()}
    for sid in sorted(obs, key=lambda k: (clocks[k].wake0, k)):
        ledger.prune(clocks[sid].wake0)
        rows = cal.active(f.integrate(env, sid, obs[sid][0]["lon"], obs[sid][0]["lat"], clocks[sid], band, RULES[name], ledger))
        ledger.add(sid, rows)
        out[sid] = rows
    with (OUT/f"free-{kind}-{name}.pkl").open("wb") as g:
        pickle.dump(out, g)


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


def score():
    obs, truth = old.observed(), {}
    for k, r in obs.items():
        n = max((i for i, q in enumerate(r) if q["kt"] and float(q["kt"]) >= 20), default=None)
        if n is not None:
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
        for lat in (40, 45, 50):
            row[f"past{lat}"] = 100*np.mean([any(abs(q["lat"]) >= lat for q in x) for x in p.values()])
        for area in ("NW Pacific", "NE Pacific", "N Atlantic", "N Indian", "SW Indian", "Australia", "SW Pacific", "Other"):
            row["past30 "+area] = 100*np.mean([reach(x) for k, x in p.items() if areas[k] == area])
        rows.append({k: v if isinstance(v, str) else round(float(v), 1) for k, v in row.items()})
        print(rows[-1])
        print("   zonal, poleward m/s by latitude", motion(p.values()))
    c.DOC.mkdir(parents=True, exist_ok=True)
    with (c.DOC/("free-second.csv" if JOBS is SECOND else "free.csv")).open("w") as g:
        w = csv.DictWriter(g, rows[0], lineterminator="\n")
        w.writeheader()
        w.writerows(rows)


if __name__ == "__main__":
    if "score" not in sys.argv:
        with ProcessPoolExecutor(4) as pool:
            list(pool.map(job, JOBS))
    score()
