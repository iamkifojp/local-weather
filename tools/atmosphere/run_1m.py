# SPDX-License-Identifier: GPL-3.0-or-later
"""Score pre-registered Stage 1M monsoon candidates against Stage 1C protocol and pass marks.

Usage:
    python3 -m tools.atmosphere.run_1m
"""

from __future__ import annotations

import csv
from dataclasses import replace
import json
from pathlib import Path
import platform
import subprocess
from typing import Any

import numpy as np

from .contract import angular_diff_deg, vec_to_bearing_from
from .model import ModelConfig, evaluate_date, prepare_grid
from .monsoon import FOLLOW_UP, MonsoonConfig, annual_mean, apply_planetsmith_land_track, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256, planetsmith_prevailing_wind, read_planetsmith_tsv
from .readers.real_earth import read_real_earth
from .render_1m import render_1m_maps
from .run_1a import _belt_comparison, _guard_not_reserved, _seam_and_geometry_checks
from .run_1c import (
    HEIGHTS,
    HIGH_GROUND_M,
    REF,
    REGIONS as REGIONS_1C,
    SEASONS,
    check_reference,
    interpolate,
    load_reference,
    reference_fields,
    region_mask,
    score,
    season_mean,
    weighted_median,
)

OUT = Path(".local/atmosphere/1m-m5-m8")
PROTOCOL_COMMIT = "04d2e3f"
DEV_WORLDS = [
    ".local/11g-typhoon/full-local-weather-11-dev.tsv",
    ".local/11g-typhoon/full-local-weather-11-dev-earth30.tsv",
    ".local/11g-typhoon/full-local-weather-11-dev-earth40.tsv",
]
CHECK_REGIONS = {
    "West Africa": (-15, 10, 5, 15),
    "Northern Australia": (120, 145, -20, -10),
}
ALL_REGIONS = {**REGIONS_1C, "West Africa": CHECK_REGIONS["West Africa"]}
COMPLEXITY_ORDER = ("M7_ref", "M5_heat", "M6_cool", "M8_combo")


def _eval_earth(world, reference, cfg: ModelConfig, m_cfg: MonsoonConfig):
    w_eff = apply_planetsmith_land_track(world) if m_cfg.use_planetsmith_land_track else world
    grid = prepare_grid(w_eff, cfg)
    data, lat, lon, days = reference
    states_1b: dict[int, Any] = {}
    masks = {"observed_land": w_eff.is_land, "observed_ocean": w_eff.is_ocean,
             "observed_temperature": np.ones_like(w_eff.is_land, dtype=bool)}
    controls = {name: {} for name in masks}
    annual = {}
    if m_cfg.thermal_rule in ("heating", "cooling", "combined"):
        mean = interpolate(season_mean(data["t2m"], days, tuple(range(12))),
                           lat, lon, w_eff.lat_deg, w_eff.lon_deg)
        for name, mask in masks.items():
            year = replace(w_eff, winter_temp_c=np.where(mask, mean, w_eff.winter_temp_c),
                           summer_temp_c=np.where(mask, mean, w_eff.summer_temp_c))
            annual[name] = annual_mean(prepare_grid(year, cfg))
    for day in cfg.sample_days:
        d = int(day)
        states_1b[d] = evaluate_monsoon_date(grid, d, cfg, m_cfg)
        t = interpolate(season_mean(data["t2m"], days, SEASONS[d]), lat, lon, w_eff.lat_deg, w_eff.lon_deg)
        for name, mask in masks.items():
            observed = replace(
                w_eff,
                winter_temp_c=np.where(mask, t, w_eff.winter_temp_c),
                summer_temp_c=np.where(mask, t, w_eff.summer_temp_c),
            )
            controls[name][d] = evaluate_monsoon_date(
                prepare_grid(observed, cfg), d, cfg, m_cfg, annual=annual.get(name)
            )
    return grid, states_1b, controls


