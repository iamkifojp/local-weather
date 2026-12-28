# SPDX-License-Identifier: GPL-3.0-or-later
"""Trial C1: storm rain from central pressure, size, moisture and luck. See docs/atmosphere/c1-storm-rain.md.

test    made-up storms only
run     24 cities over the saved 20 storm years, once
"""
from functools import lru_cache
import hashlib
import pickle
from statistics import NormalDist
import sys

import numpy as np

from . import rain_3d2 as old

city, fc, p, s, t, w = old.city, old.fc, old.p, old.s, old.t, old.w
DOC = old.a.Path("docs/atmosphere/c1")
CLOCK = 365/60        # Ordinary rain fits a real year into 60 days.
SIZE = 4.8            # Middle reach of storm winds, degrees. The measured averages carry no size.
SPREAD = .5           # Assumed storm-to-storm scatter (log). No source found.
KM = 111.2


@lru_cache(None)
def _table():
    v = np.linspace(0, 100, 201)
    return np.array([s.build_profile(q, SIZE, 20.).dp_centre_hpa for q in v]), v


def luck(sid):
    """One draw per storm, averaging 1. Two in three storms fall between about half and one and a half."""
    h = int.from_bytes(hashlib.blake2b(f"{sid}|rain".encode(), digest_size=8).digest(), "big")
    return float(np.exp(SPREAD*NormalDist().inv_cdf((h+.5)/2**64)-SPREAD**2/2))


def rate(prof, d):
    """Mean rain in real mm/h at d degrees: R-CLIPER (Tuleya et al. 2007, as coded in CLIMADA), driven by the pressure drop."""
    if prof.r_rain <= 0 or d >= prof.r_rain:
        return 0.
    dp, v = _table()
    u = 1+(np.interp(prof.dp_centre_hpa, dp, v)/.514444-35)/33
    mid, top = max(0., -1.1+3.96*u), max(0., -1.6+4.8*u)
    peak, fade = max(10., 64-13*u), max(40., 150-16*u)
    km = d*KM*SIZE/prof.r_outer
    r = mid+(top-mid)*km/peak if km <= peak else top*np.exp(-(km-peak)/fade)
    if d < prof.r_eye:
        r *= (d/prof.r_eye)**3
    edge = min(1., (1-d/prof.r_rain)/.25)
    return float(r*25.4/24*edge*(.4+.75*prof.q_env))


