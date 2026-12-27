# SPDX-License-Identifier: GPL-3.0-or-later
"""3A-2 trade-wind review (read-only).

Reproduces every table in docs/atmosphere/3a-trades.md#antigravity-review from
saved 3A-1/3A-2 pairs, Earth 1B/ERA5 inputs, and dev-world birth snapshots.
Does not run track integrations or modify any frozen wind module.
"""
from __future__ import annotations

from collections import defaultdict
import csv
import numpy as np

from . import (
    fix_1t6d as f6d,
    planetary_1p as p1,
    regional_1r5b as r5b,
    run_1e as e,
    run_1u2 as r1u,
    run_3a as a,
    upper_1u as u1,
)
from .band_3a2 import TyphoonBand
from .limited_3a2 import Trial, t
from .model import smooth_spherical
from .review_3a2 import score as rev_score

KEYS = ("split", "season", "lat_bin", "intensity")
SPLIT_BASINS = (
    "SW Pacific 155-180E",
    "Australia 110-<155E",
    "NW Pacific",
    "NE Pacific",
    "N Atlantic",
    "N Indian",
    "SW Indian",
)


def split_basin(row: dict[str, str]) -> str:
    if row["basin"] == "Australia / SW Pacific":
        return "SW Pacific 155-180E" if float(row["lon"]) >= 155.0 else "Australia 110-<155E"
    return row["basin"]


def local_season(row: dict[str, str]) -> str:
    y = float(row["lat"])
    idx = a.e.SEASON.index(row["season"])
    return ("spring", "summer", "autumn", "winter")[(idx + 2 * (y < 0)) % 4]


def ramp(x: np.ndarray, lo: float, hi: float) -> np.ndarray:
    return np.clip((x - lo) / (hi - lo), 0.0, 1.0)


def geo_fields(g) -> dict[str, np.ndarray]:
    """Planet-wide geography proxies from land_frac and seasonal water/land temps."""
    nlat, nlon = g.land_frac.shape
    step = g.config.grid_deg
    lat = g.lat_centers
    is_sea = g.land_frac < 0.35
    width = np.zeros((nlat, nlon))
    d_east = np.zeros((nlat, nlon))
    d_west = np.zeros((nlat, nlon))
    for i in range(nlat):
        row = is_sea[i]
        if row.all():
            width[i, :] = 360.0
            d_east[i, :] = 180.0
            d_west[i, :] = 180.0
        elif row.any():
            for s in np.flatnonzero(row & ~np.roll(row, 1)):
                length = 0
                while row[(s + length) % nlon]:
                    length += 1
                w_deg = length * step
                for k in range(length):
                    idx = (s + k) % nlon
                    width[i, idx] = w_deg
                    d_west[i, idx] = (k + 0.5) * step
                    d_east[i, idx] = (length - k - 0.5) * step

    cos_w = np.cos(np.radians(lat))
    m_nh = (lat >= 20) & (lat <= 50)
    m_sh = (lat <= -20) & (lat >= -50)
    lf_nh = float(np.average(g.land_frac[m_nh].mean(axis=1), weights=cos_w[m_nh]))
    lf_sh = float(np.average(g.land_frac[m_sh].mean(axis=1), weights=cos_w[m_sh]))
    hem_land = np.broadcast_to(np.where(lat[:, None] >= 0, lf_nh, lf_sh), (nlat, nlon)).copy()

    t_ann_land = 0.5 * (g.t_sl_land_winter + g.t_sl_land_summer)
    warm_land = g.land_frac * np.clip((t_ann_land - 15.0) / 15.0, 0.0, 1.0)

    return dict(
        d_east=smooth_spherical(d_east, 6.0, lat, step),
        d_west=smooth_spherical(d_west, 6.0, lat, step),
        width=smooth_spherical(width, 6.0, lat, step),
        hem_land=hem_land,
        warm_land=smooth_spherical(warm_land, 8.0, lat, step),
    )


def v_ek_rf(lat: np.ndarray, u8: np.ndarray, v8: np.ndarray, rf: float = 0.025) -> tuple[np.ndarray, np.ndarray]:
    """Strip excess cross-isobar Ekman inflow above free-tropospheric r_free, capped to equatorward v850."""
    sgn = np.sign(lat)
    f = np.abs(np.sin(np.radians(lat)))
    r_old = np.sqrt(0.06**2 + (0.14 * np.exp(-((lat / 10.0) ** 2))) ** 2)
    fade = 1.0 - ramp(np.abs(lat), 25.0, 35.0)
    dv = fade * (np.maximum(0.0, r_old - rf) / np.hypot(f, r_old)) * np.maximum(0.0, -u8)
    eqw = np.maximum(0.0, -sgn * v8)
    return u8, v8 + sgn * np.minimum(dv, eqw)


def v_ek_cap(lat: np.ndarray, u8: np.ndarray, v8: np.ndarray, al: float = 0.8) -> tuple[np.ndarray, np.ndarray]:
    """Scaled full Ekman cross-isobar term capped to equatorward v850 (sensitivity check)."""
    sgn = np.sign(lat)
    f = np.abs(np.sin(np.radians(lat)))
    r_old = np.sqrt(0.06**2 + (0.14 * np.exp(-((lat / 10.0) ** 2))) ** 2)
    fade = 1.0 - ramp(np.abs(lat), 25.0, 35.0)
    dv = al * fade * (r_old / np.hypot(f, r_old)) * np.maximum(0.0, -u8)
    eqw = np.maximum(0.0, -sgn * v8)
    return u8, v8 + sgn * np.minimum(dv, eqw)


