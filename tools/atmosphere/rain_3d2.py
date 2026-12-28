# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3D-2 part 2: storm rain inside the accepted yearly totals, and floods against 1.1. See docs/atmosphere/3d2-impacts.md.

test                    made-up storms only
control 0|1|2|earth     rebuild the storm-free ledgers, one process each
run                     24 cities over the saved 20 storm years, once
"""
from __future__ import annotations

import csv
import json
import pickle
import subprocess
import sys

import numpy as np

from . import calendar_3a2 as cal, cities_2c as city, forecast_3d1 as fc, passage_3d2 as p, run_3a as a, sea_2c, structure_3b as s, tracks_3a2 as t, weather_2b as w

# rain_2c picks its rule from the command line on import. Hide ours, so it keeps the accepted fronts_v2.
ARGS, sys.argv = sys.argv, sys.argv[:1]
from . import rain_2c  # noqa: E402
sys.argv = ARGS

OUT, DOC = p.OUT, p.DOC
PROJECT = a.Path("tools/atmosphere/flood_3d2")
DLL = PROJECT/"bin/Release/net10.0/Flood.dll"
TILES = OUT/"cost/earth-1.1.tsv"
YEARS, HOURS = 20, w.YEAR
DESERT = .2           # Moisture below which a city counts as desert.
FROZEN = -7.          # 1.1 starts no river flood in colder air.


def ledger(name):
    with (city.OUT/f"{name}.csv").open() as g:
        rows = list(csv.DictReader(g))
    return {k: np.array([float(r[k]) for r in rows]) for k in ("mm", "season", "temperature_c", "year_budget")}


def storm_rain(rows, lon, lat):
    """Hour numbers and the 3B rain rate there, in mm/h, plus the 1.1-style strength felt at the closest approach."""
    track = p.Track(rows)
    hours = np.arange(-(-track.start//t.HOUR), (track.end-1)//t.HOUR+1)
    d, r = track.zones(hours*t.HOUR, lon, lat)
    rate = np.zeros(len(hours))
    i, left = np.divmod(hours*t.HOUR-track.start, p.FIX)
    k = np.minimum(i+1, len(track.x)-1)
    state = track.state[i]+(left/p.FIX)[:, None]*(track.state[k]-track.state[i])
    for n in np.flatnonzero(d < r["rain"]):
        v, size, fp, land, q = state[n]
        rate[n] = s.rain_rate_at(s.build_profile(v, size, lat, fp, land, q), float(d[n]))
    n = int(d.argmin())
    felt = min(1., state[n][0]/50)*max(0., 1-(d[n]/state[n][1])**2)
    return hours, rate, felt


def add(base, budgets, storms):
    """One owner per hour: the heaviest of ordinary rain and every storm. Then the accepted yearly allocation."""
    raw = base.copy()
    for hours, rate, _ in storms:
        ok = (hours >= 0) & (hours < len(raw))
        np.maximum.at(raw, hours[ok], rate[ok])
    return raw, w.allocate(raw, budgets)[0]


def dry_run(mm):
    best = n = 0
    for wet in mm.reshape(-1, 24).sum(1) >= 1:
        n = 0 if wet else n+1
        best = max(best, n)
    return best


def day_max(mm):
    total = np.concatenate([[0.], np.cumsum(mm)])
    return float((total[24:]-total[:-24]).max())


def share(mm):
    d = mm.reshape(-1, 60, 24).sum(2)
    return d.max(1)/d.sum(1)


def ask(rows=None, cities=None):
    if cities:
        out = subprocess.run([a.DOTNET, DLL, TILES, cities], check=True, capture_output=True, text=True).stdout
    else:
        out = subprocess.run([a.DOTNET, DLL], input="".join(",".join(map(str, r))+"\n" for r in rows), check=True, capture_output=True, text=True).stdout
    return list(csv.DictReader(out.splitlines()))


def build():
    subprocess.run([a.DOTNET, "build", PROJECT, "-c", "Release", "-v", "q", "--nologo"], check=True, stdout=subprocess.DEVNULL)


def cases():
    """One storm meets a coast. The same yearly ledger, Numazu's first, is used for every place."""
    base, budget = (ledger("Numazu")[k][:HOURS] for k in ("mm", "year_budget"))
    def landing(decay):
        rows, v, dry = p.straight(40., 5., 5., start=23*t.DAY), 40., 0.
        for r in rows:
            r["land"] = float(r["lon"] < 140)
            r["v_max"] = v
            if r["land"] and decay:            # The frozen land rule of lifecycle_3c2.step in moist air.
                floor = 13*np.exp(-dry/48)
                v, dry = max(v-12, floor+(v-floor)*np.exp(-.57)) if v > floor else v*np.exp(-.12), dry+6
        return rows
    out, asked = [], []
    for name, west, decay in (("coast", 0, True), ("inland", 2, True), ("deep inland", 5, True), ("deep inland, no decay", 5, False)):
        storm = storm_rain(landing(decay), 140.-west, 18.)
        _, mm = add(base, budget[0], [storm])
        hours, rate, felt = storm
        out.append(dict(case=name, storm_hours=int((rate > 0).sum()), storm_peak_mm_h=rate.max(), year_mm=mm.sum(), peak_mm_h=mm.max(), day_mm=day_max(mm),
                        plain_day_mm=day_max(base), moved_share=abs(mm-base).sum()/2/base.sum(), felt=felt))
        asked.append((name.replace(",", ""), 1, 0, felt, 0, 0, 1.76))
    for r, f in zip(out, ask(asked)):
        r.update(flood_chance_on_river=float(f["chance"]), flood_chance_without_river=0.)
    return out


