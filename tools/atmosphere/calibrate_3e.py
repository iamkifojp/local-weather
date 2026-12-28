# SPDX-License-Identifier: GPL-3.0-or-later
"""Fit storm strength on observed typhoon tracks with real conditions. See docs/atmosphere/3e-earth.md.

fit     search on even years only
test    score the frozen choice once on odd years
"""
from dataclasses import asdict, replace
import csv
import json
from pathlib import Path
import sys

import numpy as np

from . import lifecycle_3c2 as f, structure_3b as s
from .bench_3e import OUT
from .maps_3c import basin
from .run_3c2 import OWN

DOC = Path("docs/atmosphere/3e")
NAMES = ("warm", "cool", "width", "grow", "cold", "tear", "settle", "top", "spread")
LOW = np.array([20, 16, 8, 24, .0005, .002, 0, 60, 1])
NORTH = ("turn", "north")
LIFE = ("spent", "gust", "span", "vary", "wane")
EDGE = ("spin", "curl", "peak", "carry")
CHOSEN = dict(warm=20.76, cool=22.19, width=13.12, grow=114.7, cold=.0019, tear=.0194, settle=.0127, top=125.8, spread=3.839)
POLE = .14
CHOSEN_NORTH = dict(CHOSEN, turn=3., north=30.)
CHOSEN_LIFE = dict(CHOSEN, turn=1.5, north=30., spent=16., gust=13.5, span=370., vary=.6, wane=.05)
CHOSEN_EDGE = dict(CHOSEN_LIFE, turn=.9, spent=13., spin=6., curl=2.8, peak=108., carry=1.5)
HIGH = np.array([60, 24, 40, 120, .010, .030, .04, 130, 4])
LATS, WINDS = ((8, 20), (20, 30), (30, 40), (40, 60)), ((10, 25), (25, 40), (40, 90))
CHECK = (48, 120, 240)


def spells(ids):
    return np.array([[f.spell(OWN, k, 6*i) for k in ids] for i in range(57)])


def births(ids):
    """Each storm's place in the spread of natural spans."""
    return np.log([f.lifespan(OWN, k, f.Rules("one", span=1., vary=1.)) for k in ids])


class Free:
    """Conditions along our own free-moving tracks, which do not stop where the real storm stopped."""
    def __init__(self, years, name="era5-north"):
        import pickle
        from . import run_3c as old, tracks_3a2 as t
        obs, truth = old.observed(), {}
        for k, r in obs.items():
            n = max((i for i, q in enumerate(r) if q["kt"] and float(q["kt"]) >= 20), default=None)
            if n is not None and r[0]["year"] % 2 in years:
                truth[k] = [q for q in r[:n+1] if q["tick"]-r[0]["tick"] <= 336*t.HOUR]
        with (OUT/f"free-{name}.pkl").open("rb") as g:
            paths = pickle.load(g)
        self.ids = sorted(truth)
        z = np.full((57, len(self.ids), 5), np.nan)
        for j, k in enumerate(self.ids):
            for i, q in enumerate(paths[k]):
                z[i, j] = abs(q["lat"]), q["land"], q["sea"], q["q_env"], q["shear"]
        self.lat, self.land, self.sst, self.q, self.shear = np.moveaxis(z, 2, 0)
        self.on = np.isfinite(self.lat)
        self.vig, self.spell, self.born = np.array([s.storm_vigour(OWN, k) for k in self.ids]), spells(self.ids), births(self.ids)
        self.life = np.array([(truth[k][-1]["tick"]-truth[k][0]["tick"])/t.HOUR for k in self.ids])
        self.top = np.array([max(float(q["kt"] or 0)*.514444 for q in truth[k]) for k in self.ids])
        self.north = np.array([max(abs(q["lat"]) for q in truth[k]) for k in self.ids])


def lives(b, r):
    """Life, reach and peak along free tracks as (ours, observed)."""
    wind, end = run(b, r)
    far, top, life = np.where(wind > 0, b.lat, 0).max(0), wind.max(0), 6*end
    out = {f"alive{h}": (100*np.mean(life >= h), 100*np.mean(b.life >= h)) for h in (48, 120, 192, 240, 288, 336)}
    out |= {f"past{a}": (100*np.mean(far >= a), 100*np.mean(b.north >= a)) for a in (30, 40, 45, 50)}
    return out | {f"peak{p}": (np.percentile(top, p), np.percentile(b.top, p)) for p in (25, 50, 75, 90)} | {"life": (np.median(life), np.median(b.life))}


