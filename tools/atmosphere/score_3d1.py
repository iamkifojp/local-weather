# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3D-1 scorer: calibrate uncertainty on years 0–2 ONLY, freeze, evaluate years 3–19."""
from __future__ import annotations

from collections import defaultdict
import csv
import json
from math import isfinite
from pathlib import Path
import pickle
from typing import Any

import numpy as np
from PIL import Image, ImageDraw

from . import births_3e as b, forecast_3d1 as fc, tracks_3a2 as t
from .maps_3c import INK, panel
from .render_2a import _font

DEG_TO_KM = 111.195
CAL_YEARS = (0, 2)
EVAL_YEARS = (3, 19)
LEAD_BUCKETS = ((0, 24, "<=24"), (24, 48, "24-48"), (48, 72, "48-72"), (72, 96, "72-96"), (96, 120, "96-120"))


def _read_pkl(path: Path) -> Any:
    with path.open("rb") as g:
        return pickle.load(g)


def _actual_by_tick(path: list[dict[str, Any]]) -> dict[int, dict[str, Any]]:
    return {int(r["tick"]): r for r in path}


def _first_landfall_tick(rows: list[dict[str, Any]], tick_key: str = "tick") -> tuple[int, float, float] | None:
    for prev, cur in zip(rows, rows[1:]):
        if prev.get("land", 0.0) < 0.5 <= cur.get("land", 0.0):
            return int(cur[tick_key]), float(cur["lon"]), float(cur["lat"])
    return None


def _heading_deg(lon1: float, lat1: float, lon2: float, lat2: float) -> float | None:
    d = fc.great_circle_deg(lon1, lat1, lon2, lat2)
    if d < 0.05:
        return None
    return fc.approach_bearing_deg(lon1, lat1, lon2, lat2)


def _ang_diff(a_deg: float, b_deg: float) -> float:
    return abs((a_deg - b_deg + 180.0) % 360.0 - 180.0)


def _calibrate_y0_2(
    actual_paths: dict[str, list[dict[str, Any]]],
    meta: dict[str, dict[str, Any]],
    issues_by_method: dict[str, dict[tuple[str, int], list[dict[str, Any]]]],
) -> dict[str, dict[str, Any]]:
    """Compute cumulative-max R67 and R90 uncertainty radii (deg) from years 0–2 ONLY."""
    cal: dict[str, dict[str, Any]] = {}
    act_maps = {sid: _actual_by_tick(p) for sid, p in actual_paths.items() if CAL_YEARS[0] <= meta[sid]["birth_year"] <= CAL_YEARS[1]}
    for method in fc.METHODS:
        errs: dict[int, list[float]] = {L: [] for L in fc.LEADS_H}
        for (sid, _itick), frows in issues_by_method[method].items():
            amap = act_maps.get(sid)
            if amap is None:
                continue
            for fr in frows:
                L = int(fr["lead_h"])
                if L in errs:
                    ar = amap.get(int(fr["valid_tick"]))
                    if ar is not None:
                        errs[L].append(fc.great_circle_deg(fr["lon"], fr["lat"], ar["lon"], ar["lat"]))
        r67_raw = {L: float(np.percentile(errs[L], 67)) if errs[L] else 0.0 for L in fc.LEADS_H}
        r90_raw = {L: float(np.percentile(errs[L], 90)) if errs[L] else 0.0 for L in fc.LEADS_H}
        # Enforce non-decreasing cone width with lead time.
        r67_mono: dict[str, float] = {}
        r90_mono: dict[str, float] = {}
        m67 = m90 = 0.0
        for L in fc.LEADS_H:
            m67 = max(m67, r67_raw[L])
            m90 = max(m90, r90_raw[L])
            r67_mono[str(L)] = m67
            r90_mono[str(L)] = m90
        cal[method] = dict(
            n_by_lead={str(L): len(errs[L]) for L in fc.LEADS_H},
            r67_deg=r67_mono,
            r90_deg=r90_mono,
        )
    return cal


