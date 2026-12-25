# SPDX-License-Identifier: GPL-3.0-or-later
"""Score the pre-registered Stage 1P core planetary physics ladder once.

Usage:
    python3 -m tools.atmosphere.run_1p --check   # structural checks only, writes nothing
    python3 -m tools.atmosphere.run_1p           # single scoring run -> .local/atmosphere/1p/
"""

from __future__ import annotations

from dataclasses import asdict, replace
import json
from pathlib import Path
import platform
import subprocess
import sys
from typing import Any

import numpy as np

from . import planetary_1p as p1p
from .contract import WorldInput, angular_diff_deg, vec_to_bearing_from
from .model import AtmosphereDateField, evaluate_date, prepare_grid
from .monsoon import annual_mean, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256, planetsmith_prevailing_wind, read_planetsmith_tsv
from .render import CMAP_DIVERGING_PRES, CMAP_SPEED, _compose_grid, _render_panel
from .render_1c import LAYERS, NAMES, _region
from .render_1m import CMAP_TERRAIN
from .run_1a import _guard_not_reserved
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
from .run_1d import CFG, FREEZE, M5, verify_freeze
from .run_1m import ALL_REGIONS, ARABIAN, DEV_WORLDS, NW_INDIA, _write_csv
from .run_1r import Z850
from .run_1r3 import BELTS, health, healthy
from .run_1r4 import tropics_correlation
from .run_1r4_diagnosis import Frame, bearing

CACHE_1B = Path(".local/atmosphere/1b")
OUT = Path(".local/atmosphere/1p")
MAPS = OUT / "maps"

TRADE_REGIONS = (
    "North Pacific trades",
    "North Atlantic trades",
    "South Pacific trades",
    "South Atlantic trades",
)
MIDLAT_REGIONS = (
    "North Atlantic westerlies",
    "North Pacific westerlies",
    "Southern Indian Ocean westerlies",
    "South Pacific westerlies",
)
SAHARA = (-10, 30, 12, 30)
ARABIA = (40, 56, 18, 30)
MASCARENE = (45, 75, -38, -22)
SIBERIA = (95, 125, 45, 58)
ERA5_TURN_DEG = {(5, 20): 12.65, (35, 55): 7.50}
ZONAL_CHECK_BANDS = ((-75.0, -60.0), (60.0, 75.0))
ZONAL_REPORT_LATS = (-71.25, -61.25, -31.25, -1.25, 28.75, 58.75, 73.75)
CHECK_TOL = 1e-12


def load_verified_1b_cache() -> tuple[WorldInput, dict[str, np.ndarray], dict[str, str]]:
    """Load cached 1B arrays and verify SHA-256 against 1B manifest and frozen M5."""
    m1b = json.loads((CACHE_1B / "manifest.json").read_text())
    frozen = json.loads((FREEZE / "manifest.json").read_text())

    inputs_path = CACHE_1B / "inputs.npz"
    ref_path = CACHE_1B / "reference.npz"
    inputs_sha = compute_sha256(inputs_path)
    ref_sha = compute_sha256(ref_path)
    if inputs_sha != m1b["outputs"]["inputs.npz"]:
        raise ValueError(f"1B inputs.npz hash mismatch: {inputs_sha}")
    if ref_sha != m1b["outputs"]["reference.npz"]:
        raise ValueError(f"1B reference.npz hash mismatch: {ref_sha}")
    for k, v in m1b["hashes"].items():
        if k in frozen["input_files"] and frozen["input_files"][k] != v:
            raise ValueError(f"1B manifest hash mismatch vs frozen M5 for {k}")
    ref_era5_sha = compute_sha256(REF)
    if frozen["input_files"][REF.name] != ref_era5_sha:
        raise ValueError(f"ERA5 reference hash mismatch: {ref_era5_sha}")

    inp = np.load(inputs_path)
    ref_arr = np.load(ref_path)
    world = WorldInput(
        source_name="primor.realearth",
        world_id="Real Earth",
        input_path=str(inputs_path),
        input_sha256=inputs_sha,
        seed=None,
        average_tile_span_deg=None,
        tile_ids=inp["tile_ids"],
        lon_deg=inp["lon_deg"],
        lat_deg=inp["lat_deg"],
        is_land=inp["is_land"].astype(bool),
        is_ocean=inp["is_ocean"].astype(bool),
        is_other_water=inp["is_other_water"].astype(bool),
        elevation_m=inp["elevation_m"],
        winter_temp_c=inp["winter_temp_c"],
        summer_temp_c=inp["summer_temp_c"],
        belt_lat_deg=inp["belt_lat_deg"],
        storm_track_north=inp["storm_track_north"],
        storm_track_south=inp["storm_track_south"],
    )
    fields = {
        "mean_temp_c": ref_arr["mean_temp_c"],
        "seasonal_amplitude_c": ref_arr["seasonal_amplitude_c"],
        "daily_amplitude_c": ref_arr["daily_amplitude_c"],
    }
    hashes = {
        **m1b["hashes"],
        "1b/inputs.npz": inputs_sha,
        "1b/reference.npz": ref_sha,
        REF.name: ref_era5_sha,
    }
    # Cryptographically confirm cached 1B reproduces all 42 frozen M5 arrays
    grid_1b = prepare_grid(world, CFG)
    m5_1b = {d: evaluate_monsoon_date(grid_1b, d, CFG, M5) for d in SEASONS}
    verify_freeze(grid_1b, m5_1b, frozen)
    return world, fields, hashes


