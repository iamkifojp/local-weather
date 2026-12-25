# SPDX-License-Identifier: GPL-3.0-or-later
"""Reproducible CLI runner for Phase 1, Stage 1A (Planetsmith baseline).

Usage:
    python3 -m tools.atmosphere.run_1a --variants

Outputs (gitignored):
    .local/atmosphere/1a/manifest.json
    .local/atmosphere/1a/summary.json
    .local/atmosphere/1a/samples.csv
    .local/atmosphere/1a/samples.json
    .local/atmosphere/1a/variants_summary.json  (when --variants is set)
    .local/atmosphere/1a/maps/*.png
"""

from __future__ import annotations

import argparse
import csv
from dataclasses import replace
from datetime import datetime, timezone
import json
from pathlib import Path
import platform
import subprocess
import sys
import time
from typing import Any

import numpy as np
import PIL

from .contract import MODEL_REVISION, WorldInput, angular_diff_deg, vec_to_bearing_from
from .model import (
    AtmosphereDateField,
    ModelConfig,
    PreparedGrid,
    evaluate_date,
    prepare_grid,
    query_location,
)
from .readers.planetsmith_tsv import planetsmith_prevailing_wind, read_planetsmith_tsv
from .render import render_all_1a_maps

DEFAULT_PRIMARY = ".local/11g-typhoon/full-local-weather-11-dev.tsv"
DEFAULT_VARIANTS = [
    ".local/11g-typhoon/full-local-weather-11-dev-earth30.tsv",
    ".local/11g-typhoon/full-local-weather-11-dev-earth40.tsv",
]
DEFAULT_OUT_DIR = ".local/atmosphere/1a"


def _guard_not_reserved(path: str | Path) -> None:
    name = Path(path).name.lower()
    if "parity-beta" in name:
        raise ValueError(
            f"Refusing to read reserved Stage 1E confirmation world in Stage 1A: {path}"
        )


def _git_head() -> str:
    try:
        out = subprocess.check_output(["git", "rev-parse", "--short", "HEAD"], text=True, stderr=subprocess.DEVNULL)
        return out.strip()
    except Exception:
        return "unknown"


def _layer_stats(layer: Any, calm_threshold: float) -> dict[str, Any]:
    u = layer.u
    v = layer.v
    sp = layer.speed
    br = layer.source_bearing_deg
    nonfinite = int(
        np.sum(~np.isfinite(u)) + np.sum(~np.isfinite(v)) + np.sum(~np.isfinite(sp))
    )
    calm = sp < calm_threshold
    calm_undefined = int(np.sum(~np.isfinite(br[calm]))) == int(np.sum(calm))
    return {
        "nonfinite_uv_speed": nonfinite,
        "speed_min": float(np.min(sp)),
        "speed_p10": float(np.percentile(sp, 10)),
        "speed_median": float(np.median(sp)),
        "speed_p90": float(np.percentile(sp, 90)),
        "speed_max": float(np.max(sp)),
        "calm_cells": int(np.sum(calm)),
        "calm_pct": float(100.0 * np.mean(calm)),
        "calm_bearings_all_undefined": calm_undefined,
    }