def _score_errors_by_lead(
    actual_paths: dict[str, list[dict[str, Any]]],
    meta: dict[str, dict[str, Any]],
    issues_by_method: dict[str, dict[tuple[str, int], list[dict[str, Any]]]],
    cal: dict[str, dict[str, Any]],
) -> tuple[list[dict[str, Any]], dict[str, dict[int, float]]]:
    eval_sids = {sid for sid in actual_paths if EVAL_YEARS[0] <= meta[sid]["birth_year"] <= EVAL_YEARS[1]}
    act_maps = {sid: _actual_by_tick(actual_paths[sid]) for sid in eval_sids}

    med_by_m: dict[str, dict[int, float]] = {m: {} for m in fc.METHODS}
    stats: dict[tuple[str, int], dict[str, Any]] = {}
    for method in fc.METHODS:
        r67 = cal[method]["r67_deg"]
        r90 = cal[method]["r90_deg"]
        for L in fc.LEADS_H:
            errs: list[float] = []
            in67 = in90 = 0
            n_issues = 0
            n_ad_fa = n_aa_fd = n_bd = n_ad_merged = 0
            for (sid, itick), frows in issues_by_method[method].items():
                if sid not in eval_sids:
                    continue
                # Skip issues whose valid tick would exceed the 336 h maximum storm age.
                if (itick - meta[sid]["birth_tick"]) // t.HOUR + L > 336:
                    continue
                n_issues += 1
                vtick = itick + L * t.HOUR
                ar = act_maps[sid].get(vtick)
                fr = next((q for q in frows if int(q["lead_h"]) == L), None)
                if ar is not None and fr is not None:
                    d = fc.great_circle_deg(fr["lon"], fr["lat"], ar["lon"], ar["lat"])
                    errs.append(d)
                    if d <= r67[str(L)]:
                        in67 += 1
                    if d <= r90[str(L)]:
                        in90 += 1
                elif ar is None and fr is not None:
                    n_ad_fa += 1
                    if meta[sid]["merged"]:
                        n_ad_merged += 1
                elif ar is not None and fr is None:
                    n_aa_fd += 1
                else:
                    n_bd += 1
                    if meta[sid]["merged"]:
                        n_ad_merged += 1
            med = float(np.median(errs)) if errs else float("nan")
            p90 = float(np.percentile(errs, 90)) if errs else float("nan")
            med_by_m[method][L] = med
            n_ad = n_ad_fa + n_bd
            stats[(method, L)] = dict(
                method=method,
                lead_h=L,
                n_issues=n_issues,
                n_both_alive=len(errs),
                median_err_deg=med,
                p90_err_deg=p90,
                median_err_km=med * DEG_TO_KM if isfinite(med) else float("nan"),
                p90_err_km=p90 * DEG_TO_KM if isfinite(p90) else float("nan"),
                r67_deg=r67[str(L)],
                cov67_pct=100.0 * in67 / len(errs) if errs else float("nan"),
                r90_deg=r90[str(L)],
                cov90_pct=100.0 * in90 / len(errs) if errs else float("nan"),
                n_actual_dead_fcst_alive=n_ad_fa,
                n_actual_alive_fcst_dead=n_aa_fd,
                n_both_dead=n_bd,
                merged_share_of_actual_dead_pct=100.0 * n_ad_merged / n_ad if n_ad else 0.0,
            )

    rows = []
    for method in fc.METHODS:
        for L in fc.LEADS_H:
            st = stats[(method, L)]
            med = st["median_err_deg"]
            cv = med_by_m["constant_velocity"][L]
            ps = med_by_m["persistence_steering"][L]
            st["skill_vs_const_vel_pct"] = 100.0 * (1.0 - med / cv) if cv > 0 else float("nan")
            st["skill_vs_persist_pct"] = 100.0 * (1.0 - med / ps) if ps > 0 else float("nan")
            rows.append(st)
    return rows, med_by_m