class Bench:
    def __init__(self, years, real=True):
        d = np.load(OUT/"bench.npz")
        keep = np.isin(d["year"] % 2, years)
        x, pos = d["x"][keep], {k: i for i, k in enumerate(d["fields"])}
        self.ids = [str(k) for k in d["ids"][keep]]
        pre = "real_" if real else ""
        g = lambda k: x[:, :, pos[k]].T
        self.lat, self.obs, self.land = abs(g("lat")), g("wind"), g("land")
        self.sst, self.q, self.shear = g(pre+"sst"), g(pre+"q"), g(pre+"shear")
        self.sst = np.where(np.isfinite(g("sst")), self.sst, np.nan)
        self.on = np.isfinite(g("lat"))
        self.last = self.on.sum(0)-1
        self.vig = np.array([s.storm_vigour(OWN, k) for k in self.ids])
        self.basin = np.array([basin(x[i, 0, 0], x[i, 0, 1]) for i in range(len(x))])
        self.spell, self.born = spells(self.ids), births(self.ids)
        self.north = np.nanmax(np.where(self.on, self.lat, np.nan), 0)
        sea = self.on & (self.land < .05) & np.isfinite(self.sst)
        rows = np.arange(len(self.on)-4)
        ok = np.array([sea[i:i+5].all(0) & np.isfinite(self.obs[i]) & np.isfinite(self.obs[i+4]) & (self.obs[i] >= 10) for i in rows])
        self.i, self.k = np.nonzero(ok)
        self.change = self.obs[self.i+4, self.k]-self.obs[self.i, self.k]


def step(v, phase, dry_h, lat, land, sst, q, shear, vig, r, dt=6, late=0., age=0., born=0.):
    """Array form of lifecycle_3c2.step for full rules without fronts."""
    clip = np.clip
    warm, cool, width, grow, cold, tear, settle, top, spread, turn, north, spent, _, span, vary, wane, spin, curl, peak, carry = (*r, *[0]*11)[:20]
    wet = (land < 1) & np.isfinite(sst)
    T = np.where(np.isfinite(sst), sst, 20.)
    dry, moist = clip((.7-q)/.45, 0, 1), clip((q-.28)/.30, 0, 1)
    relief = 1-.65*phase*moist
    potential = np.where(T >= 26, warm+(top-warm)*clip((T-26)/6, 0, 1), warm*clip((T-cool)/(26-cool), 0, 1))
    target = (1+(vig-1)*spread)*potential*(.45+.55*clip((q-.15)/.7, 0, 1)**.7)/(1+(np.maximum(0, shear-6)*(.7+.6*dry)/width)**2)
    if peak:
        target = np.where(target > peak-30, peak-30*np.exp(-(target-peak+30)/30), target)
    if spin:
        target = target*np.minimum(1, lat/spin)**curl
    target = np.maximum(target, north*phase*(np.exp(-late/(spent*np.exp(carry*born))) if spent else 1))
    fresh = 1/(1+(age/(span*np.exp(vary*born)))**4) if span else 1.
    target = target*fresh
    calm = 1-phase if north else 1
    up = v+(target-v)*(1-np.exp(-dt/grow))*(1-land)
    loss = (settle+cold*np.maximum(0, 26-T)*relief+tear*np.maximum(0, (shear-14)/10)*(.5+dry)*relief*calm +
            .010*np.maximum(0, .55-q)+wane*(1-fresh))*dt*(1-land)
    nxt = np.where(wet, np.where(target > v, up, target+(v-target)*np.exp(-loss)), v)
    base = 13*moist*np.exp(-dry_h/48)
    nxt = np.where(land > 0, np.where(nxt > base, base+(nxt-base)*np.exp(-.095*land*dt), nxt*np.exp(-.02*land*dt)), nxt)
    nxt = np.maximum(0, v+clip(nxt-v, -2*dt, 1.5*dt))
    chill = np.where(np.isfinite(sst), np.maximum(0, (24-T)/6), 0)
    p = clip(phase+dt/24*(.4*chill-.15), 0, 1)
    push = np.where(~np.isfinite(sst) | (T < 26), .5*clip((shear-12)/15, 0, 1)*clip((lat-18)/10, 0, 1)*moist, 0)
    push = push+np.where(wet & (T < 26), turn*clip((26-T)/6, 0, 1)*clip((lat-25)/10, 0, 1), 0)
    return nxt, clip(p+dt/24*push, 0, 1), np.maximum(0, dry_h+dt*land-.5*dt*(1-land))


def run(b, r):
    """Whole life from 14 m/s along the observed track. Returns wind [step, storm] and last living step."""
    n = b.on.shape[1]
    v, phase, dry, late = np.full(n, 14.), np.zeros(n), np.zeros(n), np.zeros(n)
    shear = np.maximum(0, b.shear+r[12]*b.spell) if len(r) > 12 else b.shear
    wind, alive, end = np.zeros(b.on.shape), np.ones(n, bool), np.zeros(n, int)
    for i in range(len(b.on)):
        w = v*min(1, max(0, (336-6*i)/24))
        alive &= b.on[i] & ((w >= 10) | (6*i > 312))
        wind[i] = np.where(alive, w, 0)
        end[alive] = i
        before = phase
        v, phase, dry = step(v, phase, dry, *(np.nan_to_num(z[i]) if z is not b.sst else z[i] for z in (b.lat, b.land, b.sst, b.q, shear)), b.vig, r, late=late, age=6*i, born=b.born)
        late = late+6*before
    return wind, end