NW_INDIA = (65, 80, 24, 32)
ARABIAN = ALL_REGIONS["Arabian Sea"]


def _centre_distance_km(box1, box2):
    def centre(box):
        w, e, s, n = box
        return np.radians([(w + e) / 2, (s + n) / 2])

    x1, y1 = centre(box1)
    x2, y2 = centre(box2)
    h = np.sin((y2 - y1) / 2)**2 + np.cos(y1) * np.cos(y2) * np.sin((x2 - x1) / 2)**2
    return float(12742 * np.arcsin(np.sqrt(h)))


def _score_earth(grid, states_by_input: dict[str, dict[int, Any]], ref0, cfg: ModelConfig):
    lon2, lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat2))
    low_ground = grid.land_elev_m * grid.land_frac <= HIGH_GROUND_M
    everywhere = np.ones_like(low_ground)
    masks = {h: low_ground if h == "lower" else everywhere for h in HEIGHTS}
    boxes = {name: region_mask(lat2, lon2, box) for name, box in ALL_REGIONS.items()}

    def _anomaly(p):
        return p - np.average(p[low_ground], weights=area[low_ground])

    sea = boxes["Arabian Sea"] & low_ground
    inland = region_mask(lat2, lon2, NW_INDIA) & low_ground
    distance = _centre_distance_km(ARABIAN, NW_INDIA)

    def pressure_drop(field):
        return float(np.average(field[sea], weights=area[sea]) -
                     np.average(field[inland], weights=area[inland]))

    gradients = []
    region_rows: list[dict[str, Any]] = []
    pressure_rows: list[dict[str, Any]] = []
    centres: list[dict[str, Any]] = []
    ocean_turn: list[dict[str, Any]] = []
    scales: dict[str, float] = {}

    for input_kind, states in states_by_input.items():
        for height, (code, calm) in HEIGHTS.items():
            m = masks[height]
            for day in SEASONS:
                layer = getattr(states[day], height)
                ru, rv = (ref0[day][c + code] for c in "uv")
                for name, box in boxes.items():
                    region_rows.append(
                        {
                            "input": input_kind,
                            "region": name,
                            "height": height,
                            "day": day,
                            **score(layer.u, layer.v, ru, rv, box & m, area, calm, cfg.calm_threshold),
                        }
                    )
        for day in SEASONS:
            p = _anomaly(states[day].p_sfc_rel_hpa)
            r = _anomaly(ref0[day]["msl"])
            model_drop, ref_drop = pressure_drop(p), pressure_drop(r)
            gradients.append(dict(
                input=input_kind, day=day, distance_km=distance,
                model_drop_rel_hpa=model_drop, era5_drop_hpa=ref_drop,
                model_rel_hpa_per_1000km=model_drop * 1000 / distance,
                era5_hpa_per_1000km=ref_drop * 1000 / distance,
            ))
            w = area * low_ground
            corr = float(np.sum(w * p * r) / np.sqrt(np.sum(w * p * p) * np.sum(w * r * r)))
            pressure_rows.append(dict(input=input_kind, day=day, correlation=corr))

        if input_kind == "1b":
            for height, (code, _) in HEIGHTS.items():
                m, top, bottom = masks[height], 0.0, 0.0
                for day in SEASONS:
                    layer = getattr(states[day], height)
                    ru, rv = (ref0[day][c + code] for c in "uv")
                    top += float(np.sum((area * np.hypot(layer.u, layer.v) * np.hypot(ru, rv))[m]))
                    bottom += float(np.sum((area * (layer.u**2 + layer.v**2))[m]))
                scales[height] = top / bottom

            for name, box in {
                "Northwest India and Pakistan": NW_INDIA,
                "Siberia": (95, 125, 45, 58),
                "Aleutians": (165, -165, 45, 58),
            }.items():
                m = region_mask(lat2, lon2, box) & low_ground
                for day in (20, 50):
                    st = states[day]
                    centres.append(
                        dict(
                            place=name,
                            day=day,
                            era5_anomaly=float(np.average(_anomaly(ref0[day]["msl"])[m], weights=area[m])),
                            model_anomaly=float(np.average(_anomaly(st.p_sfc_rel_hpa)[m], weights=area[m])),
                            belt_part=float(np.average(st.p_belt_rel_hpa[m], weights=area[m])),
                            thermal_part=float(np.average(st.p_therm_rel_hpa[m], weights=area[m])),
                        )
                    )

            for south, north in ((5, 20), (35, 55)):
                band = (grid.ocean_frac > 0.9) & (np.abs(lat2) >= south) & (np.abs(lat2) < north)
                for day in (20, 50):
                    st = states[day]
                    m = band & (st.surface.speed >= cfg.calm_threshold) & (st.lower.speed >= cfg.calm_threshold)
                    turn = angular_diff_deg(
                        np.degrees(np.arctan2(st.surface.u, st.surface.v)),
                        np.degrees(np.arctan2(st.lower.u, st.lower.v)),
                    )
                    ocean_turn.append(
                        dict(latitude=[south, north], day=day, model_deg=weighted_median(turn[m], area[m]))
                    )

    return dict(
        regions=region_rows,
        gradients=gradients,
        pressure=pressure_rows,
        centres=centres,
        ocean_turning=ocean_turn,
        scale_ms_per_rel=scales,
    )


