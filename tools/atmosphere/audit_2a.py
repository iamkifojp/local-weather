# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 2A pre-scoring audit: inputs, 2B rainfall source, carried wind-speed checks,
and Arabian Sea / Bay of Bengal pressure-gradient vs wind response.

Strictly read-only against the frozen Phase 1 wind model (SC+M2+I followed by FZ).
"""
from __future__ import annotations

import csv
import json
from pathlib import Path
from typing import Any

import numpy as np

from . import run_1e as e
from . import run_1t6 as six
from . import run_1u as r1u
from .model import spherical_gradient
from .run_1m import _write_csv

p, c, r5 = e.p, e.c, e.r5
S = r1u.SCALES
DEV = tuple(Path(x) for x in r1u.DEV)


def _frozen_fz(grid):
    base = e.frozen(grid)
    return {k: r1u.up.apply(grid, base[k], r1u.up.OPTIONS["FZ"]) for k in e.DAYS}


def _bearing_from_uv(u: float, v: float) -> float | None:
    if not (np.isfinite(u) and np.isfinite(v)) or np.hypot(u, v) < 1e-6:
        return None
    return float(np.degrees(np.arctan2(-u, -v)) % 360.0)


def _bearing_toward_uv(u: float, v: float) -> float | None:
    if not (np.isfinite(u) and np.isfinite(v)) or np.hypot(u, v) < 1e-6:
        return None
    return float(np.degrees(np.arctan2(u, v)) % 360.0)


def _audit_inputs_and_dev_winds() -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    inventory_rows: list[dict[str, Any]] = []
    wind_rows: list[dict[str, Any]] = []
    for path in DEV:
        label = path.stem.removeprefix("full-local-weather-")
        world, grid, inv = e.load_world(path)
        states = _frozen_fz(grid)
        lon2, lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
        area = np.cos(np.radians(lat2))
        mid = (np.abs(lat2) >= 35.0) & (np.abs(lat2) <= 60.0)
        land = grid.land_frac > 0.5
        sea = ~land

        inventory_rows.append(
            dict(
                world=label,
                input_path=str(path),
                sha256=inv["sha256"],
                seed=world.seed,
                tiles=world.tile_count,
                land_tiles=int(world.is_land.sum()),
                ocean_tiles=int(world.is_ocean.sum()),
                other_water_tiles=int(world.is_other_water.sum()),
                supplied_fields="id,lon,lat,belt,kind,winter,summer,inland,moist,east,biome,elev,storm_track_north,storm_track_south",
                absent_fields="hilliness,annual_rainfall_mm,monsoon_strength,coastal_anomaly,rain_shadow",
                habitability_status="unverified (hilliness absent)",
                rainfall_note="moist is aridity index (dimensionless); never invert to annual mm",
            )
        )

        for h in e.HEIGHTS:
            for reg, mask in (("all", mid), ("land", mid & land), ("ocean", mid & sea)):
                if not mask.any():
                    continue
                speeds = np.concatenate([getattr(states[k], h).speed[mask] * S[h] for k in e.DAYS])
                us = np.concatenate([getattr(states[k], h).u[mask] * S[h] for k in e.DAYS])
                w = np.tile(area[mask], len(e.DAYS))
                q10, q50, q90 = (float(x) for x in np.percentile(speeds, [10, 50, 90]))
                wind_rows.append(
                    dict(
                        world=label,
                        height=h,
                        band="35-60_abs",
                        surface_type=reg,
                        cells=int(mask.sum()),
                        mean_ms=float(np.average(speeds, weights=w)),
                        p10_ms=q10,
                        p50_ms=q50,
                        p90_ms=q90,
                        mean_u_ms=float(np.average(us, weights=w)),
                        eastward_share=float(np.average(us > 0.0, weights=w)),
                    )
                )
    return inventory_rows, wind_rows


def _audit_earth() -> tuple[
    list[dict[str, Any]],
    list[dict[str, Any]],
    list[dict[str, Any]],
]:
    data, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, _, _ = p.build_earth_inputs(data, cache, ref)
    obs = p.reference_fields(ref, grid)
    lon2, lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat2))
    sea = grid.land_frac <= 0.5
    land = ~sea

    states = _frozen_fz(grid)

    # 1. Midlatitude 850 hPa ocean speed shortfall (FZ vs ERA5)
    ocean_850_rows: list[dict[str, Any]] = []
    bands = [
        ("40-60N", (lat2 >= 40.0) & (lat2 < 60.0)),
        ("40-60S", (lat2 >= -60.0) & (lat2 < -40.0)),
        ("35-60N", (lat2 >= 35.0) & (lat2 < 60.0)),
        ("35-60S", (lat2 >= -60.0) & (lat2 < -35.0)),
    ]
    for bname, bmask in bands:
        m = sea & bmask
        for k, season in zip(e.DAYS, e.SEASON):
            sp_m = states[k].lower.speed[m] * S["lower"]
            sp_o = np.hypot(obs[k]["u850"][m], obs[k]["v850"][m])
            w = area[m]
            mm = float(np.average(sp_m, weights=w))
            mo = float(np.average(sp_o, weights=w))
            p95_m = float(np.percentile(sp_m, 95))
            p95_o = float(np.percentile(sp_o, 95))
            ocean_850_rows.append(
                dict(
                    band=bname,
                    season=season,
                    cells=int(m.sum()),
                    fz_mean_ms=mm,
                    era5_mean_ms=mo,
                    ratio_mean=mm / mo if mo > 0 else float("nan"),
                    shortfall_pct=(1.0 - mm / mo) * 100.0 if mo > 0 else float("nan"),
                    fz_p95_ms=p95_m,
                    era5_p95_ms=p95_o,
                )
            )

    # 2. Reproduce 1.36x 250 hPa speed ratio with Planetsmith latitude profile
    from dataclasses import replace

    temps = [f"t_sl_{a}{b}" for a in ("", "land_", "water_") for b in ("winter", "summer")]
    other_grid = e.load_world(DEV[1])[1]  # 11-dev-earth30 (same as review_assumptions.py)
    zmean = lambda g: (0.5 * (g.t_sl_winter + g.t_sl_summer)).mean(axis=1, keepdims=True)
    ps_grid = replace(grid, **{f: getattr(grid, f) - zmean(grid) + zmean(other_grid) for f in temps})
    ps_states = _frozen_fz(ps_grid)

    upper_rows: list[dict[str, Any]] = []
    mid = (np.abs(lat2) >= 35.0) & (np.abs(lat2) <= 60.0)
    truth_u = np.array([[obs[k][q + "250"] for q in "uv"] for k in e.DAYS])
    truth_sp = np.hypot(truth_u[:, 0], truth_u[:, 1])
    for label, st_map in (("Earth_FZ", states), ("Earth_FZ_PlanetsmithProfile", ps_states)):
        mod_u = np.array([[getattr(st_map[k].upper, q) * S["upper"] for q in "uv"] for k in e.DAYS])
        mod_sp = np.hypot(mod_u[:, 0], mod_u[:, 1])
        for reg, m in (("world", land | sea), ("mid_35_60", mid)):
            w4 = np.broadcast_to(area, mod_sp.shape)
            m4 = np.broadcast_to(m, mod_sp.shape)
            mm = float(np.average(mod_sp[m4], weights=w4[m4]))
            mo = float(np.average(truth_sp[m4], weights=w4[m4]))
            sc = r5.score(mod_u, truth_u, m, area, range(4))
            upper_rows.append(
                dict(
                    arm=label,
                    region=reg,
                    fz_mean_ms=mm,
                    era5_mean_ms=mo,
                    speed_ratio=mm / mo if mo > 0 else float("nan"),
                    within45=sc["within45"],
                    opposed=sc["opposed"],
                )
            )

    # 3. Arabian Sea & Bay of Bengal pressure gradient vs wind response
    regions = six._region_masks(lat2, lon2, sea, land)
    monsoon_rows: list[dict[str, Any]] = []
    raw_data, raw_la, raw_lo, _ = ref
    for reg_name in ("Arabian Sea", "Bay of Bengal"):
        rmask = regions[reg_name]
        for k, season in zip(e.DAYS, e.SEASON):
            month_idx = {5: 2, 20: 5, 35: 8, 50: 11}[k]  # MAM/JJA/SON/DJF center months
            msl_obs = c.interpolate(raw_data["msl"][month_idx], raw_la, raw_lo, lat2, lon2)
            gx_mo, gy_mo = spherical_gradient(states[k].p_sfc_rel_hpa, grid.lat_centers, grid.config.grid_deg)
            gx_eo, gy_eo = spherical_gradient(msl_obs, grid.lat_centers, grid.config.grid_deg)
            gm_mo = np.hypot(gx_mo, gy_mo)
            gm_eo = np.hypot(gx_eo, gy_eo)

            # Surface wind & gradient stats
            um = states[k].surface.u * S["surface"]
            vm = states[k].surface.v * S["surface"]
            uo = obs[k]["u10"]
            vo = obs[k]["v10"]
            w = area[rmask]

            w_m = np.array([[um, vm]])
            w_o = np.array([[uo, vo]])
            sc_sfc = r5.score(w_m, w_o, rmask, area, [0])

            sp_m = float(np.average(np.hypot(um[rmask], vm[rmask]), weights=w))
            sp_o = float(np.average(np.hypot(uo[rmask], vo[rmask]), weights=w))
            grad_m = float(np.average(gm_mo[rmask], weights=w))
            grad_o = float(np.average(gm_eo[rmask], weights=w))
            # Force direction points down-gradient (-gx, -gy)
            fgx_m, fgy_m = float(np.average(-gx_mo[rmask], weights=w)), float(np.average(-gy_mo[rmask], weights=w))
            fgx_o, fgy_o = float(np.average(-gx_eo[rmask], weights=w)), float(np.average(-gy_eo[rmask], weights=w))
            force_m_deg = _bearing_toward_uv(fgx_m, fgy_m)
            force_o_deg = _bearing_toward_uv(fgx_o, fgy_o)
            wind_m_deg = _bearing_from_uv(float(np.average(um[rmask], weights=w)), float(np.average(vm[rmask], weights=w)))
            wind_o_deg = _bearing_from_uv(float(np.average(uo[rmask], weights=w)), float(np.average(vo[rmask], weights=w)))

            monsoon_rows.append(
                dict(
                    region=reg_name,
                    height="surface",
                    season=season,
                    cells=int(rmask.sum()),
                    model_grad_hpa_deg=grad_m,
                    era5_grad_hpa_deg=grad_o,
                    grad_ratio=grad_m / grad_o if grad_o > 0 else float("nan"),
                    model_force_toward_deg=force_m_deg,
                    era5_force_toward_deg=force_o_deg,
                    model_speed_ms=sp_m,
                    era5_speed_ms=sp_o,
                    model_wind_from_deg=wind_m_deg,
                    era5_wind_from_deg=wind_o_deg,
                    model_response_ms_per_grad=sp_m / grad_m if grad_m > 0 else float("nan"),
                    era5_response_ms_per_grad=sp_o / grad_o if grad_o > 0 else float("nan"),
                    within45=sc_sfc["within45"],
                    reversed_over90=sc_sfc["opposed"],
                )
            )

            # 850 hPa wind stats (model p_low gradient reported; ERA5 z850 not needed for wind comparison)
            gx_l, gy_l = spherical_gradient(states[k].p_low_rel_hpa, grid.lat_centers, grid.config.grid_deg)
            gm_l = np.hypot(gx_l, gy_l)
            ulm = states[k].lower.u * S["lower"]
            vlm = states[k].lower.v * S["lower"]
            ulo = obs[k]["u850"]
            vlo = obs[k]["v850"]
            sc_l = r5.score(np.array([[ulm, vlm]]), np.array([[ulo, vlo]]), rmask, area, [0])
            spl_m = float(np.average(np.hypot(ulm[rmask], vlm[rmask]), weights=w))
            spl_o = float(np.average(np.hypot(ulo[rmask], vlo[rmask]), weights=w))
            grad_l = float(np.average(gm_l[rmask], weights=w))
            monsoon_rows.append(
                dict(
                    region=reg_name,
                    height="850hPa",
                    season=season,
                    cells=int(rmask.sum()),
                    model_grad_hpa_deg=grad_l,
                    era5_grad_hpa_deg=None,
                    grad_ratio=None,
                    model_force_toward_deg=_bearing_toward_uv(
                        float(np.average(-gx_l[rmask], weights=w)),
                        float(np.average(-gy_l[rmask], weights=w)),
                    ),
                    era5_force_toward_deg=None,
                    model_speed_ms=spl_m,
                    era5_speed_ms=spl_o,
                    model_wind_from_deg=_bearing_from_uv(float(np.average(ulm[rmask], weights=w)), float(np.average(vlm[rmask], weights=w))),
                    era5_wind_from_deg=_bearing_from_uv(float(np.average(ulo[rmask], weights=w)), float(np.average(vlo[rmask], weights=w))),
                    model_response_ms_per_grad=spl_m / grad_l if grad_l > 0 else float("nan"),
                    era5_response_ms_per_grad=None,
                    within45=sc_l["within45"],
                    reversed_over90=sc_l["opposed"],
                )
            )
    return ocean_850_rows, upper_rows, monsoon_rows


def run_audit(out_dir: Path) -> dict[str, Any]:
    out_dir.mkdir(parents=True, exist_ok=True)
    inv_rows, dev_wind_rows = _audit_inputs_and_dev_winds()
    ocean_850, upper_profile, monsoon_resp = _audit_earth()

    _write_csv(out_dir / "audit_inventory.csv", inv_rows)
    _write_csv(out_dir / "audit_dev_winds.csv", dev_wind_rows)
    _write_csv(out_dir / "audit_850_ocean.csv", ocean_850)
    _write_csv(out_dir / "audit_250_profile.csv", upper_profile)
    _write_csv(out_dir / "audit_monsoon_response.csv", monsoon_resp)

    summary = {
        "scales_used": S,
        "inventory": inv_rows,
        "rainfall_source_for_2b": {
            "exists_in_local_full_exports": False,
            "checked_files": [
                ".local/11g-typhoon/full-local-weather-11-dev.tsv (12 cols, omits annual mm)",
                ".local/11g-typhoon/full-local-weather-11-dev-earth30.tsv (12 cols, omits annual mm)",
                ".local/11g-typhoon/full-local-weather-11-dev-earth40.tsv (12 cols, omits annual mm)",
                ".local/11a/fixtures/meta-core.json (50% coverage, 9 tiles only)",
            ],
            "runtime_source": "SurfaceTile.rainfall via src/Game/TileClimateReader.cs:46 (mm/year)",
            "recommendation": (
                "In 2B, perform one read-only windowed RimWorld calibration export for "
                "11-dev, 11-dev-earth30, and 11-dev-earth40 at 100% coverage containing "
                "id, lon, lat, kind, rainfall_mm, hilliness, monsoon_strength, coastal_anomaly, "
                "rain_shadow; join by (world_id, tile_id) and verify lon/lat/kind match."
            ),
        },
        "nh_850_ocean_shortfall_pct": {
            r["season"]: round(r["shortfall_pct"], 1)
            for r in ocean_850
            if r["band"] == "40-60N"
        },
        "upper_250_planetsmith_ratio_world": next(
            r["speed_ratio"]
            for r in upper_profile
            if r["arm"] == "Earth_FZ_PlanetsmithProfile" and r["region"] == "world"
        ),
    }
    (out_dir / "audit_summary.json").write_text(json.dumps(summary, indent=2) + "\n", encoding="utf-8")
    return summary