def test():
    build()
    base, budgets = ledger("Numazu")["mm"], ledger("Numazu")["year_budget"][::HOURS]
    assert abs(add(base, budgets, [])[1]-base).max() < 1e-9
    storm = storm_rain(p.straight(40., 5., 5., start=30*t.DAY), 140., 18.)
    raw, mm = add(base, budgets, [storm, storm])
    assert np.array_equal(mm, add(base, budgets, [storm])[1]), "an overlap was counted twice"
    assert abs(mm.reshape(-1, HOURS).sum(1)/budgets-1).max() < 1e-9 and not mm[raw == 0].any()
    assert not add(base*0, budgets*0, [storm])[1].any(), "zero stays zero"
    # The rate agrees with the frozen exposure sampler.
    rows = p.straight(40., 5., 5., start=30*t.DAY)
    hours, rate, _ = storm
    r = rows[24]
    n = r["tick"]//t.HOUR-hours[0]
    prof = s.build_profile(r["v_max"], r["r_outer"], 18., 0, 0, .8)
    d = s._local_radial_unit(r["lon"], r["lat"], 140., 18.)[0]
    assert rate[n] > 0 and abs(rate[n]-s.rain_rate_at(prof, d)) < 1e-6
    f = ask([("x", 5, 0, .5, 0, 0, 1.), ("x", 5, 0, .01, 0, 0, 1.)])
    assert float(f[0]["chance"]) == .25 and float(f[1]["chance"]) == 0
    print("rain tests passed")


def control(which):
    if which == "earth":
        grid, _, _ = a.p.build_earth_inputs(*a.p.load_verified_1b_cache()[:2], a.p.load_reference())
        bg, seas = city.trace.prepare(grid, 0)
        systems = city.f.generate_systems(bg, 0, w.HOURS.size, city.r.MODE, front_variety=True)
        guess, got = city.lookalikes(), []
        for name, c in city.EVERY.items():
            one = lambda v: np.array([float(v)])
            g = guess[name]
            world = city.SimpleNamespace(tile_ids=np.array([0]), lon_deg=one(c["lon"]), lat_deg=one(c["lat"]), elevation_m=one(c["elev"]),
                                         winter_temp_c=one(min(c["temp"])), summer_temp_c=one(max(c["temp"])), annual_rainfall_mm=one(sum(c["rain"])),
                                         aridity_moisture=one(g["aridity_moisture"]), continentality=one(g["continentality"]),
                                         monsoon_strength=one(g["monsoon_strength"]), seed=0, is_land=np.array([True]))
            got.append((name, w.weather(world, bg, systems, seas, dict(tile_id=0), True, w.FRONTS)[1]["mm"], ledger(name)["mm"], None))
    else:
        r = sea_2c.r
        world, evidence = r.join(r.e.p.read_planetsmith_tsv(r.DEV[int(which)])[0])
        name = evidence["world"]
        bg, seas, systems = r.build(world, True)
        with (rain_2c.sea_2c.OUT/"audit.csv").open() as g:
            passed = {(x["world"], x["category"]): x["passed"] for x in csv.DictReader(g)}
        got = []
        for site in json.loads(r.LOCK.read_text())["sites"]:
            if site["world_id"] != name:
                continue
            _, c, _, budget = w.weather(world, bg, systems, seas, site, True, w.FRONTS)
            with (rain_2c.sea_2c.OUT/f"{name}_{site['category']}.csv").open() as g:
                old = np.array([float(x["mm"]) for x in csv.DictReader(g)])
            meta = dict(world=name, category=site["category"], tile=site["tile_id"])
            got.append((f"{name} {site['category']}", c["mm"], old, all(r.audit(meta, c, budget, y)["passed"] for y in range(3)) and passed[name, site["category"]] == "True"))
    rows = [dict(place=n, years=3, largest_difference_mm=float(abs(x-y).max()), identical=bool(np.array_equal(x, y)), gate_b="" if ok is None else bool(ok)) for n, x, y, ok in got]
    p.write(f"rain-control-{which}", rows)
    print(which, len(rows), "places,", sum(r["identical"] for r in rows), "identical,", sum(r["gate_b"] is True for r in rows), "pass Gate B")