def _turn(lookup, inp, reg, h):
    a = lookup[inp, reg, h, 20]["model_from"]
    b = lookup[inp, reg, h, 50]["model_from"]
    return None if a is None or b is None else float(angular_diff_deg(a, b))


def _evaluate_marks(cand_scored, base_scored):
    lk = {(r["input"], r["region"], r["height"], r["day"]): r for r in cand_scored["regions"]}
    bl = {(r["input"], r["region"], r["height"], r["day"]): r for r in base_scored["regions"]}

    def _sa_metrics(inp):
        arab_sfc = lk[inp, "Arabian Sea", "surface", 20]["regional_error"]
        arab_low = lk[inp, "Arabian Sea", "lower", 20]["regional_error"]
        ind_sfc = lk[inp, "India and Bay of Bengal", "surface", 20]["regional_error"]
        ind_low = lk[inp, "India and Bay of Bengal", "lower", 20]["regional_error"]
        arab_turn = _turn(lk, inp, "Arabian Sea", "surface")
        ind_turn = _turn(lk, inp, "India and Bay of Bengal", "surface")
        passed = (
            all(x is not None and x <= 45.0 for x in (arab_sfc, arab_low, ind_sfc, ind_low))
            and all(x is not None and x >= 90.0 for x in (arab_turn, ind_turn))
        )
        return dict(
            passed=passed,
            arabian_jja_sfc=arab_sfc,
            arabian_jja_low=arab_low,
            arabian_sfc_turn=arab_turn,
            india_jja_sfc=ind_sfc,
            india_jja_low=ind_low,
            india_sfc_turn=ind_turn,
        )

    mark1_1b = _sa_metrics("1b")
    mark1_obs = _sa_metrics("observed_temperature")

    # Mark 2: non-regression on the 12 1C regions x 3 heights x 4 dates (1B inputs)
    violations: list[dict[str, Any]] = []
    worst_delta = {"surface": -999.0, "lower": -999.0, "upper": -999.0}
    for reg in REGIONS_1C:
        for h in HEIGHTS:
            for d in SEASONS:
                b = bl["1b", reg, h, d]
                c = lk["1b", reg, h, d]
                if b["label"] != "agrees":
                    continue
                delta = None if c["regional_error"] is None else float(c["regional_error"] - b["regional_error"])
                if delta is not None and delta > worst_delta[h]:
                    worst_delta[h] = delta
                if c["label"] != "agrees" or delta is None or delta > 10.0:
                    violations.append(
                        dict(
                            region=reg,
                            height=h,
                            day=d,
                            base_err=b["regional_error"],
                            cand_err=c["regional_error"],
                            cand_label=c["label"],
                            delta=delta,
                        )
                    )

    bp = {(r["input"], r["day"]): r["correlation"] for r in base_scored["pressure"]}
    cp = {(r["input"], r["day"]): r["correlation"] for r in cand_scored["pressure"]}
    p_deltas = {str(d): float(cp["1b", d] - bp["1b", d]) for d in SEASONS}
    min_p_delta = min(p_deltas.values())
    mark2_passed = (len(violations) == 0) and (min_p_delta >= -0.02)

    # Mark 3: check regions (reported only)
    def _check_reg(inp):
        wa_20 = lk[inp, "West Africa", "surface", 20]["regional_error"]
        wa_50 = lk[inp, "West Africa", "surface", 50]["regional_error"]
        wa_turn = _turn(lk, inp, "West Africa", "surface")
        wa_ok = (wa_20 is not None and wa_20 <= 45.0) and (wa_turn is not None and wa_turn >= 90.0)
        na_20 = lk[inp, "Northern Australia", "surface", 20]["regional_error"]
        na_50 = lk[inp, "Northern Australia", "surface", 50]["regional_error"]
        na_turn = _turn(lk, inp, "Northern Australia", "surface")
        na_ok = (na_50 is not None and na_50 <= 45.0) and (na_turn is not None and na_turn >= 90.0)
        return dict(
            west_africa=dict(d20_sfc=wa_20, d50_sfc=wa_50, sfc_turn=wa_turn, reversal_ok=wa_ok),
            northern_australia=dict(d20_sfc=na_20, d50_sfc=na_50, sfc_turn=na_turn, reversal_ok=na_ok),
            scope="general" if (wa_ok and na_ok) else "regional",
        )

    # Diagnostics (not tuned)
    trade_names = [r for r in REGIONS_1C if "trades" in r]
    upper_trade_opposes = sum(
        1 for reg in trade_names for d in SEASONS if lk["1b", reg, "upper", d]["label"] == "opposes"
    )
    japan = dict(
        sfc_d20=lk["1b", "Japan", "surface", 20]["regional_error"],
        sfc_d50=lk["1b", "Japan", "surface", 50]["regional_error"],
        sfc_turn=_turn(lk, "1b", "Japan", "surface"),
        low_d20=lk["1b", "Japan", "lower", 20]["regional_error"],
        low_d50=lk["1b", "Japan", "lower", 50]["regional_error"],
        upp_d20=lk["1b", "Japan", "upper", 20]["regional_error"],
        upp_d50=lk["1b", "Japan", "upper", 50]["regional_error"],
    )

    return dict(
        mark1_south_asia_1b=mark1_1b,
        mark1_south_asia_obs_temp=mark1_obs,
        isolated_controls={
            inp: dict(south_asia=_sa_metrics(inp), check_regions=_check_reg(inp))
            for inp in ("observed_land", "observed_ocean")
        },
        mark2_non_regression=dict(
            passed=mark2_passed,
            violations=violations,
            worst_delta_by_height=worst_delta,
            pressure_corr_deltas=p_deltas,
            min_pressure_corr_delta=min_p_delta,
        ),
        mark3_check_regions_1b=_check_reg("1b"),
        mark3_check_regions_obs_temp=_check_reg("observed_temperature"),
        diagnostics=dict(
            upper_trade_opposes_of_16=upper_trade_opposes,
            japan=japan,
            pressure_centres=cand_scored["centres"],
            ocean_turning=cand_scored["ocean_turning"],
        ),
    )