def _belt_comparison(
    state: AtmosphereDateField,
    grid: PreparedGrid,
    prev_bearing: np.ndarray,
    layer_name: str,
) -> dict[str, Any]:
    """Compare wind source bearing against Planetsmith WindModel.PrevailingWind by belt."""
    layer = getattr(state, layer_name)
    br = layer.source_bearing_deg
    abs_belt = np.abs(grid.belt_lat_grid)
    lat = grid.lat_centers[:, None] * np.ones((1, grid.lon_centers.shape[0]))
    valid = np.isfinite(br) & np.isfinite(prev_bearing)
    diff = np.where(valid, angular_diff_deg(br, prev_bearing), np.nan)

    bands = {
        "NH_trades_7_23": (lat > 0) & (abs_belt >= 7) & (abs_belt <= 23),
        "NH_westerlies_37_53": (lat > 0) & (abs_belt >= 37) & (abs_belt <= 53),
        "NH_polar_67_83": (lat > 0) & (abs_belt >= 67) & (abs_belt <= 83),
        "SH_trades_7_23": (lat < 0) & (abs_belt >= 7) & (abs_belt <= 23),
        "SH_westerlies_37_53": (lat < 0) & (abs_belt >= 37) & (abs_belt <= 53),
        "SH_polar_67_83": (lat < 0) & (abs_belt >= 67) & (abs_belt <= 83),
        "ALL_core_bands": (
            ((abs_belt >= 7) & (abs_belt <= 23))
            | ((abs_belt >= 37) & (abs_belt <= 53))
            | ((abs_belt >= 67) & (abs_belt <= 83))
        ),
        "ALL_globe": np.ones_like(abs_belt, dtype=bool),
    }

    out: dict[str, Any] = {}
    for label, mask in bands.items():
        m = mask & valid
        vals = diff[m]
        if vals.size == 0:
            out[label] = {"n": 0, "median_deg": None, "p90_deg": None, "mean_deg": None, "within_45_pct": None}
        else:
            out[label] = {
                "n": int(vals.size),
                "median_deg": float(np.median(vals)),
                "p90_deg": float(np.percentile(vals, 90)),
                "mean_deg": float(np.mean(vals)),
                "within_45_pct": float(100.0 * np.mean(vals <= 45.0)),
            }
    return out


def _seam_steps(field: np.ndarray) -> dict[str, float | int]:
    """Compare equal longitude steps within each row, including the date line."""
    seam = np.abs(field[:, 0] - field[:, -1])
    interior = np.max(np.abs(np.diff(field, axis=1)), axis=1)
    if not np.all(np.isfinite(field)):
        raise ValueError("Non-finite pressure or wind in seam check")
    return {
        "max_step": float(seam.max()),
        "max_interior_step": float(interior.max()),
        "max_row_ratio": float(np.max(seam / np.maximum(interior, 1e-9))),
        "flagged_rows": int(np.count_nonzero(seam > 1.5 * interior + 1e-9)),
    }