def build_earth_inputs(world: WorldInput, fields: dict[str, np.ndarray], ref):
    """Build daily-free primary input (1b_seasonal) and ERA5 t2m control."""
    data, lat, lon, days = ref
    swing = np.where(world.is_land, fields["seasonal_amplitude_c"] - fields["daily_amplitude_c"], 0.0)
    if np.any(swing < 0.0):
        raise ValueError("Negative daily-free land swing found")
    median = float(np.median(swing[world.is_land]))
    if abs(median - 9.34) > 0.01:
        raise ValueError(f"Unexpected daily-free land swing median: {median}")
    mean_t = fields["mean_temp_c"]
    seasonal_world = replace(
        world,
        winter_temp_c=np.where(world.is_land, mean_t - swing, world.winter_temp_c),
        summer_temp_c=np.where(world.is_land, mean_t + swing, world.summer_temp_c),
    )
    grid_seas = prepare_grid(seasonal_world, CFG)
    ann_seas = annual_mean(grid_seas)

    t_ann_obs = interpolate(season_mean(data["t2m"], days, tuple(range(12))), lat, lon, world.lat_deg, world.lon_deg)
    ann_obs = annual_mean(prepare_grid(replace(world, winter_temp_c=t_ann_obs, summer_temp_c=t_ann_obs), CFG))

    inputs: dict[str, dict[int, tuple[Any, np.ndarray]]] = {
        "1b_seasonal": {d: (grid_seas, ann_seas) for d in SEASONS},
        "observed_temperature": {},
    }
    for d, months in SEASONS.items():
        t_d = interpolate(season_mean(data["t2m"], days, months), lat, lon, world.lat_deg, world.lon_deg)
        g_d = prepare_grid(replace(world, winter_temp_c=t_d, summer_temp_c=t_d), CFG)
        inputs["observed_temperature"][d] = (g_d, ann_obs)
    return grid_seas, inputs, median


def run_structural_checks(grid_seas) -> dict[str, float]:
    """Verify structural identities and health without scoring against ERA5."""
    worlds = [("1b_seasonal", grid_seas)]
    for path in map(Path, DEV_WORLDS):
        _guard_not_reserved(path)
        dev_world, _ = read_planetsmith_tsv(path)
        worlds.append((path.stem.removeprefix("full-local-weather-"), prepare_grid(dev_world, CFG)))
    worst: dict[str, float] = {}

    def record(key: str, val: float) -> None:
        worst[key] = max(worst.get(key, 0.0), float(val))

    for label, grid in worlds:
        ann = annual_mean(grid)
        for d in SEASONS:
            base = evaluate_date(grid, d, CFG)
            p0 = p1p.evaluate_1p_date(grid, d, CFG, p1p.LADDER[0], annual=ann)
            record("P0_equals_1A_p_sfc", np.max(np.abs(p0.p_sfc_rel_hpa - base.p_sfc_rel_hpa)))
            record("P0_equals_1A_p_low", np.max(np.abs(p0.p_low_rel_hpa - base.p_low_rel_hpa)))
            record("P0_equals_1A_p_upp", np.max(np.abs(p0.p_upp_rel_hpa - base.p_upp_rel_hpa)))
            record("P0_equals_1A_sfc_u", np.max(np.abs(p0.surface.u - base.surface.u)))
            record("P0_equals_1A_low_u", np.max(np.abs(p0.lower.u - base.lower.u)))
            record("P0_equals_1A_upp_u", np.max(np.abs(p0.upper.u - base.upper.u)))
            for c in p1p.LADDER:
                st = p1p.evaluate_1p_date(grid, d, CFG, c, annual=ann)
                h = health(grid, st)
                if h["nonfinite"] or h["seams"] or h["wrap_wind"] or h["wrap_pressure"]:
                    raise ValueError(f"Health failed for {c.name} on {label} day {d}: {h}")
                if c.name in ("P1_drag", "P2_vertical"):
                    record(f"{c.name}_preserves_p_sfc", np.max(np.abs(st.p_sfc_rel_hpa - base.p_sfc_rel_hpa)))
    for k, v in worst.items():
        if v > CHECK_TOL:
            raise ValueError(f"Structural check failed: {k} = {v:.3e} > {CHECK_TOL:.1e}")
    return worst