def _describe_monsoon_geography(grid, s20, s50) -> dict[str, Any]:
    lon2, lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
    valid = np.isfinite(s20.surface.source_bearing_deg) & np.isfinite(s50.surface.source_bearing_deg)
    turn = angular_diff_deg(s20.surface.source_bearing_deg, s50.surface.source_bearing_deg)
    rev = valid & (turn >= 90.0)
    coastal = (grid.land_frac >= 0.15) & (grid.land_frac <= 0.85)
    land = grid.land_frac > 0.85
    ocean = grid.land_frac < 0.15
    trop = np.abs(lat2) <= 35.0
    subtrop_rev = rev & trop
    # Top 5 30x20-deg bins in |lat|<=35 by count of reversing coastal/land cells
    clusters = []
    for lat0 in range(-35, 35, 15):
        for lon0 in range(-180, 180, 30):
            box = (lat2 >= lat0) & (lat2 < lat0 + 15) & (lon2 >= lon0) & (lon2 < lon0 + 30)
            m = box & rev & (coastal | land)
            cnt = int(m.sum())
            if cnt > 0:
                clusters.append(
                    dict(
                        lat_range=[lat0, lat0 + 15],
                        lon_range=[lon0, lon0 + 30],
                        land_coast_rev_cells=cnt,
                        mean_turn_deg=float(np.mean(turn[m])),
                        mean_elev_m=float(np.mean(grid.land_elev_m[m])),
                    )
                )
    clusters.sort(key=lambda x: x["land_coast_rev_cells"], reverse=True)
    return dict(
        valid_cells=int(valid.sum()),
        reversing_cells_all=int(rev.sum()),
        reversing_coastal=int((rev & coastal).sum()),
        coastal_total=int((valid & coastal).sum()),
        reversing_land=int((rev & land).sum()),
        land_total=int((valid & land).sum()),
        reversing_ocean=int((rev & ocean).sum()),
        ocean_total=int((valid & ocean).sum()),
        trop_reversing_cells=int(subtrop_rev.sum()),
        top_land_coast_clusters=clusters[:6],
    )