def _score_landfall_dissipation(
    actual_paths: dict[str, list[dict[str, Any]]],
    meta: dict[str, dict[str, Any]],
    issues_by_method: dict[str, dict[tuple[str, int], list[dict[str, Any]]]],
) -> list[dict[str, Any]]:
    eval_sids = {sid for sid in actual_paths if EVAL_YEARS[0] <= meta[sid]["birth_year"] <= EVAL_YEARS[1]}
    rows = []
    for method in fc.METHODS:
        tp = fn = fp = tn = 0
        lf_time_errs: list[float] = []
        lf_pos_errs: list[float] = []
        diss_errs_all: list[float] = []
        diss_errs_nomerge: list[float] = []
        for (sid, itick), frows in issues_by_method[method].items():
            if sid not in eval_sids:
                continue
            ap = actual_paths[sid]
            end_tick = int(itick + fc.MAX_LEAD_H * t.HOUR)
            # Actual segment inside forecast window [itick, itick + 120 h].
            a_win = [r for r in ap if itick <= int(r["tick"]) <= end_tick]
            if not a_win:
                continue
            a_lf = _first_landfall_tick(a_win, "tick")
            f_lf = _first_landfall_tick(frows, "valid_tick")
            if a_lf is not None and f_lf is not None:
                tp += 1
                lf_time_errs.append((f_lf[0] - a_lf[0]) / t.HOUR)
                lf_pos_errs.append(fc.great_circle_deg(f_lf[1], f_lf[2], a_lf[1], a_lf[2]))
            elif a_lf is not None:
                fn += 1
            elif f_lf is not None:
                fp += 1
            else:
                tn += 1

            # Dissipation timing error (only where both end within forecast horizon OR compare predicted vs actual end).
            a_end_tick = int(ap[-1]["tick"])
            f_end_tick = int(frows[-1]["valid_tick"])
            f_ended = bool(frows[-1]["reason"] != "")
            a_ended = a_end_tick <= end_tick
            if f_ended and a_ended:
                err_h = (f_end_tick - a_end_tick) / t.HOUR
                diss_errs_all.append(err_h)
                if not meta[sid]["merged"]:
                    diss_errs_nomerge.append(err_h)

        abs_all = np.abs(diss_errs_all) if diss_errs_all else np.array([np.nan])
        abs_nm = np.abs(diss_errs_nomerge) if diss_errs_nomerge else np.array([np.nan])
        rows.append(dict(
            method=method,
            lf_tp=tp, lf_fn=fn, lf_fp=fp, lf_tn=tn,
            lf_miss_rate_pct=100.0 * fn / (tp + fn) if (tp + fn) else float("nan"),
            lf_far_pct=100.0 * fp / (tp + fp) if (tp + fp) else float("nan"),
            lf_csi=tp / (tp + fn + fp) if (tp + fn + fp) else float("nan"),
            lf_time_med_err_h=float(np.median(lf_time_errs)) if lf_time_errs else float("nan"),
            lf_time_mae_h=float(np.mean(np.abs(lf_time_errs))) if lf_time_errs else float("nan"),
            lf_pos_med_err_deg=float(np.median(lf_pos_errs)) if lf_pos_errs else float("nan"),
            diss_n_all=len(diss_errs_all),
            diss_bias_all_h=float(np.mean(diss_errs_all)) if diss_errs_all else float("nan"),
            diss_mae_all_h=float(np.mean(abs_all)) if diss_errs_all else float("nan"),
            diss_p90_all_h=float(np.percentile(abs_all, 90)) if diss_errs_all else float("nan"),
            diss_within12_all_pct=100.0 * float(np.mean(abs_all <= 12.0)) if diss_errs_all else float("nan"),
            diss_within24_all_pct=100.0 * float(np.mean(abs_all <= 24.0)) if diss_errs_all else float("nan"),
            diss_n_nomerge=len(diss_errs_nomerge),
            diss_bias_nomerge_h=float(np.mean(diss_errs_nomerge)) if diss_errs_nomerge else float("nan"),
            diss_mae_nomerge_h=float(np.mean(abs_nm)) if diss_errs_nomerge else float("nan"),
            diss_p90_nomerge_h=float(np.percentile(abs_nm, 90)) if diss_errs_nomerge else float("nan"),
            diss_within12_nomerge_pct=100.0 * float(np.mean(abs_nm <= 12.0)) if diss_errs_nomerge else float("nan"),
            diss_within24_nomerge_pct=100.0 * float(np.mean(abs_nm <= 24.0)) if diss_errs_nomerge else float("nan"),
        ))
    return rows