def storm_rain(rows, lon, lat, sid=None, clock=CLOCK):
    """Hours, rain in game mm/h, closest distance and the central pressure then."""
    track = p.Track(rows)
    hours = np.arange(-(-track.start//t.HOUR), (track.end-1)//t.HOUR+1)
    d, r = track.zones(hours*t.HOUR, lon, lat)
    i, left = np.divmod(hours*t.HOUR-track.start, p.FIX)
    k = np.minimum(i+1, len(track.x)-1)
    state = track.state[i]+(left/p.FIX)[:, None]*(track.state[k]-track.state[i])
    prof = lambda n: s.build_profile(state[n][0], state[n][1], lat, *state[n][2:])
    out = np.zeros(len(hours))
    for n in np.flatnonzero(d < r["rain"]):
        out[n] = rate(prof(n), float(d[n]))
    n = int(d.argmin())
    return hours, out*clock*(1. if sid is None else luck(sid)), float(d[n]), prof(n).p_centre_hpa


def test():
    f = lambda v, size, d: rate(s.build_profile(v, size, 20.), d)
    # At the reference size and moisture the published numbers come back: 45 m/s, 111.2 km out.
    u = 1+(45/.514444-35)/33
    assert abs(f(45, SIZE, 1.)-(-1.6+4.8*u)*np.exp(-(KM-(64-13*u))/(150-16*u))*25.4/24) < .03
    total = lambda v, size: storm_rain(p.straight(v, size, 5., start=30*t.DAY), 140., 18.)[1].sum()
    by_wind, by_size = [total(v, 4.8) for v in (20, 30, 45, 60)], [total(40, q) for q in (3.5, 4.8, 6.5)]
    assert by_wind == sorted(by_wind) and by_size == sorted(by_size), (by_wind, by_size)
    draws = np.array([luck(n) for n in range(4000)])
    assert abs(draws.mean()-1) < .03 and luck(5) == luck(5)
    print("tests passed", np.round(by_wind), np.round(by_size), np.percentile(draws, [5, 16, 50, 84, 95]).round(2))


def day(mm):
    return old.day_max(mm) if len(mm) > 24 else float(mm.sum())


def run():
    assert not (DOC/"marks.csv").exists(), "scored once already"
    DOC.mkdir(parents=True, exist_ok=True)
    with (fc.OUT/"actual_y0_19.pkl").open("rb") as g:
        paths = {k: v for k, v in pickle.load(g)["paths"].items() if len(v) > 1}
    inputs = {n: x["inputs"] for n, x in old.json.loads((city.OUT/"summary.json").read_text()).items()}
    Y, H = old.YEARS, old.HOURS
    checks, passes, table, wet, saved = {}, [], [], {}, {}
    def mark(name, place, ok):
        checks.setdefault(name, []).extend([] if ok else [place])
    for name, c in city.EVERY.items():
        led, years = old.ledger(name), np.arange(Y) % 3
        base = led["mm"].reshape(3, H)[years].ravel()
        season = led["season"].reshape(3, H)[years]
        budgets = led["year_budget"][::H][years]
        storms, about = [], []
        for sid, rows in paths.items():
            x, y = (np.array([r[k] for r in rows]) for k in ("lon", "lat"))
            if p.away(x, y, c["lon"], c["lat"]).min() > 1.45*11.5+6*30*t.PHYSICAL:
                continue
            h, mm, d, hpa = storm_rain(rows, c["lon"], c["lat"], sid)
            if mm.any():
                storms.append((h, mm, 0))
                about.append((sid, h, mm, d, hpa))
        raw, mm = old.add(base, budgets, storms)
        by, plain, ours = mm.reshape(Y, H), base.reshape(Y, H), np.where(raw > base, mm, 0.)
        ordinary = base[:3*H].reshape(-1, 24).sum(1)
        heavy = float(np.percentile(ordinary[ordinary >= 1], 90))
        for sid, h, q, d, hpa in about:
            ok = (h >= 0) & (h < Y*H)
            if not ok.all():
                continue
            wettest = day(ours[h])
            when = int(h[q.argmax()])//H
            passes.append(dict(city=name, storm=sid, closest_deg=d, centre_hpa=hpa, luck=luck(sid), raw_mm=float(q.sum()), final_mm=float(ours[h].sum()), wettest_24h_mm=wettest,
                               heavy_day_mm=heavy, light=wettest <= heavy, sets_year=wettest >= .5*day(by[when]) and day(by[when]) > day(plain[when]), raw_peak=float(q.max())))
        desert = inputs[name]["aridity_moisture"] < old.DESERT
        middle, single = old.rain_2c.LIMIT["desert" if desert else "other"]
        share = old.share(mm)
        mark("yearly total within 1%", name, abs(by.sum(1)/budgets-1).max() <= .01)
        mark("hourly limit kept", name, (by.max(1) <= np.minimum(100, .1*budgets)+1e-9).all())
        if name != "Yakutsk":
            mark("wettest day share", name, np.median(share) <= middle and share.max() <= single)
        if inputs[name]["monsoon_strength"] > .3:
            mark("monsoon cities wettest in the warm half", name, min(q[z > 0].sum()/q.sum() for q, z in zip(by, season)) > .5)
        wet[name] = (by.reshape(Y, 60, 24).sum(2) > 0).sum(1)
        table.append(dict(city=name, storms_per_year=len(about)/Y, storm_share=float(ours.sum()/mm.sum()), day_max=max(map(day, by)), day_max_plain=max(map(day, plain)),
                          hour_max=float(mm.max()), hour_max_plain=float(base.max()), least_ordinary_left=float(min(np.where(raw > base, 0, mm).reshape(Y, H).sum(1)/budgets))))
        saved[name] = mm
    for name in city.EVERY:
        if inputs[name]["aridity_moisture"] < old.DESERT:
            mark("deserts have fewer wet days than Singapore", name, (wet[name] < wet["Singapore"]).all())
    near = [q for q in passes if q["closest_deg"] < 1.5]
    mid = lambda lo, hi: [q["raw_mm"] for q in near if lo <= q["centre_hpa"] < hi]
    deep, weak = mid(0, 970), mid(995, 1100)
    mark("deep close passes bring at least twice a weak one's rain", f"{np.median(deep):.0f} vs {np.median(weak):.0f} mm, {len(deep)} and {len(weak)} passes", np.median(deep) >= 2*np.median(weak))
    around = [q["light"] for q in passes if q["closest_deg"] < 3 and 970 <= q["centre_hpa"] < 990 and q["city"] != "Karachi"]
    mark("15 to 60% of storms near 980 hPa are light", f"{np.mean(around):.2f} of {len(around)}", .15 <= np.mean(around) <= .6)
    hits = [q["sets_year"] for q in near if q["centre_hpa"] < 970 and q["city"] != "Karachi"]
    mark("at least half of deep close passes set the year's wettest day", f"{np.mean(hits):.2f} of {len(hits)}", np.mean(hits) >= .5)
    shares = []
    for name, lon, lat, mm, lo, hi in (("Taiwan", 121.5, 24., 2400, 10, 60), ("Hainan", 109.8, 19.2, 1700, 15, 80), ("East Kyushu", 131.4, 31.9, 2600, 7.5, 30)):
        z = sum(q[1].sum() for sid, rows in paths.items() for q in [storm_rain(rows, lon, lat, sid)])/Y/mm
        shares.append(dict(place=name, estimated_share_pct=100*z/(1+z), low=lo, high=hi))
        mark("yearly storm share within a factor of two of measured", f"{name} {100*z/(1+z):.0f}%", lo <= 100*z/(1+z) <= hi)
    p.DOC, keep = DOC, p.DOC
    p.write("cities", [q for q in table if q["storms_per_year"]])
    p.write("passes", passes)
    p.write("shares", shares)
    p.write("marks", [dict(mark=k, passed=not v, failed_at="; ".join(v)) for k, v in checks.items()])
    p.DOC = keep
    (old.OUT.parent/"c1").mkdir(exist_ok=True)
    with (old.OUT.parent/"c1/rain.pkl").open("wb") as g:
        pickle.dump(dict(mm=saved, passes=passes), g)
    for n in ("marks", "cities", "shares"):
        print("==", n, (DOC/f"{n}.csv").read_text(), sep="\n")
    print("deep/weak", np.median(deep), len(deep), np.median(weak), len(weak), "light", np.mean(around), len(around), "sets", np.mean(hits), len(hits))


if __name__ == "__main__":
    dict(test=test, run=run)[sys.argv[1]]()
