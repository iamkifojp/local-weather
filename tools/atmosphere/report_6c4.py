# SPDX-License-Identifier: GPL-3.0-or-later
"""Analyze 6C-4 baseline rescore and diagnostic outputs from .local/atmosphere/6c4/."""
import csv
import struct
import sys
from collections import Counter, defaultdict
from datetime import datetime
from pathlib import Path

import numpy as np

from .run_1c import interpolate, season_mean

BASIN_BOUNDS = {
    "NW Pacific": (110, 160, 5, 25),
    "NE Pacific": (-130, -95, 8, 22),
    "N Atlantic": (-75, -25, 8, 25),
    "N Indian": (55, 95, 5, 20),
    "SW Indian": (45, 90, -22, -8),
    "Australia / SW Pacific": (110, 180, -22, -8),
}


def basin(x, y):
    for name, (l, r, b, h) in BASIN_BOUNDS.items():
        if b <= y <= h and (x - l) % 360 <= r - l:
            return name if "/" not in name else ("Australia" if x % 360 < 155 else "SW Pacific")
    return "Equatorial" if abs(y) < 5 else "Other"


def months(births):
    out = {}
    for name, sign in (("N", 1), ("S", -1)):
        h = np.bincount([min(11, int(f * 12)) for f, lat in births if lat * sign > 0], minlength=12)
        out[name] = 100 * h / h.sum()
    return out


def load_3c6_observed():
    with Path("docs/atmosphere/3c6/results.csv").open() as f:
        for r in csv.DictReader(f):
            if r["calendar"] == "observed":
                res = dict(
                    births_yr=float(r["births"]),
                    edge_8_10=float(r["edge"]),
                    band_20_25=float(r["high"]),
                    turn_med=float(r["turn"]),
                    turn_gt45=float(r["sharp"]),
                    speed_med=float(r["speed"]),
                    alive120=float(r["alive120"]),
                    peak_med=float(r["peak"]),
                    peak_p90=float(r["p90"]),
                    peak_max=float(r["max"]),
                    landfall=float(r["landfall"]),
                    past30=float(r["past30"]),
                    past55=float(r["past55"]),
                    past60=float(r["past60"]),
                    crossings=int(float(r["crossings"])),
                    spacing_viol=0,
                    n_jan_mar=float(r["quiet_n"]),
                    n_aug_oct=float(r["busy_n"]),
                    n_jul_sep=float("nan"),
                    s_jul_sep=float(r["quiet_s"]),
                    s_jan_mar=float(r["busy_s"]),
                )
                for bn in BASINS:
                    res[f"basin:{bn}"] = float(r[f"born {bn}"])
                return res
    raise RuntimeError("observed row missing in docs/atmosphere/3c6/results.csv")

OUT = Path(sys.argv[1]) if len(sys.argv) > 1 else Path(".local/atmosphere/6c4")
HOUR_TICKS = 2500
DAY_TICKS = 24 * HOUR_TICKS
YEAR_DAYS = 60
YEAR_TICKS = YEAR_DAYS * DAY_TICKS
ARMS = ["3e_frozen", "3e_current", "6c1_frozen", "6c1_current"]
BASINS = ["NW Pacific", "NE Pacific", "N Atlantic", "N Indian", "SW Indian", "Australia", "SW Pacific", "Other"]
SURFACE_MS = 3.79232355335609
LOWER_MS = 5.871622056138663
UPPER_MS = 23.193407105866285


def load_storms(path):
    """Group CSV fixes by storm id."""
    storms = defaultdict(list)
    with path.open() as f:
        for r in csv.DictReader(f):
            storms[int(r["id"])].append(
                dict(
                    start=int(r["start_tick"]),
                    end=int(r["end_tick"]),
                    death=int(r["death_tick"]) if r["death_tick"] else None,
                    tick=int(r["tick"]),
                    lon=float(r["lon"]),
                    lat=float(r["lat"]),
                    east=float(r["east"]),
                    north=float(r["north"]),
                    v=float(r["wind_ms"]),
                    size=float(r["size_deg"]),
                    northern=float(r["northern"]),
                    land=float(r["land"]),
                    damp=float(r["damp"]),
                )
            )
    return dict(storms)