def _eval_planetsmith_worlds(cfg: ModelConfig):
    worlds_data = []
    for p_str in DEV_WORLDS:
        p = Path(p_str)
        _guard_not_reserved(p)
        w, _ = read_planetsmith_tsv(p)
        g = prepare_grid(w, cfg)
        lon2, lat2 = np.meshgrid(g.lon_centers, g.lat_centers)
        pu, pv = planetsmith_prevailing_wind(lon2, lat2, w.storm_track_north, w.storm_track_south)
        pb = vec_to_bearing_from(pu, pv, 0.1)
        base_meds = {}
        for d in cfg.sample_days:
            st = evaluate_date(g, int(d), cfg)
            base_meds[int(d)] = {
                "surface": _belt_comparison(st, g, pb, "surface")["ALL_core_bands"]["median_deg"],
                "lower": _belt_comparison(st, g, pb, "lower")["ALL_core_bands"]["median_deg"],
            }
        worlds_data.append((p.stem.replace("full-local-weather-", ""), g, pb, base_meds))

    rows: list[dict[str, Any]] = []
    by_cand: dict[str, dict[str, Any]] = {}
    monsoon_geo: dict[str, dict[str, Any]] = {}
    ps_11dev_states: dict[str, dict[int, Any]] = {}

    for m_cfg in FOLLOW_UP:
        nonfinite_total = 0
        seam_flagged_total = 0
        max_d_low = -999.0
        max_d_sfc = -999.0
        for wname, g, pb, base_meds in worlds_data:
            st_map = {}
            for d in cfg.sample_days:
                day = int(d)
                st = evaluate_monsoon_date(g, day, cfg, m_cfg)
                st_map[day] = st
                nf = sum(
                    int(np.sum(~np.isfinite(getattr(st, h).u)) + np.sum(~np.isfinite(getattr(st, h).v)))
                    for h in HEIGHTS
                ) + int(np.sum(~np.isfinite(st.p_sfc_rel_hpa)))
                geom = _seam_and_geometry_checks(st, g)
                sf_med = _belt_comparison(st, g, pb, "surface")["ALL_core_bands"]["median_deg"]
                lw_med = _belt_comparison(st, g, pb, "lower")["ALL_core_bands"]["median_deg"]
                d_sfc = float(sf_med - base_meds[day]["surface"])
                d_low = float(lw_med - base_meds[day]["lower"])
                nonfinite_total += nf
                seam_flagged_total += geom["seam_flagged_rows"]
                max_d_sfc = max(max_d_sfc, d_sfc)
                max_d_low = max(max_d_low, d_low)
                rows.append(
                    dict(
                        candidate=m_cfg.name,
                        world=wname,
                        day=day,
                        nonfinite=nf,
                        seam_flagged_rows=geom["seam_flagged_rows"],
                        seam_max_ratio=geom["seam_max_row_ratio"],
                        surface_core_med_deg=sf_med,
                        lower_core_med_deg=lw_med,
                        delta_surface_deg=d_sfc,
                        delta_lower_deg=d_low,
                    )
                )
            if wname == "11-dev":
                monsoon_geo[m_cfg.name] = _describe_monsoon_geography(g, st_map[20], st_map[50])
                ps_11dev_states[m_cfg.name] = st_map

        by_cand[m_cfg.name] = dict(
            passed=(nonfinite_total == 0 and seam_flagged_total == 0 and max_d_sfc <= 10.0 and max_d_low <= 10.0),
            nonfinite_total=nonfinite_total,
            seam_flagged_total=seam_flagged_total,
            max_delta_surface_deg=max_d_sfc,
            max_delta_lower_deg=max_d_low,
            monsoon_geography_11dev=monsoon_geo[m_cfg.name],
        )

    return rows, by_cand, worlds_data[0][1], ps_11dev_states


