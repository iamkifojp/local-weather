# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 2A runner: --audit, --check, and single pre-registered scoring pass."""
from __future__ import annotations

import csv
import json
import math
from pathlib import Path
import subprocess
import sys
import time
from typing import Any

import numpy as np

from . import audit_2a, render_2a, run_1e as e, run_1u as r1u, sites_2a
from . import systems_2a as s2
from .run_1m import _write_csv

DEV = tuple(Path(x) for x in r1u.DEV)
OUT = Path(".local/atmosphere/2a")
PRE_DIR = OUT / "pre_registration"

# Registered moderate-pacing exit bands (35-60 deg abs latitude)
DUR_BAND_H = (12.0, 24.0)
INT_BAND_H = (72.0, 120.0)
TROPICAL_RATE_MAX_RATIO = 0.25
PAIRED_INTERP_TOL_H = 1.0
REPLAY_TOL_FLOAT = 1e-6
SCORE_START_H = 0.0
SCORE_END_H = 3.0 * s2.HOURS_PER_YEAR  # 3 full years (4320 h)


def _load_bg(path: Path) -> tuple[Any, s2.BackgroundAtmosphere, float]:
    t0 = time.perf_counter()
    world, grid, _ = e.load_world(path)
    base = e.frozen(grid)
    states = {k: r1u.up.apply(grid, base[k], r1u.up.OPTIONS["FZ"]) for k in e.DAYS}
    bg = s2.BackgroundAtmosphere(world.seed, grid, states)
    return world, bg, time.perf_counter() - t0