def run():
    assert not (DOC/"rain-marks.csv").exists(), "scored once already"
    build()
    with (fc.OUT/"actual_y0_19.pkl").open("rb") as g:
        paths = {k: v for k, v in pickle.load(g)["paths"].items() if len(v) > 1}
    inputs = {n: x["inputs"] for n, x in json.loads((city.OUT/"summary.json").read_text()).items()}
    listing = OUT/"cities.csv"
    listing.write_text("".join(f"{n},{c['lon']},{c['lat']},{inputs[n]['continentality']},{inputs[n]['aridity_moisture']}\n" for n, c in city.EVERY.items()))
    table, extreme, asked, marks = [], [], [], {}
    def mark(name, ok, value=0):
        good, worst, n = marks.get(name, (True, value, 0))
        marks[name] = good and bool(ok), max(worst, value), n+(not ok)
    wet_days, sums = {}, {}
    for name, c in city.EVERY.items():
        led = ledger(name)
        years = np.arange(YEARS) % 3
        pick = lambda x: x.reshape(3, HOURS)[years].ravel()
        base, season, temp = pick(led["mm"]), pick(led["season"]), pick(led["temperature_c"])
        budgets = led["year_budget"][::HOURS][years]
        storms, about = [], []
        for sid, rows in paths.items():
            x, y = (np.array([r[k] for r in rows]) for k in ("lon", "lat"))
            if p.away(x, y, c["lon"], c["lat"]).min() > 1.45*11.5+6*30*t.PHYSICAL:
                continue
            storm = storm_rain(rows, c["lon"], c["lat"])
            hours, rate, felt = storm
            if not rate.any():
                continue
            storms.append(storm)
            n = int(rate.argmax())
            peak = int(hours[n])
            warm = 0 <= peak < len(temp) and temp[peak] >= FROZEN
            heavy = int((rate >= .5*rate.max()).sum())
            asked.append((name, sid, int(hours[rate > 0][0])*t.HOUR, felt if warm else 0., heavy, peak*t.HOUR, inputs[name]["aridity_moisture"]))
            about.append((peak, sid, float(rate.max()), int((rate > 0).sum())))
        raw, mm = add(base, budgets, storms)
        by, old = mm.reshape(YEARS, HOURS), base.reshape(YEARS, HOURS)
        from_storm = raw > base
        error = abs(by.sum(1)/budgets-1)
        quiet = ~from_storm.reshape(YEARS, HOURS).any(1)
        now, was = share(mm), share(base)
        desert = inputs[name]["aridity_moisture"] < DESERT
        middle, single = rain_2c.LIMIT["desert" if desert else "other"]
        mark("yearly total within 1% of its seeded target", error.max() <= .01, float(error.max()))
        mark("no rain in hours with neither ordinary nor storm rain", not mm[raw == 0].any(), float(mm[raw == 0].max(initial=0)))
        mark("hourly limit kept", (by.max(1) <= np.minimum(100, .1*budgets)+1e-9).all(), float((by.max(1)/np.minimum(100, .1*budgets)).max()))
        mark("years without storms unchanged", not quiet.any() or abs(by-old)[quiet].max() < 1e-9, float(abs(by-old)[quiet].max(initial=0)))
        mark("wettest day share, years 0-2", np.median(now[:3]) <= middle and now[:3].max() <= single, float(now[:3].max()/single))
        mark("wettest day share, 20 years", np.median(now) <= middle and now.max() <= single, float(now.max()/single))
        if inputs[name]["monsoon_strength"] > .3:
            warm_share = [float(q[z > 0].sum()/q.sum()) for q, z in zip(by, season.reshape(YEARS, HOURS))]
            mark("monsoon cities stay wettest in the warm half", min(warm_share) > .5, 1-min(warm_share))
        wet_days[name] = (by.reshape(YEARS, 60, 24).sum(2) > 0).sum(1)
        for y in range(YEARS):
            mine = [q for q in about if q[0]//HOURS == y]
            extreme.append(dict(city=name, year=y, day_mm=day_max(by[y]), plain_day_mm=day_max(old[y]), hour_mm=float(by[y].max()), share=float(now[y]), limit=single,
                                storm=max(mine, key=lambda q: q[2])[1] if mine else "", storm_peak_mm_h=max((q[2] for q in mine), default=0.),
                                storm_hours=sum(q[3] for q in mine), budget_mm=float(budgets[y]), scale=float(by[y].sum()/raw.reshape(YEARS, HOURS)[y].sum())))
        table.append(dict(city=name, desert=desert, yearly_mm=float(budgets.mean()), storms_per_year=len(storms)/YEARS, storm_rain_share=float(mm[from_storm].sum()/mm.sum()),
                          moved_share=float(abs(mm-base).sum()/2/base.sum()), hour_max=float(mm.max()), hour_max_plain=float(base.max()),
                          day_max=max(day_max(q) for q in by), day_max_plain=max(day_max(q) for q in old), share_median=float(np.median(now)), share_median_plain=float(np.median(was)),
                          share_max=float(now.max()), share_max_plain=float(was.max()), dry_days_longest=max(map(dry_run, by)), dry_days_longest_plain=max(map(dry_run, old)),
                          least_scale=min(e["scale"] for e in extreme[-YEARS:])))
        sums[name] = mm
    for name in city.EVERY:
        if inputs[name]["aridity_moisture"] < DESERT:
            mark("deserts have fewer wet days than Singapore", (wet_days[name] < wet_days["Singapore"]).all(), float((wet_days[name]/wet_days["Singapore"]).max()))
    mark("zero budget stays zero", not add(np.zeros(HOURS), 0., [storms_any(paths)])[1].any())

    limit = YEARS*t.YEAR
    floods = [r for r in ask(cities=listing)+ask(asked) if 0 <= int(r["arrival"]) < limit]
    keys = [(r["model"], r["city"], r["id"]) for r in floods]
    mark("one flood chance per storm and city", len(keys) == len(set(keys)), len(keys)-len(set(keys)))
    compare = []
    for name in city.EVERY:
        row = dict(city=name, moisture=inputs[name]["aridity_moisture"])
        for model, tag in (("1.1", "old"), ("new", "new")):
            mine = [r for r in floods if r["model"] == model and r["city"] == name and float(r["chance"]) > 0]
            row |= {f"{tag}_storms_per_year": len(mine)/YEARS, f"{tag}_floods_per_year": sum(float(r["chance"]) for r in mine)/YEARS,
                    f"{tag}_rolled_20y": sum(int(r["flood"]) for r in mine), f"{tag}_heavy_hours": float(np.median([int(r["heavy_hours"]) for r in mine])) if mine else 0.}
        if row["old_storms_per_year"] or row["new_storms_per_year"]:
            row["increase"] = row["new_floods_per_year"] > row["old_floods_per_year"]
            compare.append(row)
    rows = [dict(mark=k, passed=v[0], failures=v[2], worst=float(v[1])) for k, v in marks.items()]
    p.write("rain-cities", table)
    p.write("rain-extremes", sorted(extreme, key=lambda e: -e["share"]/e["limit"])[:40])
    p.write("rain-cases", cases())
    p.write("floods", compare)
    p.write("rain-marks", rows)
    with (OUT/"rain.pkl").open("wb") as g:
        pickle.dump(dict(mm=sums, floods=floods, extreme=extreme), g)
    for name in ("rain-marks", "rain-cities", "rain-cases", "floods"):
        print("==", name)
        print((DOC/f"{name}.csv").read_text())
    print("".join((DOC/"rain-extremes.csv").read_text().splitlines(True)[:13]))


def storms_any(paths):
    r = next(iter(paths.values()))[4]
    return storm_rain(next(iter(paths.values())), r["lon"], r["lat"])


if __name__ == "__main__":
    dict(test=test, control=lambda: control(sys.argv[2]), run=run)[sys.argv[1]]()
