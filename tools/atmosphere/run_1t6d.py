# SPDX-License-Identifier: GPL-3.0-or-later
"""Single registered scoring run for Stage 1T-6d.

See docs/atmosphere/1t6d-shelter-drag-heating.md. Use --check for structural
verification without ERA5 scoring. Preserves .local/atmosphere/1t6d/planning.txt
and refuses to overwrite existing results.json / manifest.json.
"""
from __future__ import annotations

from dataclasses import asdict, replace
import json
from pathlib import Path
import subprocess
import sys

import numpy as np

from . import fix_1t6d as d, run_1t6 as six, run_1t6b as b
from .model import spherical_gradient
from .run_1m import _write_csv

p, t, eq, c, r5, ice = six.p, six.t, six.eq, six.c, six.r5, six.ice_1t5
OUT = Path(".local/atmosphere/1t6d")
SRC_1T6B = b.OUT
REVERSED_MIN_MOVING = 30
REVERSED_MAX_RISE = 0.05


def _reversed_guard(rows_arm: list[dict], rows_final: list[dict]) -> tuple[bool, float, str]:
    """Return (passed, worst_rise, worst_label) for regions/seasons with >= 30 scored cells."""
    base = {(r["region"], r["season"]): r for r in rows_final}
    worst_rise = -1e9
    worst_label = ""
    for r in rows_arm:
        if r["moving"] < REVERSED_MIN_MOVING:
            continue
        ref = base[r["region"], r["season"]]
        rise = float(r["opposed"] - ref["opposed"])
        if rise > worst_rise:
            worst_rise = rise
            worst_label = f"{r['region']} {r['season']} ({ref['opposed']*100:.1f}% -> {r['opposed']*100:.1f}%)"
    return (worst_rise <= REVERSED_MAX_RISE), worst_rise, worst_label


def rank(result: dict) -> tuple:
    score = result["regions"]
    extra_and_rev = sum(result["extra"].values()) + int(result["reversed_guard"]["passed"])
    return (
        result["checks"]["inherited_14"],
        sum(result["checks"].values()) + extra_and_rev,
        extra_and_rev,
        sum(result["checks"].values()),
        sum(score["Arabian Sea"]["seasons"][s]["within45"] for s in six.SEASON[:3]),
        score["World"]["all"],
    )


def _check_world_health(label: str, g) -> int:
    dates = {day: (g, p.annual_mean(g)) for day in six.DAYS}
    o3_w, anoms_w = six._base_o3(dates)
    ann_w = six.adjusted_annual(g, anoms_w)
    for name, opt in d.OPTIONS.items():
        for day in six.DAYS:
            st = d.apply(g, o3_w[day], ann_w, opt)
            h = p.health(g, st)
            if h["nonfinite"] > 0 or h["seams"] > 0:
                raise ValueError(f"Health/seam failure on {label} {name} day {day}: {h}")
    return len(d.OPTIONS) * len(six.DAYS)