def great_circle_deg(lon1, lat1, lon2, lat2):
    x1, y1 = np.radians(lon1), np.radians(lat1)
    x2, y2 = np.radians(lon2), np.radians(lat2)
    dx, dy = (x2 - x1) * np.cos(0.5 * (y1 + y2)), y2 - y1
    d = np.sin(0.5 * dy) ** 2 + np.cos(y1) * np.cos(y2) * np.sin(0.5 * (x2 - x1)) ** 2
    return float(2 * np.degrees(np.arcsin(np.minimum(1.0, np.sqrt(d)))))


def spacing_violations(storms, apart=13.5):
    """Check if any storm started within `apart` degrees of a living storm at birth."""
    order = sorted(storms.items(), key=lambda kv: kv[1][0]["tick"])
    bad = 0
    for i, (_, p) in enumerate(order):
        t0, lon0, lat0 = p[0]["tick"], p[0]["lon"], p[0]["lat"]
        for _, q in order[:i]:
            last = q[-1]["tick"]
            if last <= t0:
                continue
            # Linear interpolate q at t0
            idx = max(0, min(len(q) - 2, (t0 - q[0]["tick"]) // (6 * HOUR_TICKS)))
            a, b_ = q[idx], q[idx + 1]
            dt = b_["tick"] - a["tick"]
            w = (t0 - a["tick"]) / dt if dt > 0 else 0.0
            dlon = ((b_["lon"] - a["lon"] + 540) % 360) - 180
            qlon = a["lon"] + w * dlon
            qlat = a["lat"] + w * (b_["lat"] - a["lat"])
            if great_circle_deg(lon0, lat0, qlon, qlat) < apart:
                bad += 1
                break
    return bad


def storm_metrics(storms, years, observed=False, apart=13.5):
    paths = list(storms.values())
    if not paths:
        return {}
    if observed:
        speeds, turns = [], []
        for p in paths:
            x, y = np.radians([[q["lon"], q["lat"]] for q in p]).T
            dx = np.diff(np.unwrap(x)) * np.cos((y[:-1] + y[1:]) / 2)
            dy = np.diff(y)
            steps = np.diff([q["tick"] for q in p]) == 6 * 3600
            sp = np.hypot(dx, dy) * 6371000 / 21600
            speeds.extend(sp[steps])
            ok = steps & (sp > 1e-6)
            ang = np.degrees(np.arctan2(dy, dx))
            turns.extend(abs((np.diff(ang) + 180) % 360 - 180)[ok[1:] & ok[:-1]])
        peaks = [max(float(q["kt"] or 0) * 0.514444 for q in p) for p in paths]
        alive120 = 100 * np.mean([p[-1]["tick"] - p[0]["tick"] >= 120 * 3600 for p in paths])
        landfall = 100 * np.mean([any(q["land"] for q in p) for p in paths])
        dates = old.observed()
        when = [((datetime.fromisoformat(dates[k][0]["date"]).timetuple().tm_yday - 1) / 365.25, v[0]["lat"]) for k, v in storms.items()]
        crossings = sum(any(q["lat"] * p[0]["lat"] < 0 for q in p) for p in paths)
        viol = 0
    else:
        speeds, turns = [], []
        for p in paths:
            x, y = np.radians([[q["lon"], q["lat"]] for q in p]).T
            dx = np.diff(np.unwrap(x)) * np.cos((y[:-1] + y[1:]) / 2)
            dy = np.diff(y)
            steps = np.diff([q["tick"] for q in p]) == 6 * HOUR_TICKS
            sp = np.hypot(dx, dy) * 6371000 / 21600
            speeds.extend(sp[steps])
            ok = steps & (sp > 1e-6)
            ang = np.degrees(np.arctan2(dy, dx))
            turns.extend(abs((np.diff(ang) + 180) % 360 - 180)[ok[1:] & ok[:-1]])
        peaks = [max(q["v"] for q in p) for p in paths]
        alive120 = 100 * np.mean([p[-1]["tick"] - p[0]["tick"] >= 120 * HOUR_TICKS for p in paths])
        landfall = 100 * np.mean([any(q["land"] >= 0.5 for q in p) for p in paths])
        when = [((p[0]["tick"] / DAY_TICKS / YEAR_DAYS - 0.8) % 1, p[0]["lat"]) for p in paths]
        crossings = sum(any(q["lat"] * p[0]["lat"] < 0 for q in p) for p in paths)
        viol = spacing_violations(storms, apart=apart)

    lats = np.array([abs(p[0]["lat"]) for p in paths])
    m = months(when)
    where = Counter(basin(p[0]["lon"], p[0]["lat"]) for p in paths)
    res = dict(
        births_yr=len(paths) / years,
        edge_8_10=100 * np.mean(lats < 10),
        band_20_25=100 * np.mean(lats >= 20),
        turn_med=float(np.median(turns)),
        turn_gt45=100 * np.mean(np.array(turns) > 45),
        speed_med=float(np.median(speeds)),
        alive120=float(alive120),
        peak_med=float(np.median(peaks)),
        peak_p90=float(np.percentile(peaks, 90)),
        peak_max=float(max(peaks)),
        landfall=float(landfall),
        past30=100 * np.mean([any(abs(q["lat"]) >= 30 for q in p) for p in paths]),
        past55=100 * np.mean([any(abs(q["lat"]) >= 55 for q in p) for p in paths]),
        past60=100 * np.mean([any(abs(q["lat"]) >= 60 for q in p) for p in paths]),
        crossings=int(crossings),
        spacing_viol=int(viol),
        n_jan_mar=float(m["N"][:3].sum()),
        n_aug_oct=float(m["N"][7:10].sum()),
        n_jul_sep=float(m["N"][6:9].sum()),
        s_jul_sep=float(m["S"][6:9].sum()),
        s_jan_mar=float(m["S"][:3].sum()),
    )
    for bn in BASINS:
        res[f"basin:{bn}"] = 100 * where[bn] / len(paths)
    return res


def load_env_6c1():
    with (OUT / "env_6c1.bin").open("rb") as f:
        rows, cols = struct.unpack("<ii", f.read(8))
        n = rows * cols
        read = lambda k: np.frombuffer(f.read(8 * k), dtype=np.float64)
        lat = read(rows)
        lon = read(cols)
        ocean = read(n).reshape(rows, cols)
        land = read(n).reshape(rows, cols)
        winds_sea = np.stack([read(n).reshape(rows, cols) for _ in range(4)])
        sea_change = np.stack([read(n).reshape(rows, cols) for _ in range(4)])
        storm_sea = np.stack([read(n).reshape(rows, cols) for _ in range(4)])
        sfc_u, sfc_v, low_u, low_v, upp_u, upp_v = [], [], [], [], [], []
        for _ in range(4):
            sfc_u.append(read(n).reshape(rows, cols))
            sfc_v.append(read(n).reshape(rows, cols))
            low_u.append(read(n).reshape(rows, cols))
            low_v.append(read(n).reshape(rows, cols))
            upp_u.append(read(n).reshape(rows, cols))
            upp_v.append(read(n).reshape(rows, cols))
        sea_flow = []
        for _ in range(4):
            sea_flow.append([read(n).reshape(rows, cols) for _ in range(4)])
        spin = np.stack([read(n).reshape(rows, cols) for _ in range(4)])
        gather = np.stack([read(n).reshape(rows, cols) for _ in range(4)])
    return dict(
        lat=lat, lon=lon, ocean=ocean, land=land,
        winds_sea=winds_sea, sea_change=sea_change, storm_sea=storm_sea,
        sfc_u=np.stack(sfc_u) * SURFACE_MS, sfc_v=np.stack(sfc_v) * SURFACE_MS,
        low_u=np.stack(low_u) * LOWER_MS, low_v=np.stack(low_v) * LOWER_MS,
        upp_u=np.stack(upp_u) * UPPER_MS, upp_v=np.stack(upp_v) * UPPER_MS,
        sea_flow=np.array(sea_flow), spin=spin, gather=gather,
    )


def section_typhoons():
    print("=== 1. TYPHOON 3C-6 RESCORE (years 40-59, seed -1401110502) ===")
    obs = load_3c6_observed()
    loaded = {arm: load_storms(OUT / f"storms-{arm}-y40_59.csv") for arm in ARMS}
    res = {arm: storm_metrics(loaded[arm], 20, apart=10.0 if arm.endswith("_current") else 13.5) for arm in ARMS}

    keys = [
        ("births_yr", "Births/yr"),
        ("edge_8_10", "Births 8-10 deg %"),
        ("band_20_25", "Births 20-25 deg %"),
        ("turn_med", "Median turn/6h deg"),
        ("turn_gt45", "Turns >45 deg %"),
        ("speed_med", "Median speed m/s"),
        ("alive120", "Alive 120h %"),
        ("peak_med", "Median peak m/s"),
        ("peak_p90", "P90 peak m/s"),
        ("peak_max", "Max peak m/s"),
        ("landfall", "Landfall %"),
        ("past30", "Past 30 deg %"),
        ("past55", "Past 55 deg %"),
        ("past60", "Past 60 deg %"),
        ("crossings", "Equator crossings"),
        ("spacing_viol", "Spacing viol (<Apart)"),
        ("n_jan_mar", "N Jan-Mar (quiet) %"),
        ("n_aug_oct", "N Aug-Oct (busy) %"),
        ("n_jul_sep", "N Jul-Sep %"),
        ("s_jul_sep", "S Jul-Sep (quiet) %"),
        ("s_jan_mar", "S Jan-Mar (busy) %"),
    ]
    print(f"{'Metric':<24} {'Obs':>8} " + " ".join(f"{a:>12}" for a in ARMS))
    for k, label in keys:
        print(f"{label:<24} {obs[k]:8.2f} " + " ".join(f"{res[a][k]:12.2f}" for a in ARMS))

    print("\n--- Basin birth shares (%) ---")
    print(f"{'Basin':<24} {'Obs':>8} " + " ".join(f"{a:>12}" for a in ARMS))
    for bn in BASINS:
        k = f"basin:{bn}"
        print(f"{bn:<24} {obs[k]:8.1f} " + " ".join(f"{res[a][k]:12.1f}" for a in ARMS))

    # Track delta Frozen vs Current (3e and 6c1)
    print("\n--- Track delta: Frozen vs Current (y40-59) ---")
    for prefix in ("3e", "6c1"):
        a, b_ = loaded[f"{prefix}_frozen"], loaded[f"{prefix}_current"]
        shared = sorted(set(a) & set(b_))
        identical = 0
        max_diffs = []
        for sid in shared:
            pa, pb = a[sid], b_[sid]
            if len(pa) == len(pb) and all(abs(x["lon"] - y["lon"]) < 1e-6 and abs(x["lat"] - y["lat"]) < 1e-6 and abs(x["v"] - y["v"]) < 1e-6 for x, y in zip(pa, pb)):
                identical += 1
            else:
                d = max(great_circle_deg(x["lon"], x["lat"], y["lon"], y["lat"]) for x, y in zip(pa, pb))
                max_diffs.append(d)
        print(f"  {prefix}: frozen={len(a)} current={len(b_)} shared={len(shared)} identical={identical} changed={len(max_diffs)} "
              f"med_max_diff_deg={np.median(max_diffs) if max_diffs else 0:.2f} max_diff_deg={max(max_diffs) if max_diffs else 0:.2f}")

    # Birthplace environment by basin on 6C-1
    print("\n--- 6C-1 birthplace chance & environment by basin (births_6c1.csv) ---")
    by_b = defaultdict(lambda: dict(chance=0.0, patches=set(), tiles=0, day_chance=np.zeros(60), sst_w=0.0, shear_w=0.0, spin_w=0.0, damp_w=0.0, wsum=0.0))
    with (OUT / "births_6c1.csv").open() as f:
        for r in csv.DictReader(f):
            lon, lat = float(r["lon"]), float(r["lat"])
            bn = basin(lon, lat)
            ch = float(r["chance"])
            d = int(r["day"])
            rec = by_b[bn]
            rec["chance"] += ch
            rec["day_chance"][d] += ch
            pid = int(r["patch"])
            if pid not in rec["patches"]:
                rec["patches"].add(pid)
                rec["tiles"] += int(r["tiles"])
            if r["sea_c"]:
                rec["sst_w"] += ch * float(r["sea_c"])
                rec["shear_w"] += ch * float(r["shear_ms"])
                rec["spin_w"] += ch * float(r["spin_gather"])
                rec["damp_w"] += ch * float(r["damp"])
                rec["wsum"] += ch
    tot_ch = sum(r["chance"] for r in by_b.values())
    print(f"{'Basin':<14} {'Chance%':>8} {'Patches':>8} {'Tiles':>7} {'PeakDay':>8} {'SST_C':>7} {'Shear':>7} {'Spin+G':>7} {'Damp':>7}")
    for bn in BASINS:
        r = by_b[bn]
        ws = max(r["wsum"], 1e-12)
        pk = int(np.argmax(r["day_chance"]))
        # Model day 0 is ~Nov 10 (50 days past Sep 21)? Actually day 20 = Jul 15 / peak N summer (season cos(2pi*(day-20)/60))
        print(f"{bn:<14} {100*r['chance']/tot_ch:8.1f} {len(r['patches']):8d} {r['tiles']:7d} {pk:8d} "
              f"{r['sst_w']/ws:7.2f} {r['shear_w']/ws:7.2f} {r['spin_w']/ws:7.4f} {r['damp_w']/ws:7.3f}")


def section_benchmarks_passages():
    print("\n=== 2. BENCHMARKS, PASSAGES & WARNINGS (y0-19) ===")
    rows = {a: list(csv.DictReader((OUT / f"benchmarks-{a}.csv").open())) for a in ARMS}
    print(f"{'Place':<12} " + " ".join(f"{a+'_sh%':>12}" for a in ARMS) + f" {'3eF_gale':>9} {'3eC_gale':>9} {'6cF_eye':>8} {'6cC_eye':>8} {'6cC_spin':>9}")
    for i in range(len(rows["3e_frozen"])):
        p = rows["3e_frozen"][i]["place"]
        vals = " ".join(f"{100*float(rows[a][i]['set_aside']):12.1f}" for a in ARMS)
        print(f"{p:<12} {vals} {rows['3e_frozen'][i]['gale_hours']:>9} {rows['3e_current'][i]['gale_hours']:>9} "
              f"{rows['6c1_frozen'][i]['eye_hours']:>8} {rows['6c1_current'][i]['eye_hours']:>8} {rows['6c1_current'][i]['expected_spinups']:>9}")

    section_passages()


def section_passages():
    print("\n--- 24-city passages summary (y0-19) ---")
    for a in ARMS:
        ps = list(csv.DictReader((OUT / f"passages-{a}.csv").open()))
        hits = sum(int(r["storms_hit"]) for r in ps)
        direct = sum(int(r["direct_hits"]) for r in ps)
        gale_p = sum(int(r["gale_passages"]) for r in ps)
        gale_h = sum(int(r["gale_hours"]) for r in ps)
        core_h = sum(int(r["core_hours"]) for r in ps)
        eyes = sum(int(r["eye_hits"]) for r in ps)
        if not (OUT / f"warnings-{a}.csv").exists():
            print(f"  {a:<12}: historical proximity counts only, local arrivals unavailable")
            continue
        with (OUT / f"warnings-{a}.csv").open() as f:
            windows = list(csv.DictReader(f))
        if not hits or len(windows) != hits:
            raise ValueError(f"{a}: missing or inconsistent warning records")
        warn_m = sum(float(r["warn_lead_h_sum"]) for r in ps) / max(hits, 1)
        sign_m = sum(float(r["sign_lead_h_sum"]) for r in ps) / max(hits, 1)
        print(f"  {a:<12}: hits={hits} direct={direct} gale_passages={gale_p} avg_gale_h={gale_h/max(gale_p,1):.1f} "
              f"core_h={core_h} eyes={eyes} mean_warning_window={warn_m:.2f}h mean_sign_window={sign_m:.2f}h")
        for key in (("alert_h", "outlook_h") if "alert_h" in windows[0] else ("alert_poll_h", "hourly_outlook_h")):
            missed = [w for w in windows if float(w["warning_h"]) > 0 and float(w[key]) == 0]
            print(f"    {key}: missed={len(missed)}, gales={sum(w['gale'] == 'True' for w in missed)}")


def section_sea_trades():
    print("\n=== 3. SEA COOLING & WIDE-OCEAN TRADES (6C-1 Earth vs ERA5) ===")
    env = load_env_6c1()
    lat_g, lon_g = np.meshgrid(env["lat"], env["lon"], indexing="ij")
    ocean = env["ocean"] > 0.5
    cosw = np.cos(np.radians(lat_g))

    # ERA5 0.25° SST interpolated to 72×144
    era025 = np.load(".local/atmosphere/6c1/era5_025_climate.npz")
    era_sst = []
    # Note: era025['sst_c'] is already in model seasonal order (days 5, 20, 35, 50)
    for n in range(4):
        src = era025["sst_c"][n].astype(float)
        # simple nearest-neighbor / subsampled avg for 2.5° grid
        ri = np.round((env["lat"] + 90) / 0.25).astype(int).clip(0, 720)
        # era025 lat ordering check
        if era025["lat"][0] > era025["lat"][-1]:
            ri = np.round((90 - env["lat"]) / 0.25).astype(int).clip(0, 720)
        ci = np.round(((env["lon"] % 360) / 0.25)).astype(int) % 1440
        era_sst.append(src[np.ix_(ri, ci)])
    era_sst = np.stack(era_sst)

    print("Band      | winds.SeaC | storm.SeaC | ERA5 SST | dT(w-s) | dSupply | >=26C w/s/ERA5 (cells*4)")
    for label, lo, hi in [("0-20", 0, 20), ("20-35", 20, 35), ("35-60", 35, 60)]:
        m = ocean & (np.abs(lat_g) >= lo) & (np.abs(lat_g) < hi)
        w3 = np.broadcast_to(cosw[m], (4, m.sum()))
        ws = env["winds_sea"][:, m]
        ss = env["storm_sea"][:, m]
        es = era_sst[:, m]
        fin = np.isfinite(es)
        def avg(arr):
            return float(np.average(arr[fin], weights=w3[fin]))
        sup_w = 0.35 + 0.65 * np.clip((ws + 5) / 35, 0, 1)
        sup_s = 0.35 + 0.65 * np.clip((ss + 5) / 35, 0, 1)
        ge_w, ge_s, ge_e = int((ws >= 26).sum()), int((ss >= 26).sum()), int((es[fin] >= 26).sum())
        print(f"{label:<9} | {avg(ws):10.2f} | {avg(ss):10.2f} | {avg(es):8.2f} | {avg(ws-ss):+7.2f} | {avg(sup_w-sup_s):+7.3f} | {ge_w}/{ge_s}/{ge_e}")

    # Wide-ocean trade winds u850 and u10 vs ERA5 monthly
    ref = np.load(".local/atmosphere/1c/era5_monthly.npz")
    days = ref["month_days"]
    # Model days 5,20,35,50 correspond to MAM(2,3,4), JJA(5,6,7), SON(8,9,10), DJF(11,0,1)
    season_months = [(2, 3, 4), (5, 6, 7), (8, 9, 10), (11, 0, 1)]
    u850_era = np.stack([interpolate(season_mean(ref["u850"], days, ms), ref["lat"], ref["lon"], lat_g, lon_g) for ms in season_months])
    u10_era = np.stack([interpolate(season_mean(ref["u10"], days, ms), ref["lat"], ref["lon"], lat_g, lon_g) for ms in season_months])

    boxes = [
        ("N Pac W (125-145E, 10-18N)", 125, 145, 10, 18, [1, 2]),
        ("N Pac C (160E-160W, 10-18N)", 160, 200, 10, 18, [1, 2]),
        ("N Pac E (140-110W, 10-18N)", -140, -110, 10, 18, [1, 2]),
        ("S Pac W (160-180E, 10-18S)", 160, 180, -18, -10, [3, 0]),
        ("S Pac C (170-130W, 10-18S)", -170, -130, -18, -10, [3, 0]),
        ("S Indian W (45-65E, 10-18S)", 45, 65, -18, -10, [3, 0]),
        ("S Indian E (85-110E, 10-18S)", 85, 110, -18, -10, [3, 0]),
        ("N Atlantic (60-30W, 10-18N)", -60, -30, 10, 18, [1, 2]),
        ("Darwin box (125-136E, 14-10S)", 125, 136, -14, -10, [0, 1, 2, 3]),
    ]
    print("\nWide-ocean trade winds (zonal m/s, positive=east, negative=west; local warm+storm seasons):")
    print(f"{'Region':<30} {'u850 mod':>9} {'u850 ERA5':>9} {'u10 mod':>9} {'u10 ERA5':>9}")
    lon360 = np.where(lon_g < 0, lon_g + 360, lon_g)
    for label, x0, x1, y0, y1, seas in boxes:
        lx0, lx1 = x0 % 360, x1 % 360
        in_lon = (lon360 >= lx0) & (lon360 <= lx1) if lx0 <= lx1 else ((lon360 >= lx0) | (lon360 <= lx1))
        m = in_lon & (lat_g >= y0) & (lat_g <= y1)
        if not m.any():
            continue
        mu8 = float(np.mean(env["low_u"][seas][:, m]))
        eu8 = float(np.mean(u850_era[seas][:, m]))
        mu10 = float(np.mean(env["sfc_u"][seas][:, m]))
        eu10 = float(np.mean(u10_era[seas][:, m]))
        print(f"{label:<30} {mu8:9.2f} {eu8:9.2f} {mu10:9.2f} {eu10:9.2f}")


def section_rain_monsoon():
    print("\n=== 4. RAIN & MONSOON (Frozen vs Current) ===")
    for fname, label in [("rain_24.csv", "24 4A Earth cities (20y)"), ("rain_18.csv", "18 6C-1 cities (10y)")]:
        print(f"\n--- {label} ---")
        rows = list(csv.DictReader((OUT / fname).open()))
        for rule in ("frozen", "current"):
            rs = [r for r in rows if r["rule"] == rule]
            ratios = [float(r["ratio_to_normal"]) for r in rs]
            max_yr = max(float(r["max_yr_over_ceil"]) for r in rs)
            max_hr = max(float(r["max_hr_over_cap"]) for r in rs)
            wet_h = np.mean([float(r["wet_hours_pct"]) for r in rs])
            dry_s = np.mean([float(r["dry_spell_med_h"]) for r in rs])
            wet_d = np.mean([float(r["wet_days_yr"]) for r in rs])
            mon = [r for r in rs if float(r["monsoon"]) > 0.3]
            mon_min = min((float(r["warm_half_share"]) for r in mon), default=float("nan"))
            wd_bad = [r["city"] for r in rs if r["city"] != "Yakutsk" and (float(r["wet_day_med_share"]) > (0.60 if float(r["damp"]) < 0.45 else 0.35))]
            print(f"  {rule:<8}: mean_ratio=[{min(ratios):.2f}, {max(ratios):.2f}] max_yr/ceil={max_yr:.3f} max_hr/cap={max_hr:.3f} "
                  f"wet_h={wet_h:.1f}% dry_med={dry_s:.1f}h wet_days={wet_d:.1f}/yr monsoon_min_warm={mon_min:.3f} wd_over={wd_bad or 'none'}")


def section_downstream():
    print("\n=== 5. DOWNSTREAM GAMEPLAY EFFECTS (report only, Frozen vs Current) ===")
    print("\n--- Turbines (Balanced/Balanced, Realistic/Balanced, Vanilla/Balanced) ---")
    trows = list(csv.DictReader((OUT / "turbines.csv").open()))
    tmap = {(r["set"], r["rule"], r["site"]): r for r in trows}
    for key in sorted({(r["set"], r["site"]) for r in trows}):
        f, c = tmap[(key[0], "frozen", key[1])], tmap[(key[0], "current", key[1])]
        print(f"  {key[0]:<3} {key[1]:<14}: ms {f['mean_ms']}->{c['mean_ms']}  BalW {f['balanced_bal_w']}->{c['balanced_bal_w']}  "
              f"RealW {f['realistic_bal_w']}->{c['realistic_bal_w']}  VanEff {f['vanilla_bal_eff']}->{c['vanilla_bal_eff']}  poor(B) {f['balanced_poor']}->{c['balanced_poor']}")

    print("\n--- Heavy snow (>=3 mm/h) & whiteouts (>=6 m/s) ---")
    srows = list(csv.DictReader((OUT / "snow.csv").open()))
    smap = {(r["set"], r["rule"], r["city"]): r for r in srows}
    for key in sorted({(r["set"], r["city"]) for r in srows}):
        f, c = smap[(key[0], "frozen", key[1])], smap[(key[0], "current", key[1])]
        print(f"  {key[0]:<3} {key[1]:<14}: snow_h {f['snow_hours_yr']}->{c['snow_hours_yr']}  heavy3 {f['heavy_3mm_yr']}->{c['heavy_3mm_yr']}  "
              f"whiteout {f['whiteout_yr']}->{c['whiteout_yr']}  wind_snow {f['mean_wind_snow']}->{c['mean_wind_snow']}")

    print("\n--- Supercell thunderstorm / squall runs per year ---")
    qrows = list(csv.DictReader((OUT / "tornadoes.csv").open()))
    qmap = {(r["set"], r["rule"], r["site"]): r for r in qrows}
    for key in [("terrain320", "ALL")] + sorted({(r["set"], r["site"]) for r in qrows if r["set"] == "city"}):
        f, c = qmap[(key[0], "frozen", key[1])], qmap[(key[0], "current", key[1])]
        print(f"  {key[0]:<10} {key[1]:<14}: thunder_runs {f['thunder_runs_yr']}->{c['thunder_runs_yr']}  "
              f"squall_runs {f['squall_runs_yr']}->{c['squall_runs_yr']}  t_wind_mean {f['thunder_wind_mean']}->{c['thunder_wind_mean']}  ge5% {f['thunder_wind_ge5_pct']}->{c['thunder_wind_ge5_pct']}")


def main():
    if "--warnings" in sys.argv:
        section_passages()
        return
    section_typhoons()
    section_benchmarks_passages()
    section_sea_trades()
    section_rain_monsoon()
    section_downstream()


if __name__ == "__main__":
    main()