def bins(b, r):
    v, phase, dry = b.obs[b.i, b.k], np.zeros(len(b.i)), np.zeros(len(b.i))
    v0 = v
    for j in range(4):
        i = b.i+j
        v, phase, dry = step(v, phase, dry, b.lat[i, b.k], b.land[i, b.k], b.sst[i, b.k], b.q[i, b.k], b.shear[i, b.k], 1., r, age=6*i, born=b.born[b.k])
    la, out = b.lat[b.i, b.k], []
    for lo, hi in LATS:
        for a, c in WINDS:
            m = (la >= lo) & (la < hi) & (v0 >= a) & (v0 < c)
            out.append((f"{lo}-{hi}", f"{a}-{c}", int(m.sum()), float(b.change[m].mean()), float((v-v0)[m].mean())))
    return out


def measure(b, r):
    wind, end = run(b, r)
    past = (np.where(wind > 0, b.lat, 0) >= 30).any(0)
    out = dict(n=len(past), past30=100*past.mean(), past30_obs=100*(b.north >= 30).mean())
    for h in CHECK:
        out[f"alive{h}"], out[f"alive{h}_obs"] = 100*(end >= h//6).mean(), 100*(b.last >= h//6).mean()
    for a in (40, 45, 50):
        out[f"past{a}"], out[f"past{a}_obs"] = 100*(np.where(wind > 0, b.lat, 0) >= a).any(0).mean(), 100*(b.north >= a).mean()
    top, seen = wind.max(0), np.nanmax(np.where(b.on, b.obs, np.nan), 0)
    for name, pct in (("median", 50), ("p90", 90)):
        out["peak_"+name], out[f"peak_{name}_obs"] = float(np.percentile(top, pct)), float(np.percentile(seen, pct))
    fix = np.where(np.isfinite(b.obs), np.arange(len(b.on))[:, None], -1).max(0)
    sea = (b.land[fix, np.arange(len(fix))] < .5) & (fix < len(b.on)-5)
    out["end_wind"], out["end_wind_obs"] = float(wind[fix, np.arange(len(fix))][sea].mean()), float(b.obs[fix, np.arange(len(fix))][sea].mean())
    out["bins"] = bins(b, r)
    out["bin_mae"] = float(np.mean([abs(p-o) for _, _, n, o, p in out["bins"] if n >= 30]))
    out["basins"] = {k: (int(m.sum()), 100*float((b.north[m] >= 30).mean()), 100*float(past[m].mean())) for k in sorted(set(b.basin)) for m in [b.basin == k]}
    return out


def cost(b, r):
    m = measure(b, r)
    gap = lambda k: m[k]-m[k+"_obs"]
    area = [abs(p-o) for n, o, p in m["basins"].values() if n >= 50]
    return (abs(gap("past30"))/5+np.mean(area)/10+sum(abs(gap(f"alive{h}")) for h in CHECK)/15+m["bin_mae"]/2+abs(gap("end_wind"))/4 +
            abs(gap("peak_median"))/5+abs(gap("peak_p90"))/8)


def fit(b, seed):
    rng = np.random.default_rng(seed)
    pop = LOW+(HIGH-LOW)*rng.random((28, len(LOW)))
    score = np.array([cost(b, r) for r in pop])
    for _ in range(32):  # Differential evolution.
        for i in range(len(pop)):
            x, y, z = pop[rng.choice(len(pop), 3, replace=False)]
            trial = np.where(rng.random(len(LOW)) < .8, pop[score.argmin()]*.5+x*.5+.6*(y-z), pop[i])
            trial = np.where((trial < LOW) | (trial > HIGH), pop[i], trial)
            c = cost(b, trial)
            if c < score[i]:
                pop[i], score[i] = trial, c
    return float(score.min()), pop[score.argmin()].tolist()


def vector(rules):
    return np.array([getattr(rules, k) for k in NAMES])


def rules(r, name="earth"):
    return replace(f.FULL, name=name, **dict(zip(NAMES+NORTH+LIFE+EDGE, map(float, r))))


def full():
    return replace(rules([CHOSEN_LIFE[k] for k in NAMES+NORTH+LIFE], "full"), pole=POLE)


def edge():
    return replace(rules([CHOSEN_EDGE[k] for k in NAMES+NORTH+LIFE+EDGE], "edge"), pole=POLE)


def show(title, m):
    print(title, {k: round(float(v), 1) for k, v in m.items() if isinstance(v, (int, float))})
    print("  24 h change, observed / model:", " ".join(f"{a}|{w}:{o:.1f}/{p:.1f}" for a, w, n, o, p in m["bins"] if n >= 30))
    print("  past 30, observed / model:", " ".join(f"{k}({n}):{o:.0f}/{p:.0f}" for k, (n, o, p) in m["basins"].items() if n >= 50))


def main():
    from concurrent.futures import ProcessPoolExecutor
    b = Bench([0])
    if sys.argv[1] == "fit":
        show("3C-2 rules, model Earth", measure(Bench([0], False), vector(f.FULL)))
        show("3C-2 rules, real conditions", measure(b, vector(f.FULL)))
        with ProcessPoolExecutor(4) as pool:
            got = sorted(pool.map(fit, [b]*4, range(4)))
        for c, r in got:
            print(round(c, 3), dict(zip(NAMES, np.round(r, 4).tolist())))
        show("best fit, real conditions", measure(b, np.array(got[0][1])))
        show("best fit, model Earth", measure(Bench([0], False), np.array(got[0][1])))
        show("chosen, rounded", measure(b, np.array([CHOSEN[k] for k in NAMES])))
        (OUT/"fit.json").write_text(json.dumps(dict(cost=got[0][0], rules=dict(zip(NAMES, got[0][1])), all=got), indent=1))

    if sys.argv[1] == "test":
        test()
    if sys.argv[1] == "north":
        north()


def test():
    odd, r = Bench([1]), np.array([CHOSEN[k] for k in NAMES])
    m, base = measure(odd, r), measure(odd, vector(f.FULL))
    show("3C-2 rules, held-back years", base)
    show("chosen, held-back years", m)
    show("chosen, held-back years, model Earth", measure(Bench([1], False), r))
    gap = lambda k: m[k]-m[k+"_obs"]
    marks = [("past 30 within 5 points", gap("past30"), abs(gap("past30")) <= 5)]
    marks += [(f"past 30 within 10 points, {k}", p-o, abs(p-o) <= 10) for k, (n, o, p) in m["basins"].items() if n >= 50]
    marks += [(f"alive at {h} h within 5 points", gap(f"alive{h}"), abs(gap(f"alive{h}")) <= 5) for h in CHECK]
    marks += [(f"peak {k} within 15%", m["peak_"+k]/m[f"peak_{k}_obs"], abs(m["peak_"+k]/m[f"peak_{k}_obs"]-1) <= .15) for k in ("median", "p90")]
    marks += [("24 h change error at most 2.5 m/s and below 3C-2", m["bin_mae"], m["bin_mae"] <= 2.5 and m["bin_mae"] < base["bin_mae"])]
    DOC.mkdir(parents=True, exist_ok=True)
    with (DOC/"strength-marks.csv").open("w") as g:
        w = csv.writer(g, lineterminator="\n")
        w.writerow(("mark", "value", "passed"))
        for k, v, ok in marks:
            w.writerow((k, round(float(v), 3), bool(ok)))
            print("PASS" if ok else "MISS", k, round(float(v), 2))



def north():
    odd = Bench([1])
    m = measure(odd, np.array([CHOSEN_NORTH[k] for k in NAMES+NORTH]))
    before = measure(odd, np.array([CHOSEN[k] for k in NAMES]))
    show("step 1 rules, held-back years", before)
    show("with mid-latitude change, held-back years", m)
    gap = lambda k: m[k]-m[k+"_obs"]
    marks = [(f"past {a} within 2 points", gap(f"past{a}"), abs(gap(f"past{a}")) <= 2) for a in (40, 45, 50)]
    marks += [(f"24 h change at 40-60, {w} m/s, within 3 m/s", p-o, abs(p-o) <= 3) for a, w, n, o, p in m["bins"] if a == "40-60" and n >= 30]
    marks += [("past 30 within 5 points", gap("past30"), abs(gap("past30")) <= 5)]
    marks += [(f"alive at {h} h within 5 points", gap(f"alive{h}"), abs(gap(f"alive{h}")) <= 5) for h in CHECK]
    marks += [(f"peak {k} within 15%", m["peak_"+k]/m[f"peak_{k}_obs"], abs(m["peak_"+k]/m[f"peak_{k}_obs"]-1) <= .15) for k in ("median", "p90")]
    with (DOC/"north-marks.csv").open("w") as g:
        w = csv.writer(g, lineterminator="\n")
        w.writerow(("mark", "value", "passed"))
        for k, v, ok in marks:
            w.writerow((k, round(float(v), 3), bool(ok)))
            print("PASS" if ok else "MISS", k, round(float(v), 2))


if __name__ == "__main__":
    main()