def _run_check() -> None:
    """Structural, determinism, world-switch, shuffled-tile, and wrap checks (no 3-yr scoring)."""
    print("Running Stage 2A structural & replay checks...", flush=True)
    w0, bg0, dt0 = _load_bg(DEV[0])
    _, bg1, _ = _load_bg(DEV[1])
    t0, t1 = 360.0, 1560.0  # [15, 65) includes year boundary
    mode = s2.TRANSPORT_MODES["blend_bounded"]

    # 1. Cold rebuild exact equality
    sys_a = s2.generate_systems(bg0, t0, t1, mode)
    sys_b = s2.generate_systems(bg0, t0, t1, mode)
    assert [s.system_id for s in sys_a] == [s.system_id for s in sys_b]
    for sa, sb in zip(sys_a, sys_b):
        assert np.array_equal(sa.lon_deg, sb.lon_deg)
        assert np.array_equal(sa.lat_deg, sb.lat_deg)
        assert np.array_equal(sa.amp, sb.amp)

    # 2. World switch and back
    _ = s2.generate_systems(bg1, t0, t1, mode)
    sys_c = s2.generate_systems(bg0, t0, t1, mode)
    assert [s.system_id for s in sys_a] == [s.system_id for s in sys_c]
    assert all(np.array_equal(sa.lon_deg, sc.lon_deg) for sa, sc in zip(sys_a, sys_c))

    # 3. Shuffled tile order invariance
    order = np.random.default_rng(7).permutation(w0.tile_count)
    w_shuf = e.reorder(w0, order)
    g_shuf = e.p.prepare_grid(w_shuf, e.CFG)
    base_s = e.frozen(g_shuf)
    st_s = {k: r1u.up.apply(g_shuf, base_s[k], r1u.up.OPTIONS["FZ"]) for k in e.DAYS}
    bg_s = s2.BackgroundAtmosphere(w_shuf.seed, g_shuf, st_s)
    sys_s = s2.generate_systems(bg_s, t0, t1, mode)
    assert [s.system_id for s in sys_a] == [s.system_id for s in sys_s], "Shuffled tile order changed birth IDs"
    max_pos_diff = max(float(np.max(np.abs(sa.xyz - ss.xyz))) for sa, ss in zip(sys_a, sys_s))
    assert max_pos_diff <= REPLAY_TOL_FLOAT, f"Shuffled position diff {max_pos_diff} > {REPLAY_TOL_FLOAT}"

    # Cover a known dual-front crossing as well as the calendar seam.
    coast = next(site for site in json.loads((PRE_DIR / "locked_sites.json").read_text())["sites"]
                 if site["world_id"] == "11-dev" and site["category"] == "coast")
    lon, lat = coast["lon_deg"], coast["lat_deg"]
    hours = np.arange(t0, t1)
    reference, skipped = s2.derive_site_crossings(sys_a, lon, lat, t0, t1)
    assert not skipped and any(c.warm_front_hour and c.cold_front_hour for c in reference)
    rows = s2.evaluate_site_series(bg0, sys_a, lon, lat, hours)
    max_p_diff = max_w_diff = max_hour_diff = 0.
    for bg, systems, tol in ((bg0, sys_b, 0.), (bg0, sys_c, 0.), (bg_s, sys_s, REPLAY_TOL_FLOAT)):
        events, skipped = s2.derive_site_crossings(systems, lon, lat, t0, t1)
        assert not skipped and len(events) == len(reference)
        for a, b in zip(reference, events):
            assert (a.system_id, a.front_id) == (b.system_id, b.front_id)
            for key in ("crossing_hour", "warm_front_hour", "cold_front_hour", "approach_hour", "clearing_hour"):
                x, y = getattr(a, key), getattr(b, key)
                if x is None or y is None:
                    assert x is y
                else:
                    assert abs(x-y) <= tol
                    max_hour_diff = max(max_hour_diff, abs(x-y))
        replay = s2.evaluate_site_series(bg, systems, lon, lat, hours)
        assert len(rows) == len(replay) == len(hours)
        for row, other in zip(rows, replay):
            for key, value in row.items():
                if isinstance(value, float):
                    assert abs(value - other[key]) <= tol, key
                else:
                    assert value == other[key], key
            max_p_diff = max(max_p_diff, abs(row["total_p_sfc"] - other["total_p_sfc"]))
            max_w_diff = max(max_w_diff, abs(row["total_sfc_u"] - other["total_sfc_u"]))
    print(f"blend_bounded: {len(reference)} events, max hour difference {max_hour_diff:.3g}")

    # 5. Year-end continuity check (hour 1439 -> 1440 background jump)
    b0 = bg0.sample_point(1439.0, 10.0, 45.0)
    b1 = bg0.sample_point(1440.0, 10.0, 45.0)
    assert abs(b1["p_sfc"] - b0["p_sfc"]) < 0.05
    assert abs(b1["u_low"] - b0["u_low"]) < 0.05

    print(
        f"CHECK PASSED: prep={dt0:.2f}s, systems={len(sys_a)}, "
        f"shuf_xyz={max_pos_diff:.2e}, shuf_p={max_p_diff:.2e}, shuf_u={max_w_diff:.2e}, "
        f"year_wrap_dp={abs(b1['p_sfc']-b0['p_sfc']):.4f} hPa"
    )


