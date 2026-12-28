# SPDX-License-Identifier: GPL-3.0-or-later
"""Trial C3: ordinary rain makes room for typhoons. See docs/atmosphere/c3-rain-split.md.

test    made-up numbers only
run     24 cities and nine benchmark places over the saved 20 storm years, once
"""
from concurrent.futures import ProcessPoolExecutor
import pickle
import sys

import numpy as np

from . import rain_c1 as c1, width_c2 as w

DOC, STORMS = w.a.Path("docs/atmosphere/c3"), w.a.Path(".local/atmosphere/c2b/actual_y0_19.pkl")
old, city, p = c1.old, c1.city, w.p
Y, H = 20, old.HOURS
MOST = .5                # Typhoons never take more than half of an average year.
AROUND = 2.              # Degrees to each side over which the expected share is averaged.
_paths = None


def ceiling(yearly):
    """Wettest year allowed, against the average. Dry places swing further."""
    return 1.8+1.2*np.clip((600-yearly)/400, 0, 1)


def setup():
    global _paths
    with STORMS.open("rb") as g:
        _paths = {k: v for k, v in pickle.load(g)["paths"].items() if len(v) > 1}


def place(job):
    """Storm rain hour by hour here, each storm's closest pass, and the rain expected in an average year from the area."""
    name, lon, lat, whole = job
    total, series, passes = [], np.zeros(Y*H), []
    for dx in (-AROUND, 0, AROUND):
        for dy in (-AROUND, 0, AROUND):
            x, y = (lon+dx/np.cos(np.radians(lat))+180) % 360-180, lat+dy
            mine = 0.
            for sid, rows in _paths.items():
                if not w.close(rows, x, y):
                    continue
                h = w.hourly(rows, sid, x, y)
                ok = (h["hours"] >= 0) & (h["hours"] < Y*H)
                mine += h["mm"][ok].sum()/c1.luck(sid)
                if whole and dx == dy == 0 and h["mm"].any():
                    np.maximum.at(series, h["hours"][ok], h["mm"][ok])
                    n = int(h["d"].argmin())
                    passes.append((sid, float(h["d"][n]), 1010-w.drop(float(h["v"][n]), float(h["w"][n]), y), h["hours"][ok]))
            total.append(mine/Y)
    return name, float(np.mean(total)), series, passes


def split(base, storm, yearly, expected, budgets):
    """Ordinary rain times what is left of an average year, storms on top, then the yearly ceiling and hourly limit."""
    share = min(MOST, expected/yearly) if yearly > 0 else 0.
    fit = share*yearly/expected if expected > 0 else 0.
    plain = base*(1-share)
    storm = np.minimum(storm*fit, np.repeat(np.minimum(100, .1*budgets), H))
    out = np.maximum(plain, storm)
    for y in range(len(budgets)):
        part = slice(y*H, y*H+H)
        extra, room = (out[part]-plain[part]).sum(), ceiling(yearly)*yearly-plain[part].sum()
        if extra > room:
            out[part] = plain[part]+(out[part]-plain[part])*max(room, 0)/extra
    return out, share, out > plain