def _seam_and_geometry_checks(state: AtmosphereDateField, grid: PreparedGrid) -> dict[str, Any]:
    """Verify exact ±180° longitude wrap, polar finiteness, and equator smoothness."""
    max_seam_diff = 0.0
    max_seam_p = 0.0
    for lat in np.linspace(-88.0, 88.0, 89):
        a = query_location(state, grid, -180.0, float(lat))
        b = query_location(state, grid, 180.0, float(lat))
        max_seam_p = max(
            max_seam_p,
            abs(a.pressure_sfc_rel_hpa - b.pressure_sfc_rel_hpa),
            abs(a.pressure_low_rel_hpa - b.pressure_low_rel_hpa),
            abs(a.pressure_upp_rel_hpa - b.pressure_upp_rel_hpa),
        )
        for la, lb in (
            (a.surface, b.surface),
            (a.lower, b.lower),
            (a.upper, b.upper),
        ):
            max_seam_diff = max(max_seam_diff, abs(la.u - lb.u), abs(la.v - lb.v), abs(la.speed - lb.speed))

    steps = {}
    for name, pressure, wind in (
        ("surface", state.p_sfc_rel_hpa, state.surface),
        ("lower", state.p_low_rel_hpa, state.lower),
        ("upper", state.p_upp_rel_hpa, state.upper),
    ):
        for key, field in (("pressure", pressure), ("u", wind.u), ("v", wind.v)):
            steps[f"{name}_{key}"] = _seam_steps(field)

    # Equator smoothness: max adjacent-row jump across -1.25° <-> +1.25°
    i_s = int(np.argmin(np.abs(grid.lat_centers + 1.25)))
    i_n = int(np.argmin(np.abs(grid.lat_centers - 1.25)))
    eq_p_jump = float(np.max(np.abs(state.p_sfc_rel_hpa[i_n] - state.p_sfc_rel_hpa[i_s])))
    eq_u_jump_sfc = float(np.max(np.abs(state.surface.u[i_n] - state.surface.u[i_s])))
    eq_v_jump_sfc = float(np.max(np.abs(state.surface.v[i_n] - state.surface.v[i_s])))

    # Polar band vs midlatitude jet ratio (verify no 1/cos(lat) blow-up)
    abs_lat = np.abs(grid.lat_centers)
    mid_mask = (abs_lat >= 30) & (abs_lat <= 60)
    pol_mask = abs_lat >= 80
    upp_mid_max = float(np.max(state.upper.speed[mid_mask, :]))
    upp_pol_max = float(np.max(state.upper.speed[pol_mask, :]))
    sfc_mid_max = float(np.max(state.surface.speed[mid_mask, :]))
    sfc_pol_max = float(np.max(state.surface.speed[pol_mask, :]))

    return {
        "seam_steps": steps,
        "seam_flagged_rows": sum(x["flagged_rows"] for x in steps.values()),
        "seam_max_row_ratio": max(x["max_row_ratio"] for x in steps.values()),
        "max_seam_wind_diff_rel": max_seam_diff,
        "max_seam_pressure_diff_hpa": max_seam_p,
        "equator_max_p_sfc_jump_hpa": eq_p_jump,
        "equator_max_sfc_u_jump_rel": eq_u_jump_sfc,
        "equator_max_sfc_v_jump_rel": eq_v_jump_sfc,
        "upper_midlat_max_rel": upp_mid_max,
        "upper_polar_max_rel": upp_pol_max,
        "upper_polar_to_midlat_ratio": upp_pol_max / max(upp_mid_max, 1e-9),
        "surface_midlat_max_rel": sfc_mid_max,
        "surface_polar_max_rel": sfc_pol_max,
    }