def _write_csv(path: Path, rows: list[dict[str, Any]]) -> None:
    with path.open("w", newline="", encoding="utf-8") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()))
        w.writeheader()
        w.writerows(rows)


def main() -> int:
    OUT.mkdir(parents=True, exist_ok=True)
    frozen = subprocess.run(
        ["git", "diff", "--quiet", "0fb0ab1", "--", "tools/atmosphere/model.py", "tools/atmosphere/contract.py"]
    )
    if frozen.returncode:
        raise ValueError("model.py or contract.py differs from frozen 0fb0ab1")

    cfg = ModelConfig()
    reference = load_reference()
    checks = check_reference(*reference)
    world, audit, _ = read_real_earth()
    base_grid = prepare_grid(world, cfg)
    ref0 = reference_fields(reference, base_grid, 0)

    # Verify M0_baseline matches Stage 1C unchanged_run.npz exactly
    unch = np.load(".local/atmosphere/1c/unchanged_run.npz")
    earth_grids = {}
    earth_states = {}
    earth_scored = {}
    for m_cfg in FOLLOW_UP:
        g, s1b, controls = _eval_earth(world, reference, cfg, m_cfg)
        earth_grids[m_cfg.name] = g
        earth_states[m_cfg.name] = s1b
        earth_scored[m_cfg.name] = _score_earth(g, {"1b": s1b, **controls}, ref0, cfg)
        if m_cfg.name == "M0_baseline":
            max_diff = 0.0
            for d in SEASONS:
                st = s1b[d]
                for h in HEIGHTS:
                    for c in "uv":
                        max_diff = max(
                            max_diff, float(np.max(np.abs(getattr(getattr(st, h), c) - unch[f"{h}_{c}_day{d}"])))
                        )
            if max_diff > 1e-12:
                raise ValueError(f"M0_baseline drifted from Stage 1C unchanged_run.npz: {max_diff}")
            print(f"Verified M0_baseline matches Stage 1C unchanged_run.npz (max_diff={max_diff:.2e})")

    ps_rows, ps_marks, ps_11dev_grid, ps_11dev_states = _eval_planetsmith_worlds(cfg)

    base_scored = earth_scored["M0_baseline"]
    marks_by_cand: dict[str, Any] = {}
    all_region_rows: list[dict[str, Any]] = []
    summary_rows: list[dict[str, Any]] = []

    for m_cfg in FOLLOW_UP:
        mk = _evaluate_marks(earth_scored[m_cfg.name], base_scored)
        mk["mark4_planetsmith"] = ps_marks[m_cfg.name]
        all_passed = (
            mk["mark1_south_asia_1b"]["passed"]
            and mk["mark2_non_regression"]["passed"]
            and mk["mark4_planetsmith"]["passed"]
        )
        mk["all_marks_passed"] = all_passed
        marks_by_cand[m_cfg.name] = mk
        for r in earth_scored[m_cfg.name]["regions"]:
            all_region_rows.append({"candidate": m_cfg.name, **r})
        m1 = mk["mark1_south_asia_1b"]
        m2 = mk["mark2_non_regression"]
        m3 = mk["mark3_check_regions_1b"]
        m4 = mk["mark4_planetsmith"]
        summary_rows.append(
            dict(
                candidate=m_cfg.name,
                revision=m_cfg.revision,
                all_passed=all_passed,
                m1_pass=m1["passed"],
                arab_jja_sfc=round(m1["arabian_jja_sfc"], 1) if m1["arabian_jja_sfc"] is not None else "calm",
                arab_jja_low=round(m1["arabian_jja_low"], 1) if m1["arabian_jja_low"] is not None else "calm",
                arab_turn=round(m1["arabian_sfc_turn"], 1) if m1["arabian_sfc_turn"] is not None else "calm",
                ind_jja_sfc=round(m1["india_jja_sfc"], 1) if m1["india_jja_sfc"] is not None else "calm",
                ind_jja_low=round(m1["india_jja_low"], 1) if m1["india_jja_low"] is not None else "calm",
                ind_turn=round(m1["india_sfc_turn"], 1) if m1["india_sfc_turn"] is not None else "calm",
                m2_pass=m2["passed"],
                m2_violations=len(m2["violations"]),
                min_p_corr_delta=round(m2["min_pressure_corr_delta"], 4),
                wa_turn=round(m3["west_africa"]["sfc_turn"], 1) if m3["west_africa"]["sfc_turn"] is not None else "calm",
                wa_d20_sfc=round(m3["west_africa"]["d20_sfc"], 1) if m3["west_africa"]["d20_sfc"] is not None else "calm",
                na_turn=round(m3["northern_australia"]["sfc_turn"], 1) if m3["northern_australia"]["sfc_turn"] is not None else "calm",
                na_d50_sfc=round(m3["northern_australia"]["d50_sfc"], 1) if m3["northern_australia"]["d50_sfc"] is not None else "calm",
                scope=m3["scope"],
                m4_pass=m4["passed"],
                m4_max_d_sfc=round(m4["max_delta_surface_deg"], 2),
                m4_max_d_low=round(m4["max_delta_lower_deg"], 2),
                m4_seams=m4["seam_flagged_total"],
            )
        )

    # Keep all new experiments and the M4 control available for paired inspection.
    passing = [name for name in COMPLEXITY_ORDER if marks_by_cand[name]["all_marks_passed"]]
    frozen_name = passing[0] if passing else None
    render_name = frozen_name or "M4_combo"
    rendered = [c.name for c in FOLLOW_UP if c.name != "M0_baseline"]

    # Save frozen_run.npz if a candidate passed
    extra_outputs: list[Path] = []
    if frozen_name is not None:
        states = earth_states[frozen_name]
        g = earth_grids[frozen_name]
        fields = {
            f"{h}_{c}_day{d}": getattr(getattr(s, h), c)
            for d, s in states.items()
            for h in HEIGHTS
            for c in "uv"
        }
        fields.update(
            {
                f"{n}_day{d}": getattr(s, a)
                for d, s in states.items()
                for n, a in (
                    ("p_sfc", "p_sfc_rel_hpa"),
                    ("p_low", "p_low_rel_hpa"),
                    ("p_upp", "p_upp_rel_hpa"),
                    ("t_sl", "t_sl_c"),
                )
            }
        )
        frozen_npz = OUT / "frozen_run.npz"
        np.savez_compressed(frozen_npz, lat=g.lat_centers, lon=g.lon_centers, **fields)
        extra_outputs.append(frozen_npz)

    maps = []
    for name in rendered:
        maps.extend(render_1m_maps(
            earth_grids[name], earth_states[name], name, ref0,
            earth_scored[name]["scale_ms_per_rel"], ps_11dev_grid,
            ps_11dev_states[name], OUT / "maps" / name, cfg,
        ))

    winds = [
        dict(candidate=r["candidate"], input=r["input"], day=r["day"], region=r["region"],
             height=r["height"], model_speed_rel=r["model_speed"], era5_speed_ms=r["ref_speed_ms"],
             within_45_pct=None if r["within_45"] is None else 100 * r["within_45"],
             calm_share=r["calm_share"])
        for r in all_region_rows
        if r["region"] in ("Arabian Sea", "India and Bay of Bengal") and r["height"] in ("surface", "lower")
    ]
    gradients = [dict(candidate=name, **row) for name, scores in earth_scored.items()
                 for row in scores["gradients"]]
    _write_csv(OUT / "south_asia.csv", winds)
    _write_csv(OUT / "pressure_gradient.csv", gradients)
    _write_csv(OUT / "summary.csv", summary_rows)
    _write_csv(OUT / "regions.csv", all_region_rows)
    _write_csv(OUT / "planetsmith.csv", ps_rows)
    payload = dict(
        protocol_commit=PROTOCOL_COMMIT,
        frozen_candidate=frozen_name,
        rendered_candidate=render_name,
        rendered_candidates=rendered,
        passing_candidates=passing,
        candidates=[c.to_dict() for c in FOLLOW_UP],
        summary=summary_rows,
        marks=marks_by_cand,
        pressure_by_candidate={k: v["pressure"] for k, v in earth_scored.items()},
        scales_by_candidate={k: v["scale_ms_per_rel"] for k, v in earth_scored.items()},
    )
    (OUT / "results.json").write_text(json.dumps(payload, indent=1) + "\n", encoding="utf-8")

    here = Path(__file__).parent
    manifest = dict(
        stage="1M",
        command="python3 -m tools.atmosphere.run_1m",
        protocol_commit=PROTOCOL_COMMIT,
        frozen_candidate=frozen_name,
        rendered_candidate=render_name,
        rendered_candidates=rendered,
        environment=dict(python=platform.python_version(), numpy=np.__version__, platform=platform.platform()),
        reference_checks=checks,
        input_sha256=world.input_sha256,
        input_files={
            **audit["hashes"],
            **{Path(path).name: compute_sha256(Path(path)) for path in DEV_WORLDS},
            REF.name: compute_sha256(REF),
            "unchanged_run.npz": compute_sha256(Path(".local/atmosphere/1c/unchanged_run.npz")),
        },
        code_sha256={
            n: compute_sha256(here / n)
            for n in (
                "contract.py",
                "model.py",
                "monsoon.py",
                "run_1m.py",
                "render_1m.py",
                "render.py",
                "render_1c.py",
                "run_1a.py",
                "run_1c.py",
                "readers/real_earth.py",
                "readers/planetsmith_tsv.py",
            )
        },
        outputs={
            str(p.relative_to(OUT)): compute_sha256(p)
            for p in (
                OUT / "south_asia.csv",
                OUT / "pressure_gradient.csv",
                OUT / "results.json",
                OUT / "summary.csv",
                OUT / "regions.csv",
                OUT / "planetsmith.csv",
                *extra_outputs,
                *map(Path, maps),
            )
        },
    )
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n", encoding="utf-8")

    print(f"Stage 1M complete. frozen={frozen_name}, rendered={render_name}, passing={passing}")
    for row in summary_rows:
        print(row)
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
