# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T-6 runner: equatorial wind and monsoon timing.

See docs/atmosphere/1t6-equator-monsoon.md. Use --check for structural verification
without ERA5 scoring. Refuses to overwrite .local/atmosphere/1t6/results.json.
"""
from __future__ import annotations

from dataclasses import asdict, replace
import json
from pathlib import Path
import subprocess
import sys

import numpy as np

from . import equator_1t6 as eq, ice_1t5, run_1c as c, run_1t as t, run_1t4 as four, run_1t5 as r5
from .model import PreparedGrid
from .run_1m import _write_csv

p, DAYS, SEASON = t.p, r5.DAYS, ("MAM", "JJA", "SON", "DJF")
OUT = Path(".local/atmosphere/1t6")
MAX_MIRROR_ERR = 1e-11
SEASONS_KEYS = ("Arabian Sea", "Bay of Bengal")


def _flip_grid_ns(grid: PreparedGrid) -> PreparedGrid:
    """Mirror a PreparedGrid north-south for hemisphere symmetry verification."""
    return replace(
        grid,
        tile_count=grid.tile_count[::-1, :].copy(),
        land_frac=grid.land_frac[::-1, :].copy(),
        ocean_frac=grid.ocean_frac[::-1, :].copy(),
        other_water_frac=grid.other_water_frac[::-1, :].copy(),
        elev_mean_m=grid.elev_mean_m[::-1, :].copy(),
        land_elev_m=grid.land_elev_m[::-1, :].copy(),
        elev_std_m=grid.elev_std_m[::-1, :].copy(),
        t_sl_winter=grid.t_sl_winter[::-1, :].copy(),
        t_sl_summer=grid.t_sl_summer[::-1, :].copy(),
        t_sl_land_winter=grid.t_sl_land_winter[::-1, :].copy(),
        t_sl_land_summer=grid.t_sl_land_summer[::-1, :].copy(),
        t_sl_water_winter=grid.t_sl_water_winter[::-1, :].copy(),
        t_sl_water_summer=grid.t_sl_water_summer[::-1, :].copy(),
        belt_lat_grid=-grid.belt_lat_grid[::-1, :].copy(),
    )


def _base_o3(dates):
    _, _, u2 = t.o._base_fields(dates)
    o3, anoms, _ = t.o.o1o.evaluate_ocean_coupled(dates, u2, t.O3, p.CFG)
    return o3, anoms


def _wind_bearing_str(u, v, m, area):
    u_m = float(np.average(u[m], weights=area[m]))
    v_m = float(np.average(v[m], weights=area[m]))
    return f"{np.hypot(u_m, v_m):.2f}@{np.degrees(np.arctan2(-u_m, -v_m)) % 360:03.0f}"


def _region_masks(lat, lon, sea, land):
    def box(*b):
        return p.region_mask(lat, lon, b)

    return {
        "Arabian Sea": sea & box(50, 75, 5, 25),
        "Bay of Bengal": sea & box(80, 98, 5, 22),
        "India land": land & box(70, 90, 8, 28),
        "Equatorial sea 8S-8N": sea & (np.abs(lat) <= 8),
        "Equatorial Pacific": sea & box(160, -85, -8, 8),
        "Trades sea 10-25": sea & (np.abs(lat) >= 10) & (np.abs(lat) <= 25),
        "Antarctica": land & (lat < -60),
        "Greenland": land & (lat > 59) & (lon > -75) & (lon < -10),
        "World": np.ones_like(sea, dtype=bool),
    }


def _ranking_masks(lat, lon, sea, land):
    def box(*b):
        return p.region_mask(lat, lon, b)

    return {
        "Arabian Sea": sea & box(50, 75, 5, 25),
        "Bay of Bengal": sea & box(80, 98, 5, 22),
        "India land": land & box(70, 90, 8, 28),
        "Equatorial Pacific": sea & box(160, -85, -8, 8),
        "Equatorial Atlantic": sea & box(-45, 5, -8, 8),
        "Equatorial Indian": sea & box(45, 100, -8, 8),
        "Maritime Continent": box(95, 155, -10, 10),
        "Amazon / Eq S America": land & box(-75, -45, -10, 8),
        "Congo / Eq Africa": land & box(10, 35, -8, 8),
        "West Africa land": land & box(-15, 10, 5, 15),
        "Northern Australia": box(120, 145, -20, -10),
        "Japan": box(128, 146, 30, 45),
        "East Asia land": land & box(100, 130, 20, 45),
        "SE Asia / S China Sea": sea & box(102, 125, 0, 22),
        "Mediterranean": box(-6, 36, 30, 46),
        "Central Asia land": land & box(50, 88, 35, 55),
        "Sahara / Arabia": land & box(-15, 58, 15, 32),
        "North Pacific trades": sea & box(-170, -120, 10, 20),
        "North Atlantic trades": sea & box(-55, -25, 10, 20),
        "South Pacific trades": sea & box(-150, -100, -20, -10),
        "South Atlantic trades": sea & box(-30, 5, -22, -8),
        "North Atlantic westerlies": sea & box(-50, -10, 42, 57),
        "North Pacific westerlies": sea & box(160, -140, 38, 52),
        "Southern Ocean westerlies": sea & (lat >= -60) & (lat <= -40),
        "North America land": land & box(-130, -70, 25, 55),
        "Europe land": land & box(-10, 40, 45, 65),
        "Southern Africa land": land & box(12, 36, -34, -15),
        "Southern S America land": land & box(-75, -52, -55, -25),
        "Antarctica": land & (lat < -60),
        "Greenland region": land & (lat > 59) & (lon > -75) & (lon < -10),
        "World": np.ones_like(sea, dtype=bool),
    }


def adjusted_annual(grid, anomalies):
    return p.annual_mean(t.o.o1o.apply_ocean_grid(grid, anomalies[0], t.O3.alpha_air))


def inherited(options, grid):
    ice = ice_1t5.ice_weight(grid)

    def adapter(eo, mo):
        def run(g, state, annual, observed):
            return eq.apply(g, state, annual, eo, mo, ice=ice if observed else None,
                            ref_grid=grid if observed else None)
        return run

    return four.run_inherited({name: adapter(*pair) for name, pair in options.items()}, with_annual=True)


def run_structural_checks(grid: PreparedGrid, annual: np.ndarray, combos=None) -> dict[str, float]:
    """Verify finiteness, seams, cutoff, solstice parity, lam=0 equivalence, and mirror symmetry."""
    dates = {d: (grid, annual) for d in DAYS}
    o3, anomalies = _base_o3(dates)
    raw_annual = annual
    annual = adjusted_annual(grid, anomalies)
    baseline = {d: ice_1t5.apply(grid, o3[d], ice_1t5.OPTIONS[3]) for d in DAYS}
    lat = grid.lat_centers
    outside = (np.abs(lat) >= eq.EQ_CUTOFF_DEG)[:, None]

    # 1. Exact agreement with solve_damped_wind when lam0 = 0 (E2_drag_only)
    drag_only = eq.EQUATOR_DIAGNOSTICS[1]
    assert drag_only.name == "E2_drag_only"
    max_lam0_diff = 0.0
    for d in DAYS:
        st_d = eq.apply(grid, o3[d], annual, eq_opt=drag_only)
        gx_hg, gy_hg, r_base_hg = eq._high_ground_terms(grid, o3[d])
        t_old = eq.R_EQ_SFC * np.exp(-((lat / grid.config.eq_damping_width_deg) ** 2))[:, None]
        t_new = t_old * (1.0 - drag_only.c_r * eq._eq_bump(lat, drag_only.l_r)[:, None])
        w_ref = eq.solve_damped_wind(gx_hg, gy_hg, lat, np.sqrt(r_base_hg**2 + t_new**2), grid.config)
        eq_m = (np.abs(lat) < eq.EQ_CUTOFF_DEG)[:, None]
        max_lam0_diff = max(
            max_lam0_diff,
            float(np.max(np.abs(st_d.surface.u - np.where(eq_m, w_ref.u, baseline[d].surface.u)))),
            float(np.max(np.abs(st_d.surface.v - np.where(eq_m, w_ref.v, baseline[d].surface.v)))),
        )
    if max_lam0_diff > 1e-13:
        raise ValueError(f"E2_drag_only diverged from solve_damped_wind: {max_lam0_diff}")

    # 2. Earth checks: finite, seams, |lat| >= 20 exact zero, solstice parity
    combos = combos or (
        *[(opt, None) for opt in eq.EQUATOR_OPTIONS],
        *[(None, opt) for opt in eq.MONSOON_OPTIONS],
        *((e, m) for e in eq.EQUATOR_OPTIONS for m in eq.MONSOON_OPTIONS),
    )
    max_outside_diff = 0.0
    max_solstice_diff = 0.0
    for eq_opt, mon_opt in combos:
        label = f"{eq_opt.name if eq_opt else 'none'}+{mon_opt.name if mon_opt else 'none'}"
        for d in DAYS:
            st = eq.apply(grid, o3[d], annual, eq_opt=eq_opt, mon_opt=mon_opt)
            h = p.health(grid, st)
            if h["nonfinite"] > 0 or h["seams"] > 0:
                raise ValueError(f"Health/seam failure on Earth {label} day {d}: {h}")
            if eq_opt is not None:
                control = eq.apply(grid, o3[d], annual, mon_opt=mon_opt)
                dp = float(np.max(np.abs(st.p_sfc_rel_hpa[outside[:, 0]] - control.p_sfc_rel_hpa[outside[:, 0]])))
                du = float(np.max(np.abs(st.surface.u[outside[:, 0]] - control.surface.u[outside[:, 0]])))
                dv = float(np.max(np.abs(st.surface.v[outside[:, 0]] - control.surface.v[outside[:, 0]])))
                max_outside_diff = max(max_outside_diff, dp, du, dv)
                if max(dp, du, dv) != 0.0:
                    raise ValueError(f"{label} leaked outside |lat| >= 20 on day {d}: dp={dp}, du={du}, dv={dv}")
            if mon_opt is not None and d in (20, 50):
                control = eq.apply(grid, o3[d], annual, eq_opt=eq_opt)
                for attr in ("p_sfc_rel_hpa", "p_low_rel_hpa", "p_upp_rel_hpa"):
                    diff = float(np.max(np.abs(getattr(st, attr) - getattr(control, attr))))
                    max_solstice_diff = max(max_solstice_diff, diff)
                    if diff != 0.0:
                        raise ValueError(f"{label} altered solstice {attr} on day {d}: {diff}")
                for layer in ("surface", "lower", "upper"):
                    for comp in ("u", "v"):
                        diff = float(
                            np.max(np.abs(getattr(getattr(st, layer), comp) - getattr(getattr(control, layer), comp)))
                        )
                        max_solstice_diff = max(max_solstice_diff, diff)
                        if diff != 0.0:
                            raise ValueError(f"{label} altered solstice {layer}.{comp} on day {d}: {diff}")

    # 3. Hemisphere mirror symmetry on Earth grid (compare added delta against baseline mirror err)
    g_flip = _flip_grid_ns(grid)
    ann_flip = raw_annual[::-1, :].copy()
    o3_flip, flipped = _base_o3({d: (g_flip, ann_flip) for d in DAYS})
    ann_flip = adjusted_annual(g_flip, flipped)
    max_mirror_err = 0.0
    max_base_mirror_err = 0.0
    for d in DAYS:
        d_flip = (d + 30) % 60
        b_orig = ice_1t5.apply(grid, o3[d], ice_1t5.OPTIONS[3])
        b_flip = ice_1t5.apply(g_flip, o3_flip[d_flip], ice_1t5.OPTIONS[3])
        max_base_mirror_err = max(
            max_base_mirror_err,
            float(np.max(np.abs(b_flip.p_sfc_rel_hpa - b_orig.p_sfc_rel_hpa[::-1, :]))),
            float(np.max(np.abs(b_flip.surface.u - b_orig.surface.u[::-1, :]))),
            float(np.max(np.abs(b_flip.surface.v + b_orig.surface.v[::-1, :]))),
        )
    for eq_opt, mon_opt in combos:
        label = f"{eq_opt.name if eq_opt else 'none'}+{mon_opt.name if mon_opt else 'none'}"
        for d in DAYS:
            d_flip = (d + 30) % 60
            b_orig = ice_1t5.apply(grid, o3[d], ice_1t5.OPTIONS[3])
            b_flip = ice_1t5.apply(g_flip, o3_flip[d_flip], ice_1t5.OPTIONS[3])
            s_orig = eq.apply(grid, o3[d], annual, eq_opt=eq_opt, mon_opt=mon_opt)
            s_flip = eq.apply(g_flip, o3_flip[d_flip], ann_flip, eq_opt=eq_opt, mon_opt=mon_opt)
            dp_o = s_orig.p_sfc_rel_hpa - b_orig.p_sfc_rel_hpa
            dp_f = s_flip.p_sfc_rel_hpa - b_flip.p_sfc_rel_hpa
            du_o = s_orig.surface.u - b_orig.surface.u
            du_f = s_flip.surface.u - b_flip.surface.u
            dv_o = s_orig.surface.v - b_orig.surface.v
            dv_f = s_flip.surface.v - b_flip.surface.v
            ep = float(np.max(np.abs(dp_f - dp_o[::-1, :])))
            eu = float(np.max(np.abs(du_f - du_o[::-1, :])))
            ev = float(np.max(np.abs(dv_f + dv_o[::-1, :])))
            err = max(ep, eu, ev)
            max_mirror_err = max(max_mirror_err, err)
            if err >= 1e-7:
                raise ValueError(f"Mirror symmetry violated for {label} day {d}->{d_flip}: ep={ep}, eu={eu}, ev={ev}")

    # 4. Development worlds: finite & 0 seams
    for path in map(Path, p.DEV_WORLDS):
        p._guard_not_reserved(path)
        w, _ = p.read_planetsmith_tsv(path)
        g = p.prepare_grid(w, p.CFG)
        ann = p.annual_mean(g)
        o3_d, anomalies = _base_o3({d: (g, ann) for d in DAYS})
        ann = adjusted_annual(g, anomalies)
        for eq_opt, mon_opt in combos:
            label = f"{eq_opt.name if eq_opt else 'none'}+{mon_opt.name if mon_opt else 'none'}"
            for d in DAYS:
                st = eq.apply(g, o3_d[d], ann, eq_opt=eq_opt, mon_opt=mon_opt)
                h = p.health(g, st)
                if h["nonfinite"] > 0 or h["seams"] > 0:
                    raise ValueError(f"Health/seam failure on {path.name} {label} day {d}: {h}")

    return dict(
        max_lam0_diff=max_lam0_diff,
        max_outside_diff=max_outside_diff,
        max_solstice_diff=max_solstice_diff,
        max_base_mirror_err=max_base_mirror_err,
        max_mirror_err=max_mirror_err,
    )


def _score_candidate(name: str, states: dict, scales: dict, truth_by_h: dict, regions: dict, area: np.ndarray,
                     base_scores: dict | None, inherited_ok: bool) -> dict:
    w_sfc = r5.vectors(states, scales["surface"])
    w_low = np.array([[states[d].lower.u * scales["lower"], states[d].lower.v * scales["lower"]] for d in DAYS])
    w_upp = np.array([[states[d].upper.u * scales["upper"], states[d].upper.v * scales["upper"]] for d in DAYS])

    sc = {}
    for rname, m in regions.items():
        all_s = r5.score(w_sfc, truth_by_h["surface"], m, area)
        per_s = [r5.score(w_sfc, truth_by_h["surface"], m, area, [k]) for k in range(4)]
        sc[rname] = dict(
            all=all_s["within45"],
            all_speed=all_s["speed"],
            all_ref_speed=all_s["ref_speed"],
            seasons={s: dict(within45=per_s[k]["within45"], speed=per_s[k]["speed"], ref_speed=per_s[k]["ref_speed"])
                     for k, s in enumerate(SEASON)},
        )

    eq_m = regions["Equatorial sea 8S-8N"]
    aloft = {
        "lower": r5.score(w_low, truth_by_h["lower"], eq_m, area)["within45"],
        "upper": r5.score(w_upp, truth_by_h["upper"], eq_m, area)["within45"],
    }

    checks = {}
    if base_scores is not None:
        bs = base_scores["regions"]
        ba = base_scores["aloft"]
        checks = {
            "eq_sea_all>=60": sc["Equatorial sea 8S-8N"]["all"] >= 0.60,
            "eq_sea_MAM_not_lower": sc["Equatorial sea 8S-8N"]["seasons"]["MAM"]["within45"] >= bs["Equatorial sea 8S-8N"]["seasons"]["MAM"]["within45"] - 1e-12,
            "eq_sea_JJA_not_lower": sc["Equatorial sea 8S-8N"]["seasons"]["JJA"]["within45"] >= bs["Equatorial sea 8S-8N"]["seasons"]["JJA"]["within45"] - 1e-12,
            "eq_sea_SON_not_lower": sc["Equatorial sea 8S-8N"]["seasons"]["SON"]["within45"] >= bs["Equatorial sea 8S-8N"]["seasons"]["SON"]["within45"] - 1e-12,
            "eq_sea_DJF>=45": sc["Equatorial sea 8S-8N"]["seasons"]["DJF"]["within45"] >= 0.45,
            "eq_pacific>=50": sc["Equatorial Pacific"]["all"] >= 0.50,
            "bob_MAM>=50": sc["Bay of Bengal"]["seasons"]["MAM"]["within45"] >= 0.50,
            "bob_SON>=50": sc["Bay of Bengal"]["seasons"]["SON"]["within45"] >= 0.50,
            "as_MAM>=50": sc["Arabian Sea"]["seasons"]["MAM"]["within45"] >= 0.50,
            "as_SON>=50": sc["Arabian Sea"]["seasons"]["SON"]["within45"] >= 0.50,
            "india_MAM>=50": sc["India land"]["seasons"]["MAM"]["within45"] >= 0.50,
            "bob_JJA_within5": sc["Bay of Bengal"]["seasons"]["JJA"]["within45"] >= bs["Bay of Bengal"]["seasons"]["JJA"]["within45"] - 0.05 - 1e-12,
            "bob_DJF_within5": sc["Bay of Bengal"]["seasons"]["DJF"]["within45"] >= bs["Bay of Bengal"]["seasons"]["DJF"]["within45"] - 0.05 - 1e-12,
            "as_JJA_within5": sc["Arabian Sea"]["seasons"]["JJA"]["within45"] >= bs["Arabian Sea"]["seasons"]["JJA"]["within45"] - 0.05 - 1e-12,
            "as_DJF_within5": sc["Arabian Sea"]["seasons"]["DJF"]["within45"] >= bs["Arabian Sea"]["seasons"]["DJF"]["within45"] - 0.05 - 1e-12,
            "trades>=86": sc["Trades sea 10-25"]["all"] >= 0.86,
            "antarctica_within2": sc["Antarctica"]["all"] >= bs["Antarctica"]["all"] - 0.02 - 1e-12,
            "greenland_within2": sc["Greenland"]["all"] >= bs["Greenland"]["all"] - 0.02 - 1e-12,
            "world_not_lower": sc["World"]["all"] >= bs["World"]["all"] - 1e-12,
            "eq_850_within2": aloft["lower"] >= ba["lower"] - 0.02 - 1e-12,
            "eq_250_within2": aloft["upper"] >= ba["upper"] - 0.02 - 1e-12,
            "inherited_14": bool(inherited_ok),
        }

    return dict(name=name, regions=sc, aloft=aloft, checks=checks, all_passed=all(checks.values()) if checks else None)


_EQ_GUARDS = (
    "eq_sea_all>=60", "eq_sea_MAM_not_lower", "eq_sea_JJA_not_lower", "eq_sea_SON_not_lower",
    "eq_sea_DJF>=45", "eq_pacific>=50", "trades>=86", "antarctica_within2", "greenland_within2",
    "world_not_lower", "eq_850_within2", "eq_250_within2", "inherited_14",
)
_MON_GUARDS = (
    "bob_MAM>=50", "bob_SON>=50", "as_MAM>=50", "as_SON>=50", "india_MAM>=50",
    "bob_JJA_within5", "bob_DJF_within5", "as_JJA_within5", "as_DJF_within5",
    "trades>=86", "antarctica_within2", "greenland_within2", "world_not_lower",
    "eq_850_within2", "eq_250_within2", "inherited_14",
)


def _select_best(opts, results, guard_keys, metric_fn):
    def rank(opt):
        res = results[opt.name]
        missed = sum(1 for k in guard_keys if not res["checks"][k])
        return (-missed, metric_fn(res))
    return max(opts, key=rank)


def _monthly_table(grid, ref, annual, anoms, scales, eq_opt, mon_opt, regions, area, lat, lon):
    """Month-by-month Arabian Sea & Bay of Bengal surface winds using annual O3 SST anomaly."""
    data, la, lo, _ = ref
    g_o3 = t.o.o1o.apply_ocean_grid(grid, anoms[0], t.O3.alpha_air)
    ann_mod = p.annual_mean(g_o3)
    rows = []
    for month in range(12):
        day = (20 + 5 * (month - 6)) % 60
        base_d = p.p1p.evaluate_1p_date(g_o3, day, p.CFG, t.o.o1o.P3, annual=ann_mod)
        o3_d = t.o.o1o.u_reg.apply(g_o3, base_d, ann_mod, t.o.o1o.U2)
        st_final = ice_1t5.apply(grid, o3_d, ice_1t5.OPTIONS[3])
        st_new = eq.apply(grid, o3_d, ann_mod, eq_opt=eq_opt, mon_opt=mon_opt, ref_grid=grid)
        u_obs = c.interpolate(data["u10"][month], la, lo, lat, lon)
        v_obs = c.interpolate(data["v10"][month], la, lo, lat, lon)
        for rname in SEASONS_KEYS:
            m = regions[rname]
            sc = scales["surface"]
            wf = np.array([[st_final.surface.u * sc, st_final.surface.v * sc]])
            wn = np.array([[st_new.surface.u * sc, st_new.surface.v * sc]])
            wo = np.array([[u_obs, v_obs]])
            rows.append(dict(
                month=month + 1,
                day=day,
                region=rname,
                era5=_wind_bearing_str(u_obs, v_obs, m, area),
                final=_wind_bearing_str(st_final.surface.u * sc, st_final.surface.v * sc, m, area),
                final_within45=r5.score(wf, wo, m, area, [0])["within45"],
                candidate=_wind_bearing_str(st_new.surface.u * sc, st_new.surface.v * sc, m, area),
                candidate_within45=r5.score(wn, wo, m, area, [0])["within45"],
            ))
    return rows


def _dev_changes(scales, eq_opt, mon_opt):
    rows = []
    sc = scales["surface"]
    for path in map(Path, p.DEV_WORLDS):
        p._guard_not_reserved(path)
        w, _ = p.read_planetsmith_tsv(path)
        g = p.prepare_grid(w, p.CFG)
        ann = p.annual_mean(g)
        o3_d, anomalies = _base_o3({d: (g, ann) for d in DAYS})
        ann = adjusted_annual(g, anomalies)
        lat = np.broadcast_to(g.lat_centers[:, None], g.land_frac.shape)
        sea = g.land_frac <= 0.5
        eq_m = sea & (np.abs(lat) <= 8)
        sh_m = sea & (np.abs(lat) >= 5) & (np.abs(lat) <= 25)
        wname = path.stem.removeprefix("full-local-weather-")
        for d, sname in zip(DAYS, SEASON):
            sf = ice_1t5.apply(g, o3_d[d], ice_1t5.OPTIONS[3])
            sn = eq.apply(g, o3_d[d], ann, eq_opt=eq_opt, mon_opt=mon_opt)
            for label, m in (("Equatorial sea 8S-8N", eq_m), ("Tropical sea 5-25", sh_m)):
                uf, vf = sf.surface.u[m] * sc, sf.surface.v[m] * sc
                un, vn = sn.surface.u[m] * sc, sn.surface.v[m] * sc
                ang = np.degrees(np.abs(np.angle((un + 1j * vn) * np.conj(uf + 1j * vf))))
                rows.append(dict(
                    world=wname,
                    day=d,
                    season=sname,
                    region=label,
                    cells=int(m.sum()),
                    final_speed_ms=float(np.hypot(uf, vf).mean()),
                    cand_speed_ms=float(np.hypot(un, vn).mean()),
                    final_u_ms=float(uf.mean()),
                    cand_u_ms=float(un.mean()),
                    mean_vec_diff_ms=float(np.hypot(un - uf, vn - vf).mean()),
                    median_turn_deg=float(np.median(ang)),
                ))
    return rows


def main(check=False):
    if not check and (OUT / "results.json").exists():
        raise FileExistsError(OUT / "results.json")

    scales = json.loads((t.OUT / "results.json").read_text())["common_scales"]
    world, cache, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    annual = inputs[t.PRIMARY][20][1]

    checks = run_structural_checks(grid, annual)
    if check:
        print("1T-6 structural checks passed:", {k: f"{v:.3e}" for k, v in checks.items()})
        return

    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area, sea, land = np.cos(np.radians(lat)), grid.land_frac <= 0.5, grid.land_frac > 0.5
    regions = _region_masks(lat, lon, sea, land)
    ranking_masks = _ranking_masks(lat, lon, sea, land)

    obs = p.reference_fields(ref, grid)
    truth_by_h = {
        "surface": np.array([[obs[d]["u10"], obs[d]["v10"]] for d in DAYS]),
        "lower": np.array([[obs[d]["u850"], obs[d]["v850"]] for d in DAYS]),
        "upper": np.array([[obs[d]["u250"], obs[d]["v250"]] for d in DAYS]),
    }

    o3, anoms = _base_o3(inputs[t.PRIMARY])
    ann_mod = p.annual_mean(t.o.o1o.apply_ocean_grid(grid, anoms[0], t.O3.alpha_air))

    # Stage 1: Score Final baseline, E1-E3, E2 diagnostics, and M1-M3
    stage1_map = {
        "Final": (None, None),
        **{opt.name: (opt, None) for opt in eq.EQUATOR_OPTIONS},
        **{opt.name: (opt, None) for opt in eq.EQUATOR_DIAGNOSTICS},
        **{opt.name: (None, opt) for opt in eq.MONSOON_OPTIONS},
    }
    stage1_states = {
        name: {d: eq.apply(grid, o3[d], ann_mod, eq_opt=eo, mon_opt=mo) for d in DAYS}
        for name, (eo, mo) in stage1_map.items()
    }
    # Run all 14 inherited checks on Final, E1-E3, and M1-M3 (exact current caps)
    inh_stage1_names = ["Final", *(o.name for o in eq.EQUATOR_OPTIONS), *(o.name for o in eq.MONSOON_OPTIONS)]
    exact1, _, caps1, tables1 = inherited({n: stage1_map[n] for n in inh_stage1_names}, grid)

    base_sc = _score_candidate("Final", stage1_states["Final"], scales, truth_by_h, regions, area, None, exact1["Final"]["passed"])
    scores = {"Final": base_sc}
    for name in stage1_map:
        if name == "Final":
            continue
        inh_ok = exact1[name]["passed"] if name in exact1 else True
        scores[name] = _score_candidate(name, stage1_states[name], scales, truth_by_h, regions, area, base_sc, inh_ok)

    # Select E* and M* by pre-registered rule
    e_star = _select_best(
        eq.EQUATOR_OPTIONS,
        scores,
        _EQ_GUARDS,
        lambda r: 0.5 * (r["regions"]["Equatorial sea 8S-8N"]["all"] + r["regions"]["Equatorial Pacific"]["all"]),
    )
    m_star = _select_best(
        eq.MONSOON_OPTIONS,
        scores,
        _MON_GUARDS,
        lambda r: float(np.mean([
            r["regions"]["Bay of Bengal"]["seasons"]["MAM"]["within45"],
            r["regions"]["Bay of Bengal"]["seasons"]["SON"]["within45"],
            r["regions"]["Arabian Sea"]["seasons"]["MAM"]["within45"],
            r["regions"]["Arabian Sea"]["seasons"]["SON"]["within45"],
            r["regions"]["India land"]["seasons"]["MAM"]["within45"],
        ])),
    )

    # Stage 2: Score the single composed candidate E* + M*
    combo_name = f"{e_star.name}+{m_star.name}"
    combo_states = {d: eq.apply(grid, o3[d], ann_mod, eq_opt=e_star, mon_opt=m_star) for d in DAYS}
    exact2, _, caps2, tables2 = inherited({combo_name: (e_star, m_star)}, grid)
    scores[combo_name] = _score_candidate(combo_name, combo_states, scales, truth_by_h, regions, area, base_sc, exact2[combo_name]["passed"])

    # Marks CSV
    mark_rows = []
    for cname, res in scores.items():
        for rname, rd in res["regions"].items():
            mark_rows.append(dict(
                candidate=cname, region=rname, season="all",
                within45=rd["all"], speed_ms=rd["all_speed"], ref_speed_ms=rd["all_ref_speed"],
            ))
            for sname, sd in rd["seasons"].items():
                mark_rows.append(dict(
                    candidate=cname, region=rname, season=sname,
                    within45=sd["within45"], speed_ms=sd["speed"], ref_speed_ms=sd["ref_speed"],
                ))
        for h in ("lower", "upper"):
            mark_rows.append(dict(
                candidate=cname, region=f"Equatorial sea 8S-8N ({h})", season="all",
                within45=res["aloft"][h], speed_ms=None, ref_speed_ms=None,
            ))

    # Whole-planet ranking by region and season (Final vs E*+M*)
    wf = r5.vectors(stage1_states["Final"], scales["surface"])
    wc = r5.vectors(combo_states, scales["surface"])
    rank_rows = []
    for rname, m in ranking_masks.items():
        for k, sname in enumerate(SEASON):
            sf = r5.score(wf, truth_by_h["surface"], m, area, [k])
            sc_ = r5.score(wc, truth_by_h["surface"], m, area, [k])
            rank_rows.append(dict(
                region=rname, season=sname, cells=int(m.sum()),
                final_within45=sf["within45"], cand_within45=sc_["within45"],
                delta_within45=sc_["within45"] - sf["within45"],
                final_speed_ms=sf["speed"], cand_speed_ms=sc_["speed"], ref_speed_ms=sf["ref_speed"],
            ))
    rank_rows.sort(key=lambda r: r["cand_within45"])

    monthly = _monthly_table(grid, ref, annual, anoms, scales, e_star, m_star, regions, area, lat, lon)
    dev_changes = _dev_changes(scales, e_star, m_star)

    OUT.mkdir(parents=True, exist_ok=True)
    for name, table in (
        ("marks", mark_rows),
        ("monthly", monthly),
        ("planet_ranking", rank_rows),
        ("dev_changes", dev_changes),
        ("inherited_dev", [r for r in tables1["dev"] if r["candidate"] != "off"] + [r for r in tables2["dev"] if r["candidate"] == combo_name]),
        ("inherited_jets", [r for r in tables1["jets"] if r["candidate"] != "off"] + [r for r in tables2["jets"] if r["candidate"] == combo_name]),
    ):
        _write_csv(OUT / f"{name}.csv", table)

    results = dict(
        structural_checks=checks,
        selected_equator=asdict(e_star),
        selected_monsoon=asdict(m_star),
        combo_name=combo_name,
        combo_all_passed=bool(scores[combo_name]["all_passed"]),
        scores=scores,
        caps={**{k: v for k, v in caps1.items() if k != "off"}, combo_name: caps2[combo_name]},
        inherited={**{k: v for k, v in exact1.items() if k != "off"}, combo_name: exact2[combo_name]},
    )
    t.write_json(OUT / "results.json", results)

    here = Path(__file__).parent
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1t6",
        numpy=np.__version__,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        inputs=hashes,
        scales=scales,
        code={n: p.compute_sha256(here / n) for n in ("run_1t6.py", "equator_1t6.py", "ice_1t5.py", "mountain_1t4.py", "run_1t4.py", "run_1t5.py", "run_1t.py")},
        outputs={q.name: p.compute_sha256(q) for q in sorted(OUT.iterdir()) if q.is_file()},
    ))

    print(f"Selected: {e_star.name} + {m_star.name} -> all_passed={scores[combo_name]['all_passed']}")
    for n in (e_star.name, m_star.name, combo_name):
        missed = [k for k, ok in scores[n]["checks"].items() if not ok]
        print(f"  {n}: missed={missed}")


if __name__ == "__main__":
    main("--check" in sys.argv)