def v_rfree_eqw(lat: np.ndarray, u8: np.ndarray, v8: np.ndarray, rf: float = 0.025) -> tuple[np.ndarray, np.ndarray]:
    """Naive latitude scaling of all equatorward v850 by r_free / r_low_eff."""
    eq_g = np.exp(-((lat / 10.0) ** 2))
    r_old = np.sqrt(0.06**2 + (0.14 * eq_g) ** 2)
    fade = 1.0 - ramp(np.abs(lat), 25.0, 35.0)
    scale = 1.0 - fade * (1.0 - np.minimum(1.0, rf / r_old))
    sgn = np.sign(lat)
    return u8, np.where(sgn * v8 < 0, v8 * scale, v8)


def v_lat_eqw(lat: np.ndarray, u8: np.ndarray, v8: np.ndarray, av: float = 0.8, lv: float = 16.0) -> tuple[np.ndarray, np.ndarray]:
    """Simple cos^2 latitude taper on equatorward v850."""
    sgn = np.sign(lat)
    bump = np.cos(0.5 * np.pi * np.clip(np.abs(lat) / lv, 0.0, 1.0)) ** 2
    return u8, np.where(sgn * v8 < 0, v8 * (1.0 - av * bump), v8)


def pairs_and_ocean(pairs: list[dict[str, str]], grid, model: np.ndarray, era: np.ndarray) -> None:
    print("=== Q1A: 850 hPa excess (model - ERA5) at IBTrACS pairs, even vs odd ===")
    print(f"{'Basin':22s} {'Band':7s} {'Split':5s} {'N':5s} | {'m_west':7s} {'e_west':7s} {'d_west':7s} | {'m_eqw':7s} {'e_eqw':7s} {'d_eqw':7s} | {'m_spd':6s} {'e_spd':6s} {'ang':5s}")
    lat_bands = [("5-9", 5, 9), ("9-12", 9, 12), ("12-16", 12, 16), ("16-20", 16, 20), ("20-25", 20, 25)]
    for b in SPLIT_BASINS:
        for bname, lo, hi in lat_bands:
            sub_all = [r for r in pairs if split_basin(r) == b and lo <= abs(float(r["lat"])) < hi]
            if len(sub_all) < 20:
                continue
            for sp in ("all", "even", "odd"):
                if sp != "all" and b not in ("SW Pacific 155-180E", "Australia 110-<155E", "NW Pacific", "SW Indian"):
                    continue
                sub = sub_all if sp == "all" else [r for r in sub_all if r["split"] == sp]
                if not sub:
                    continue
                lat = np.array([float(r["lat"]) for r in sub])
                sgn = np.sign(lat)
                mu = np.array([float(r["model850_u"]) for r in sub])
                mv = np.array([float(r["model850_v"]) for r in sub])
                eu = np.array([float(r["era850_u"]) for r in sub])
                ev = np.array([float(r["era850_v"]) for r in sub])
                mw, ew = -mu.mean(), -eu.mean()
                meq, eeq = (-sgn * mv).mean(), (-sgn * ev).mean()
                mvec = np.array([mu.mean(), (sgn * mv).mean()])
                evec = np.array([eu.mean(), (sgn * ev).mean()])
                ms, es = np.linalg.norm(mvec), np.linalg.norm(evec)
                ang = a.heading(mvec, evec) if min(ms, es) >= 0.5 else float("nan")
                print(f"{b:22s} {bname:7s} {sp:5s} {len(sub):5d} | {mw:7.2f} {ew:7.2f} {mw-ew:+7.2f} | {meq:7.2f} {eeq:7.2f} {meq-eeq:+7.2f} | {ms:6.2f} {es:6.2f} {ang:5.1f}")

    print("\n=== Q1B: Local season breakdown at 5-9° and 12-16° (even vs odd) ===")
    for b in SPLIT_BASINS:
        for bname, lo, hi in [("5-9", 5, 9), ("12-16", 12, 16)]:
            for lsea in ("spring", "summer", "autumn", "winter"):
                sub = [r for r in pairs if split_basin(r) == b and lo <= abs(float(r["lat"])) < hi and local_season(r) == lsea]
                if len(sub) < 15:
                    continue
                vals = []
                for sp in ("even", "odd"):
                    s = [r for r in sub if r["split"] == sp]
                    if not s:
                        vals.append("        n/a        ")
                        continue
                    sgn = np.sign([float(r["lat"]) for r in s])
                    dw = np.mean([-(float(r["model850_u"]) - float(r["era850_u"])) for r in s])
                    deq = np.mean(-sgn * (np.array([float(r["model850_v"]) for r in s]) - np.array([float(r["era850_v"]) for r in s])))
                    vals.append(f"n={len(s):3d} dw={dw:+5.2f} deq={deq:+5.2f}")
                print(f"{b:22s} {bname:5s} {lsea:6s} | even: {vals[0]} | odd: {vals[1]}")

    lat, lon = grid.lat_centers, grid.lon_centers
    lon2d, lat2d = np.meshgrid(lon, lat)
    sea = grid.land_frac <= 0.5
    area = np.cos(np.radians(lat2d))

    print("\n=== Q1C: Ocean-area 850 hPa means and inflow angle (annual / local summer / local autumn) ===")
    print(f"{'Box':22s} {'Band':6s} {'Sea':6s} | {'m_west':6s} {'e_west':6s} {'d_west':7s} | {'m_eqw':6s} {'e_eqw':6s} {'d_eqw':7s} | {'m_ang':6s} {'e_ang':6s}")
    boxes = {
        "SW Pacific 155-180E": (155, 180, -25, -5),
        "Australia 110-<155E": (110, 155, -25, -5),
        "NW Pacific": (110, 160, 5, 25),
        "NE Pacific": (-130, -95, 5, 25),
        "N Atlantic": (-75, -25, 5, 25),
        "N Indian": (55, 95, 5, 25),
        "SW Indian": (45, 90, -25, -5),
    }
    for name, (l, r, _lo, hi) in boxes.items():
        sgn = 1.0 if hi > 0 else -1.0
        sea_map = {
            "annual": [0, 1, 2, 3],
            "summer": [1] if sgn > 0 else [3],
            "autumn": [2] if sgn > 0 else [0],
        }
        for bname, blo, bhi in [("5-9", 5, 9), ("12-16", 12, 16), ("16-22", 16, 22)]:
            rmask = sea & a.p.region_mask(lat2d, lon2d, (l, r, blo if sgn > 0 else -bhi, bhi if sgn > 0 else -blo))
            if not rmask.any():
                continue
            w = area[rmask]
            for sname, idxs in sea_map.items():
                mw = -np.mean([np.average(model[0, k, 0][rmask], weights=w) for k in idxs])
                ew = -np.mean([np.average(era[0, k, 0][rmask], weights=w) for k in idxs])
                meq = -sgn * np.mean([np.average(model[0, k, 1][rmask], weights=w) for k in idxs])
                eeq = -sgn * np.mean([np.average(era[0, k, 1][rmask], weights=w) for k in idxs])
                mang = np.degrees(np.arctan2(meq, mw))
                eang = np.degrees(np.arctan2(eeq, ew))
                print(f"{name:22s} {bname:6s} {sname:6s} | {mw:6.2f} {ew:6.2f} {mw-ew:+7.2f} | {meq:6.2f} {eeq:6.2f} {meq-eeq:+7.2f} | {mang:5.1f}° {eang:5.1f}°")

    print("\n=== Q2A: Global ocean-area zonal-mean 850 hPa by |lat| ===")
    print(f"{'|lat|':7s} {'LSea':6s} | {'m_west':6s} {'e_west':6s} {'d_west':7s} | {'m_eqw':6s} {'e_eqw':6s} {'d_eqw':7s} | {'m_inflow':8s} {'e_inflow':8s}")
    for blo, bhi in [(2.5, 5), (5, 9), (9, 12), (12, 16), (16, 20), (20, 25), (25, 30), (30, 35)]:
        for sname, nh_idx, sh_idx in [("annual", [0, 1, 2, 3], [0, 1, 2, 3]), ("summer", [1], [3]), ("autumn", [2], [0]), ("winter", [3], [1])]:
            if sname != "annual" and blo not in (5, 12, 20):
                continue
            mw_l, ew_l, meq_l, eeq_l, wt_l = [], [], [], [], []
            for sgn, idxs in [(1.0, nh_idx), (-1.0, sh_idx)]:
                rmask = sea & (lat2d * sgn >= blo) & (lat2d * sgn < bhi)
                w = area[rmask]
                for k in idxs:
                    mw_l.append(np.average(-model[0, k, 0][rmask], weights=w))
                    ew_l.append(np.average(-era[0, k, 0][rmask], weights=w))
                    meq_l.append(np.average(-sgn * model[0, k, 1][rmask], weights=w))
                    eeq_l.append(np.average(-sgn * era[0, k, 1][rmask], weights=w))
                    wt_l.append(w.sum())
            mw, ew = np.average(mw_l, weights=wt_l), np.average(ew_l, weights=wt_l)
            meq, eeq = np.average(meq_l, weights=wt_l), np.average(eeq_l, weights=wt_l)
            print(f"{blo:3.1f}-{bhi:<3.0f} {sname:6s} | {mw:6.2f} {ew:6.2f} {mw-ew:+7.2f} | {meq:6.2f} {eeq:6.2f} {meq-eeq:+7.2f} | {np.degrees(np.arctan2(meq, mw)):7.1f}° {np.degrees(np.arctan2(eeq, ew)):7.1f}°")

    print("\n=== Q2B: Subtropical ridge latitude (u=0 on ocean) in local summer+autumn ===")
    for label, sgn, ks, lmin, lmax in [
        ("SW Pac 155-180E (DJF+MAM)", -1, (3, 0), 155, 180),
        ("Aus 110-155E (DJF+MAM)", -1, (3, 0), 110, 155),
        ("E SPac 150-90W (DJF+MAM)", -1, (3, 0), -150, -90),
        ("SW Ind 45-90E (DJF+MAM)", -1, (3, 0), 45, 90),
        ("NW Pac 110-160E (JJA+SON)", +1, (1, 2), 110, 160),
        ("N Atl 75-25W (JJA+SON)", +1, (1, 2), -75, -25),
        ("Global SH sea (DJF+MAM)", -1, (3, 0), -180, 180),
        ("Global NH sea (JJA+SON)", +1, (1, 2), -180, 180),
    ]:
        jmask = np.ones(len(lon), dtype=bool) if (lmin == -180 and lmax == 180) else (((lon - lmin) % 360) <= (lmax - lmin) % 360)

        def zlat(u_arr: np.ndarray) -> float:
            ys, prof = [], []
            for i, y in enumerate(lat):
                if 10 <= sgn * y <= 45:
                    m_ = sea[i] & jmask
                    if m_.any():
                        ys.append(sgn * y)
                        prof.append(np.mean([u_arr[k, i, m_].mean() for k in ks]))
            ys_a, pr_a = np.array(ys), np.array(prof)
            order = np.argsort(ys_a)
            ys_a, pr_a = ys_a[order], pr_a[order]
            for i in range(len(ys_a) - 1):
                if pr_a[i] <= 0 and pr_a[i + 1] > 0:
                    return float(ys_a[i] + (-pr_a[i]) / (pr_a[i + 1] - pr_a[i]) * (ys_a[i + 1] - ys_a[i]))
            return float("nan")

        print(f"  {label:28s}: u850=0 model={zlat(model[0, :, 0]):5.1f}° ERA5={zlat(era[0, :, 0]):5.1f}° | u250=0 model={zlat(model[1, :, 0]):5.1f}° ERA5={zlat(era[1, :, 0]):5.1f}°")

    print("\n=== Q2C: West-to-east 850 hPa profiles (10-18°, local summer+autumn) ===")
    for name, sgn, l_start, l_end, step in [
        ("S Pacific (150E -> 270E)", -1, 150, 275, 20),
        ("N Pacific (125E -> 245E)", +1, 125, 255, 20),
        ("S Indian  (50E -> 110E)", -1, 50, 120, 15),
        ("N Atlantic (285E -> 330E)", +1, 285, 340, 15),
        ("S Atlantic (325E -> 355E)", -1, 325, 365, 15),
    ]:
        ks = (1, 2) if sgn > 0 else (3, 0)
        print(f"  {name}:")
        for l0 in np.arange(l_start, l_end + 1, step):
            lwrap = ((l0 + 180) % 360) - 180
            d = ((lon2d - lwrap + 180) % 360) - 180
            bmask = sea & (np.abs(d) <= step / 2) & (sgn * lat2d >= 10) & (sgn * lat2d <= 18)
            if bmask.sum() < 3:
                continue
            w = area[bmask]
            mu = np.mean([np.average(model[0, k, 0][bmask], weights=w) for k in ks])
            eu = np.mean([np.average(era[0, k, 0][bmask], weights=w) for k in ks])
            meq = np.mean([np.average(-sgn * model[0, k, 1][bmask], weights=w) for k in ks])
            eeq = np.mean([np.average(-sgn * era[0, k, 1][bmask], weights=w) for k in ks])
            mu2 = np.mean([np.average(model[1, k, 0][bmask], weights=w) for k in ks])
            eu2 = np.mean([np.average(era[1, k, 0][bmask], weights=w) for k in ks])
            print(f"    lon={l0:4d}°E: u850 m={mu:+5.2f} e={eu:+5.2f} (d={mu-eu:+5.2f}) | eqv m={meq:+5.2f} e={eeq:+5.2f} | u250 m={mu2:+5.2f} e={eu2:+5.2f}")