def _belt_median_masked(u: np.ndarray, v: np.ndarray, grid, target_bearing: np.ndarray, mask: np.ndarray) -> float:
    lat2 = np.broadcast_to(grid.lat_centers[:, None], u.shape)
    spd = np.hypot(u, v)
    br = vec_to_bearing_from(u, v, CFG.calm_threshold)
    m = mask & (np.abs(lat2) >= 5.0) & (np.abs(lat2) <= 75.0) & np.isfinite(target_bearing) & (spd >= CFG.calm_threshold)
    errs = angular_diff_deg(br[m], target_bearing[m])
    w = np.cos(np.radians(lat2[m]))
    return weighted_median(errs, w)


def _annual_wind_layer(states_by_day: dict[int, AtmosphereDateField], height: str) -> tuple[np.ndarray, np.ndarray]:
    us = [getattr(states_by_day[d], height).u for d in SEASONS]
    vs = [getattr(states_by_day[d], height).v for d in SEASONS]
    return np.mean(us, axis=0), np.mean(vs, axis=0)


def _zonal_low_mean(field: np.ndarray, f: Frame) -> np.ndarray:
    num = (field * f.w).sum(axis=1)
    den = f.w.sum(axis=1)
    return np.where(den > 0.0, num / np.maximum(den, 1e-12), np.nan)


def _band_bias(model_anom: np.ndarray, obs_anom: np.ndarray, f: Frame, lo: float, hi: float) -> float:
    m = (f.lat2 >= lo) & (f.lat2 <= hi) & f.low
    w = f.w * m
    return float(np.sum(w * (model_anom - obs_anom)) / np.sum(w))


def _ocean_turning(grid, state: AtmosphereDateField, south: float, north: float) -> float:
    lat2 = np.broadcast_to(grid.lat_centers[:, None], state.surface.u.shape)
    area = np.cos(np.radians(lat2))
    band = (grid.ocean_frac > 0.9) & (np.abs(lat2) >= south) & (np.abs(lat2) < north)
    m = band & (state.surface.speed >= CFG.calm_threshold) & (state.lower.speed >= CFG.calm_threshold)
    turn = angular_diff_deg(
        np.degrees(np.arctan2(state.surface.u, state.surface.v)),
        np.degrees(np.arctan2(state.lower.u, state.lower.v)),
    )
    return weighted_median(turn[m], area[m])


def _global_slp_map(f: Frame, states, reference, name: str) -> None:
    panels = []
    for d in SEASONS:
        obs = f.anomaly(reference[d]["msl"])
        mod = f.anomaly(states[d].p_sfc_rel_hpa)
        diff = np.where(f.low, mod - obs, np.nan)
        anom = np.where(f.low, mod, np.nan)
        panels.append(_render_panel(diff, f.grid.land_frac, -25, 25, CMAP_DIVERGING_PRES,
                                    f"Model - ERA5 | {NAMES[d]}", "rel hPa"))
        panels.append(_render_panel(anom, f.grid.land_frac, -25, 25, CMAP_DIVERGING_PRES,
                                    f"Model SLP anom | {NAMES[d]}", "rel hPa"))
    _compose_grid(panels, 2, f"1P | {name} | Global SLP (1b_seasonal)",
                  "Low-ground anomaly (<= 1,500 m). Gray excludes high ground.",
                  MAPS / f"{name}_global_slp.png")