def run_structural_checks(grid, annual_raw: np.ndarray) -> dict:
    dates = {day: (grid, annual_raw) for day in six.DAYS}
    o3, anoms = six._base_o3(dates)
    annual = six.adjusted_annual(grid, anoms)
    lat = grid.lat_centers
    lon, lat2 = np.meshgrid(grid.lon_centers, lat)
    outside = (np.abs(lat) >= eq.EQ_CUTOFF_DEG)[:, None]

    # 1. Earth + 3 dev worlds: finite and zero seams for all 7 arms × 4 dates.
    checked_states = _check_world_health("Earth", grid)
    for path in p.DEV_WORLDS:
        w_dev, _ = p.read_planetsmith_tsv(path)
        g_dev = p.prepare_grid(w_dev, p.CFG)
        checked_states += _check_world_health(Path(path).stem, g_dev)

    # 2. Equator cutoff parity outside |lat| >= 20 deg (SC+M2+I+DH vs M2+I+DH).
    opt_full = d.OPTIONS["SC+M2+I+DH"]
    opt_no_eq = replace(opt_full, name="no_eq", eq_opt=None)
    max_outside_diff = 0.0
    for day in six.DAYS:
        st = d.apply(grid, o3[day], annual, opt_full)
        ctrl = d.apply(grid, o3[day], annual, opt_no_eq)
        dp = float(np.max(np.abs(st.p_sfc_rel_hpa[outside[:, 0]] - ctrl.p_sfc_rel_hpa[outside[:, 0]])))
        du = float(np.max(np.abs(st.surface.u[outside[:, 0]] - ctrl.surface.u[outside[:, 0]])))
        dv = float(np.max(np.abs(st.surface.v[outside[:, 0]] - ctrl.surface.v[outside[:, 0]])))
        max_outside_diff = max(max_outside_diff, dp, du, dv)
        if max(dp, du, dv) != 0.0:
            raise ValueError(f"SC+M2+I+DH leaked outside |lat| >= 20 on day {day}: dp={dp}, du={du}, dv={dv}")

    # 3. Solstice parity on days 20 and 50 (SC+M2+I+DH vs SC+DH).
    opt_no_mon = replace(opt_full, name="no_mon", mon_opt=None)
    max_solstice_diff = 0.0
    for day in (20, 50):
        st = d.apply(grid, o3[day], annual, opt_full)
        ctrl = d.apply(grid, o3[day], annual, opt_no_mon)
        for attr in ("p_sfc_rel_hpa", "p_low_rel_hpa", "p_upp_rel_hpa"):
            diff = float(np.max(np.abs(getattr(st, attr) - getattr(ctrl, attr))))
            max_solstice_diff = max(max_solstice_diff, diff)
            if diff != 0.0:
                raise ValueError(f"SC+M2+I+DH altered solstice {attr} on day {day}: {diff}")
        for layer in ("surface", "lower", "upper"):
            for comp in ("u", "v"):
                diff = float(np.max(np.abs(getattr(getattr(st, layer), comp) - getattr(getattr(ctrl, layer), comp))))
                max_solstice_diff = max(max_solstice_diff, diff)
                if diff != 0.0:
                    raise ValueError(f"SC+M2+I+DH altered solstice {layer}.{comp} on day {day}: {diff}")

    # 4. H latitude-row-mean conservation and largest open-ocean wind change from H.
    sea = grid.land_frac <= 0.5
    trades = sea & (np.abs(lat2) >= 10.0) & (np.abs(lat2) <= 25.0)
    max_h_row_mean = 0.0
    max_h_sea_du = 0.0
    max_h_trades_du = 0.0
    for day in six.DAYS:
        dp_h = d.seasonal_heat_delta(grid, o3[day].t_sl_c, annual)
        max_h_row_mean = max(max_h_row_mean, float(np.max(np.abs(dp_h.mean(axis=1)))))
        st_h = d.apply(grid, o3[day], annual, d.OPTIONS["SC+M2+I+H"])
        st_0 = d.apply(grid, o3[day], annual, d.OPTIONS["SC+M2+I"])
        dw = np.hypot(st_h.surface.u - st_0.surface.u, st_h.surface.v - st_0.surface.v)
        max_h_sea_du = max(max_h_sea_du, float(np.max(dw[sea])))
        max_h_trades_du = max(max_h_trades_du, float(np.max(dw[trades])))
    if max_h_row_mean >= 1e-12:
        raise ValueError(f"H altered latitude row mean: {max_h_row_mean}")

    # 5. Hemisphere mirror symmetry on Earth for all 7 arms.
    g_flip = six._flip_grid_ns(grid)
    dates_flip = {day: (g_flip, annual_raw[::-1, :].copy()) for day in six.DAYS}
    o3_flip, anoms_flip = six._base_o3(dates_flip)
    ann_flip = six.adjusted_annual(g_flip, anoms_flip)
    max_mirror_err = 0.0
    for name, opt in d.OPTIONS.items():
        if name == "Final":
            continue
        for day, day_f in ((5, 35), (20, 50), (35, 5), (50, 20)):
            a = d.apply(grid, o3[day], annual, opt)
            a0 = d.apply(grid, o3[day], annual, d.OPTIONS["Final"])
            b_st = d.apply(g_flip, o3_flip[day_f], ann_flip, opt)
            b0 = d.apply(g_flip, o3_flip[day_f], ann_flip, d.OPTIONS["Final"])
            du_a, du_b = a.surface.u - a0.surface.u, b_st.surface.u[::-1, :] - b0.surface.u[::-1, :]
            dv_a, dv_b = a.surface.v - a0.surface.v, -(b_st.surface.v[::-1, :] - b0.surface.v[::-1, :])
            dp_a, dp_b = a.p_sfc_rel_hpa - a0.p_sfc_rel_hpa, b_st.p_sfc_rel_hpa[::-1, :] - b0.p_sfc_rel_hpa[::-1, :]
            err = max(float(np.max(np.abs(du_a - du_b))), float(np.max(np.abs(dv_a - dv_b))), float(np.max(np.abs(dp_a - dp_b))))
            max_mirror_err = max(max_mirror_err, err)
            if err > 1e-7:
                raise ValueError(f"Mirror symmetry failed for {name} day {day}/{day_f}: {err}")

    return dict(
        checked_states=checked_states,
        max_outside_diff=max_outside_diff,
        max_solstice_diff=max_solstice_diff,
        max_h_row_mean=max_h_row_mean,
        max_h_sea_wind_delta_rel=max_h_sea_du,
        max_h_trades_wind_delta_rel=max_h_trades_du,
        max_mirror_err=max_mirror_err,
    )