def causes(pairs: list[dict[str, str]], grid_1b, inputs: dict, ref, model_1b: np.ndarray, era: np.ndarray) -> None:
    lat, lon = grid_1b.lat_centers, grid_1b.lon_centers
    lon2d, lat2d = np.meshgrid(lon, lat)
    sea = grid_1b.land_frac <= 0.5
    area = np.cos(np.radians(lat2d))
    base_1b = e.frozen(grid_1b)
    obs = a.p.reference_fields(ref, grid_1b)

    print("\n=== Q3A: Exact 850 hPa damping balance in frozen SC+M2+I (day 50) ===")
    for blo, bhi in [(5, 9), (9, 12), (12, 16), (16, 20)]:
        mask = sea & (np.abs(lat2d) >= blo) & (np.abs(lat2d) < bhi)
        w = area[mask]
        f_abs = np.abs(np.sin(np.radians(lat2d)))[mask]
        r_low = base_1b[50].r_low_eff[mask]
        ang = np.degrees(np.arctan2(r_low, f_abs))
        print(f"  |lat| {blo:2d}-{bhi:2d}: mean |f|={np.average(f_abs, weights=w):.3f}, mean r_low={np.average(r_low, weights=w):.3f}, atan(r/f)={np.average(ang, weights=w):.1f}°")

    p3_cand = p1.LADDER[3]
    u2_cand = r5b.LADDER[1]
    sc_opt = f6d.OPTIONS["SC+M2+I"]
    fz_opt = u1.OPTIONS["FZ"]
    obs_states = {}
    for d in e.DAYS:
        g_d, ann_obs = inputs["observed_temperature"][d]
        s_p3 = p1.evaluate_1p_date(g_d, d, a.p.CFG, p3_cand, annual=ann_obs)
        s_u2 = r5b.apply(g_d, s_p3, ann_obs, u2_cand)
        s_sc = f6d.apply(g_d, s_u2, ann_obs, sc_opt, ref_grid=grid_1b)
        obs_states[d] = u1.apply(g_d, s_sc, fz_opt)
    model_obs = np.array([[r1u.wind(obs_states[k], layer) for k in e.DAYS] for layer in ("lower", "upper")])

    print("\n=== Q3B: Warm-pool control — Model (1B) vs Model (obsT, no O3 double-count) vs ERA5 ===")
    for reg, l, r in [("SW Pac 155-180E", 155, 180), ("Aus 110-155E", 110, 155), ("NW Pac 110-160E", 110, 160)]:
        sgn = -1 if ("Aus" in reg or "SW" in reg) else 1
        seasons = [("DJF", 3), ("MAM", 0)] if sgn < 0 else [("JJA", 1), ("SON", 2)]
        for bname, blo, bhi in [("5-9", 5, 9), ("12-16", 12, 16), ("16-22", 16, 22)]:
            rmask = sea & a.p.region_mask(lat2d, lon2d, (l, r, blo if sgn > 0 else -bhi, bhi if sgn > 0 else -blo))
            w = area[rmask]
            for sname, k in seasons:
                u1b = np.average(model_1b[0, k, 0][rmask], weights=w)
                uob = np.average(model_obs[0, k, 0][rmask], weights=w)
                uer = np.average(era[0, k, 0][rmask], weights=w)
                v1b = -sgn * np.average(model_1b[0, k, 1][rmask], weights=w)
                vob = -sgn * np.average(model_obs[0, k, 1][rmask], weights=w)
                ver = -sgn * np.average(era[0, k, 1][rmask], weights=w)
                u2_1b = np.average(model_1b[1, k, 0][rmask], weights=w)
                u2_ob = np.average(model_obs[1, k, 0][rmask], weights=w)
                u2_er = np.average(era[1, k, 0][rmask], weights=w)
                print(f"  {reg:16s} {bname:5s} {sname:3s} | u850: 1B={u1b:+5.2f} obsT={uob:+5.2f} ERA={uer:+5.2f} | eqv850: 1B={v1b:+5.2f} obsT={vob:+5.2f} ERA={ver:+5.2f} | u250: 1B={u2_1b:+6.2f} obsT={u2_ob:+6.2f} ERA={u2_er:+6.2f}")

    south = [r for r in pairs if r["basin"] == "Australia / SW Pacific"]
    samples = {
        "155-180E": [r for r in south if float(r["lon"]) >= 155],
        "110-<155E": [r for r in south if float(r["lon"]) < 155],
        "NW typh": [r for r in pairs if r["basin"] == "NW Pacific" and float(r["kt"]) >= 64],
        "SW Ind": [r for r in pairs if r["basin"] == "SW Indian"],
        "N Atl": [r for r in pairs if r["basin"] == "N Atlantic"],
    }
    print("\n=== Q3C: IBTrACS band+drift grouped error (even / odd): 1B vs obsT vs ERA5 ===")
    for label, fld in [("Model 1B", model_1b), ("Model obsT", model_obs), ("ERA5", era[:2])]:
        print(f"  {label:12s}: " + "  ".join(f"{k}={rev_score(v, fld[0], fld[1], grid_1b)}" for k, v in samples.items()))

    print("\n=== Q3D: Zonal-mean T_sl(lat) in DJF (day 50): 1B vs ERA5 vs earth30 ===")
    _, g30, _ = a.e.load_world(a.r.DEV[1])
    base_30 = e.frozen(g30)
    for la_t in [-45, -35, -25, -15, -5, 5, 15, 25, 35, 45]:
        i = int(np.argmin(np.abs(lat - la_t)))
        om = grid_1b.land_frac[i] <= 0.5
        print(f"  lat={lat[i]:+5.1f}: all 1B={base_1b[50].t_sl_c[i].mean():+5.1f} ERA5={obs[50]['t2m'][i].mean():+5.1f} e30={base_30[50].t_sl_c[i].mean():+5.1f} | ocean 1B={base_1b[50].t_sl_c[i, om].mean():+5.1f} ERA5={obs[50]['t2m'][i, om].mean():+5.1f}")
    i14s = int(np.argmin(np.abs(lat - (-14.0))))
    t_14s = base_1b[50].t_sl_c[i14s, sea[i14s]]
    print(f"  14°S ocean T_sl (DJF): min={t_14s.min():.2f}°C, max={t_14s.max():.2f}°C, std={t_14s.std():.2f}°C")

    print("\n=== Q3E: P3 BELT_REDIST_FRAC effect in SW Pac 155-180E (DJF) ===")
    orig_redist = p1.BELT_REDIST_FRAC
    try:
        s_with = p1.evaluate_1p_date(grid_1b, 50.0, a.p.CFG, p1.LADDER[3])
        p1.BELT_REDIST_FRAC = 0.0
        s_nored = p1.evaluate_1p_date(grid_1b, 50.0, a.p.CFG, p1.LADDER[3])
    finally:
        p1.BELT_REDIST_FRAC = orig_redist
    sc_lo = a.r.SCALES["lower"]
    for bname, box in [("12-16S", (155, 180, -16, -12)), ("5-9S", (155, 180, -9, -5))]:
        m_swp = sea & a.p.region_mask(lat2d, lon2d, box)
        w = area[m_swp]
        print(f"  SW Pac {bname}: redist=0.50 -> {np.average(s_with.lower.u[m_swp]*sc_lo, weights=w):+.2f} m/s | redist=0.00 -> {np.average(s_nored.lower.u[m_swp]*sc_lo, weights=w):+.2f} m/s")

    print("\n=== Q3F: Zonal-mean ocean u850, eqv850, u250 (local summer+autumn): Earth vs Dev worlds ===")
    worlds_data = [("Earth 1B", grid_1b, model_1b), ("Earth ERA5", grid_1b, era[:2])]
    for path in a.r.DEV:
        name = path.stem.removeprefix("full-local-weather-")
        _, g, _ = a.e.load_world(path)
        worlds_data.append((name, g, a.fields(g)))
    for hem, sgn, ks in [("NH (JJA+SON)", 1, (1, 2)), ("SH (DJF+MAM)", -1, (3, 0))]:
        print(f"  {hem}:")
        print(f"  {'World':16s} | {'u850 5-9':8s} {'12-16':7s} {'20-25':7s} {'30-35':7s} | {'eqv 5-9':8s} {'12-16':7s} | {'u250 12-16':10s} {'16-22':7s} {'25-30':7s}")
        for wname, g, fld in worlds_data:
            la = g.lat_centers[:, None]
            ar = np.cos(np.radians(la)) * np.ones_like(g.land_frac)
            sm = g.land_frac <= 0.5

            def avg(lvl: int, comp: int, blo: float, bhi: float, mult: float = 1.0) -> float:
                m_ = sm & (sgn * la >= blo) & (sgn * la < bhi)
                return float(np.mean([np.average(mult * fld[lvl, k, comp][m_], weights=ar[m_]) for k in ks]))

            print(f"  {wname:16s} | {avg(0,0,5,9):+8.2f} {avg(0,0,12,16):+7.2f} {avg(0,0,20,25):+7.2f} {avg(0,0,30,35):+7.2f} | {avg(0,1,5,9,-sgn):+8.2f} {avg(0,1,12,16,-sgn):+7.2f} | {avg(1,0,12,16):+10.2f} {avg(1,0,16,22):+7.2f} {avg(1,0,25,30):+7.2f}")