def _score_colony_alerts_and_stability(
    actual_paths: dict[str, list[dict[str, Any]]],
    meta: dict[str, dict[str, Any]],
    issues_by_method: dict[str, dict[tuple[str, int], list[dict[str, Any]]]],
    cal: dict[str, dict[str, Any]],
) -> tuple[list[dict[str, Any]], list[dict[str, Any]], list[dict[str, Any]]]:
    eval_sids = sorted(sid for sid in actual_paths if EVAL_YEARS[0] <= meta[sid]["birth_year"] <= EVAL_YEARS[1])

    # Precompute actual colony hits (first arrival tick for r_outer and r_gale).
    actual_hits: dict[tuple[str, str], dict[str, int]] = {}
    for sid in eval_sids:
        p = actual_paths[sid]
        for cname, clon, clat in fc.COLONIES:
            first_outer = first_gale = None
            for r in p:
                d = fc.great_circle_deg(r["lon"], r["lat"], clon, clat)
                if first_outer is None and d <= r["r_outer"]:
                    first_outer = int(r["tick"])
                if first_gale is None:
                    rg = fc.r_gale_fast(r["v_max"], r["r_outer"], r["front_phase"])
                    if rg > 0.0 and d <= rg:
                        first_gale = int(r["tick"])
            if first_outer is not None or first_gale is not None:
                actual_hits[(sid, cname)] = {}
                if first_outer is not None:
                    actual_hits[(sid, cname)]["outer"] = first_outer
                if first_gale is not None:
                    actual_hits[(sid, cname)]["gale"] = first_gale

    alert_rows: list[dict[str, Any]] = []
    arrival_rows: list[dict[str, Any]] = []
    stab_rows: list[dict[str, Any]] = []

    for method in fc.METHODS:
        r67 = cal[method]["r67_deg"]
        # Group issues by storm ID sorted by issue_tick.
        by_sid: dict[str, list[tuple[int, list[dict[str, Any]]]]] = defaultdict(list)
        for (sid, itick), frows in issues_by_method[method].items():
            if sid in eval_sids:
                by_sid[sid].append((int(itick), frows))
        for sid in by_sid:
            by_sid[sid].sort(key=lambda z: z[0])

        # Helper to interpolate cone radius smoothly on 6-hour leads.
        def cone_radius(lead_h: int) -> float:
            if lead_h <= 0:
                return 0.0
            if lead_h <= 12:
                return r67["12"] * (lead_h / 12.0)
            pts_l = [0, *fc.LEADS_H]
            pts_r = [0.0, *(r67[str(L)] for L in fc.LEADS_H)]
            return float(np.interp(lead_h, pts_l, pts_r))

        # 1. Alert verification (event-level per storm × colony).
        modes = ("deterministic_r_outer", "deterministic_r_gale", "cone67_r_outer")
        for mode in modes:
            tp = fn = fp = pre_birth = 0
            leads_warn: list[float] = []
            flip_flops = 0
            alert_counts: list[int] = []
            arr_by_bucket: dict[str, list[float]] = {bname: [] for _, _, bname in LEAD_BUCKETS}

            for sid in eval_sids:
                birth_tick = meta[sid]["birth_tick"]
                iss_list = by_sid.get(sid, [])
                for cname, clon, clat in fc.COLONIES:
                    ah_map = actual_hits.get((sid, cname), {})
                    ah_tick = ah_map.get("gale" if mode == "deterministic_r_gale" else "outer")
                    # Check alert sequence across this storm's issues.
                    flags: list[bool] = []
                    first_alert_tick: int | None = None
                    for itick, frows in iss_list:
                        if itick < birth_tick:
                            pre_birth += 1
                        hit_tick = None
                        for fr in frows:
                            d = fc.great_circle_deg(fr["lon"], fr["lat"], clon, clat)
                            if mode == "deterministic_r_outer":
                                ok = d <= fr["r_outer"]
                            elif mode == "deterministic_r_gale":
                                ok = fr["r_gale"] > 0.0 and d <= fr["r_gale"]
                            else:
                                ok = d <= fr["r_outer"] + cone_radius(int(fr["lead_h"]))
                            if ok:
                                hit_tick = int(fr["valid_tick"])
                                break
                        flags.append(hit_tick is not None)
                        if hit_tick is not None and first_alert_tick is None:
                            first_alert_tick = itick
                        # Issue-level arrival time error (only when both actual and forecast hit).
                        if ah_tick is not None and hit_tick is not None and itick <= ah_tick:
                            lead_actual_h = (ah_tick - itick) / t.HOUR
                            for lo, hi, bname in LEAD_BUCKETS:
                                if (lo == 0 and lead_actual_h <= hi) or (lo < lead_actual_h <= hi):
                                    arr_by_bucket[bname].append((hit_tick - ah_tick) / t.HOUR)
                                    break
                    ever_alerted = any(flags)
                    if ever_alerted:
                        alert_counts.append(sum(flags))
                        # Count Alert -> Clear -> Alert transitions.
                        seen_alert = seen_clear_after = False
                        ff = False
                        for fl in flags:
                            if fl and not seen_alert:
                                seen_alert = True
                            elif not fl and seen_alert:
                                seen_clear_after = True
                            elif fl and seen_clear_after:
                                ff = True
                                break
                        if ff:
                            flip_flops += 1

                    if ah_tick is not None and ever_alerted:
                        tp += 1
                        assert first_alert_tick is not None
                        leads_warn.append((ah_tick - first_alert_tick) / t.HOUR)
                    elif ah_tick is not None:
                        fn += 1
                    elif ever_alerted:
                        fp += 1

            lw = np.array(leads_warn) if leads_warn else np.array([])
            alert_rows.append(dict(
                method=method,
                mode=mode,
                tp=tp, fn=fn, fp=fp,
                pod=tp / (tp + fn) if (tp + fn) else float("nan"),
                far=fp / (tp + fp) if (tp + fp) else float("nan"),
                csi=tp / (tp + fn + fp) if (tp + fn + fp) else float("nan"),
                lead_med_h=float(np.median(lw)) if len(lw) else float("nan"),
                lead_p10_h=float(np.percentile(lw, 10)) if len(lw) else float("nan"),
                lead_p90_h=float(np.percentile(lw, 90)) if len(lw) else float("nan"),
                lead_ge24_pct=100.0 * float(np.mean(lw >= 24.0)) if len(lw) else float("nan"),
                lead_ge48_pct=100.0 * float(np.mean(lw >= 48.0)) if len(lw) else float("nan"),
                lead_ge72_pct=100.0 * float(np.mean(lw >= 72.0)) if len(lw) else float("nan"),
                pre_birth_alerts=pre_birth,
                mean_alerts_per_event=float(np.mean(alert_counts)) if alert_counts else float("nan"),
                flip_flop_pct=100.0 * flip_flops / len(alert_counts) if alert_counts else float("nan"),
            ))
            for _, _, bname in LEAD_BUCKETS:
                vals = arr_by_bucket[bname]
                arrival_rows.append(dict(
                    method=method,
                    mode=mode,
                    lead_bucket_h=bname,
                    n_pairs=len(vals),
                    bias_h=float(np.mean(vals)) if vals else float("nan"),
                    med_err_h=float(np.median(vals)) if vals else float("nan"),
                    mae_h=float(np.mean(np.abs(vals))) if vals else float("nan"),
                ))

        # 2. Consecutive-issue stability (12h-to-12h position correction & 48h heading reversal).
        corrs: list[float] = []
        rev_count = rev_total = 0
        for sid in eval_sids:
            iss_list = by_sid.get(sid, [])
            for (t1, f1), (t2, f2) in zip(iss_list, iss_list[1:]):
                if t2 - t1 != fc.ISSUE_EVERY_H * t.HOUR:
                    continue
                m1 = {int(q["valid_tick"]): q for q in f1}
                m2 = {int(q["valid_tick"]): q for q in f2}
                for vt in sorted(m1.keys() & m2.keys()):
                    lead1 = (vt - t1) // t.HOUR
                    if 12 <= lead1 <= 108:
                        corrs.append(fc.great_circle_deg(m1[vt]["lon"], m1[vt]["lat"], m2[vt]["lon"], m2[vt]["lat"]))
                # 48h heading reversal between consecutive issues.
                r1_48 = next((q for q in f1 if int(q["lead_h"]) == 48), None)
                r2_48 = next((q for q in f2 if int(q["lead_h"]) == 48), None)
                if r1_48 is not None and r2_48 is not None:
                    h1 = _heading_deg(f1[0]["lon"], f1[0]["lat"], r1_48["lon"], r1_48["lat"])
                    h2 = _heading_deg(f2[0]["lon"], f2[0]["lat"], r2_48["lon"], r2_48["lat"])
                    if h1 is not None and h2 is not None:
                        rev_total += 1
                        if _ang_diff(h1, h2) >= 45.0:
                            rev_count += 1
        stab_rows.append(dict(
            method=method,
            n_corr_pairs=len(corrs),
            corr_med_deg=float(np.median(corrs)) if corrs else float("nan"),
            corr_p90_deg=float(np.percentile(corrs, 90)) if corrs else float("nan"),
            n_rev_pairs=rev_total,
            reversal_ge45_pct=100.0 * rev_count / rev_total if rev_total else float("nan"),
        ))

    return alert_rows, arrival_rows, stab_rows