def _global_250_map(grid, states, reference, name: str, scale_upp: float) -> None:
    panels = []
    for d in (20, 50):
        w = states[d].upper
        ru, rv = reference[d]["u250"], reference[d]["v250"]
        panels.append(_render_panel(w.speed * scale_upp, grid.land_frac, 0, 50, CMAP_SPEED,
                                    f"Model 250 hPa | {NAMES[d]}", "m/s",
                                    u=w.u * scale_upp, v=w.v * scale_upp,
                                    calm_threshold=CFG.calm_threshold * scale_upp,
                                    arrow_ref_speed=25.0, arrow_color=(250, 250, 252)))
        rsp = np.hypot(ru, rv)
        panels.append(_render_panel(rsp, grid.land_frac, 0, 50, CMAP_SPEED,
                                    f"ERA5 250 hPa | {NAMES[d]}", "m/s",
                                    u=ru, v=rv, calm_threshold=2.0,
                                    arrow_ref_speed=25.0, arrow_color=(250, 250, 252)))
    _compose_grid(panels, 2, f"1P | {name} | Global 250 hPa (1b_seasonal)",
                  f"Shared P0 speed scale ({scale_upp:.2f} m/s per rel unit).",
                  MAPS / f"{name}_global_250.png")


def _regional_maps(grid, states, reference, name: str, scales: dict[str, float]) -> None:
    high = grid.land_elev_m * grid.land_frac > HIGH_GROUND_M
    for region, box in (("South_Asia", (45, 110, -5, 35)), ("East_Asia", (100, 165, 10, 58))):
        panels = []
        for h, (code, label, vmax) in LAYERS.items():
            for d in (20, 50):
                w = getattr(states[d], h)
                panels.append(_region(
                    grid, (w.u, w.v), (reference[d]["u" + code], reference[d]["v" + code]),
                    box, f"{label} | {NAMES[d]}", vmax, HEIGHTS[h][1], CFG.calm_threshold,
                    scales[h], mask_high=high if h == "lower" else None))
        _compose_grid(panels, 2, f"1P | {name} | {region.replace('_', ' ')} | 1b_seasonal",
                      "Orange model, blue ERA5. Shared P0 scales. Gray excludes high ground at 850 hPa.",
                      MAPS / f"{name}_{region}.png")


def _dev_map(grid, states, name: str) -> None:
    land = grid.land_frac
    turn = angular_diff_deg(states[20].surface.source_bearing_deg, states[50].surface.source_bearing_deg)
    panels = [
        _render_panel(np.where(land >= 0.5, grid.land_elev_m, np.nan), land, 0, 4000,
                      CMAP_TERRAIN, "Land elevation", "m"),
        _render_panel(turn, land, 0, 180, CMAP_SPEED, "Surface turning (gray = calm)", "degrees"),
    ]
    for d in (20, 50):
        w = states[d].surface
        panels.append(_render_panel(w.speed, land, 0, 2.5, CMAP_SPEED, f"Surface | day {d}", "relative",
                                    u=w.u, v=w.v, calm_threshold=CFG.calm_threshold,
                                    arrow_ref_speed=1.5, arrow_color=(250, 250, 252)))
    _compose_grid(panels, 2, f"1P | {name} | 11-dev",
                  "Day 20 is northern summer, day 50 northern winter.",
                  MAPS / f"{name}_11-dev.png")


def _eval_dev_worlds(hashes: dict[str, str]) -> tuple[list[dict[str, Any]], dict[str, dict[str, float]]]:
    rows: list[dict[str, Any]] = []
    summaries: dict[str, dict[str, float]] = {}
    all_specs = [(c.name, c) for c in p1p.LADDER] + [("M5_ref", None)]
    for path in map(Path, DEV_WORLDS):
        _guard_not_reserved(path)
        hashes[str(path)] = compute_sha256(path)
        world, _ = read_planetsmith_tsv(path)
        grid = prepare_grid(world, CFG)
        ann = annual_mean(grid)
        lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
        bu, bv = planetsmith_prevailing_wind(lon, lat, world.storm_track_north, world.storm_track_south)
        belt_br = vec_to_bearing_from(bu, bv, 0.1)
        all_mask = np.ones_like(grid.land_frac, dtype=bool)
        ocn_mask = grid.land_frac < 0.1
        label = path.stem.removeprefix("full-local-weather-")

        base_states = {d: evaluate_date(grid, d, CFG) for d in SEASONS}
        base_ann = {h: _belt_median_masked(*_annual_wind_layer(base_states, h), grid, belt_br, all_mask) for h in BELTS}
        base_ocn = {(d, h): _belt_median_masked(getattr(base_states[d], h).u, getattr(base_states[d], h).v,
                                                grid, belt_br, ocn_mask) for d in SEASONS for h in BELTS}
        base_all = {(d, h): _belt_median_masked(getattr(base_states[d], h).u, getattr(base_states[d], h).v,
                                                grid, belt_br, all_mask) for d in SEASONS for h in BELTS}

        for name, cand in all_specs:
            if cand is None:
                states = {d: evaluate_monsoon_date(grid, d, CFG, M5, annual=ann) for d in SEASONS}
            else:
                states = {d: p1p.evaluate_1p_date(grid, d, CFG, cand, annual=ann) for d in SEASONS}
            ann_med = {h: _belt_median_masked(*_annual_wind_layer(states, h), grid, belt_br, all_mask) for h in BELTS}
            for d, st in states.items():
                h_info = health(grid, st)
                row: dict[str, Any] = dict(candidate=name, world=label, day=d, **h_info)
                for h in BELTS:
                    layer = getattr(st, h)
                    ocn_m = _belt_median_masked(layer.u, layer.v, grid, belt_br, ocn_mask)
                    all_m = _belt_median_masked(layer.u, layer.v, grid, belt_br, all_mask)
                    row[f"{h}_ann"] = ann_med[h]
                    row[f"{h}_ann_delta"] = ann_med[h] - base_ann[h]
                    row[f"{h}_ocn"] = ocn_m
                    row[f"{h}_ocn_delta"] = ocn_m - base_ocn[d, h]
                    row[f"{h}_full"] = all_m
                    row[f"{h}_full_delta"] = all_m - base_all[d, h]
                rows.append(row)
            if label == "11-dev" and name in ("P0_control", "P3_belts"):
                _dev_map(grid, states, name)

    for name, _ in all_specs:
        crows = [r for r in rows if r["candidate"] == name]
        summaries[name] = {
            f"{kind}_{h}_max_delta": max(r[f"{h}_{kind}_delta"] for r in crows)
            for kind in ("ann", "ocn", "full")
            for h in BELTS
        }
    return rows, summaries