def _score_arm(
    world_label: str,
    bg: s2.BackgroundAtmosphere,
    mode: s2.TransportMode,
    births: list[dict[str, Any]],
    eq_sample: list[dict[str, float]],
    coast: dict[str, Any],
    interior: dict[str, Any],
) -> tuple[dict[str, Any], list[s2.MovingSystem], dict[str, Any] | None, int]:
    t0 = time.perf_counter()
    systems = s2.generate_systems(bg, SCORE_START_H, SCORE_END_H, mode, births_cache=births)
    t_gen = time.perf_counter() - t0

    # Track diagnostics
    total_pts = sum(s.hours.shape[0] for s in systems)
    stalled_pts = sum(int(s.stalled.sum()) for s in systems)
    capped_pts = sum(int(s.capped.sum()) for s in systems)
    nonfinite = any(
        not (np.all(np.isfinite(s.xyz)) and np.all(np.isfinite(s.amp)) and np.all(np.isfinite(s.motion_speed)))
        for s in systems
    )

    t_sc = time.perf_counter()
    mid_rates: list[float] = []
    mid_durs: list[float] = []
    mid_ints: list[float] = []
    mid_few_events = 0
    trop_rates: list[float] = []
    skipped_total = 0

    for pt in eq_sample:
        lat = pt["lat_deg"]
        lon = pt["lon_deg"]
        is_mid = 35.0 <= abs(lat) <= 60.0
        is_trop = abs(lat) <= 15.0
        if not (is_mid or is_trop):
            continue
        crs, sk = s2.derive_site_crossings(systems, lon, lat, SCORE_START_H, SCORE_END_H)
        skipped_total += sk
        rate_yr = len(crs) / 3.0
        if is_mid:
            mid_rates.append(rate_yr)
            mid_durs.extend(r.duration_h for r in crs)
            if len(crs) >= 2:
                times = [r.crossing_hour for r in crs]
                mid_ints.extend(times[i + 1] - times[i] for i in range(len(times) - 1))
            else:
                mid_few_events += 1
        elif is_trop:
            trop_rates.append(rate_yr)

    # Paired crossing check on locked (coast, interior)
    crs_c, _ = s2.derive_site_crossings(systems, coast["lon_deg"], coast["lat_deg"], SCORE_START_H, SCORE_END_H)
    crs_i, _ = s2.derive_site_crossings(systems, interior["lon_deg"], interior["lat_deg"], SCORE_START_H, SCORE_END_H)
    map_c = {r.system_id: r for r in crs_c}
    map_i = {r.system_id: r for r in crs_i}
    sys_by_id = {s.system_id: s for s in systems}
    shared_ids = sorted(set(map_c.keys()) & set(map_i.keys()), key=lambda sid: map_c[sid].crossing_hour)
    paired_info: dict[str, Any] | None = None
    paired_pass = False
    shared_frontal_pairs = 0
    for sid in shared_ids:
        rc, ri = map_c[sid], map_i[sid]
        if ri.crossing_hour > rc.crossing_hour:
            sy = sys_by_id[sid]
            ic = s2.independent_front_crossing_hour(sy, coast["lon_deg"], coast["lat_deg"], rc.front_kind)
            ii = s2.independent_front_crossing_hour(sy, interior["lon_deg"], interior["lat_deg"], ri.front_kind)
            ec = abs(rc.crossing_hour - ic)
            ei = abs(ri.crossing_hour - ii)
            ok = (ec <= PAIRED_INTERP_TOL_H) and (ei <= PAIRED_INTERP_TOL_H)
            is_frontal_pair = (
                sy.kind == "low"
                and rc.front_kind is not None
                and ri.front_kind is not None
            )
            if is_frontal_pair and ok:
                shared_frontal_pairs += 1
            cand = dict(
                system=sy,
                cr_coast=rc,
                cr_int=ri,
                indep_coast_h=ic,
                indep_int_h=ii,
                err_coast_h=ec,
                err_int_h=ei,
                lag_h=ri.crossing_hour - rc.crossing_hour,
                is_frontal_pair=is_frontal_pair,
                passed=ok,
            )
            if paired_info is None:
                paired_info = cand
                paired_pass = ok
            elif ok and is_frontal_pair and not (paired_info["passed"] and paired_info["is_frontal_pair"]):
                paired_info = cand
                paired_pass = ok
            elif ok and not paired_pass:
                paired_info = cand
                paired_pass = ok

    dt_sc = time.perf_counter() - t_sc
    mid_rate_mean = float(np.mean(mid_rates)) if mid_rates else 0.0
    trop_rate_mean = float(np.mean(trop_rates)) if trop_rates else 0.0
    rate_ratio = (trop_rate_mean / mid_rate_mean) if mid_rate_mean > 0 else float("inf")
    med_dur = float(np.median(mid_durs)) if mid_durs else float("nan")
    med_int = float(np.median(mid_ints)) if mid_ints else float("nan")

    checks = dict(
        mid_duration_12_24h=bool(math.isfinite(med_dur) and DUR_BAND_H[0] <= med_dur <= DUR_BAND_H[1]),
        mid_interval_72_120h=bool(math.isfinite(med_int) and INT_BAND_H[0] <= med_int <= INT_BAND_H[1]),
        tropical_rate_le_0p25=bool(rate_ratio <= TROPICAL_RATE_MAX_RATIO),
        paired_shared_crossing=bool(paired_pass),
        finite_and_seams=not nonfinite,
    )
    row = dict(
        world=world_label,
        transport=mode.name,
        systems_3yr=len(systems),
        mid_sites=len(mid_rates),
        mid_few_event_sites=mid_few_events,
        mid_crossings_3yr=len(mid_durs),
        mid_rate_per_yr=mid_rate_mean,
        mid_dur_median_h=med_dur,
        mid_int_median_h=med_int,
        trop_sites=len(trop_rates),
        trop_rate_per_yr=trop_rate_mean,
        trop_to_mid_ratio=rate_ratio,
        stalled_pct=100.0 * stalled_pts / max(1, total_pts),
        capped_pct=100.0 * capped_pts / max(1, total_pts),
        skipped_boundaries=skipped_total,
        shared_pairs_found=len(shared_ids),
        shared_frontal_pairs_found=shared_frontal_pairs,
        paired_system_id=paired_info["system"].system_id if paired_info else "",
        paired_front_coast=paired_info["cr_coast"].front_kind if paired_info else "",
        paired_front_int=paired_info["cr_int"].front_kind if paired_info else "",
        paired_wf_coast_h=paired_info["cr_coast"].warm_front_hour if paired_info else None,
        paired_cf_coast_h=paired_info["cr_coast"].cold_front_hour if paired_info else None,
        paired_wf_int_h=paired_info["cr_int"].warm_front_hour if paired_info else None,
        paired_cf_int_h=paired_info["cr_int"].cold_front_hour if paired_info else None,
        paired_lag_h=paired_info["lag_h"] if paired_info else None,
        paired_err_coast_h=paired_info["err_coast_h"] if paired_info else None,
        paired_err_int_h=paired_info["err_int_h"] if paired_info else None,
        gen_s=t_gen,
        score_s=dt_sc,
        passed_all=all(checks.values()),
        **checks,
    )
    return row, systems, paired_info, skipped_total