def _verify_1t6b_source(hashes: dict) -> dict:
    manifest = json.loads((SRC_1T6B / "manifest.json").read_text())
    here = Path(__file__).parent
    bad = [k for k, v in manifest["code"].items() if p.compute_sha256(here / k) != v]
    bad += [k for k, v in manifest["outputs"].items() if p.compute_sha256(SRC_1T6B / k) != v]
    if bad or hashes != manifest["inputs"]:
        raise ValueError(f"1T-6b source changed: {bad or 'inputs'}")
    return json.loads((SRC_1T6B / "results.json").read_text())


def _inherited(grid):
    ice_w = ice_1t5.ice_weight(grid)

    def adapter(opt: d.Option1T6D):
        def run(g, state, annual, observed):
            return d.apply(g, state, annual, opt, ice=ice_w if observed else None, ref_grid=grid if observed else None)
        return run

    return six.four.run_inherited({name: adapter(opt) for name, opt in d.OPTIONS.items()}, with_annual=True)


def _monthly_table(grid, ref, annual, anomalies, scales, opt: d.Option1T6D, regions, area, lat, lon):
    data, la, lo, _ = ref
    out = []
    for month in range(12):
        day = (20 + 5 * (month - 6)) % 60
        ocean = t.o.o1o.apply_ocean_grid(grid, anomalies[day], t.O3.alpha_air)
        base = p.p1p.evaluate_1p_date(ocean, day, p.CFG, t.o.o1o.P3, annual=annual)
        o3_m = t.o.o1o.u_reg.apply(ocean, base, annual, t.o.o1o.U2)
        st_f = d.apply(grid, o3_m, annual, d.OPTIONS["Final"])
        st_c = d.apply(grid, o3_m, annual, opt)
        uo = c.interpolate(data["u10"][month], la, lo, lat, lon)
        vo = c.interpolate(data["v10"][month], la, lo, lat, lon)
        truth = np.array([[uo, vo]])
        uf, vf = st_f.surface.u * scales["surface"], st_f.surface.v * scales["surface"]
        uc, vc = st_c.surface.u * scales["surface"], st_c.surface.v * scales["surface"]
        for name in six.SEASONS_KEYS:
            q = regions[name]
            zf = r5.score(np.array([[uf, vf]]), truth, q, area, [0])
            zc = r5.score(np.array([[uc, vc]]), truth, q, area, [0])
            out.append(dict(
                month=month + 1,
                region=name,
                era5=six._wind_bearing_str(uo, vo, q, area),
                final=six._wind_bearing_str(uf, vf, q, area),
                candidate=six._wind_bearing_str(uc, vc, q, area),
                final_within45=zf["within45"],
                candidate_within45=zc["within45"],
                candidate_speed=zc["speed"],
                era5_speed=zc["ref_speed"],
                candidate_u=float(np.average(uc[q], weights=area[q])),
                candidate_v=float(np.average(vc[q], weights=area[q])),
                era5_u=float(np.average(uo[q], weights=area[q])),
                era5_v=float(np.average(vo[q], weights=area[q])),
                candidate_opposed=zc["opposed"],
            ))
    return out