def _score_candidate(
    name: str,
    states_by_input: dict[str, dict[int, AtmosphereDateField]],
    f: Frame,
    reference: dict[int, dict[str, np.ndarray]],
    phi: np.ndarray,
):
    grid = f.grid
    boxes = {r: region_mask(f.lat2, f.lon2, box) for r, box in ALL_REGIONS.items()}
    masks = {h: f.low if h == "lower" else np.ones_like(f.low) for h in HEIGHTS}
    region_rows, pressure_rows, zonal_rows, turning_rows, diag_rows = [], [], [], [], []
    health_rows = []

    for inp_name, states in states_by_input.items():
        for d, st in states.items():
            health_rows.append(dict(candidate=name, input=inp_name, day=d, **health(grid, st)))

        for h, (code, calm) in HEIGHTS.items():
            m = masks[h]
            for d in SEASONS:
                layer = getattr(states[d], h)
                ru, rv = (reference[d][c + code] for c in "uv")
                for rname, bmask in boxes.items():
                    region_rows.append(dict(
                        candidate=name, input=inp_name, region=rname, height=h, day=d,
                        **score(layer.u, layer.v, ru, rv, bmask & m, f.area, calm, CFG.calm_threshold),
                    ))

        for d in SEASONS:
            obs_a = f.anomaly(reference[d]["msl"])
            mod_a = f.anomaly(states[d].p_sfc_rel_hpa)
            corr = float((f.w * mod_a * obs_a).sum() / np.sqrt((f.w * mod_a**2).sum() * (f.w * obs_a**2).sum()))
            trop = tropics_correlation(f, states[d], reference[d]["msl"])
            b_sh = _band_bias(mod_a, obs_a, f, *ZONAL_CHECK_BANDS[0])
            b_nh = _band_bias(mod_a, obs_a, f, *ZONAL_CHECK_BANDS[1])
            pressure_rows.append(dict(
                candidate=name, input=inp_name, day=d,
                correlation=corr, tropics=trop,
                bias_60_75s=b_sh, bias_60_75n=b_nh,
            ))
            if inp_name == "1b_seasonal":
                zm = _zonal_low_mean(mod_a, f)
                zo = _zonal_low_mean(obs_a, f)
                for lt in ZONAL_REPORT_LATS:
                    idx = int(np.argmin(np.abs(f.lat - lt)))
                    zonal_rows.append(dict(
                        candidate=name, day=d, lat=float(f.lat[idx]),
                        model_anom=float(zm[idx]), era5_anom=float(zo[idx]),
                        diff=float(zm[idx] - zo[idx]),
                    ))

        if inp_name == "1b_seasonal":
            for south, north in ((5, 20), (35, 55)):
                for d in (20, 50):
                    turning_rows.append(dict(
                        candidate=name, band=f"{south}-{north}", day=d,
                        model_deg=_ocean_turning(grid, states[d], south, north),
                        era5_deg=ERA5_TURN_DEG[(south, north)],
                    ))

        # Diagnostics for 1R-5 starting point
        lk = {(r["region"], r["height"], r["day"]): r for r in region_rows if r["input"] == inp_name}
        sea = f.box(ARABIAN)
        sea_s = sea & (f.lat2 < 15.0)
        sea_n = sea & (f.lat2 >= 15.0)
        ru850, rv850 = reference[20]["u850"], reference[20]["v850"]
        s_all = score(states[20].lower.u, states[20].lower.v, ru850, rv850, sea, f.area, 1.0, CFG.calm_threshold)
        s_s = score(states[20].lower.u, states[20].lower.v, ru850, rv850, sea_s, f.area, 1.0, CFG.calm_threshold)
        s_n = score(states[20].lower.u, states[20].lower.v, ru850, rv850, sea_n, f.area, 1.0, CFG.calm_threshold)

        obs20 = f.anomaly(reference[20]["msl"])
        mod20 = f.anomaly(states[20].p_sfc_rel_hpa)
        obs50 = f.anomaly(reference[50]["msl"])
        mod50 = f.anomaly(states[50].p_sfc_rel_hpa)

        def turn(rname: str, h: str = "surface") -> float | None:
            a, b = lk[rname, h, 20]["model_from"], lk[rname, h, 50]["model_from"]
            return None if a is None or b is None else float(angular_diff_deg(a, b))

        diag_rows.append(dict(
            candidate=name, input=inp_name,
            arab_sfc_d20=lk["Arabian Sea", "surface", 20]["regional_error"],
            arab_low_d20=s_all["regional_error"],
            arab_low_within45=s_all["within_45"],
            arab_low_s_err=s_s["regional_error"],
            arab_low_n_err=s_n["regional_error"],
            arab_force_all=bearing(*f.force(states[20].p_low_rel_hpa, sea)),
            arab_force_s=bearing(*f.force(states[20].p_low_rel_hpa, sea_s)),
            arab_force_n=bearing(*f.force(states[20].p_low_rel_hpa, sea_n)),
            era5_force_all=bearing(*f.force(phi, sea)),
            india_sfc_d20=lk["India and Bay of Bengal", "surface", 20]["regional_error"],
            india_low_d20=lk["India and Bay of Bengal", "lower", 20]["regional_error"],
            arab_sfc_turn=turn("Arabian Sea"),
            india_sfc_turn=turn("India and Bay of Bengal"),
            wa_sfc_turn=turn("West Africa"),
            na_sfc_turn=turn("Northern Australia"),
            japan_sfc_d20=lk["Japan", "surface", 20]["regional_error"],
            japan_sfc_d50=lk["Japan", "surface", 50]["regional_error"],
            japan_sfc_turn=turn("Japan"),
            siberia_djf=f.mean(mod50, f.box(SIBERIA)),
            siberia_djf_era5=f.mean(obs50, f.box(SIBERIA)),
            sahara_jja=f.mean(mod20, f.box(SAHARA)),
            sahara_jja_era5=f.mean(obs20, f.box(SAHARA)),
            nw_india_jja=f.mean(mod20, f.box(NW_INDIA)),
            nw_india_jja_era5=f.mean(obs20, f.box(NW_INDIA)),
            mascarene_jja=f.mean(mod20, f.box(MASCARENE)),
            mascarene_jja_era5=f.mean(obs20, f.box(MASCARENE)),
            arabia_jja=f.mean(mod20, f.box(ARABIA)),
            arabia_jja_era5=f.mean(obs20, f.box(ARABIA)),
        ))

    scales: dict[str, float] = {}
    for h, (code, _) in HEIGHTS.items():
        m, top, bottom = masks[h], 0.0, 0.0
        for d in SEASONS:
            layer = getattr(states_by_input["1b_seasonal"][d], h)
            ru, rv = (reference[d][c + code] for c in "uv")
            top += float(np.sum((f.area * np.hypot(layer.u, layer.v) * np.hypot(ru, rv))[m]))
            bottom += float(np.sum((f.area * (layer.u**2 + layer.v**2))[m]))
        scales[h] = top / bottom

    return dict(
        regions=region_rows,
        pressure=pressure_rows,
        zonal=zonal_rows,
        turning=turning_rows,
        diagnostics=diag_rows,
        health=health_rows,
        scales=scales,
    )


