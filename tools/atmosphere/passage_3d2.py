# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3D-2 part 1: what a colony lives through as a frozen storm passes. See docs/atmosphere/3d2-impacts.md.

test   made-up tracks only
run    the 12 colonies of 3D-1 over the saved 20 years, once
"""
from __future__ import annotations

import csv
import json
from math import pi
from pathlib import Path
import pickle
import sys
from time import perf_counter

import numpy as np

from . import calendar_3a2 as cal, forecast_3d1 as fc, structure_3b as s, tracks_3a2 as t

OUT = Path(".local/atmosphere/3d2")
DOC = Path("docs/atmosphere/3d2")
FIX = 6*t.HOUR
COARSE = 250          # Six game minutes.
NEAR = .1             # Degrees from a boundary at which a turning point is searched tick by tick.
RECOVERY = 3*t.HOUR   # As in 1.1.
FADE = 4000           # The game's sky fade, in ticks.
FIELDS = ("v_max", "r_outer", "front_phase", "land", "q_env")
ZONES = ("rain", "outer", "core", "eye")


def radii(v, r_outer, fp, land, q):
    """Array form of structure_3b.build_profile: reach of rain, wind, 50 kt wind and eye."""
    clip = np.clip
    v, size = np.maximum(v, 0), clip(r_outer, 2., 11.5)
    fp, land, q = clip(fp, 0, 1), clip(land, 0, 1), clip(q, 0, 1)
    rmax = np.minimum(np.maximum(.22+.14*size-.005*np.maximum(0, v-20)+.55*fp, .22), .45*size)
    b = clip(1.15+.75*clip((v-18)/45, 0, 1)-.35*clip((size-4)/6, 0, 1)-.40*fp, .9, 2.1)
    eye = np.where((v >= s.EYE_VMAX_MS) & (fp < .55) & (land < .5), .55*rmax, 0)
    lo, hi = rmax.copy(), size.copy()
    for _ in range(32):
        mid = .5*(lo+hi)
        ratio = rmax/mid
        base = ratio**(.5*b)*np.exp(.5*(1-np.minimum(ratio**b, 80)))
        taper = np.where(mid <= .75*size, 1, .5*(1+np.cos(pi*(mid-.75*size)/(.25*size))))
        up = v*base*taper >= s.DESTRUCTIVE_MS
        lo, hi = np.where(up, mid, lo), np.where(up, hi, mid)
    core = np.where((v < s.DESTRUCTIVE_MS) | (size <= rmax), 0, np.where(v == s.DESTRUCTIVE_MS, rmax, lo))
    dry = (q < .28) & (v < 15) & (fp < .25)
    rain = np.where(dry | (v < 7.5), 0, clip(size*(.85+.35*q+.30*fp), .6*size, 1.45*size))
    return dict(rain=rain, outer=np.where(v > 0, size, 0), core=core, eye=eye)


def move(x, y, u, v, factor):
    """Array form of tracks_3a2.move, position only."""
    speed = np.hypot(u, v)
    safe = np.where(speed > 0, speed, 1)
    arc, lat = np.radians(speed*factor), np.radians(y)
    sa, ca, e, n = np.sin(arc), np.cos(arc), u/safe, v/safe
    z = np.sin(lat)*ca+np.cos(lat)*sa*n
    dx = np.arctan2(e*sa, np.cos(lat)*ca-np.sin(lat)*sa*n)
    return (x+np.degrees(dx)+180) % 360-180, np.degrees(np.arcsin(np.clip(z, -1, 1)))


def away(x, y, lon, lat):
    """Degrees from each point to one place. The frozen function needs arrays of one length."""
    return np.degrees(cal.a.displacement(x, y, np.full_like(x, lon), np.full_like(y, lat))[0])


class Track:
    """A saved path at any tick. The centre follows the frozen step, size and wind change evenly between fixes."""
    def __init__(self, rows):
        self.start, self.end = int(rows[0]["tick"]), int(rows[-1]["tick"])
        self.x, self.y, self.u, self.v = (np.array([r[k] for r in rows], float) for k in ("lon", "lat", "u", "v"))
        self.state = np.array([[r[k] for k in FIELDS] for r in rows], float)

    def zones(self, ticks, lon, lat):
        ticks = np.asarray(ticks, np.int64)
        i, left = np.divmod(ticks-self.start, FIX)
        f = left/FIX
        x, y = move(self.x[i], self.y[i], self.u[i], self.v[i], 6*f*t.PHYSICAL)
        k = np.minimum(i+1, len(self.x)-1)
        r = radii(*(self.state[i]+f[:, None]*(self.state[k]-self.state[i])).T)
        d = away(x, y, lon, lat)
        return d, r


def spans(track, lon, lat):
    """Tick intervals [first inside, first outside) for each zone, and the closest approach."""
    ticks = np.arange(track.start, track.end+1, COARSE)
    if ticks[-1] != track.end:
        ticks = np.append(ticks, track.end)
    d, r = track.zones(ticks, lon, lat)
    out = {}
    for name in ZONES:
        g = d-r[name]
        turn = np.flatnonzero(((g[1:-1] <= g[:-2]) & (g[1:-1] <= g[2:]) & (g[1:-1] >= 0) |
                               (g[1:-1] >= g[:-2]) & (g[1:-1] >= g[2:]) & (g[1:-1] <= 0)) & (abs(g[1:-1]) < NEAR))+1
        at, inside = ticks, (r[name] > 0) & (g < 0)
        if len(turn):
            extra = np.concatenate([np.arange(ticks[i-1], ticks[i+1]+1) for i in turn])
            at = np.union1d(ticks, extra)
            dd, rr = track.zones(at, lon, lat)
            inside = (rr[name] > 0) & (dd < rr[name])
        n = np.flatnonzero(inside[1:] != inside[:-1])
        lo, hi, was = at[n].copy(), at[n+1].copy(), inside[n]
        while len(lo) and (hi-lo).max() > 1:
            mid = (lo+hi)//2
            dd, rr = track.zones(mid, lon, lat)
            same = ((rr[name] > 0) & (dd < rr[name])) == was
            lo, hi = np.where(same, mid, lo), np.where(same, hi, mid)
        edges = [track.start]*bool(inside[0])+hi.tolist()+[track.end]*bool(inside[-1])
        out[name] = [(int(p), int(q)) for p, q in zip(edges[::2], edges[1::2]) if q > p]
    i = int(d.argmin())
    fine = np.arange(ticks[max(i-1, 0)], ticks[min(i+1, len(ticks)-1)]+1)
    dd = track.zones(fine, lon, lat)[0]
    return out, int(fine[dd.argmin()]), float(dd.min())


def event(sid, site, track, lon, lat):
    fix = away(track.x, track.y, lon, lat)
    if fix.min() > 1.45*11.5+6*30*t.PHYSICAL:
        return None
    z, closest, near = spans(track, lon, lat)
    if not z["rain"] and not z["outer"]:
        return None
    total = lambda k: sum(q-p for p, q in z[k])
    rain = z["rain"]
    return dict(storm=sid, site=site, formed=track.start, died=track.end, zones=z, closest=closest, near_deg=near,
                entry=rain[0][0] if rain else None, last_rain=rain[-1][1] if rain else None,
                gaps=max(len(rain)-1, 0), rain_h=total("rain")/t.HOUR, core_h=total("core")/t.HOUR,
                eye_ticks=max((q-p for p, q in z["eye"]), default=0), wind_h=total("outer")/t.HOUR,
                passage_h=(rain[-1][1]+RECOVERY-rain[0][0])/t.HOUR if rain else 0.,
                born_here=bool(rain and rain[0][0] == track.start), died_here=bool(rain and rain[-1][1] == track.end))


def stage(e, tick):
    """The stage a colony sees. Rain without a core turns from outer to rear at the closest approach."""
    has = lambda k: any(p <= tick < q for p, q in e["zones"][k])
    if has("eye"):
        return "eye"
    if has("core"):
        return "core"
    if has("rain"):
        core = e["zones"]["core"]
        return "outer" if tick < (core[0][0] if core else e["closest"]) else "rear" if not core or tick >= core[-1][1] else "between"
    if e["last_rain"] is not None and e["last_rain"] <= tick < e["last_rain"]+RECOVERY:
        return "recovery"
    return "none"


def direct(rows, tick, lon, lat):
    """Independent answer from the frozen scalar functions, sharing none of the array code above."""
    i, left = divmod(tick-rows[0]["tick"], FIX)
    p, k = rows[i], rows[min(i+1, len(rows)-1)]
    f = left/FIX
    x, y = (p["lon"], p["lat"]) if not left else t.move(p["lon"], p["lat"], p["u"], p["v"], 6*f*t.PHYSICAL)[:2]
    v, size, fp, land, q = (p[n]+f*(k[n]-p[n]) for n in FIELDS)
    prof = s.build_profile(v, size, y, fp, land, q)
    d = s._local_radial_unit(x, y, lon, lat)[0]
    return dict(rain=prof.r_rain > 0 and d < prof.r_rain, outer=v > 0 and d < prof.r_outer,
                core=prof.r_destructive > 0 and d < prof.r_destructive, eye=prof.r_eye > 0 and d < prof.r_eye)


def verify(paths, events, sites, seed=3, n=6000):
    """Sampled ticks must agree exactly. Boundaries may differ by at most one tick from rounding."""
    rng = np.random.default_rng(seed)
    wrong = edges = late = 0
    for i in rng.integers(0, len(events), n):
        e = events[i]
        rows, (lon, lat) = paths[e["storm"]], sites[e["site"]]
        tick = int(rng.integers(rows[0]["tick"], rows[-1]["tick"]))
        if e["entry"] is not None and rng.random() < .7:
            tick = int(rng.integers(max(rows[0]["tick"], e["entry"]-RECOVERY), min(rows[-1]["tick"], e["last_rain"]+RECOVERY)))
        got = direct(rows, tick, lon, lat)
        wrong += any(got[k] != any(p <= tick < q for p, q in e["zones"][k]) for k in ZONES)
    for i in rng.permutation(len(events))[:400]:
        e = events[i]
        rows, (lon, lat) = paths[e["storm"]], sites[e["site"]]
        for k in ZONES:
            for a, b in e["zones"][k]:
                for at, inside in ((a, True), (b, False)):
                    if at in (e["formed"], e["died"]):
                        continue
                    edges += 1
                    late += direct(rows, at-2, lon, lat)[k] == inside or direct(rows, min(at+1, e["died"]), lon, lat)[k] != inside
    return dict(samples=n, wrong=int(wrong), edges=edges, edges_off_by_more_than_one_tick=int(late))


def straight(v, size, speed, days=14, lat=18., heading=(-1., 0.), start=0, decay=0.):
    """A made-up storm passing over 140 E at mid-life."""
    x, y, rows = 140.+speed*t.PHYSICAL*days*12/np.cos(np.radians(lat)), lat, []
    for i in range(days*4+1):
        rows.append(dict(tick=start+i*FIX, lon=x, lat=y, u=speed*heading[0], v=speed*heading[1], v_max=max(0., v-decay*i),
                         r_outer=size, front_phase=0., land=0., q_env=.8, reason=""))
        x, y = t.move(x, y, speed*heading[0], speed*heading[1], 6*t.PHYSICAL)[:2]
    return rows


CASES = dict(compact_intense=(55., 3., 5.), broad_moderate=(30., 9., 5.), typical=(38., 5., 5.), stalled=(38., 5., 1.), fast=(38., 5., 12.))


def cases():
    out = []
    for name, (v, size, speed) in CASES.items():
        rows = straight(v, size, speed)
        near = min(rows, key=lambda r: abs((r["lon"]-140+180) % 360-180))
        for label, off in (("over", 0.), ("aside", 2.)):
            e = event(name, label, Track(rows), near["lon"], near["lat"]+off)
            out.append(dict(case=name, pass_=label, wind_ms=v, size_deg=size, speed_ms=speed,
                            **{k: round(e[k], 2) for k in ("passage_h", "rain_h", "core_h", "wind_h", "near_deg")}, eye_ticks=e["eye_ticks"]))
    return out


def test():
    rng = np.random.default_rng(1)
    v, size, fp, land, q = (rng.uniform(a, b, 300) for a, b in ((0, 90), (2, 11.5), (0, 1), (0, 1), (.05, 1)))
    r = radii(v, size, fp, land, q)
    for i in range(300):
        p = s.build_profile(v[i], size[i], 20., fp[i], land[i], q[i])
        np.testing.assert_allclose([r[k][i] for k in ("rain", "core", "eye")], [p.r_rain, p.r_destructive, p.r_eye], atol=1e-12)
    paths, sites, events = {}, {"a": (140., 18.), "b": (140., 20.5), "c": (141., 17.4)}, []
    for i, (name, c) in enumerate(CASES.items()):
        paths[name] = straight(*c, start=t.YEAR-7*t.DAY-i*777, decay=.3)
        track = Track(paths[name])
        for site, at in sites.items():
            e = event(name, site, track, *at)
            if e:
                events.append(e)
                for tick in range(e["entry"], e["last_rain"], 9973):
                    assert stage(e, tick) != "none"
    assert any(e["entry"] < t.YEAR < e["last_rain"] for e in events)
    # Nothing shorter than the coarse step may slip through: a storm whose eye only grazes a site.
    rows = straight(50., 4., 5.)
    mid = rows[28]
    edge = s.build_profile(50., 4., mid["lat"], 0, 0, .8).r_eye
    for miss in (1e-3, 1e-4, 1e-5):
        z = spans(Track(rows), mid["lon"], mid["lat"]+edge-miss)[0]["eye"]
        assert len(z) == 1, (miss, z)
    assert not spans(Track(rows), mid["lon"], mid["lat"]+edge+.05)[0]["eye"]
    check = verify(paths, events, sites, n=600)
    assert not check["wrong"] and not check["edges_off_by_more_than_one_tick"], check
    print("passage tests passed", check)


def write(name, rows):
    DOC.mkdir(parents=True, exist_ok=True)
    with (DOC/(name+".csv")).open("w", newline="") as g:
        w = csv.DictWriter(g, rows[0], lineterminator="\n")
        w.writeheader()
        w.writerows({k: round(v, 3) if isinstance(v, float) else v for k, v in r.items()} for r in rows)


def pct(x, q):
    return float(np.percentile(x, q)) if len(x) else float("nan")


def run():
    start = perf_counter()
    OUT.mkdir(parents=True, exist_ok=True)
    assert not (OUT/"passages.pkl").exists(), "scored once already"
    with (fc.OUT/"actual_y0_19.pkl").open("rb") as g:
        saved = pickle.load(g)
    paths, meta = saved["paths"], saved["meta"]
    sites = {n: (x, y) for n, x, y in fc.COLONIES}
    tracks = {k: Track(p) for k, p in paths.items() if len(p) > 1}
    events = [e for k, tr in tracks.items() for n, at in sites.items() if (e := event(k, n, tr, *at))]
    again = [e for k in reversed(tracks) for n in reversed(sites) if (e := event(k, n, Track(paths[k]), *sites[n]))]
    replay = sorted(map(repr, events)) == sorted(map(repr, again))
    check = verify(paths, events, sites)

    with (fc.OUT/"issues_extrapolate_systems.pkl").open("rb") as g:
        issues = pickle.load(g)
    first = {}
    for (sid, tick), rows in sorted(issues.items(), key=lambda p: p[0][1]):
        for n, (x, y) in sites.items():
            if (sid, n) not in first and any(fc.great_circle_deg(r["lon"], r["lat"], x, y) <= r["r_outer"] for r in rows):
                first[sid, n] = tick
    leads = []
    for e in events:
        e["alert"] = first.get((e["storm"], e["site"]))
        if e["zones"]["outer"] and e["alert"] is not None:
            e["lead_h"] = (e["zones"]["outer"][0][0]-e["alert"])/t.HOUR
            leads.append(e["lead_h"])
    wet = [e for e in events if e["zones"]["rain"]]
    groups = dict(all=wet, direct_hit=[e for e in wet if e["zones"]["core"]], eye=[e for e in wet if e["eye_ticks"]],
                  passing=[e for e in wet if not e["zones"]["core"]])
    table = []
    for name, es in groups.items():
        whole = [e for e in es if not e["born_here"] and not e["died_here"]]
        for kind, chosen in (("every", es), ("neither formed nor died here", whole)):
            p = np.array([e["passage_h"] for e in chosen])
            table.append(dict(group=name, storms=kind, n=len(chosen), passage_p10_h=pct(p, 10), passage_med_h=pct(p, 50), passage_p90_h=pct(p, 90),
                              share_12_28h=float(np.mean((p >= 12) & (p <= 28))) if len(p) else float("nan"),
                              rain_med_h=pct([e["rain_h"] for e in chosen], 50), wind_med_h=pct([e["wind_h"] for e in chosen], 50),
                              core_med_h=pct([e["core_h"] for e in chosen], 50), eye_med_ticks=pct([e["eye_ticks"] for e in chosen if e["eye_ticks"]], 50),
                              eyes=sum(e["eye_ticks"] > 0 for e in chosen), eyes_4000=sum(e["eye_ticks"] >= FADE for e in chosen)))
    by_site, overlaps = [], []
    for n in sites:
        mine = sorted((e for e in wet if e["site"] == n), key=lambda e: e["entry"])
        marks = sorted([(p, 1) for e in mine for p, q in e["zones"]["rain"]]+[(q, -1) for e in mine for p, q in e["zones"]["rain"]])
        busy = wet_ticks = depth = 0
        for (p, k), (q, _) in zip(marks, marks[1:]):
            depth += k
            wet_ticks += (q-p)*(depth > 0)
            busy += (q-p)*(depth > 1)
        pairs = sum(b["entry"] < a["last_rain"] for i, a in enumerate(mine) for b in mine[i+1:])
        overlaps.append(pairs)
        by_site.append(dict(site=n, storms_per_year=len(mine)/20, direct_per_year=sum(bool(e["zones"]["core"]) for e in mine)/20,
                            eyes_per_year=sum(e["eye_ticks"] > 0 for e in mine)/20, rain_share_of_year=wet_ticks/(20*t.YEAR),
                            overlapping_pairs=pairs, overlap_h_per_year=busy/20/t.HOUR,
                            passage_med_h=pct([e["passage_h"] for e in mine], 50)))
    keys = [(e["storm"], e["site"]) for e in events]
    rows_of = lambda e: paths[e["storm"]]
    false_eye = 0
    for e in events:
        for a, b in e["zones"]["eye"]:
            for tick in np.linspace(a, b-1, 5).astype(int):
                i, left = divmod(int(tick)-e["formed"], FIX)
                r = rows_of(e)
                v = r[i]["v_max"]+left/FIX*(r[min(i+1, len(r)-1)]["v_max"]-r[i]["v_max"])
                false_eye += v < s.EYE_VMAX_MS-1e-9
    marks = [("sampled ticks agree with the frozen scalar functions", check["wrong"], check["wrong"] == 0),
             ("boundaries within one tick", check["edges_off_by_more_than_one_tick"], check["edges_off_by_more_than_one_tick"] == 0),
             ("no warning before formation", sum(e["alert"] is not None and e["alert"] < e["formed"] for e in events), None),
             ("no eye below typhoon strength", false_eye, false_eye == 0),
             ("one event per storm and colony", len(keys)-len(set(keys)), len(keys) == len(set(keys))),
             ("reverse order and cold rebuild identical", int(not replay), replay),
             ("events across a year boundary were included", sum(e["entry"]//t.YEAR != e["last_rain"]//t.YEAR for e in wet), None)]
    marks[2] = (*marks[2][:2], marks[2][1] == 0)
    marks[6] = (*marks[6][:2], marks[6][1] > 0)
    summary = dict(events=len(events), wet=len(wet), check=check, gaps=sum(e["gaps"] > 0 for e in wet), born_here=sum(e["born_here"] for e in wet),
                   died_here=sum(e["died_here"] for e in wet), overlapping_pairs=sum(overlaps),
                   wind_events=sum(bool(e["zones"]["outer"]) for e in events), never_alerted=sum(bool(e["zones"]["outer"]) and e["alert"] is None for e in events),
                   alerted_no_wind=sum(k not in {(e["storm"], e["site"]) for e in events if e["zones"]["outer"]} for k in first),
                   lead_h={q: pct(leads, q) for q in (10, 50, 90)}, lead_at_least_12h=float(np.mean(np.array(leads) >= 12)),
                   seconds=perf_counter()-start)
    with (OUT/"passages.pkl").open("wb") as g:
        pickle.dump(events, g)
    write("passages", table)
    write("passages-by-colony", by_site)
    write("passage-cases", cases())
    write("passage-marks", [dict(mark=a, value=b, passed=bool(c)) for a, b, c in marks])
    (DOC/"passage-summary.json").write_text(json.dumps(summary, indent=2)+"\n")
    for r in (*table, *by_site, *cases(), *marks, summary):
        print(r)


if __name__ == "__main__":
    dict(test=test, run=run)[sys.argv[1]]()