def _select_representative_tiles(world: WorldInput) -> list[dict[str, Any]]:
    """Deterministically pick real representative coastal, inland, mountain and ocean tiles."""
    biomes = world.biome_names or [""] * world.tile_count
    inland = world.continentality if world.continentality is not None else np.full(world.tile_count, np.nan)
    lat = world.lat_deg
    lon = world.lon_deg
    elev = world.elevation_m
    is_l = world.is_land
    is_o = world.is_ocean
    belt = world.belt_lat_deg if world.belt_lat_deg is not None else lat
    amp = world.summer_temp_c - world.winter_temp_c

    def pick(label: str, mask: np.ndarray, score: np.ndarray | None = None) -> dict[str, Any] | None:
        idxs = np.flatnonzero(mask)
        if idxs.size == 0:
            return None
        if score is not None:
            best = int(idxs[int(np.argmax(score[idxs]))])
        else:
            best = int(idxs[0])
        return {
            "role": label,
            "tile_id": int(world.tile_ids[best]),
            "lon_deg": round(float(lon[best]), 3),
            "lat_deg": round(float(lat[best]), 3),
            "belt_lat_deg": round(float(belt[best]), 3),
            "kind": "L" if is_l[best] else ("O" if is_o[best] else "W"),
            "biome": biomes[best],
            "elev_m": round(float(elev[best]), 1),
            "winter_c": round(float(world.winter_temp_c[best]), 2),
            "summer_c": round(float(world.summer_temp_c[best]), 2),
            "inland": None if np.isnan(inland[best]) else round(float(inland[best]), 3),
        }

    specs = [
        ("NH tropical coast", is_l & (lat >= 10) & (lat <= 20) & (inland <= 0.25) & (elev < 300), -elev),
        ("SH tropical coast", is_l & (lat <= -10) & (lat >= -20) & (inland <= 0.25) & (elev < 300), -elev),
        ("NH subtropical coast (monsoon band)", is_l & (lat >= 20) & (lat <= 30) & (inland <= 0.25) & (elev < 300), amp),
        ("NH midlat coast", is_l & (lat >= 35) & (lat <= 50) & (inland <= 0.25) & (elev < 350), -np.abs(lat - 42.0)),
        ("SH midlat coast", is_l & (lat <= -35) & (lat >= -50) & (inland <= 0.25) & (elev < 350), -np.abs(lat + 42.0)),
        ("NH deep inland continental", is_l & (lat >= 35) & (lat <= 55) & (inland >= 0.85), amp),
        ("SH deep inland continental", is_l & (lat <= -25) & (lat >= -50) & (inland >= 0.80), amp),
        ("NH high mountain (>2500m)", is_l & (lat >= 15) & (lat <= 55) & (elev >= 2500), elev),
        ("SH high mountain (>2000m)", is_l & (lat <= -10) & (lat >= -55) & (elev >= 2000), elev),
        ("NH tropical ocean (trades)", is_o & (lat >= 12) & (lat <= 20), -np.abs(lat - 15.0)),
        ("SH tropical ocean (trades)", is_o & (lat <= -12) & (lat >= -20), -np.abs(lat + 15.0)),
        ("NH storm-track ocean", is_o & (lat >= 40) & (lat <= 52), -np.abs(lat - 46.0)),
        ("SH storm-track ocean", is_o & (lat <= -40) & (lat >= -52), -np.abs(lat + 46.0)),
        ("Equator control", (np.abs(lat) < 0.25), -np.abs(lat)),
        ("North polar control", is_l & (lat >= 82), lat),
        ("South polar control", (lat <= -80), -lat),
    ]

    picked: list[dict[str, Any]] = []
    for role, mask, score in specs:
        item = pick(role, mask, score)
        if item is not None:
            picked.append(item)
    return picked


def _build_samples_table(
    tiles: list[dict[str, Any]],
    states: list[AtmosphereDateField],
    grid: PreparedGrid,
) -> list[dict[str, Any]]:
    rows: list[dict[str, Any]] = []
    for t in tiles:
        for st in states:
            q = query_location(st, grid, t["lon_deg"], t["lat_deg"])
            rows.append(
                {
                    "role": t["role"],
                    "tile_id": t["tile_id"],
                    "lon_deg": t["lon_deg"],
                    "lat_deg": t["lat_deg"],
                    "kind": t["kind"],
                    "biome": t["biome"],
                    "elev_m": t["elev_m"],
                    "day_of_year": int(round(st.day_of_year)),
                    "p_sfc_rel_hpa": round(q.pressure_sfc_rel_hpa, 2),
                    "p_upp_rel_hpa": round(q.pressure_upp_rel_hpa, 2),
                    "sfc_speed": round(q.surface.speed, 3),
                    "sfc_from_deg": None if q.surface.source_bearing_deg is None else round(q.surface.source_bearing_deg, 1),
                    "low_speed": round(q.lower.speed, 3),
                    "low_from_deg": None if q.lower.source_bearing_deg is None else round(q.lower.source_bearing_deg, 1),
                    "upp_speed": round(q.upper.speed, 3),
                    "upp_from_deg": None if q.upper.source_bearing_deg is None else round(q.upper.source_bearing_deg, 1),
                    "ctrl_sfc_from_deg": (
                        None
                        if q.shared_control_surface.source_bearing_deg is None
                        else round(q.shared_control_surface.source_bearing_deg, 1)
                    ),
                }
            )
    return rows