def _evaluate_gates(name: str, sc, p0_sc, dev_rows, dev_summary) -> dict[str, Any]:
    pr = {(r["input"], r["day"]): r for r in sc["pressure"]}
    p0_pr = {(r["input"], r["day"]): r for r in p0_sc["pressure"]}
    rk = {(r["input"], r["region"], r["height"], r["day"]): r for r in sc["regions"]}
    p0_rk = {(r["input"], r["region"], r["height"], r["day"]): r for r in p0_sc["regions"]}

    # 1. slp_global
    min_corr = min(pr["1b_seasonal", d]["correlation"] for d in SEASONS)
    bias_s = float(np.mean([abs(pr["1b_seasonal", d]["bias_60_75s"]) for d in SEASONS]))
    bias_n = float(np.mean([abs(pr["1b_seasonal", d]["bias_60_75n"]) for d in SEASONS]))
    p0_bias_s = float(np.mean([abs(p0_pr["1b_seasonal", d]["bias_60_75s"]) for d in SEASONS]))
    p0_bias_n = float(np.mean([abs(p0_pr["1b_seasonal", d]["bias_60_75n"]) for d in SEASONS]))
    slp_global = (min_corr >= 0.80) and (bias_s <= 0.50 * p0_bias_s) and (bias_n <= 0.50 * p0_bias_n)

    # 2. slp_tropics
    min_trop_delta = min(pr["1b_seasonal", d]["tropics"] - p0_pr["1b_seasonal", d]["tropics"] for d in SEASONS)
    slp_tropics = min_trop_delta >= -0.02

    # 3. trades_and_turning
    trade_deltas = {}
    for tr in TRADE_REGIONS:
        c_mean = float(np.mean([rk["1b_seasonal", tr, "surface", d]["regional_error"] for d in SEASONS]))
        p_mean = float(np.mean([p0_rk["1b_seasonal", tr, "surface", d]["regional_error"] for d in SEASONS]))
        trade_deltas[tr] = c_mean - p_mean
    turn_ok = True
    turn_summary = {}
    for band in ("5-20", "35-55"):
        lo, hi = map(int, band.split("-"))
        target = ERA5_TURN_DEG[(lo, hi)]
        c_m = float(np.mean([r["model_deg"] for r in sc["turning"] if r["band"] == band]))
        p_m = float(np.mean([r["model_deg"] for r in p0_sc["turning"] if r["band"] == band]))
        improved = abs(c_m - target) < abs(p_m - target)
        turn_ok = turn_ok and improved
        turn_summary[band] = dict(model=c_m, p0=p_m, era5=target, improved=improved)
    trades_and_turning = all(d < 0.0 for d in trade_deltas.values()) and turn_ok

    # 4. midlat_non_regression
    midlat_violations = []
    for reg in MIDLAT_REGIONS:
        for h in HEIGHTS:
            for d in SEASONS:
                b = p0_rk["1b_seasonal", reg, h, d]
                c = rk["1b_seasonal", reg, h, d]
                if b["label"] == "agrees":
                    err_b, err_c = b["regional_error"], c["regional_error"]
                    if c["label"] != "agrees" or err_c is None or err_c > err_b + 10.0:
                        midlat_violations.append(dict(region=reg, height=h, day=d, before=err_b, after=err_c, label=c["label"]))
    midlat_non_regression = len(midlat_violations) == 0

    # 5. upper_trades
    opposes = sum(1 for tr in TRADE_REGIONS for d in SEASONS if rk["1b_seasonal", tr, "upper", d]["label"] == "opposes")
    upper_trades = opposes <= 3

    # 6. health
    c_dev = [r for r in dev_rows if r["candidate"] == name]
    is_healthy = healthy(sc["health"]) and healthy(c_dev)

    # 7. dev_belts (annual-mean & open-ocean <= 10 deg)
    dev_belts = max(
        dev_summary[f"{kind}_{h}_max_delta"]
        for kind in ("ann", "ocn")
        for h in BELTS
    ) <= 10.0

    gates = dict(
        slp_global=slp_global,
        slp_tropics=slp_tropics,
        trades_and_turning=trades_and_turning,
        midlat_non_regression=midlat_non_regression,
        upper_trades=upper_trades,
        health=is_healthy,
        dev_belts=dev_belts,
    )
    return dict(
        gates=gates,
        all_passed=all(gates.values()),
        metrics=dict(
            min_slp_corr=min_corr,
            bias_60_75s=bias_s,
            bias_60_75n=bias_n,
            p0_bias_60_75s=p0_bias_s,
            p0_bias_60_75n=p0_bias_n,
            min_trop_delta=min_trop_delta,
            trade_deltas=trade_deltas,
            turning=turn_summary,
            midlat_violations=midlat_violations,
            upper_trade_opposes=opposes,
            dev_belts=dev_summary,
        ),
    )