def _plot_skill_by_lead(
    err_rows: list[dict[str, Any]],
    alert_rows: list[dict[str, Any]],
) -> None:
    colors = {
        "constant_velocity": (122, 134, 154),
        "persistence_steering": (217, 119, 6),
        "extrapolate_systems": (15, 118, 110),
        "seasonal_climate": (99, 102, 241),
    }
    labels = {
        "constant_velocity": "Const. vel.",
        "persistence_steering": "Persistence",
        "extrapolate_systems": "Extrap. sys.",
        "seasonal_climate": "Seasonal (abl.)",
    }
    W, H = 1620, 560
    img = Image.new("RGB", (W, H), "white")
    draw = ImageDraw.Draw(img)
    f_title = _font(22)
    f_sub = _font(16)
    f_lbl = _font(13)
    f_sm = _font(12)
    draw.text((28, 14), "Stage 3D-1 · Five-day forecast skill (calibrated y0–2, evaluated y3–19)", font=f_title, fill=INK)

    leads = list(fc.LEADS_H)

    def draw_dashed(p1: tuple[float, float], p2: tuple[float, float], color: tuple[int, int, int], width: int = 2, dash: int = 7) -> None:
        x1, y1 = p1
        x2, y2 = p2
        dist = float(np.hypot(x2 - x1, y2 - y1))
        if dist < 1e-3:
            return
        n = max(1, int(dist / (dash * 1.8)))
        for i in range(n):
            t0 = i / n
            t1 = min(1.0, (i + 0.55) / n)
            draw.line((x1 + (x2 - x1) * t0, y1 + (y2 - y1) * t0, x1 + (x2 - x1) * t1, y1 + (y2 - y1) * t1), fill=color, width=width)

    # Panel 1: Track error vs lead (solid=median, dashed=p90)
    px0, py0, pw, ph = 64, 96, 440, 350
    draw.text((px0, 62), "Track error vs lead (solid=med, dashed=p90)", font=f_sub, fill=INK)
    draw.rectangle((px0, py0, px0 + pw, py0 + ph), outline="#99a8ad", width=1)
    ymax = 22.0
    for yv in (0, 5, 10, 15, 20):
        yy = py0 + ph - (yv / ymax) * ph
        draw.line((px0, yy, px0 + pw, yy), fill="#e5ebec", width=1)
        draw.text((px0 - 34, yy - 7), f"{yv}°", font=f_sm, fill=INK)
    for L in leads:
        xx = px0 + (L / 120.0) * pw
        draw.line((xx, py0, xx, py0 + ph), fill="#eef2f3", width=1)
        draw.text((xx - 12, py0 + ph + 8), f"{L}h", font=f_sm, fill=INK)
    draw.text((px0 + pw // 2 - 48, py0 + ph + 28), "Lead time (hours)", font=f_lbl, fill=INK)

    for m in fc.METHODS:
        sub = [r for r in err_rows if r["method"] == m]
        med_pts = [(px0 + (r["lead_h"] / 120.0) * pw, py0 + ph - (r["median_err_deg"] / ymax) * ph) for r in sub]
        p90_pts = [(px0 + (r["lead_h"] / 120.0) * pw, py0 + ph - (min(ymax, r["p90_err_deg"]) / ymax) * ph) for r in sub]
        for a_p, b_p in zip(p90_pts, p90_pts[1:]):
            draw_dashed(a_p, b_p, colors[m], width=2, dash=6)
        draw.line(med_pts, fill=colors[m], width=3)
        for xx, yy in med_pts:
            draw.ellipse((xx - 4, yy - 4, xx + 4, yy + 4), fill=colors[m])
    # Legend inside panel 1
    ly = py0 + 10
    for m in fc.METHODS:
        draw.line((px0 + 12, ly + 7, px0 + 34, ly + 7), fill=colors[m], width=3)
        draw.text((px0 + 40, ly), labels[m], font=f_sm, fill=INK)
        ly += 19

    # Panel 2: Cone coverage on held-out years 3–19
    qx0, qy0, qw, qh = 590, 96, 440, 350
    draw.text((qx0, 62), "Cone coverage on held-out years 3–19", font=f_sub, fill=INK)
    draw.rectangle((qx0, qy0, qx0 + qw, qy0 + qh), outline="#99a8ad", width=1)
    y0c, y1c = 55.0, 98.0
    for yv in (60, 67, 75, 85, 90, 95):
        yy = qy0 + qh - ((yv - y0c) / (y1c - y0c)) * qh
        if yv in (67, 90):
            draw_dashed((qx0, yy), (qx0 + qw, yy), (80, 90, 95), width=1, dash=6)
        else:
            draw.line((qx0, yy, qx0 + qw, yy), fill="#e5ebec", width=1)
        draw.text((qx0 - 38, yy - 7), f"{yv}%", font=f_sm, fill=INK)
    for L in leads:
        xx = qx0 + (L / 120.0) * qw
        draw.line((xx, qy0, xx, qy0 + qh), fill="#eef2f3", width=1)
        draw.text((xx - 12, qy0 + qh + 8), f"{L}h", font=f_sm, fill=INK)
    draw.text((qx0 + qw // 2 - 48, qy0 + qh + 28), "Lead time (hours)", font=f_lbl, fill=INK)
    for m in fc.METHODS:
        sub = [r for r in err_rows if r["method"] == m]
        c67_pts = [(qx0 + (r["lead_h"] / 120.0) * qw, qy0 + qh - ((r["cov67_pct"] - y0c) / (y1c - y0c)) * qh) for r in sub]
        c90_pts = [(qx0 + (r["lead_h"] / 120.0) * qw, qy0 + qh - ((r["cov90_pct"] - y0c) / (y1c - y0c)) * qh) for r in sub]
        draw.line(c67_pts, fill=colors[m], width=3)
        for a_p, b_p in zip(c90_pts, c90_pts[1:]):
            draw_dashed(a_p, b_p, colors[m], width=2, dash=4)
        for xx, yy in c67_pts:
            draw.ellipse((xx - 3, yy - 3, xx + 3, yy + 3), fill=colors[m])
    draw.text((qx0 + 12, qy0 + 10), "Dashed: 90% cone   Solid: 67% cone", font=f_sm, fill=INK)

    # Panel 3: Deterministic r_outer colony alerts (POD / FAR / CSI)
    rx0, ry0, rw, rh = 1116, 96, 460, 350
    draw.text((rx0, 62), "Colony alerts (deterministic r_outer)", font=f_sub, fill=INK)
    draw.rectangle((rx0, ry0, rx0 + rw, ry0 + rh), outline="#99a8ad", width=1)
    for yv in (0.0, 0.25, 0.5, 0.75, 1.0):
        yy = ry0 + rh - yv * rh
        draw.line((rx0, yy, rx0 + rw, yy), fill="#e5ebec", width=1)
        draw.text((rx0 - 38, yy - 7), f"{yv:.2f}", font=f_sm, fill=INK)

    bar_cols = [("pod", (15, 118, 110), "POD (hit)"), ("far", (220, 38, 38), "FAR (false)"), ("csi", (37, 99, 235), "CSI (skill)")]
    group_w = rw / len(fc.METHODS)
    bw = 26
    for i, m in enumerate(fc.METHODS):
        r = next(row for row in alert_rows if row["method"] == m and row["mode"] == "deterministic_r_outer")
        cx = rx0 + (i + 0.5) * group_w
        for bi, (key, col, _lbl) in enumerate(bar_cols):
            val = float(r[key])
            bx0 = cx + (bi - 1.5) * (bw + 2)
            by0 = ry0 + rh - val * rh
            draw.rectangle((bx0, by0, bx0 + bw, ry0 + rh), fill=col)
            draw.text((bx0 + 1, by0 - 15), f"{val:.2f}", font=f_sm, fill=INK)
        draw.text((cx - 38, ry0 + rh + 10), labels[m], font=f_sm, fill=INK)
    lx = rx0 + 16
    for _, col, lbl in bar_cols:
        draw.rectangle((lx, ry0 + rh + 38, lx + 14, ry0 + rh + 50), fill=col)
        draw.text((lx + 20, ry0 + rh + 36), lbl, font=f_sm, fill=INK)
        lx += 126

    img.save(fc.DOC / "skill_by_lead.png")


def _plot_example_issues(
    actual_paths: dict[str, list[dict[str, Any]]],
    meta: dict[str, dict[str, Any]],
    extrap_issues: dict[tuple[str, int], list[dict[str, Any]]],
    r67_deg: dict[str, float],
) -> None:
    env = b.environment()
    land = env.grid.land_frac
    eval_sids = sorted(sid for sid in actual_paths if EVAL_YEARS[0] <= meta[sid]["birth_year"] <= EVAL_YEARS[1] and len(actual_paths[sid]) >= 14)

    hit_sid = recurve_sid = short_sid = sharp_sid = None
    best_turn = -1.0
    for sid in eval_sids:
        p = actual_paths[sid]
        if hit_sid is None and len(p) >= 20:
            for _, clon, clat in fc.COLONIES:
                if any(fc.great_circle_deg(r["lon"], r["lat"], clon, clat) <= r["r_outer"] * 0.5 for r in p):
                    hit_sid = (sid, clon, clat)
                    break
        if recurve_sid is None and len(p) >= 26 and any(r["u"] < -2 for r in p[:10]) and any(r["u"] > 3 for r in p[12:]):
            if max(abs(r["lat"]) for r in p) >= 28.0:
                recurve_sid = sid
        if short_sid is None and 14 <= len(p) <= 22 and any(r["land"] >= 0.5 for r in p[-4:]) and not meta[sid]["merged"]:
            short_sid = sid
        if len(p) >= 20 and sid not in {hit_sid[0] if hit_sid else None, recurve_sid, short_sid}:
            angs = []
            for a_r, b_r in zip(p, p[1:]):
                hd = _heading_deg(a_r["lon"], a_r["lat"], b_r["lon"], b_r["lat"])
                if hd is not None:
                    angs.append(hd)
            if len(angs) >= 5:
                mx = max(_ang_diff(h1, h2) for h1, h2 in zip(angs, angs[1:]))
                if mx > best_turn:
                    best_turn = mx
                    sharp_sid = sid

    picks = []
    if hit_sid:
        picks.append((f"Colony hit · {hit_sid[0][:8]}", hit_sid[0], (hit_sid[1], hit_sid[2])))
    if recurve_sid:
        picks.append((f"Recurvature · {recurve_sid[:8]}", recurve_sid, None))
    if short_sid:
        picks.append((f"Landfall decay · {short_sid[:8]}", short_sid, None))
    if sharp_sid:
        picks.append((f"Sharp turn ({best_turn:.0f}°) · {sharp_sid[:8]}", sharp_sid, None))
    picks = picks[:4]

    pw, ph = 620, 420
    pad_x, pad_y = 32, 46
    W = 2 * pw + 3 * pad_x
    H = 2 * ph + 2 * pad_y + 105
    img = Image.new("RGB", (W, H), "white")
    draw = ImageDraw.Draw(img)
    draw.text((pad_x, 14), "Stage 3D-1 · Successive 12 h forecasts (extrapolate_systems, dotted=48/96 h R67 cone on first issue)", font=_font(21), fill=INK)
    draw.text((pad_x, 44), "Black: actual track (square=birth)   Coloured: successive 12 h issues (older→newer: blue→teal→amber→red)   Star: colony", font=_font(14), fill=INK)
    ramp = [(37, 99, 235), (15, 118, 110), (22, 163, 74), (202, 138, 4), (234, 88, 12), (220, 38, 38), (153, 27, 27)]

    for idx_p, (title, sid, col_pt) in enumerate(picks):
        gx, gy = idx_p % 2, idx_p // 2
        x0 = pad_x + gx * (pw + pad_x)
        y0 = 86 + gy * (ph + pad_y)
        draw.text((x0, y0 - 24), title, font=_font(17), fill=INK)

        p = actual_paths[sid]
        lon0 = p[0]["lon"]
        def unw(x: float) -> float:
            return lon0 + ((x - lon0 + 180.0) % 360.0 - 180.0)

        iss_keys = sorted(k for k in extrap_issues if k[0] == sid)
        if len(iss_keys) > 7:
            sel = np.linspace(0, len(iss_keys) - 1, 7, dtype=int)
            iss_keys = [iss_keys[i] for i in sel]

        all_x = [unw(r["lon"]) for r in p]
        all_y = [r["lat"] for r in p]
        for k in iss_keys:
            for fr in extrap_issues[k]:
                all_x.append(unw(fr["lon"]))
                all_y.append(fr["lat"])
        xmin, xmax = min(all_x) - 4.0, max(all_x) + 4.0
        ymin, ymax = max(-70.0, min(all_y) - 4.0), min(70.0, max(all_y) + 4.0)

        # Render zoomed background map using existing maps_3c.panel logic.
        plate = panel(land, [], (xmin, xmax, ymin, ymax), (pw, ph))
        pd = ImageDraw.Draw(plate)
        def to_px(lx: float, ly: float) -> tuple[float, float]:
            return (lx - xmin) / (xmax - xmin) * pw, (ymax - ly) / (ymax - ymin) * ph

        # Successive forecast issues
        for ii, k in enumerate(iss_keys):
            frows = extrap_issues[k]
            col = ramp[min(ii, len(ramp) - 1)]
            pts = [to_px(unw(fr["lon"]), fr["lat"]) for fr in frows]
            pd.line(pts, fill=col, width=2)
            px, py = pts[0]
            pd.ellipse((px - 3, py - 3, px + 3, py + 3), fill=col)
            if ii == 0:
                for L in (48, 96):
                    fr_l = next((q for q in frows if int(q["lead_h"]) == L), None)
                    if fr_l is not None:
                        rad = r67_deg[str(L)]
                        cx, cy = to_px(unw(fr_l["lon"]), fr_l["lat"])
                        rx = rad / (xmax - xmin) * pw
                        ry = rad / (ymax - ymin) * ph
                        for a_deg in range(0, 360, 14):
                            a1, a2 = np.radians(a_deg), np.radians(a_deg + 8)
                            pd.line((cx + rx * np.cos(a1), cy + ry * np.sin(a1), cx + rx * np.cos(a2), cy + ry * np.sin(a2)), fill=col, width=2)

        # Actual track
        apts = [to_px(unw(r["lon"]), r["lat"]) for r in p]
        pd.line(apts, fill=(20, 24, 28), width=4)
        bx, by = apts[0]
        pd.rectangle((bx - 5, by - 5, bx + 5, by + 5), fill=(20, 24, 28))
        if col_pt is not None:
            sx, sy = to_px(unw(col_pt[0]), col_pt[1])
            pd.ellipse((sx - 7, sy - 7, sx + 7, sy + 7), fill=(220, 38, 38), outline="white", width=2)
        pd.rectangle((0, 0, pw - 1, ph - 1), outline="#88989e", width=1)
        img.paste(plate, (x0, y0))
        draw.text((x0 + 4, y0 + ph + 4), f"{xmin:.0f}° to {xmax:.0f}°E,  {ymin:.0f}° to {ymax:.0f}°N", font=_font(12), fill=INK)

    img.save(fc.DOC / "example_issues.png")


def _write_csv(path: Path, rows: list[dict[str, Any]]) -> None:
    path.parent.mkdir(parents=True, exist_ok=True)
    with path.open("w", newline="") as g:
        w = csv.DictWriter(g, fieldnames=list(rows[0]), lineterminator="\n")
        w.writeheader()
        w.writerows(rows)


def main() -> None:
    fc.DOC.mkdir(parents=True, exist_ok=True)
    actual = _read_pkl(fc.OUT / "actual_y0_19.pkl")
    paths = actual["paths"]
    meta = actual["meta"]
    issues_by_method = {m: _read_pkl(fc.OUT / f"issues_{m}.pkl") for m in fc.METHODS}

    # 1. Calibrate on years 0–2 ONLY and freeze immediately.
    cal = _calibrate_y0_2(paths, meta, issues_by_method)
    (fc.DOC / "calibration_y0_2.json").write_text(json.dumps(cal, indent=2) + "\n")
    print("Froze years 0–2 uncertainty cones -> docs/atmosphere/3d1/calibration_y0_2.json", flush=True)

    # 2. Score held-out years 3–19.
    err_rows, _ = _score_errors_by_lead(paths, meta, issues_by_method, cal)
    lf_rows = _score_landfall_dissipation(paths, meta, issues_by_method)
    alert_rows, arr_rows, stab_rows = _score_colony_alerts_and_stability(paths, meta, issues_by_method, cal)
    outlook_rows = fc.compute_landing_outlook(paths, meta, EVAL_YEARS, fc.COLONIES)

    _write_csv(fc.DOC / "errors_by_lead.csv", err_rows)
    _write_csv(fc.DOC / "landfall_dissipation.csv", lf_rows)
    _write_csv(fc.DOC / "colony_alerts.csv", alert_rows)
    _write_csv(fc.DOC / "arrival_error_by_lead.csv", arr_rows)
    _write_csv(fc.DOC / "issue_stability.csv", stab_rows)
    _write_csv(fc.DOC / "landing_outlook.csv", outlook_rows)

    _plot_skill_by_lead(err_rows, alert_rows)
    _plot_example_issues(paths, meta, issues_by_method["extrapolate_systems"], cal["extrapolate_systems"]["r67_deg"])
    print("Saved CSVs and PNGs -> docs/atmosphere/3d1/", flush=True)


if __name__ == "__main__":
    main()