def _dev_changes(scales, opt: d.Option1T6D):
    rows = []
    for path in p.DEV_WORLDS:
        w, _ = p.read_planetsmith_tsv(path)
        g = p.prepare_grid(w, p.CFG)
        dates = {day: (g, p.annual_mean(g)) for day in six.DAYS}
        o3_w, anoms_w = six._base_o3(dates)
        ann_w = six.adjusted_annual(g, anoms_w)
        lon, lat = np.meshgrid(g.lon_centers, g.lat_centers)
        sea = g.land_frac <= 0.5
        bands = {"eq_sea_8": sea & (np.abs(lat) <= 8), "off_eq_sea_5_25": sea & (np.abs(lat) >= 5) & (np.abs(lat) <= 25)}
        for day, season in zip(six.DAYS, six.SEASON):
            st_f = d.apply(g, o3_w[day], ann_w, d.OPTIONS["Final"])
            st_c = d.apply(g, o3_w[day], ann_w, opt)
            uf, vf = st_f.surface.u * scales["surface"], st_f.surface.v * scales["surface"]
            uc, vc = st_c.surface.u * scales["surface"], st_c.surface.v * scales["surface"]
            ang = np.degrees(np.abs(np.angle((uc + 1j * vc) * np.conj(uf + 1j * vf))))
            for bname, mask in bands.items():
                rows.append(dict(
                    world=Path(path).stem,
                    season=season,
                    band=bname,
                    median_turn_deg=float(np.median(ang[mask])),
                    mean_speed_final=float(np.mean(np.hypot(uf, vf)[mask])),
                    mean_speed_cand=float(np.mean(np.hypot(uc, vc)[mask])),
                ))
    return rows


def _pressure_for_slope(grid, o3_state, annual, opt: d.Option1T6D) -> np.ndarray:
    """Return the exact surface pressure field used by opt before high-ground/ice."""
    fp_grid = grid
    if opt.smooth_shelter:
        exposure: np.ndarray | float = d.smooth_open_ocean_weight(fp_grid)
    elif opt.eq_opt and (opt.eq_opt.shelter_pressure or opt.eq_opt.shelter_momentum):
        exposure = eq.open_ocean_weight(fp_grid)
    else:
        exposure = 1.0
    st = o3_state
    if opt.mon_opt is not None:
        st = eq.apply_monsoon_timing(grid, st, annual, opt.mon_opt, ref_grid=grid)
    if opt.seasonal_heat:
        st = d.apply_seasonal_heat(grid, st, annual)
    if opt.eq_opt is not None:
        st = eq.apply_equator_pressure(grid, st, annual, opt.eq_opt, exposure)
    return st.p_sfc_rel_hpa