def test():
    base = np.tile(np.r_[np.full(H//2, 2.), np.zeros(H//2)], 2)
    budgets = base.reshape(2, H).sum(1)
    yearly = budgets[0]
    out, share, _ = split(base, base*0, yearly, 0., budgets)
    assert share == 0 and np.array_equal(out, base)
    storm = np.zeros(2*H)
    storm[H-50:H] = 10.                                  # 500 mm in year one, none in year two
    out, share, _ = split(base, storm, yearly, 250., budgets)
    years = out.reshape(2, H).sum(1)
    assert abs(years.mean()/yearly-1) < 1e-9 and years[0] > yearly > years[1] and abs(years[1]-(1-share)*yearly) < 1e-9
    storm[H-600:H] = 90.
    out, _, _ = split(base, storm, yearly, 250., budgets)
    assert abs(out[:H].sum()-ceiling(yearly)*yearly) < 1e-6
    assert ceiling(2000) == 1.8 and abs(ceiling(100)-3) < 1e-9
    print("tests passed")


def run():
    assert not (DOC/"marks.csv").exists(), "scored once already"
    jobs = [(n, c["lon"], c["lat"], True) for n, c in city.EVERY.items()]+[(n, q[0], q[1], False) for n, q in w.PLACES.items()]
    with ProcessPoolExecutor(6, initializer=setup) as pool:
        got = {q[0]: q[1:] for q in pool.map(place, jobs)}
    inputs = {n: x["inputs"] for n, x in old.json.loads((city.OUT/"summary.json").read_text()).items()}
    bad, table, deep, wet = {}, [], [], {}
    def mark(name, where, ok):
        bad.setdefault(name, []).extend([] if ok else [where])
    for name, c in city.EVERY.items():
        expected, storm, passes = got[name]
        led, years = old.ledger(name), np.arange(Y) % 3
        base, season = led["mm"].reshape(3, H)[years].ravel(), led["season"].reshape(3, H)[years]
        budgets, yearly = led["year_budget"][::H][years], float(led["year_budget"][::H][years].mean())
        out, share, ours = split(base, storm, yearly, expected, budgets)
        by, plain = out.reshape(Y, H), base.reshape(Y, H)
        total, was = by.sum(1), plain.sum(1)
        day = [old.day_max(q) for q in by]
        mark("average over 20 years within 10% of normal", f"{name} {total.mean()/yearly:.2f}", abs(total.mean()/yearly-1) <= .1)
        mark("no year over its ceiling", name, total.max() <= ceiling(yearly)*yearly*(1+1e-9))
        mark("hourly limit kept", name, (by.max(1) <= np.minimum(100, .1*budgets)+1e-9).all())
        if share > .03:
            mark("years differ more than before, where typhoons matter", name, np.ptp(total) > np.ptp(was))
        desert = inputs[name]["aridity_moisture"] < old.DESERT
        middle, single = old.rain_2c.LIMIT["desert" if desert else "other"]
        most = old.share(out)
        if name != "Yakutsk":
            mark("wettest day share", f"{name} {np.median(most):.2f}/{most.max():.2f}", np.median(most) <= middle and most.max() <= single)
        if inputs[name]["monsoon_strength"] > .3:
            mark("monsoon cities wettest in the warm half", name, min(q[z > 0].sum()/q.sum() for q, z in zip(by, season)) > .5)
        wet[name] = (by.reshape(Y, 60, 24).sum(2) > 0).sum(1)
        for sid, d, hpa, hours in passes:
            if d < 1.5 and hpa < 970 and name != "Karachi" and len(hours):
                y = int(hours[len(hours)//2])//H
                mine = np.where(ours, out, 0)[hours]
                deep.append(old.day_max(mine) >= .5*day[y] if len(mine) > 24 else False)
        table.append(dict(city=name, set_aside_pct=100*share, storm_share_pct=100*float(np.where(ours, out, 0).sum()/out.sum()), normal_mm=yearly, average_mm=total.mean(),
                          driest_before=was.min(), wettest_before=was.max(), driest_now=total.min(), wettest_now=total.max(), day_before=old.day_max(base), day_now=max(day)))
    for name in city.EVERY:
        if inputs[name]["aridity_moisture"] < old.DESERT:
            mark("deserts have fewer wet days than Singapore", name, (wet[name] < wet["Singapore"]).all())
    ratio = []
    for name, (_, _, mm, lo, hi) in w.PLACES.items():
        q = 100*min(MOST, got[name][0]/mm)
        ratio.append(dict(place=name, measured_low=lo, measured_high=hi, game_share=q))
        mark("typhoon share roughly Earth-like: half the measured low to twice the high", f"{name} {q:.0f}%", lo/2 <= q <= 2*hi)
    mark("at least half of deep close passes bring most of the year's wettest day", f"{np.mean(deep):.2f} of {len(deep)}", np.mean(deep) >= .5)
    keep, p.DOC = p.DOC, DOC
    p.write("cities", table)
    p.write("benchmarks", ratio)
    p.write("marks", [dict(mark=k, passed=not v, failed_at="; ".join(v)) for k, v in bad.items()])
    p.DOC = keep
    for n in ("marks", "benchmarks", "cities"):
        print("==", n, (DOC/f"{n}.csv").read_text(), sep="\n")
    print("deep", np.mean(deep), len(deep))


if __name__ == "__main__":
    dict(test=test, run=run)[sys.argv[1]]()