def _score_main(out_dir: Path | None = None) -> None:
    out_dir = out_dir or OUT
    if (out_dir / "results.json").exists():
        raise FileExistsError(f"{out_dir / 'results.json'} already exists; refusing to overwrite a scored run.")
    sites_path = PRE_DIR / "locked_sites.json"
    if not sites_path.exists():
        raise FileNotFoundError("Missing locked_sites.json; run --audit and commit pre-registration first.")
    out_dir.mkdir(parents=True, exist_ok=True)
    locked = json.loads(sites_path.read_text(encoding="utf-8"))
    eq_sample = locked["equal_area_sample"]
    all_sites = locked["sites"]

    rows: list[dict[str, Any]] = []
    arm_data: dict[tuple[str, str], tuple[Any, list[s2.MovingSystem], dict[str, Any] | None]] = {}
    timings: dict[str, Any] = {}

    for path in DEV:
        label = path.stem.removeprefix("full-local-weather-")
        world, bg, dt_prep = _load_bg(path)
        births = s2.generate_births(bg, SCORE_START_H, SCORE_END_H)
        w_prim = {s["category"]: s for s in all_sites if s["world_id"] == label and s["role"] == "primary"}
        coast, interior = w_prim["coast"], w_prim["interior"]
        timings[label] = {"prep_s": round(dt_prep, 3), "births_3yr": len(births)}
        print(f"=== {label}: prep={dt_prep:.2f}s, fixed births={len(births)} ===", flush=True)

        for mname in ("850_alone", "blend_bounded", "250_diag"):
            mode = s2.TRANSPORT_MODES[mname]
            row, systems, paired, _ = _score_arm(label, bg, mode, births, eq_sample, coast, interior)
            rows.append(row)
            arm_data[(label, mname)] = (bg, systems, paired)
            print(
                f"  {mname:14s} | mid_rate={row['mid_rate_per_yr']:5.2f}/yr dur={row['mid_dur_median_h']:5.1f}h "
                f"int={row['mid_int_median_h']:5.1f}h | tr/mid={row['trop_to_mid_ratio']:.3f} | "
                f"stall={row['stalled_pct']:4.1f}% cap={row['capped_pct']:4.1f}% skip={row['skipped_boundaries']} | "
                f"pair_lag={row['paired_lag_h']} | PASS={row['passed_all']}",
                flush=True,
            )

    # Selection rule: prefer 850_alone if passes on all 3 worlds, else blend_bounded if passes on all 3
    def _all_pass(name: str) -> bool:
        return all(r["passed_all"] for r in rows if r["transport"] == name)

    if _all_pass("850_alone"):
        selected = "850_alone"
    elif _all_pass("blend_bounded"):
        selected = "blend_bounded"
    else:
        selected = None

    # Render strips & paired tracks for selected arm (or 850_alone as diagnostic if none passed)
    render_arm = selected or "850_alone"
    strip_rows: list[dict[str, Any]] = []
    crossing_rows: list[dict[str, Any]] = []
    strip_dir = out_dir / "strips"
    track_dir = out_dir / "tracks"

    h_fixed = np.arange(360.0, 600.0, dtype=np.float64)     # Year 1 days [15, 25)
    h_wrap = np.arange(1320.0, 1560.0, dtype=np.float64)    # Year boundary days [55, 65)

    for path in DEV:
        label = path.stem.removeprefix("full-local-weather-")
        bg, systems, paired = arm_data[(label, render_arm)]
        primaries = [s for s in all_sites if s["world_id"] == label and s["role"] == "primary"]
        for site in primaries:
            crs_all, _ = s2.derive_site_crossings(systems, site["lon_deg"], site["lat_deg"], SCORE_START_H, SCORE_END_H)
            for cr in crs_all:
                crossing_rows.append(
                    dict(
                        world=label,
                        category=site["category"],
                        tile_id=site["tile_id"],
                        system_id=cr.system_id,
                        system_kind=cr.system_kind,
                        front_id=cr.front_id or "",
                        front_kind=cr.front_kind or "",
                        approach_hour=round(cr.approach_hour, 2),
                        crossing_hour=round(cr.crossing_hour, 2),
                        clearing_hour=round(cr.clearing_hour, 2),
                        duration_h=round(cr.duration_h, 2),
                        peak_dp_hpa=round(cr.peak_dp_hpa, 2),
                        max_lift=round(cr.max_lift, 3),
                        air_contrast_jump_c=round(cr.air_contrast_jump_c, 2),
                        min_dist_deg=round(cr.min_dist_deg, 2),
                        skipped_boundary=cr.skipped_boundary,
                        warm_front_hour=round(cr.warm_front_hour, 2) if cr.warm_front_hour is not None else None,
                        cold_front_hour=round(cr.cold_front_hour, 2) if cr.cold_front_hour is not None else None,
                    )
                )

            t_q = time.perf_counter()
            ser_15 = s2.evaluate_site_series(bg, systems, site["lon_deg"], site["lat_deg"], h_fixed)
            q_ms = (time.perf_counter() - t_q) * 1000.0
            timings[label][f"query_10d_ms_{site['category']}"] = round(q_ms, 2)
            render_2a.render_site_strip(
                site, ser_15, crs_all, "Year 1 days [15, 25)",
                strip_dir / f"{label}_{site['category']}_d15_25.png", render_arm
            )

            in_15 = [cr for cr in crs_all if cr.clearing_hour >= 360.0 and cr.approach_hour <= 600.0]
            if not in_15 and crs_all:
                cr0 = crs_all[0]
                s0 = max(0.0, math.floor((cr0.crossing_hour - 120.0) / 24.0) * 24.0)
                h_sup = np.arange(s0, s0 + 240.0, dtype=np.float64)
                ser_sup = s2.evaluate_site_series(bg, systems, site["lon_deg"], site["lat_deg"], h_sup)
                render_2a.render_site_strip(
                    site, ser_sup, crs_all, f"SUPPLEMENT (first event) days [{s0/24:.0f}, {(s0+240)/24:.0f})",
                    strip_dir / f"{label}_{site['category']}_supplement.png", render_arm
                )

            ser_55 = s2.evaluate_site_series(bg, systems, site["lon_deg"], site["lat_deg"], h_wrap)
            if site["category"] == "coast":
                render_2a.render_site_strip(
                    site, ser_55, crs_all, "Year-boundary days [55, 65)",
                    strip_dir / f"{label}_{site['category']}_d55_65.png", render_arm
                )
            strip_rows.append(
                dict(
                    world=label,
                    category=site["category"],
                    tile_id=site["tile_id"],
                    fixed_d15_25_crossings=len(in_15),
                    wrap_d55_65_crossings=sum(1 for cr in crs_all if cr.clearing_hour >= 1320.0 and cr.approach_hour <= 1560.0),
                    total_3yr_crossings=len(crs_all),
                    query_10d_ms=round(q_ms, 2),
                )
            )

        if paired is not None:
            w_prim = {s["category"]: s for s in primaries}
            render_2a.render_paired_track(
                label, bg.grid, w_prim["coast"], w_prim["interior"],
                paired["system"], paired["cr_coast"], paired["cr_int"],
                paired["indep_coast_h"], paired["indep_int_h"],
                track_dir / f"{label}_paired_track.png", render_arm,
            )

    _write_csv(out_dir / "transport_comparison.csv", rows)
    _write_csv(out_dir / "primary_site_crossings.csv", crossing_rows)
    _write_csv(out_dir / "strip_summary.csv", strip_rows)

    results = dict(
        round=out_dir.name if out_dir != OUT else "pass1",
        selected_transport=selected,
        rendered_transport=render_arm,
        p_birth_base=s2.P_BIRTH_BASE,
        wf_ray_angle_deg=s2.WF_RAY_ANGLE_DEG,
        wf_normal_angle_deg=s2.WF_NORMAL_ANGLE_DEG,
        cf_ray_angle_deg=s2.CF_RAY_ANGLE_DEG,
        cf_normal_angle_deg=s2.CF_NORMAL_ANGLE_DEG,
        limits=dict(
            dur_band_h=list(DUR_BAND_H),
            int_band_h=list(INT_BAND_H),
            tropical_rate_max_ratio=TROPICAL_RATE_MAX_RATIO,
            paired_interp_tol_h=PAIRED_INTERP_TOL_H,
        ),
        timings=timings,
        transport_rows=rows,
        strip_summary=strip_rows,
    )
    (out_dir / "results.json").write_text(json.dumps(results, indent=2) + "\n", encoding="utf-8")

    here = Path(__file__).parent
    cmd_str = "python3 -B -m tools.atmosphere.run_2a" + (f" --round {out_dir.name}" if out_dir != OUT else "")
    manifest = dict(
        command=cmd_str,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        code={
            q.name: e.p.compute_sha256(q)
            for q in sorted(here.glob("*_2a.py"))
        },
        inputs={str(q): e.p.compute_sha256(q) for q in DEV},
        pre_registration={
            str(q.relative_to(OUT)): e.p.compute_sha256(q)
            for q in sorted(PRE_DIR.glob("*")) if q.is_file()
        },
        outputs={
            str(q.relative_to(out_dir)): e.p.compute_sha256(q)
            for q in sorted(out_dir.rglob("*")) if q.is_file() and PRE_DIR not in q.parents
        },
    )
    (out_dir / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")
    print(f"DONE. selected_transport={selected!r}, rendered={render_arm!r}, out_dir={out_dir}")


def main() -> None:
    if "--audit" in sys.argv:
        summary = audit_2a.run_audit(PRE_DIR)
        sites = sites_2a.lock_all_sites(PRE_DIR)
        print(
            f"AUDIT COMPLETE: {sites['primary_count']} primary + {sites['control_count']} control sites locked; "
            f"missing={sites['missing_controls']}; NH 40-60N 850 shortfall={summary['nh_850_ocean_shortfall_pct']}; "
            f"250 PS ratio={summary['upper_250_planetsmith_ratio_world']:.3f}"
        )
    elif "--check" in sys.argv:
        _run_check()
    elif "--round" in sys.argv:
        rname = sys.argv[sys.argv.index("--round") + 1]
        _score_main(OUT / rname)
    else:
        _score_main()


if __name__ == "__main__":
    main()