def main(check: bool = False):
    if not check and ((OUT / "results.json").exists() or (OUT / "manifest.json").exists()):
        raise FileExistsError(f"Refusing to overwrite existing 1T-6d results in {OUT}")
    world, cache, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    dates = inputs[t.PRIMARY]
    structural = run_structural_checks(grid, dates[20][1])
    print("Structural", json.dumps(structural, indent=2), flush=True)
    if check:
        return

    hashes_full = dict(hashes)
    hashes_full.update({str(path): p.compute_sha256(Path(path)) for path in (*p.DEV_WORLDS, p.Z850, t.o.SST_NPZ)})
    saved_1t6b = _verify_1t6b_source(hashes_full)
    saved_regions = {(r["candidate"], r["region"], r["season"]): r for r in __import__("csv").DictReader(open(SRC_1T6B / "regions.csv"))}

    OUT.mkdir(exist_ok=True)
    scales = json.loads((t.OUT / "results.json").read_text())["common_scales"]
    exact, _, caps, tables = _inherited(grid)
    o3, anomalies = six._base_o3(dates)
    annual = six.adjusted_annual(grid, anomalies)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat))
    masks = lat, lon, grid.land_frac <= 0.5, grid.land_frac > 0.5
    regions = {**six._ranking_masks(*masks), **six._region_masks(*masks)}
    obs = p.reference_fields(ref, grid)
    truth = {
        h: np.array([[obs[day]["u" + z], obs[day]["v" + z]] for day in six.DAYS])
        for h, z in (("surface", "10"), ("lower", "850"), ("upper", "250"))
    }

    scores, rows, rows_by_arm, monthly, dev, slopes = {}, [], {}, [], [], []
    # ERA5 slopes
    for day, season in zip(six.DAYS, six.SEASON):
        gx_e, gy_e = spherical_gradient(obs[day]["msl"], grid.lat_centers, grid.config.grid_deg)
        for reg in six.SEASONS_KEYS:
            q = regions[reg]
            slopes.append(dict(
                arm="ERA5", region=reg, season=season,
                gx=float(np.average(gx_e[q], weights=area[q])),
                gy=float(np.average(gy_e[q], weights=area[q])),
            ))

    for name, opt in d.OPTIONS.items():
        states = {day: d.apply(grid, o3[day], annual, opt) for day in six.DAYS}
        result = six._score_candidate(name, states, scales, truth, regions, area, scores.get("Final"), exact[name]["passed"])
        scores[name] = result
        winds = r5.vectors(states, scales["surface"])
        arm_rows = []
        for region, mask in regions.items():
            for k, season in enumerate(six.SEASON):
                stats = r5.score(winds, truth["surface"], mask, area, [k])
                rec = dict(candidate=name, region=region, season=season, **stats)
                rows.append(rec)
                arm_rows.append(rec)
        rows_by_arm[name] = arm_rows

        for day, season in zip(six.DAYS, six.SEASON):
            p_sfc = _pressure_for_slope(grid, o3[day], annual, opt)
            gx_m, gy_m = spherical_gradient(p_sfc, grid.lat_centers, grid.config.grid_deg)
            for reg in six.SEASONS_KEYS:
                q = regions[reg]
                slopes.append(dict(
                    arm=name, region=reg, season=season,
                    gx=float(np.average(gx_m[q], weights=area[q])),
                    gy=float(np.average(gy_m[q], weights=area[q])),
                ))

        # Control parity check against 1T-6b before proceeding
        if name in ("Final", "C+M2"):
            for r in arm_rows:
                ref_r = saved_regions[name, r["region"], r["season"]]
                for f in ("within45", "opposed", "speed"):
                    if abs(r[f] - float(ref_r[f])) > 1e-9:
                        raise ValueError(f"1T-6b parity mismatch {name} {r['region']} {r['season']} {f}: {r[f]} vs {ref_r[f]}")
            for cap_k, cap_v in saved_1t6b["caps"][name].items():
                if abs(caps[name][cap_k] - cap_v) > 1e-6:
                    raise ValueError(f"1T-6b cap mismatch {name} {cap_k}: {caps[name][cap_k]} vs {cap_v}")

        if name == "Final":
            continue

        rev_ok, worst_rise, worst_label = _reversed_guard(arm_rows, rows_by_arm["Final"])
        result["extra"] = b.safeguards(result, scores["Final"])
        result["reversed_guard"] = dict(passed=rev_ok, worst_rise=worst_rise, worst_label=worst_label)
        result["passed_all_31"] = bool(result["all_passed"] and all(result["extra"].values()) and rev_ok)
        print(name, rank(result), f"rev={rev_ok} ({worst_label})", flush=True)
        months = _monthly_table(grid, ref, annual, anomalies, scales, opt, regions, area, lat, lon)
        monthly.extend(dict(candidate_name=name, **r) for r in months)
        dev.extend(dict(candidate_name=name, **r) for r in _dev_changes(scales, opt))

    # Build reversed.csv across all 7 arms
    rev_idx = {(r["candidate"], r["region"], r["season"]): r for r in rows}
    reversed_rows = []
    for region in regions:
        for season in six.SEASON:
            f0 = rev_idx["Final", region, season]["opposed"]
            rec = dict(
                region=region,
                season=season,
                moving=rev_idx["Final", region, season]["moving"],
                cells=rev_idx["Final", region, season]["cells"],
            )
            for arm in d.OPTIONS:
                rec[arm] = rev_idx[arm, region, season]["opposed"]
                if arm != "Final":
                    rec[f"{arm}_delta"] = rev_idx[arm, region, season]["opposed"] - f0
            reversed_rows.append(rec)

    # Mechanism verdicts per pre-registration
    def _jul_spd(arm, reg):
        m = [r for r in monthly if r["candidate_name"] == arm and r["month"] == 7 and r["region"] == reg][0]
        return abs(m["candidate_speed"] - m["era5_speed"])

    def _slope_err(arm, reg, season):
        e = [r for r in slopes if r["arm"] == "ERA5" and r["region"] == reg and r["season"] == season][0]["gx"]
        m = [r for r in slopes if r["arm"] == arm and r["region"] == reg and r["season"] == season][0]["gx"]
        return abs(m - e)

    sc = scores["SC+M2+I"]
    s_ok = bool(
        sc["checks"]["inherited_14"]
        and sc["extra"]["Arabian Sea DJF speed"]
        and sc["extra"]["Bay of Bengal DJF speed"]
        and sc["extra"]["Equatorial Indian JJA"]
        and sc["extra"]["Equatorial Indian SON"]
        and sc["extra"]["Equatorial Indian DJF"]
        and sc["extra"]["East Asia land SON"]
        and sc["regions"]["Equatorial Pacific"]["seasons"]["all"] >= 0.65
        and sc["regions"]["Equatorial sea 8S-8N"]["seasons"]["all"] >= 0.60
    ) if "all" in sc["regions"]["Equatorial Pacific"].get("seasons", {}) else bool(
        sc["checks"]["inherited_14"]
        and sc["extra"]["Arabian Sea DJF speed"]
        and sc["extra"]["Bay of Bengal DJF speed"]
        and sc["extra"]["Equatorial Indian JJA"]
        and sc["extra"]["Equatorial Indian SON"]
        and sc["extra"]["Equatorial Indian DJF"]
        and sc["extra"]["East Asia land SON"]
        and sc["regions"]["Equatorial Pacific"]["all"] >= 0.65
        and sc["regions"]["Equatorial sea 8S-8N"]["all"] >= 0.60
    )

    scd = scores["SC+M2+I+D"]
    no_new_d_fail = (
        (not (sc["checks"]["inherited_14"] and not scd["checks"]["inherited_14"]))
        and all((not v) or scd["extra"][k] for k, v in sc["extra"].items())
        and ((not sc["reversed_guard"]["passed"]) or scd["reversed_guard"]["passed"])
    )
    d_ok = bool(
        _jul_spd("SC+M2+I+D", "Arabian Sea") < _jul_spd("SC+M2+I", "Arabian Sea")
        and _jul_spd("SC+M2+I+D", "Bay of Bengal") < _jul_spd("SC+M2+I", "Bay of Bengal")
        and no_new_d_fail
    )

    sch = scores["SC+M2+I+H"]
    no_new_h_fail = (
        (not (sc["checks"]["inherited_14"] and not sch["checks"]["inherited_14"]))
        and all((not v) or sch["extra"][k] for k, v in sc["extra"].items())
        and ((not sc["reversed_guard"]["passed"]) or sch["reversed_guard"]["passed"])
    )
    h_ok = bool(
        _slope_err("SC+M2+I+H", "Arabian Sea", "DJF") < _slope_err("SC+M2+I", "Arabian Sea", "DJF")
        and _slope_err("SC+M2+I+H", "Arabian Sea", "JJA") < _slope_err("SC+M2+I", "Arabian Sea", "JJA")
        and no_new_h_fail
    )

    verdicts = dict(
        S=dict(supported=s_ok, sc_arab_djf_cap=caps["SC+M2+I"]["Arabian Sea DJF sfc"]),
        D=dict(
            supported=d_ok,
            jul_arab_err_sc=_jul_spd("SC+M2+I", "Arabian Sea"),
            jul_arab_err_scd=_jul_spd("SC+M2+I+D", "Arabian Sea"),
            jul_bob_err_sc=_jul_spd("SC+M2+I", "Bay of Bengal"),
            jul_bob_err_scd=_jul_spd("SC+M2+I+D", "Bay of Bengal"),
            no_new_fail=no_new_d_fail,
        ),
        H=dict(
            supported=h_ok,
            arab_djf_gx_err_sc=_slope_err("SC+M2+I", "Arabian Sea", "DJF"),
            arab_djf_gx_err_sch=_slope_err("SC+M2+I+H", "Arabian Sea", "DJF"),
            arab_jja_gx_err_sc=_slope_err("SC+M2+I", "Arabian Sea", "JJA"),
            arab_jja_gx_err_sch=_slope_err("SC+M2+I+H", "Arabian Sea", "JJA"),
            no_new_fail=no_new_h_fail,
        ),
    )

    closest = max(list(d.OPTIONS)[1:], key=lambda name: rank(scores[name]))
    for label, data in (
        ("regions", rows),
        ("reversed", reversed_rows),
        ("monthly", monthly),
        ("slopes", slopes),
        ("dev", dev),
        ("inherited_dev", tables["dev"]),
        ("inherited_jets", tables["jets"]),
    ):
        _write_csv(OUT / f"{label}.csv", data)
    t.write_json(OUT / "results.json", dict(
        closest=closest,
        verdicts=verdicts,
        structural=structural,
        scores=scores,
        inherited=exact,
        caps=caps,
        constants=dict(
            shelter_sigma_lon_deg=d.SHELTER_SIGMA_LON_DEG,
            tight_drag_smooth_deg=d.TIGHT_DRAG_SMOOTH_DEG,
            c_season_heat_frac=d.C_SEASON_HEAT_FRAC,
            heat_fade_start_deg=d.HEAT_FADE_START_DEG,
            heat_fade_end_deg=d.HEAT_FADE_END_DEG,
        ),
    ))
    here = Path(__file__).parent
    outputs = {q.name: p.compute_sha256(q) for q in sorted(OUT.iterdir()) if q.name != "planning.txt"}
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1t6d",
        numpy=np.__version__,
        python=sys.version,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        options={n: dict(eq=asdict(o.eq_opt) if o.eq_opt else None, mon=asdict(o.mon_opt) if o.mon_opt else None,
                         smooth_shelter=o.smooth_shelter, tight_drag=o.tight_drag, seasonal_heat=o.seasonal_heat)
                 for n, o in d.OPTIONS.items()},
        inputs=hashes_full,
        scales=scales,
        planning_txt_sha256=p.compute_sha256(OUT / "planning.txt") if (OUT / "planning.txt").exists() else None,
        code={q.name: p.compute_sha256(q) for q in sorted(here.glob("*.py"))},
        outputs=outputs,
    ))
    print("Closest:", closest)
    print("Verdicts:", json.dumps(verdicts, indent=2))


if __name__ == "__main__":
    main("--check" in sys.argv)