def write_json(name: str, value: Any) -> None:
    (OUT / name).write_text(json.dumps(value, indent=2, allow_nan=False, default=lambda x: x.item()) + "\n")


def main(check_only: bool = False) -> None:
    world, fields, hashes = load_verified_1b_cache()
    ref = load_reference()
    ref_checks = check_reference(*ref)
    grid_seas, inputs, median_swing = build_earth_inputs(world, fields, ref)
    identities = run_structural_checks(grid_seas)
    print(f"1P structural checks passed (median daily-free swing={median_swing:.2f} C). Max diffs:",
          {k: f"{v:.1e}" for k, v in identities.items()})
    if check_only:
        return

    MAPS.mkdir(parents=True, exist_ok=True)
    hashes[str(Z850)] = compute_sha256(Z850)
    reference = reference_fields(ref, grid_seas)
    f = Frame(grid_seas)
    with np.load(Z850) as z:
        phi = interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)

    dev_rows, dev_summaries = _eval_dev_worlds(hashes)

    tables: dict[str, list[dict[str, Any]]] = {
        k: [] for k in ("regions", "pressure", "zonal_slp", "turning", "diagnostics", "earth_health")
    }
    results: dict[str, Any] = {}
    p0_sc = None
    p0_scales = None
    eligible: list[tuple[int, str]] = []

    all_specs = [(c.name, c) for c in p1p.LADDER] + [("M5_ref", None)]
    for name, cand in all_specs:
        if cand is None:
            states = {k: {d: evaluate_monsoon_date(g, d, CFG, M5, annual=a) for d, (g, a) in dates.items()}
                      for k, dates in inputs.items()}
        else:
            states = {k: {d: p1p.evaluate_1p_date(g, d, CFG, cand, annual=a) for d, (g, a) in dates.items()}
                      for k, dates in inputs.items()}
        sc = _score_candidate(name, states, f, reference, phi)
        if name == "P0_control":
            p0_sc = sc
            p0_scales = sc["scales"]

        tables["regions"].extend(sc["regions"])
        tables["pressure"].extend(sc["pressure"])
        tables["zonal_slp"].extend(sc["zonal"])
        tables["turning"].extend(sc["turning"])
        tables["diagnostics"].extend(sc["diagnostics"])
        tables["earth_health"].extend(sc["health"])

        if cand is not None:
            _regional_maps(grid_seas, states["1b_seasonal"], reference, name, p0_scales)
        if name in ("P0_control", "P3_belts"):
            _global_slp_map(f, states["1b_seasonal"], reference, name)
            _global_250_map(grid_seas, states["1b_seasonal"], reference, name, p0_scales["upper"])

        ev = _evaluate_gates(name, sc, p0_sc, dev_rows, dev_summaries[name])
        results[name] = ev
        if cand is not None and cand.tier > 0 and ev["all_passed"]:
            eligible.append((cand.tier, cand.name))
        print(name, ev["gates"], f"corr_min={ev['metrics']['min_slp_corr']:.3f}",
              f"opp250={ev['metrics']['upper_trade_opposes']}/16", flush=True)

    for k, rows in tables.items():
        if rows:
            _write_csv(OUT / f"{k}.csv", rows)
    _write_csv(OUT / "dev.csv", dev_rows)

    winner = min(eligible)[1] if eligible else None
    write_json("results.json", dict(
        freeze_candidate=winner,
        daily_free_median_swing_c=median_swing,
        p0_scales=p0_scales,
        identities=identities,
        candidates=results,
    ))
    here = Path(__file__).parent
    outputs = [*OUT.glob("*.csv"), OUT / "results.json", *MAPS.glob("*.png")]
    write_json("manifest.json", dict(
        revision="1p-core-physics-v1",
        command="python3 -m tools.atmosphere.run_1p",
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        python=platform.python_version(),
        numpy=np.__version__,
        inputs=hashes,
        reference_checks=ref_checks,
        model=CFG.to_dict(),
        parameters=p1p.parameters_dict(),
        ladder=[asdict(c) for c in p1p.LADDER],
        code={str(p.relative_to(here)): compute_sha256(p) for p in sorted(here.rglob("*.py"))},
        outputs={str(p.relative_to(OUT)): compute_sha256(p) for p in sorted(outputs)},
    ))
    print("Freeze candidate:", winner)


if __name__ == "__main__":
    main("--check" in sys.argv[1:])