def candidates(pairs: list[dict[str, str]], bend: list[dict[str, str]], grid, model: np.ndarray, era: np.ndarray) -> None:
    geo_earth = geo_fields(grid)
    print("\n=== Q4A: Sample Earth upwind fetch (d_east, 6° smooth, land_frac < 0.35 barrier) ===")
    for name, lo, la in [
        ("SW Pac 165E 14S", 165, -14),
        ("Aus 130E 14S", 130, -14),
        ("NW Pac 135E 14N", 135, 14),
        ("NE Pac 115W 14N", -115, 14),
        ("N Atl 55W 14N", -55, 14),
        ("SW Ind 65E 14S", 65, -14),
        ("N Ind 75E 14N", 75, 14),
    ]:
        ii = int(np.argmin(np.abs(grid.lat_centers - la)))
        jj = int(np.argmin(np.abs(grid.lon_centers - lo)))
        print(f"  {name:18s}: d_east={geo_earth['d_east'][ii, jj]:5.1f}°  d_west={geo_earth['d_west'][ii, jj]:5.1f}°  width={geo_earth['width'][ii, jj]:5.1f}°  hem_land={geo_earth['hem_land'][ii, jj]:.3f}")

    print("\n=== Q4B: Tropical ocean (5-25°) d_east percentiles: Earth vs dev worlds ===")
    for label, g in [("Earth", grid)] + [(p.stem.removeprefix("full-local-weather-"), a.e.load_world(p)[1]) for p in a.r.DEV]:
        gg = geo_fields(g)
        m_tr = (g.land_frac <= 0.5) & (np.abs(g.lat_centers)[:, None] >= 5) & (np.abs(g.lat_centers)[:, None] <= 25)
        qs = np.percentile(gg["d_east"][m_tr], [25, 50, 75, 90, 99])
        print(f"  {label:16s}: p25={qs[0]:5.1f}° p50={qs[1]:5.1f}° p75={qs[2]:5.1f}° p90={qs[3]:5.1f}° p99={qs[4]:5.1f}° | >=60°: {100*np.mean(gg['d_east'][m_tr]>=60):4.1f}%  >=90°: {100*np.mean(gg['d_east'][m_tr]>=90):4.1f}%")

    def attach(rows: list[dict[str, str]]) -> dict[str, np.ndarray]:
        lat = np.array([float(r["lat"]) for r in rows])
        lon = np.array([float(r["lon"]) for r in rows])
        out = {k: a.interpolate(geo_earth[k], grid.lat_centers, grid.lon_centers, lat, lon) for k in geo_earth}
        out["lat"], out["lon"] = lat, lon
        out["lo"] = np.array([[float(r["model850_" + c]) for r in rows] for c in "uv"])
        out["hi"] = np.array([[float(r["model250_" + c]) for r in rows] for c in "uv"])
        out["elo"] = np.array([[float(r["era850_" + c]) for r in rows] for c in "uv"])
        out["ehi"] = np.array([[float(r["era250_" + c]) for r in rows] for c in "uv"])
        out["obs"] = np.array([[float(r[c]) for r in rows] for c in "uv"])
        out["wn"] = np.array([TyphoonBand.weights(y)["w_north"] for y in lat])
        out["drift"] = 2.0 * a.drift(lat)
        return out

    P, B = attach(pairs), attach(bend)

    def make_index(rows: list[dict[str, str]]):
        by_b, by_s, nwt = defaultdict(lambda: defaultdict(list)), defaultdict(lambda: defaultdict(list)), defaultdict(list)
        for i, r in enumerate(rows):
            bo, bs = r["basin"], split_basin(r)
            k = tuple(r[c] for c in KEYS)
            by_b[bo][k].append(i)
            by_s[bs][k].append(i)
            if bo == "NW Pacific" and float(r["kt"]) >= 64:
                nwt[k].append(i)
        return by_b, by_s, nwt

    iP, iB = make_index(pairs), make_index(bend)

    def eval_g(pred, obs, rows, gd, split: str) -> float:
        errs, wts = [], []
        for k, ids in gd.items():
            if k[0] == split and len(ids) >= 10 and len({rows[j]["sid"] for j in ids}) >= 3:
                d = pred[:, ids].mean(axis=1) - obs[:, ids].mean(axis=1)
                errs.append(np.hypot(d[0], d[1]))
                wts.append(len(ids))
        return float(np.average(errs, weights=wts)) if wts else float("nan")

    def make_fetch_u(u8, lat, d_east, cu=0.45):
        lat_env = 1.0 - ramp(np.abs(lat), 18.0, 26.0)
        fw = ramp(d_east, 55.0, 120.0)
        return np.where(u8 < 0, u8 * (1.0 - cu * fw * lat_env), u8)

    def make_lat_u(u8, lat, au=0.35, lu=16.0):
        bu = np.cos(0.5 * np.pi * np.clip(np.abs(lat) / lu, 0.0, 1.0)) ** 2
        return np.where(u8 < 0, u8 * (1.0 - au * bu), u8)

    def make_hem_bleed(lat, hem_land, ch=2.5):
        open_h = ramp(1.0 - hem_land, 0.60, 0.85)
        return ch * open_h * np.exp(-0.5 * ((np.abs(lat) - 20.0) / 8.0) ** 2)

    # Each candidate returns (u850, v850, u250, v250)
    def wrap_850(fn):
        return lambda lat, u8, v8, u2, v2, d_east, hem_land, warm_land: (*fn(lat, u8, v8, d_east, hem_land, warm_land), u2, v2)

    cands = {
        "Base": wrap_850(lambda la, u8, v8, de, hl, wl: (u8, v8)),
        "ERA850+Mod250": None,
        "ERA850+ERA250": None,
        "V_rfree=0.025_eqw": wrap_850(lambda la, u8, v8, de, hl, wl: v_rfree_eqw(la, u8, v8, 0.025)),
        "V_ek_rf=0.025": wrap_850(lambda la, u8, v8, de, hl, wl: v_ek_rf(la, u8, v8, 0.025)),
        "V_ek_cap=0.8": wrap_850(lambda la, u8, v8, de, hl, wl: v_ek_cap(la, u8, v8, 0.8)),
        "V_ek025+latU(0.35,16)": wrap_850(lambda la, u8, v8, de, hl, wl: (make_lat_u(u8, la, 0.35, 16.0), v_ek_rf(la, u8, v8, 0.025)[1])),
        "V_ek025+fetch(0.45)": wrap_850(lambda la, u8, v8, de, hl, wl: (make_fetch_u(u8, la, de, 0.45), v_ek_rf(la, u8, v8, 0.025)[1])),
        "V_ek025+EastHigh": wrap_850(lambda la, u8, v8, de, hl, wl: (
            make_fetch_u(u8, la, de, 0.45),
            v_ek_rf(la, u8, v8, 0.025)[1] + np.sign(la) * 0.6 * ramp(de, 55.0, 120.0) * (1.0 - ramp(np.abs(la), 18.0, 26.0)),
        )),
        "V_ek025+hem_bleed(2.5)": wrap_850(lambda la, u8, v8, de, hl, wl: (
            u8 + make_hem_bleed(la, hl, 2.5),
            v_ek_rf(la, u8, v8, 0.025)[1],
        )),
        "V_ek025+cont(0.5)": wrap_850(lambda la, u8, v8, de, hl, wl: (
            np.where(u8 < 0, u8 * (1.0 - 0.5 * wl), u8),
            v_ek_rf(la, u8, v8, 0.025)[1],
        )),
    }

    def eval_fields(name, D):
        if name == "ERA850+Mod250":
            return D["elo"][0], D["elo"][1], D["hi"][0], D["hi"][1]
        if name == "ERA850+ERA250":
            return D["elo"][0], D["elo"][1], D["ehi"][0], D["ehi"][1]
        return cands[name](D["lat"], D["lo"][0], D["lo"][1], D["hi"][0], D["hi"][1], D["d_east"], D["hem_land"], D["warm_land"])

    print("\n=== Q4C: Candidate IBTrACS scorecard (even / odd vector error, m/s) ===")
    hdr = f"{'Candidate':24s} | {'Comb':9s} | {'SWP155':9s} {'Aus110':9s} {'NWP':9s} {'NWtyp':9s} {'NEP':9s} {'NAtl':9s} {'NInd':9s} {'SWInd':9s}"
    print(hdr)
    print("-" * len(hdr))
    for name in cands:
        res = {}
        for split in ("even", "odd"):
            u8P, v8P, u2P, v2P = eval_fields(name, P)
            u8B, v8B, u2B, v2B = eval_fields(name, B)
            pP = np.array([u8P + 0.25 * (u2P - u8P), v8P + P["wn"] * (v2P - v8P)]) + P["drift"]
            pB = np.array([u8B + 0.25 * (u2B - u8B), v8B + B["wn"] * (v2B - v8B)]) + B["drift"]
            om = float(np.mean([eval_g(pP, P["obs"], pairs, iP[0][b], split) for b in a.BASINS]))
            bm = float(np.mean([eval_g(pB, B["obs"], bend, iB[0][b], split) for b in a.BASINS]))
            per = {b: eval_g(pP, P["obs"], pairs, iP[1][b], split) for b in SPLIT_BASINS}
            per["NW_typh"] = eval_g(pP, P["obs"], pairs, iP[2], split)
            res[split] = dict(comb=0.5 * (om + bm), **per)
        e_, o_ = res["even"], res["odd"]
        fmt = lambda k: f"{e_[k]:4.2f}/{o_[k]:4.2f}"
        print(f"{name:24s} | {fmt('comb'):9s} | {fmt('SW Pacific 155-180E'):9s} {fmt('Australia 110-<155E'):9s} {fmt('NW Pacific'):9s} {fmt('NW_typh'):9s} {fmt('NE Pacific'):9s} {fmt('N Atlantic'):9s} {fmt('N Indian'):9s} {fmt('SW Indian'):9s}")

    # Ocean-area 850 hPa RMSE vs ERA5 across Global 5-25° and 8 boxes
    lon2d, lat2d = np.meshgrid(grid.lon_centers, grid.lat_centers)
    sea = grid.land_frac <= 0.5
    area = np.cos(np.radians(lat2d))
    boxes = [
        ("Global 5-25", (-180, 180, -25, 25), (0, 1, 2, 3), True),
        ("SWP 155-180", (155, 180, -22, -5), (3, 0), False),
        ("Aus 110-155", (110, 155, -22, -5), (3, 0), False),
        ("NWP 110-160", (110, 160, 5, 25), (1, 2), False),
        ("NEP 130-95W", (-130, -95, 5, 25), (1, 2), False),
        ("NAtl 75-25W", (-75, -25, 5, 25), (1, 2), False),
        ("NInd 55-95E", (55, 95, 5, 22), (0, 2), False),
        ("SWInd 45-90", (45, 90, -22, -5), (3, 0), False),
        ("EPacS 130-90", (-130, -90, -22, -5), (3, 0), False),
    ]
    print("\n=== Q4D: Ocean-area 850 hPa vector RMSE vs ERA5 (m/s) ===")
    hdr2 = f"{'Candidate':24s} | " + " ".join(f"{b[0]:>12s}" for b in boxes)
    print(hdr2)
    print("-" * len(hdr2))
    for name in ("Base", "V_rfree=0.025_eqw", "V_ek_rf=0.025", "V_ek_cap=0.8", "V_ek025+latU(0.35,16)", "V_ek025+fetch(0.45)", "V_ek025+EastHigh", "V_ek025+hem_bleed(2.5)", "V_ek025+cont(0.5)"):
        vals = []
        for _bname, box, ks, glob in boxes:
            mask = (sea & (np.abs(lat2d) >= 5) & (np.abs(lat2d) <= 25)) if glob else (sea & a.p.region_mask(lat2d, lon2d, box))
            w = area[mask]
            sq = []
            for k in ks:
                u8, v8, _, _ = cands[name](lat2d, model[0, k, 0], model[0, k, 1], model[1, k, 0], model[1, k, 1],
                                           geo_earth["d_east"], geo_earth["hem_land"], geo_earth["warm_land"])
                d2 = (u8[mask] - era[0, k, 0][mask]) ** 2 + (v8[mask] - era[0, k, 1][mask]) ** 2
                sq.append(np.average(d2, weights=w))
            vals.append(np.sqrt(np.mean(sq)))
        print(f"{name:24s} | " + " ".join(f"{v:12.2f}" for v in vals))

    print("\n=== Q5: Weakest 5 poleward birth pushes (before wobble, of 99 dev-world births within 10°) ===")
    birth_fns = {
        "Base": lambda la, u8, v8, de: (u8, v8),
        "V_lat(0.8,16)": lambda la, u8, v8, de: v_lat_eqw(la, u8, v8, 0.8, 16.0),
        "V_ek_rf=0.025": lambda la, u8, v8, de: v_ek_rf(la, u8, v8, 0.025),
        "V_ek_cap=0.8": lambda la, u8, v8, de: v_ek_cap(la, u8, v8, 0.8),
        "V_ek025+latU(0.35,16)": lambda la, u8, v8, de: (make_lat_u(u8, la, 0.35, 16.0), v_ek_rf(la, u8, v8, 0.025)[1]),
        "V_ek025+fetch(0.45)": lambda la, u8, v8, de: (make_fetch_u(u8, la, de, 0.45), v_ek_rf(la, u8, v8, 0.025)[1]),
    }
    dev_births = []
    for path in a.r.DEV:
        name = path.stem.removeprefix("full-local-weather-")
        _, g, _ = a.e.load_world(path)
        ge = geo_fields(g)
        winds = t.Winds(name)
        for _sid, control in t.calendar()[name].items():
            x, y, tick = control[0]
            if tick < 0 or abs(y) >= 10:
                continue
            fl = winds(x, y, tick)
            de = float(a.interpolate(ge["d_east"], g.lat_centers, g.lon_centers, np.array([y]), np.array([x]))[0])
            dev_births.append((name.replace("11-dev-", "")[:3], x, y, fl, de))
    for label, fn in birth_fns.items():
        pushes = []
        for wtag, _x, y, fl, de in dev_births:
            _, v8n = fn(np.array([y]), np.array([fl[0]]), np.array([fl[1]]), np.array([de]))
            sgn, wn = np.sign(y), Trial.weights(y)["w_north"]
            pushes.append((float(sgn * ((1 - wn) * v8n[0] + wn * fl[3] + t.drift(y, 2)[1])), wtag, y))
        pushes.sort()
        worst5 = ", ".join(f"{p[0]:+.2f}({p[1]} {p[2]:+.1f})" for p in pushes[:5])
        print(f"  {label:24s}: <1.0={sum(p[0]<1 for p in pushes):2d} <1.5={sum(p[0]<1.5 for p in pushes):2d} | worst 5: {worst5}")


def main() -> None:
    with (a.OUT / "pairs.csv").open() as f:
        pairs = list(csv.DictReader(f))
    with (a.OUT / "tracks" / "bend.csv").open() as f:
        bend = list(csv.DictReader(f))
    data, cache, _ = a.p.load_verified_1b_cache()
    ref = a.p.load_reference()
    grid_1b, inputs, _ = a.p.build_earth_inputs(data, cache, ref)
    model_1b = a.fields(grid_1b)
    era = a.reference(grid_1b, ref)

    pairs_and_ocean(pairs, grid_1b, model_1b, era)
    causes(pairs, grid_1b, inputs, ref, model_1b, era)
    candidates(pairs, bend, grid_1b, model_1b, era)


if __name__ == "__main__":
    main()