def _height_turning_stats(state: AtmosphereDateField) -> dict[str, Any]:
    sl = angular_diff_deg(state.surface.source_bearing_deg, state.lower.source_bearing_deg)
    lu = angular_diff_deg(state.lower.source_bearing_deg, state.upper.source_bearing_deg)
    sl_v = sl[np.isfinite(sl)]
    lu_v = lu[np.isfinite(lu)]
    return {
        "sfc_vs_low_turning_deg": {
            "n": int(sl_v.size),
            "median": float(np.median(sl_v)) if sl_v.size else None,
            "p90": float(np.percentile(sl_v, 90)) if sl_v.size else None,
            "max": float(np.max(sl_v)) if sl_v.size else None,
        },
        "low_vs_upp_turning_deg": {
            "n": int(lu_v.size),
            "median": float(np.median(lu_v)) if lu_v.size else None,
            "p90": float(np.percentile(lu_v, 90)) if lu_v.size else None,
            "max": float(np.max(lu_v)) if lu_v.size else None,
            "pct_gt_45": float(100.0 * np.mean(lu_v > 45.0)) if lu_v.size else None,
        },
    }


def _evaluate_world_summary(
    path: Path,
    cfg: ModelConfig,
    render_maps_dir: Path | None = None,
) -> tuple[dict[str, Any], dict[str, Any], list[dict[str, Any]] | None, list[dict[str, Any]] | None]:
    t0 = time.perf_counter()
    world, inventory = read_planetsmith_tsv(path)
    t_read = time.perf_counter() - t0

    t1 = time.perf_counter()
    grid = prepare_grid(world, cfg)
    t_prep = time.perf_counter() - t1

    lon_2d, lat_2d = np.meshgrid(grid.lon_centers, grid.lat_centers)
    assert world.storm_track_north is not None and world.storm_track_south is not None
    prev_u, prev_v = planetsmith_prevailing_wind(lon_2d, lat_2d, world.storm_track_north, world.storm_track_south)
    prev_bearing = vec_to_bearing_from(prev_u, prev_v, 0.1)

    t2 = time.perf_counter()
    states = [evaluate_date(grid, d, cfg) for d in cfg.sample_days]
    t_eval = time.perf_counter() - t2

    # Belt-only ablation (thermal_enabled=False) verifies single-source belt alignment
    belt_cfg = replace(cfg, thermal_enabled=False, belt_shift_amp_deg=0.0)
    belt_state = evaluate_date(grid, 5.0, belt_cfg)
    belt_only_cmp = {
        "surface": _belt_comparison(belt_state, grid, prev_bearing, "surface"),
        "lower": _belt_comparison(belt_state, grid, prev_bearing, "lower"),
        "upper": _belt_comparison(belt_state, grid, prev_bearing, "upper"),
    }

    date_summaries: list[dict[str, Any]] = []
    for st in states:
        date_summaries.append(
            {
                "day_of_year": st.day_of_year,
                "season_label": st.season_label,
                "phi_nh_land": round(st.phi_nh_land, 4),
                "phi_nh_ocean": round(st.phi_nh_ocean, 4),
                "phi_nh_belt": round(st.phi_nh_belt, 4),
                "belt_shift_deg": round(st.belt_shift_deg, 3),
                "p_sfc_range_hpa": [float(np.min(st.p_sfc_rel_hpa)), float(np.max(st.p_sfc_rel_hpa))],
                "p_low_range_hpa": [float(np.min(st.p_low_rel_hpa)), float(np.max(st.p_low_rel_hpa))],
                "p_upp_range_hpa": [float(np.min(st.p_upp_rel_hpa)), float(np.max(st.p_upp_rel_hpa))],
                "p_therm_range_hpa": [float(np.min(st.p_therm_rel_hpa)), float(np.max(st.p_therm_rel_hpa))],
                "surface": _layer_stats(st.surface, cfg.calm_threshold),
                "lower": _layer_stats(st.lower, cfg.calm_threshold),
                "upper": _layer_stats(st.upper, cfg.calm_threshold),
                "shared_ctrl_surface": _layer_stats(st.shared_ctrl_surface, cfg.calm_threshold),
                "height_turning": _height_turning_stats(st),
                "geometry_checks": _seam_and_geometry_checks(st, grid),
                "vs_prevailing_lower": _belt_comparison(st, grid, prev_bearing, "lower"),
                "vs_prevailing_surface": _belt_comparison(st, grid, prev_bearing, "surface"),
            }
        )

    # Seasonal reversal check between Day 20 (NH summer) and Day 50 (NH winter)
    st_sum = states[1]
    st_win = states[3]
    land_mask = grid.land_frac >= 0.5
    coastal_mask = (grid.land_frac >= 0.15) & (grid.land_frac <= 0.85)
    rev_sfc = angular_diff_deg(st_sum.surface.source_bearing_deg, st_win.surface.source_bearing_deg)
    rev_sfc_land = rev_sfc[land_mask & np.isfinite(rev_sfc)]
    rev_sfc_coast = rev_sfc[coastal_mask & np.isfinite(rev_sfc)]
    rev_low = angular_diff_deg(st_sum.lower.source_bearing_deg, st_win.lower.source_bearing_deg)
    rev_low_land = rev_low[land_mask & np.isfinite(rev_low)]
    dp_land_sum_minus_win = st_sum.p_sfc_rel_hpa[land_mask] - st_win.p_sfc_rel_hpa[land_mask]

    seasonal_changes = {
        "nh_land_summer_minus_winter_p_sfc_hpa_mean": float(
            np.mean(
                (st_sum.p_sfc_rel_hpa - st_win.p_sfc_rel_hpa)[
                    (grid.land_frac >= 0.5) & (grid.lat_centers[:, None] >= 15.0) & (grid.lat_centers[:, None] <= 60.0)
                ]
            )
        )
        if np.any((grid.land_frac >= 0.5) & (grid.lat_centers[:, None] >= 15.0) & (grid.lat_centers[:, None] <= 60.0))
        else None,
        "sh_land_summer_minus_winter_p_sfc_hpa_mean": float(
            np.mean(
                (st_win.p_sfc_rel_hpa - st_sum.p_sfc_rel_hpa)[
                    (grid.land_frac >= 0.5) & (grid.lat_centers[:, None] <= -15.0) & (grid.lat_centers[:, None] >= -60.0)
                ]
            )
        )
        if np.any((grid.land_frac >= 0.5) & (grid.lat_centers[:, None] <= -15.0) & (grid.lat_centers[:, None] >= -60.0))
        else None,
        "land_day20_vs_day50_p_sfc_diff_min_max": [
            float(np.min(dp_land_sum_minus_win)),
            float(np.max(dp_land_sum_minus_win)),
        ],
        "surface_dir_shift_land_median_deg": float(np.median(rev_sfc_land)) if rev_sfc_land.size else None,
        "surface_dir_shift_land_p90_deg": float(np.percentile(rev_sfc_land, 90)) if rev_sfc_land.size else None,
        "surface_dir_shift_coast_median_deg": float(np.median(rev_sfc_coast)) if rev_sfc_coast.size else None,
        "surface_dir_shift_coast_pct_gt_90deg": float(100.0 * np.mean(rev_sfc_coast >= 90.0))
        if rev_sfc_coast.size
        else None,
        "lower_dir_shift_land_median_deg": float(np.median(rev_low_land)) if rev_low_land.size else None,
    }

    map_files: list[str] = []
    t_render = 0.0
    sample_tiles: list[dict[str, Any]] | None = None
    sample_rows: list[dict[str, Any]] | None = None
    if render_maps_dir is not None:
        t3 = time.perf_counter()
        map_files = render_all_1a_maps(grid, states, prev_u, prev_v, render_maps_dir)
        t_render = time.perf_counter() - t3
        sample_tiles = _select_representative_tiles(world)
        sample_rows = _build_samples_table(sample_tiles, states, grid)

    summary = {
        "world_id": world.world_id,
        "input_path": str(path),
        "input_sha256": world.input_sha256,
        "model_revision": cfg.revision,
        "grid_metadata": grid.metadata,
        "timings_sec": {
            "read_tsv": round(t_read, 3),
            "prepare_grid": round(t_prep, 3),
            "evaluate_4_dates": round(t_eval, 3),
            "render_maps": round(t_render, 3),
        },
        "belt_only_ablation_vs_prevailing": belt_only_cmp,
        "seasonal_changes_day20_vs_day50": seasonal_changes,
        "dates": date_summaries,
        "rendered_maps": map_files,
    }
    return inventory, summary, sample_tiles, sample_rows


def main(argv: list[str] | None = None) -> int:
    parser = argparse.ArgumentParser(description="Run Stage 1A offline atmospheric baseline.")
    parser.add_argument("--input", default=DEFAULT_PRIMARY, help="Primary full-world Planetsmith TSV export.")
    parser.add_argument("--out-dir", default=DEFAULT_OUT_DIR, help="Output directory (gitignored).")
    parser.add_argument(
        "--variants",
        action="store_true",
        help="Also run non-tuned verification on dev-family earth30 and earth40 siblings.",
    )
    args = parser.parse_args(argv)

    primary = Path(args.input)
    _guard_not_reserved(primary)
    out_dir = Path(args.out_dir)
    out_dir.mkdir(parents=True, exist_ok=True)
    maps_dir = out_dir / "maps"

    cfg = ModelConfig()
    print(f"[1A] Running {cfg.revision} on {primary} ...")
    inventory, summary, sample_tiles, sample_rows = _evaluate_world_summary(primary, cfg, render_maps_dir=maps_dir)

    manifest = {
        "stage": "1A",
        "model_revision": cfg.revision,
        "git_head": _git_head(),
        "timestamp_utc": datetime.now(timezone.utc).isoformat(),
        "command": " ".join([sys.executable, "-m", "tools.atmosphere.run_1a", *(argv if argv is not None else sys.argv[1:])]),
        "environment": {
            "python": sys.version,
            "platform": platform.platform(),
            "numpy": np.__version__,
            "pillow": PIL.__version__,
        },
        "input_primary": {
            "path": str(primary),
            "sha256": inventory["sha256"],
            "seed": inventory["seed"],
            "row_count": inventory["row_count"],
            "unique_tile_ids": inventory["unique_tile_ids"],
        },
        "config": cfg.to_dict(),
        "output_dir": str(out_dir),
        "rendered_maps": summary["rendered_maps"],
    }

    (out_dir / "manifest.json").write_text(json.dumps(manifest, indent=2), encoding="utf-8")
    (out_dir / "inventory.json").write_text(json.dumps(inventory, indent=2), encoding="utf-8")
    (out_dir / "summary.json").write_text(json.dumps(summary, indent=2), encoding="utf-8")

    if sample_tiles is not None and sample_rows is not None:
        (out_dir / "samples.json").write_text(
            json.dumps({"tiles": sample_tiles, "observations": sample_rows}, indent=2), encoding="utf-8"
        )
        csv_path = out_dir / "samples.csv"
        fieldnames = list(sample_rows[0].keys()) if sample_rows else []
        with csv_path.open("w", newline="", encoding="utf-8") as cf:
            writer = csv.DictWriter(cf, fieldnames=fieldnames)
            writer.writeheader()
            writer.writerows(sample_rows)

    print(
        f"[1A] Primary complete: {inventory['unique_tile_ids']} unique tiles, "
        f"read={summary['timings_sec']['read_tsv']}s, prep={summary['timings_sec']['prepare_grid']}s, "
        f"eval={summary['timings_sec']['evaluate_4_dates']}s, render={summary['timings_sec']['render_maps']}s"
    )
    bo = summary["belt_only_ablation_vs_prevailing"]["lower"]
    for band in ("NH_trades_7_23", "NH_westerlies_37_53", "NH_polar_67_83", "SH_trades_7_23", "SH_westerlies_37_53", "SH_polar_67_83"):
        b = bo[band]
        print(f"  [belt-only lower] {band:22s}: n={b['n']:4d} med={b['median_deg']:5.1f}° p90={b['p90_deg']:5.1f}° <=45°={b['within_45_pct']:5.1f}%")
    d20 = summary["dates"][1]
    print(f"  [seam day 20] max wind diff={d20['geometry_checks']['max_seam_wind_diff_rel']:.2e}, max P diff={d20['geometry_checks']['max_seam_pressure_diff_hpa']:.2e}")
    print(f"  [polar ratio day 20] upper polar/midlat={d20['geometry_checks']['upper_polar_to_midlat_ratio']:.2f}")
    print(f"  [turning day 20] sfc-low med={d20['height_turning']['sfc_vs_low_turning_deg']['median']:.1f}°, low-upp med={d20['height_turning']['low_vs_upp_turning_deg']['median']:.1f}°")
    print(f"  [upper speed day 20] med={d20['upper']['speed_median']:.2f} max={d20['upper']['speed_max']:.2f}")
    print(f"  [surface speed day 20] med={d20['surface']['speed_median']:.2f} max={d20['surface']['speed_max']:.2f} calm={d20['surface']['calm_pct']:.1f}%")

    def seam_flags(result):
        return sum(d["geometry_checks"]["seam_flagged_rows"] for d in result["dates"])

    flagged = seam_flags(summary)
    if args.variants:
        variants_out: list[dict[str, Any]] = []
        for vpath_str in DEFAULT_VARIANTS:
            vpath = Path(vpath_str)
            _guard_not_reserved(vpath)
            if not vpath.exists():
                print(f"[1A] Variant missing, skipping: {vpath}")
                continue
            print(f"[1A] Running non-tuned variant check on {vpath} ...")
            vinv, vsumm, _, _ = _evaluate_world_summary(vpath, cfg, render_maps_dir=None)
            flagged += seam_flags(vsumm)
            variants_out.append(
                {
                    "world_id": vsumm["world_id"],
                    "sha256": vinv["sha256"],
                    "unique_tile_ids": vinv["unique_tile_ids"],
                    "kind_counts": vinv["kind_counts"],
                    "belt_only_lower_core_med_deg": vsumm["belt_only_ablation_vs_prevailing"]["lower"]["ALL_core_bands"]["median_deg"],
                    "full_lower_day20_core_med_deg": vsumm["dates"][1]["vs_prevailing_lower"]["ALL_core_bands"]["median_deg"],
                    "seam_flagged_rows": seam_flags(vsumm),
                    "seam_max_row_ratio": max(d["geometry_checks"]["seam_max_row_ratio"] for d in vsumm["dates"]),
                    "max_seam_wind_diff_day20": vsumm["dates"][1]["geometry_checks"]["max_seam_wind_diff_rel"],
                    "upper_polar_to_midlat_ratio_day20": vsumm["dates"][1]["geometry_checks"]["upper_polar_to_midlat_ratio"],
                    "surface_dir_shift_coast_pct_gt_90": vsumm["seasonal_changes_day20_vs_day50"]["surface_dir_shift_coast_pct_gt_90deg"],
                    "nonfinite_total": sum(
                        d[lyr]["nonfinite_uv_speed"]
                        for d in vsumm["dates"]
                        for lyr in ("surface", "lower", "upper")
                    ),
                }
            )
        (out_dir / "variants_summary.json").write_text(json.dumps(variants_out, indent=2), encoding="utf-8")
        print(f"[1A] Variants summary saved: {len(variants_out)} world(s)")

    print(f"[1A] Cross-seam row comparisons flagged across all dates and worlds: {flagged}")
    return 1 if flagged else 0


if __name__ == "__main__":
    raise SystemExit(main())
