# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T-4 runner: cause separation, elevation controls, land-only high-ground
gradient rule, upstream blocking test, unchanged Stage 1 local rule, and all 14
inherited atmospheric checks.

See docs/atmosphere/1t4-mountain-wind.md for the registered protocol.
"""
from __future__ import annotations

from dataclasses import asdict
import json
from pathlib import Path
import subprocess

import numpy as np

from . import mountain_1t4 as m1t4, run_1t as t, run_1t3 as one, terrain_1t3 as terrain
from .model import smooth_spherical, solve_damped_wind, spherical_gradient
from .run_1m import _write_csv

p, DAYS = t.p, one.DAYS
OUT = Path(".local/atmosphere/1t4")
ALLOWANCE_DEG = 0.50
ALLOWANCE_CAPS = {k: v + ALLOWANCE_DEG for k, v in t.CAPS.items()}


def sim_score(wind: np.ndarray, ref: np.ndarray, mask: np.ndarray) -> float:
    x, y = wind[:, :, mask], ref[:, :, mask]
    denom = float(np.sqrt((x**2).sum() * (y**2).sum()))
    return float((x * y).sum() / denom) if denom > 0 else 0.0


def rmse_score(wind: np.ndarray, ref: np.ndarray, mask: np.ndarray) -> float:
    return float(np.sqrt(((wind[:, :, mask] - ref[:, :, mask]) ** 2).sum(1).mean()))


def speed_bias(wind: np.ndarray, ref: np.ndarray, mask: np.ndarray) -> float:
    x, y = wind[:, :, mask], ref[:, :, mask]
    return float((np.hypot(x[:, 0], x[:, 1]) - np.hypot(y[:, 0], y[:, 1])).mean())


def dir_matrix(wind: np.ndarray, ref: np.ndarray) -> np.ndarray:
    return np.array([one.direction(*wind[k], *ref[k]) for k in range(4)])


def pairwise_dir(d_cand: np.ndarray, d_base: np.ndarray, mask: np.ndarray, ks=range(4)):
    ks = list(ks)
    a = d_cand[ks][:, mask]
    b = d_base[ks][:, mask]
    ok = np.isfinite(a) & np.isfinite(b)
    if not ok.any():
        return None, None, 0
    return float(np.median(a[ok])), float(np.median(b[ok])), int(ok.sum())


def distinct_cell_dates(data: dict, mask: np.ndarray, ok_mask: np.ndarray) -> int:
    flat = data["broad"].flat
    seen = set()
    for k in range(4):
        idx = mask & ok_mask[k]
        if idx.any():
            for c in np.unique(flat[idx]):
                seen.add((k, int(c)))
    return len(seen)


def block_sim_ci(data: dict, ref: np.ndarray, base: np.ndarray, cand: np.ndarray, mask: np.ndarray, draws=2000):
    """5-degree block bootstrap 95% CI for similarity(cand) - similarity(base)."""
    _, ids = np.unique(data["block"][mask], return_inverse=True)
    nb = len(ids)
    n_blocks = int(ids.max()) + 1 if nb else 0
    if n_blocks == 0:
        return [0.0, 0.0], 0
    xr, xb, xc = ref[:, :, mask], base[:, :, mask], cand[:, :, mask]
    rr = (xr**2).sum((0, 1))
    bb = (xb**2).sum((0, 1))
    cc = (xc**2).sum((0, 1))
    rb = (xr * xb).sum((0, 1))
    rc = (xr * xc).sum((0, 1))
    brr = np.bincount(ids, rr, minlength=n_blocks)
    bbb = np.bincount(ids, bb, minlength=n_blocks)
    bcc = np.bincount(ids, cc, minlength=n_blocks)
    brb = np.bincount(ids, rb, minlength=n_blocks)
    brc = np.bincount(ids, rc, minlength=n_blocks)
    pick = np.random.default_rng(13).multinomial(n_blocks, np.full(n_blocks, 1.0 / n_blocks), draws)
    s_rr = pick @ brr
    sim_b = (pick @ brb) / np.sqrt(np.maximum((pick @ bbb) * s_rr, 1e-30))
    sim_c = (pick @ brc) / np.sqrt(np.maximum((pick @ bcc) * s_rr, 1e-30))
    return [float(v) for v in np.percentile(sim_c - sim_b, (2.5, 97.5))], n_blocks


def wind_from_states(broad, scale: float, states: dict) -> np.ndarray:
    return np.array([[broad.sample(c) * scale for c in (states[d].surface.u, states[d].surface.v)] for d in DAYS])


def stage_a_cause_and_controls(data: dict, boxes: dict) -> tuple[list[dict], list[dict]]:
    grid, broad, scale = data["grid"], data["broad"], data["scales"]["surface"]
    cfg, lat = grid.config, grid.lat_centers
    ref_s = data["season"]
    edge = data["groups"]["mountain edge"] & data["study"]
    land_f = broad(data["geo"]["land"])

    def make_w(fn):
        return np.array([[broad.sample(c) * scale for c in fn(d, data["o3"][d])] for d in DAYS])

    variants = {
        "O3": data["model"],
        "lower_pressure": make_w(
            lambda d, st: (lambda w: (w.u, w.v))(
                solve_damped_wind(*spherical_gradient(st.p_low_rel_hpa, lat, cfg.grid_deg), lat, st.r_sfc_eff, cfg)
            )
        ),
        "hypsometric_only": make_w(
            lambda d, st: (lambda w: (w.u, w.v))(
                solve_damped_wind(
                    *spherical_gradient(
                        st.p_sfc_rel_hpa
                        + cfg.alpha_low_hpa_per_c
                        * smooth_spherical(st.t_sl_c - cfg.t_ref_c, cfg.p_low_temp_sigma_deg, lat, cfg.grid_deg),
                        lat,
                        cfg.grid_deg,
                    ),
                    lat,
                    st.r_sfc_eff,
                    cfg,
                )
            )
        ),
        "non_hypsometric": make_w(
            lambda d, st: (lambda w: (w.u, w.v))(
                solve_damped_wind(
                    *spherical_gradient(
                        st.p_low_rel_hpa
                        - cfg.alpha_low_hpa_per_c
                        * smooth_spherical(st.t_sl_c - cfg.t_ref_c, cfg.p_low_temp_sigma_deg, lat, cfg.grid_deg),
                        lat,
                        cfg.grid_deg,
                    ),
                    lat,
                    st.r_sfc_eff,
                    cfg,
                )
            )
        ),
        "lower_drag": make_w(
            lambda d, st: (lambda w: (w.u, w.v))(
                solve_damped_wind(*spherical_gradient(st.p_sfc_rel_hpa, lat, cfg.grid_deg), lat, st.r_low_eff, cfg)
            )
        ),
        "full_lower": make_w(lambda d, st: (st.lower.u, st.lower.v)),
        "grad_z_3layer": wind_from_states(
            broad,
            scale,
            {
                d: m1t4.apply_high_ground(
                    grid, data["o3"][d], m1t4.HighGroundOption("p3_750_2250", z0_m=750.0, z_low_m=2250.0, use_upper=True)
                )
                for d in DAYS
            },
        ),
        "scalar_Pz_pitfall": make_w(
            lambda d, st: (lambda w: (w.u, w.v))(
                solve_damped_wind(
                    *spherical_gradient(
                        st.p_sfc_rel_hpa
                        + grid.land_frac
                        * np.clip((grid.land_elev_m - 300.0) / 1200.0, 0.0, 1.0)
                        * (st.p_low_rel_hpa - st.p_sfc_rel_hpa),
                        lat,
                        cfg.grid_deg,
                    ),
                    lat,
                    st.r_sfc_eff,
                    cfg,
                )
            )
        ),
    }

    dirs = {nm: dir_matrix(w, ref_s) for nm, w in variants.items()}
    ok_common = np.logical_and.reduce([np.isfinite(d) for d in dirs.values()])
    subsets = {
        "all edges": edge,
        "edges <1000m": edge & (data["ground"] < 1000),
        "edges >1500m": edge & (data["ground"] > 1500),
        "inland edges (>0.95)": edge & (land_f > 0.95),
        "coastal edges (<=0.95)": edge & (land_f <= 0.95),
        **{
            k: edge & boxes[k]
            for k in (
                "Rockies",
                "Himalaya and Tibet",
                "Tian Shan and Altai",
                "Northern Andes",
                "Southern Andes",
                "Zagros",
                "Mexico",
                "Caucasus and Anatolia",
            )
        },
    }
    cause_rows = []
    for sname, smask in subsets.items():
        for nm, w in variants.items():
            sim = sim_score(w, ref_s, smask)
            rmse = rmse_score(w, ref_s, smask)
            spd_rat = float(
                np.hypot(w[:, 0, smask], w[:, 1, smask]).mean()
                / np.maximum(np.hypot(ref_s[:, 0, smask], ref_s[:, 1, smask]).mean(), 1e-9)
            )
            ok_pair = np.isfinite(dirs[nm]) & np.isfinite(dirs["O3"])
            pd_all, _, n_pair = pairwise_dir(dirs[nm], dirs["O3"], smask)
            cm_vals = dirs[nm][:, smask][ok_common[:, smask]]
            cm_all = float(np.median(cm_vals)) if cm_vals.size else None
            row = dict(
                subset=sname,
                variant=nm,
                tiles=int(smask.sum()),
                pair_dirs=n_pair,
                common_dirs=int(ok_common[:, smask].sum()),
                cell_dates=distinct_cell_dates(data, smask, ok_pair),
                similarity=sim,
                rmse=rmse,
                speed_ratio=spd_rat,
                pair_dir_all=pd_all,
                common_dir_all=cm_all,
            )
            for k, d in enumerate(DAYS):
                pd_k, _, n_k = pairwise_dir(dirs[nm], dirs["O3"], smask, ks=[k])
                row[f"pair_dir_{d}"] = pd_k
                row[f"pair_n_{d}"] = n_k
            cause_rows.append(row)

    # Elevation-matched controls across land groups
    elev_rows = []
    o3 = data["model"]
    truth = data["truth"]
    parent = data["parent"]
    d_o3_b = dirs["O3"]
    d_o3_t = dir_matrix(o3, truth)
    for bname, lo, hi in [("<500m", -100, 500), ("500-1500m", 500, 1500), (">1500m", 1500, 9000)]:
        for gname in ("open", "hill edge", "mountain edge", "mountainous"):
            m = data["groups"][gname] & data["study"] & (data["ground"] >= lo) & (data["ground"] < hi)
            if m.sum() == 0:
                continue
            ok_b = np.isfinite(d_o3_b[:, m])
            ok_t = np.isfinite(d_o3_t[:, m])
            inland_frac = float((land_f[m] > 0.95).mean())
            b_mse = float(((o3[:, :, m] - ref_s[:, :, m]) ** 2).sum(1).mean())
            l_mse = float(((parent[:, :, m] - truth[:, :, m]) ** 2).sum(1).mean())
            tot_mse = float(((o3[:, :, m] - truth[:, :, m]) ** 2).sum(1).mean())
            x_m, y_m = o3[:, :, m], ref_s[:, :, m]
            alpha_b = float((x_m * y_m).sum() / np.maximum((x_m**2).sum(), 1e-12))
            amp_mse = b_mse - float(((alpha_b * x_m - y_m) ** 2).sum(1).mean())
            elev_rows.append(
                dict(
                    band=bname,
                    group=gname,
                    tiles=int(m.sum()),
                    inland_frac=inland_frac,
                    broad_sim=sim_score(o3, ref_s, m),
                    broad_rmse=float(np.sqrt(b_mse)),
                    broad_amp_ms2=amp_mse,
                    broad_pat_ms2=b_mse - amp_mse,
                    local_ms2=l_mse,
                    total_rmse=float(np.sqrt(tot_mse)),
                    calm_broad_rmse=float(np.sqrt((ref_s[:, :, m] ** 2).sum(1).mean())),
                    calm_tile_rmse=float(np.sqrt((truth[:, :, m] ** 2).sum(1).mean())),
                    broad_dir=float(np.median(d_o3_b[:, m][ok_b])) if ok_b.any() else None,
                    tile_dir=float(np.median(d_o3_t[:, m][ok_t])) if ok_t.any() else None,
                    o3_over_truth=float(
                        np.hypot(o3[:, 0, m], o3[:, 1, m]).mean()
                        / np.maximum(np.hypot(truth[:, 0, m], truth[:, 1, m]).mean(), 1e-9)
                    ),
                )
            )
    return cause_rows, elev_rows


def evaluate_hg_checks(data, ref_s, o3, slow, cand, test_mask, boxes, range_names):
    """Evaluate 1T-4 Stage B pass marks on a given test mask (pairwise directions)."""
    edge_test = data["groups"]["mountain edge"] & test_mask
    d_o3 = dir_matrix(o3, ref_s)
    d_c = dir_matrix(cand, ref_s)
    s_o3 = sim_score(o3, ref_s, edge_test)
    s_sl = sim_score(slow, ref_s, edge_test)
    s_c = sim_score(cand, ref_s, edge_test)
    ci, n_blocks = block_sim_ci(data, ref_s, o3, cand, edge_test)

    pd_c, pd_o, n_pair = pairwise_dir(d_c, d_o3, edge_test)
    seasons_ok = True
    season_details = {}
    for k, day in enumerate(DAYS):
        ck, ok_, nk = pairwise_dir(d_c, d_o3, edge_test, ks=[k])
        ok_flag = True if ck is None else (ck <= ok_ + 1e-9)
        seasons_ok = seasons_ok and ok_flag
        season_details[str(day)] = dict(cand=ck, o3=ok_, n=nk, ok=ok_flag)

    for rcheck in ("Rockies", "Himalaya and Tibet"):
        rm = edge_test & boxes[rcheck]
        if rm.sum() >= 50:
            ck, ok_, nk = pairwise_dir(d_c, d_o3, rm, ks=[1])
            ok_flag = True if ck is None else (ck <= ok_ + 1e-9)
            seasons_ok = seasons_ok and ok_flag
            season_details[f"{rcheck}_20"] = dict(cand=ck, o3=ok_, n=nk, ok=ok_flag)

    wins = 0
    total_r = 0
    for rn in range_names:
        rm = edge_test & boxes[rn]
        if rm.sum() >= 50:
            total_r += 1
            if sim_score(cand, ref_s, rm) > sim_score(o3, ref_s, rm):
                wins += 1

    checks = dict(
        sim_gain=bool(s_c > max(s_o3, s_sl) and ci[0] > 0.0),
        direction=bool(pd_c is not None and pd_c < pd_o),
        seasons=bool(seasons_ok),
        ranges=bool(total_r > 0 and wins >= (2.0 / 3.0) * total_r),
    )
    return dict(
        sim_o3=s_o3,
        sim_slow=s_sl,
        sim_cand=s_c,
        sim_delta=s_c - s_o3,
        sim_ci=ci,
        blocks=n_blocks,
        pair_dir_o3=pd_o,
        pair_dir_cand=pd_c,
        pair_n=n_pair,
        wins=wins,
        of=total_r,
        seasons=season_details,
        checks=checks,
        passed=all(checks.values()),
    )


def run_inherited(apply_map: dict, *, with_annual=False):
    """Run all 14 inherited atmospheric checks for named state-transform functions."""
    original = t.fields

    def fields(dates, observed=False):
        p0, p3, u2 = t.o._base_fields(dates)
        off, anomalies, _ = t.o.o1o.evaluate_ocean_coupled(dates, u2, t.O3, p.CFG, observed_ocean=observed)
        # Match the annual field used to build the U2 terms being replaced.
        if with_annual and not observed:
            annual = p.annual_mean(t.o.o1o.apply_ocean_grid(dates[20][0], anomalies[0], t.O3.alpha_air))

        def transform(fn, day, state):
            grid_d, annual_d = dates[day]
            if with_annual:
                return fn(grid_d, state, annual_d if observed else annual, observed)
            return fn(grid_d, state)

        return {
            t.P0: p0,
            t.P3: p3,
            "off": off,
            **{n: {d: transform(fn, d, s) for d, s in off.items()} for n, fn in apply_map.items()},
        }

    t.fields = fields
    try:
        source = json.loads((t.o.OUT / "manifest.json").read_text())
        scales = json.loads((t.o.OUT / "results.json").read_text())["p3_scales"]
        world, cache, hashes = p.load_verified_1b_cache()
        ref = p.load_reference()
        grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
        f, obs = p.Frame(grid), p.reference_fields(ref, grid)
        for path in (p.Z850, t.o.SST_NPZ):
            hashes[str(path)] = p.compute_sha256(path)
        with np.load(p.Z850) as z:
            phi = p.interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)
        dev, jets = t._development(hashes, scales["lower"])
        if hashes != source["inputs"]:
            raise ValueError("Inputs differ from 1O")
        earth = {k: fields(d, k != t.PRIMARY) for k, d in inputs.items()}
        base = earth[t.PRIMARY]
        tables = dict(dev=dev, jets=jets, recovery=[], regressions=[], speeds=[])
        scores = {}
        for name, dates in base.items():
            for day in t.SUMMER_SIGN:
                jets.append(
                    dict(
                        candidate=name,
                        world="Earth",
                        day=day,
                        added_easterly_ms=t.r5b.jet(grid, base[t.P3][day], dates[day], day, scales["lower"]),
                    )
                )
            scores[name] = p._score_candidate(name, {k: v[name] for k, v in earth.items()}, f, obs, phi)
        t.verify_control(scores["off"]["regions"])

        exact = {n: t.evaluate(n, scores, dev, tables, scales) for n in ("off", *apply_map)}

        # Evaluate again with the proposed (UNAPPROVED) +0.5 deg allowance on the two DJF ocean caps.
        orig_caps = t.CAPS
        t.CAPS = ALLOWANCE_CAPS
        dummy_tables = dict(dev=dev, jets=jets, recovery=[], regressions=[], speeds=[])
        try:
            conditional = {n: t.evaluate(n, scores, dev, dummy_tables, scales) for n in ("off", *apply_map)}
        finally:
            t.CAPS = orig_caps

        # Extract the two DJF cap errors for transparent reporting.
        cap_values = {}
        for n in ("off", *apply_map):
            reg = t.r5.index(scores[n], t.PRIMARY)
            cap_values[n] = {
                "Arabian Sea DJF sfc": float(reg[(t.r5.SEA, "surface", 50)]["regional_error"]),
                "North Atlantic DJF sfc": float(reg[("North Atlantic westerlies", "surface", 50)]["regional_error"]),
            }
        return exact, conditional, cap_values, tables
    finally:
        t.fields = original


def main():
    if (OUT / "results.json").exists():
        raise FileExistsError(OUT / "results.json")

    data = one.load()
    grid, broad, scale = data["grid"], data["broad"], data["scales"]["surface"]
    ref_s, truth, geo = data["season"], data["truth"], data["geo"]
    edge = data["groups"]["mountain edge"]
    high = data["groups"]["mountainous"]
    boxes = {k: p.region_mask(data["lat"], data["lon"], b) for k, b in one.RANGES.items()}
    range_names = [k for k, bm in boxes.items() if (bm & edge & data["study"]).sum() >= 50]

    # Unit checks: identity option reproduces O3, and all land-only options have 0.0 ocean delta.
    o3_states = data["o3"]
    o3 = data["model"]
    id_states = {d: m1t4.apply_high_ground(grid, o3_states[d], m1t4.HighGroundOption("O3", z0_m=np.inf)) for d in DAYS}
    if not np.allclose(wind_from_states(broad, scale, id_states), o3, atol=1e-12):
        raise ValueError("Identity HighGroundOption did not reproduce O3")

    pure_ocean = grid.land_frac == 0.0
    hg_states = {}
    hg_winds = {}
    for fam, opts in m1t4.HIGH_GROUND_FAMILIES.items():
        for opt in opts:
            st_map = {d: m1t4.apply_high_ground(grid, o3_states[d], opt) for d in DAYS}
            for d in DAYS:
                du = float(np.max(np.abs(st_map[d].surface.u[pure_ocean] - o3_states[d].surface.u[pure_ocean])))
                dv = float(np.max(np.abs(st_map[d].surface.v[pure_ocean] - o3_states[d].surface.v[pure_ocean])))
                if du != 0.0 or dv != 0.0:
                    raise ValueError(f"Land-only option {opt.name} leaked onto pure ocean: du={du}, dv={dv}")
            hg_states[opt.name] = st_map
            hg_winds[opt.name] = wind_from_states(broad, scale, st_map)

    # Stage A: Cause separation & elevation-matched controls
    cause_rows, elev_rows = stage_a_cause_and_controls(data, boxes)

    # Stage B: High-ground selection by vector similarity (NOT RMSE)
    slow_opt = m1t4.HIGH_GROUND_FAMILIES["slow_only"][0]
    slow_w = hg_winds[slow_opt.name]
    hg_rows = []
    splits_out = {}
    d_o3_b = dir_matrix(o3, ref_s)

    for split, (fit_key, test_key) in dict(
        registered=("fit", "test"), reverse=("test", "fit"), pooled=("study", "study")
    ).items():
        fit_mask = (edge | high) & data[fit_key]
        test_mask = data[test_key]
        picked = {
            fam: max(opts, key=lambda o: sim_score(hg_winds[o.name], ref_s, fit_mask))
            for fam, opts in m1t4.HIGH_GROUND_FAMILIES.items()
        }
        verdicts = {}
        for fam, opt in picked.items():
            w = hg_winds[opt.name]
            if fam != "slow_only":
                verdicts[fam] = evaluate_hg_checks(data, ref_s, o3, slow_w, w, test_mask, boxes, range_names)
            for sname, smask in [
                *((gname, data["groups"][gname] & test_mask) for gname in data["groups"]),
                *((rn, boxes[rn] & edge & test_mask) for rn in range_names if (boxes[rn] & edge & test_mask).sum() >= 50),
            ]:
                d_w = dir_matrix(w, ref_s)
                ok_pair = np.isfinite(d_w) & np.isfinite(d_o3_b)
                pd_c, pd_o, n_pair = pairwise_dir(d_w, d_o3_b, smask)
                hg_rows.append(
                    dict(
                        split=split,
                        family=fam,
                        option=opt.name,
                        sample=sname,
                        tiles=int(smask.sum()),
                        pair_dirs=n_pair,
                        cell_dates=distinct_cell_dates(data, smask, ok_pair),
                        sim_o3=sim_score(o3, ref_s, smask),
                        sim=sim_score(w, ref_s, smask),
                        rmse=rmse_score(w, ref_s, smask),
                        calm_rmse=float(np.sqrt((ref_s[:, :, smask] ** 2).sum(1).mean())),
                        speed_bias=speed_bias(w, ref_s, smask),
                        pair_dir_o3=pd_o,
                        pair_dir=pd_c,
                    )
                )
        splits_out[split] = dict(options={fam: asdict(o) for fam, o in picked.items()}, verdict=verdicts)
        if split == "pooled":
            pooled_picked = picked

    # Leave-One-Range-Out (LORO) validation across all 16 named ranges
    loro_rows = []
    loro_wins = {fam: 0 for fam in list(m1t4.HIGH_GROUND_FAMILIES)[1:]}
    for rn in range_names:
        hold_mask = boxes[rn] & edge & data["study"]
        fit_mask = (edge | high) & data["study"] & ~boxes[rn]
        s0 = sim_score(o3, ref_s, hold_mask)
        for fam, opts in m1t4.HIGH_GROUND_FAMILIES.items():
            if fam == "slow_only":
                continue
            opt = max(opts, key=lambda o: sim_score(hg_winds[o.name], ref_s, fit_mask))
            w = hg_winds[opt.name]
            sc = sim_score(w, ref_s, hold_mask)
            pd_c, pd_o, n_pair = pairwise_dir(dir_matrix(w, ref_s), d_o3_b, hold_mask)
            won = sc > s0
            loro_wins[fam] += int(won)
            loro_rows.append(
                dict(
                    range=rn,
                    family=fam,
                    option=opt.name,
                    tiles=int(hold_mask.sum()),
                    pair_dirs=n_pair,
                    sim_o3=s0,
                    sim=sc,
                    sim_delta=sc - s0,
                    won=won,
                    pair_dir_o3=pd_o,
                    pair_dir=pd_c,
                )
            )

    # Identify best diagnostic high-ground family (highest pooled similarity on mountain edges)
    fam_order = ["pressure_2layer", "pressure_3layer", "pressure_3layer_drag"]
    edge_study = edge & data["study"]
    best_diag_fam = max(fam_order, key=lambda f: sim_score(hg_winds[pooled_picked[f].name], ref_s, edge_study))
    best_diag_opt = pooled_picked[best_diag_fam]
    hg_base_states = hg_states[best_diag_opt.name]
    hg_base_w = hg_winds[best_diag_opt.name]

    # Stage C: Upstream blocking test against slope-only control (on O3 and on best high-ground base)
    q_obs = data["parent"][:, 0] * geo["nx"] + data["parent"][:, 1] * geo["ny"]
    ref_sp = np.hypot(data["parent"][:, 0], data["parent"][:, 1])
    pos_cuts = {
        "all": np.ones((4, len(data["lat"])), dtype=bool),
        "windward": q_obs > 0.5 * ref_sp,
        "lee": q_obs < -0.5 * ref_sp,
        "along": np.abs(q_obs) <= 0.5 * ref_sp,
    }
    blk_rows = []
    blk_states = {}
    blk_winds = {}
    for base_label, base_st_map, base_w in (("O3", o3_states, o3), (best_diag_opt.name, hg_base_states, hg_base_w)):
        d_b_broad = dir_matrix(base_w, ref_s)
        d_b_fine = dir_matrix(base_w, truth)
        for bopt in m1t4.BLOCKING_OPTIONS:
            st_map = {d: m1t4.apply_blocking(grid, base_st_map[d], bopt) for d in DAYS}
            w = wind_from_states(broad, scale, st_map)
            if base_label == best_diag_opt.name:
                blk_states[bopt.name] = st_map
                blk_winds[bopt.name] = w
            d_w_broad = dir_matrix(w, ref_s)
            d_w_fine = dir_matrix(w, truth)
            for sname, smask in [
                ("all edges", edge_study),
                ("edge_reg_test", edge & data["test"]),
                ("edge_rev_test", edge & data["fit"]),
                ("New Zealand", edge_study & boxes["New Zealand"]),
                ("Southern Andes", edge_study & boxes["Southern Andes"]),
                ("Rockies", edge_study & boxes["Rockies"]),
            ]:
                for tgt_name, tgt, d_w, d_b in (
                    ("broad_2.5", ref_s, d_w_broad, d_b_broad),
                    ("fine_0.25", truth, d_w_fine, d_b_fine),
                ):
                    for pname, pmask in pos_cuts.items():
                        if sname != "all edges" and pname not in ("all", "windward"):
                            continue
                        ok_pair = pmask & smask[None, :] & np.isfinite(d_w) & np.isfinite(d_b)
                        blk_rows.append(
                            dict(
                                base=base_label,
                                blocking=bopt.name,
                                reach_deg=bopt.reach_deg,
                                beta=bopt.beta,
                                land_only=bopt.land_only,
                                sample=sname,
                                target=tgt_name,
                                position=pname,
                                pair_dirs=int(ok_pair.sum()),
                                sim_base=sim_score(base_w, tgt, smask),
                                sim=sim_score(w, tgt, smask),
                                pair_dir_base=float(np.median(d_b[ok_pair])) if ok_pair.any() else None,
                                pair_dir=float(np.median(d_w[ok_pair])) if ok_pair.any() else None,
                                rmse=rmse_score(w, tgt, smask),
                            )
                        )

    # Pick best upstream land-only blocking candidate by windward direction improvement on broad 2.5
    ww_m = pos_cuts["windward"] & edge_study[None, :]
    d_hb = dir_matrix(hg_base_w, ref_s)

    def ww_dir(w):
        d = dir_matrix(w, ref_s)
        ok = ww_m & np.isfinite(d) & np.isfinite(d_hb)
        return float(np.median(d[ok])) if ok.any() else 999.0

    best_slope = min(
        [o for o in m1t4.BLOCKING_OPTIONS if o.reach_deg == 0.0], key=lambda o: ww_dir(blk_winds[o.name])
    )
    best_up_land = min(
        [o for o in m1t4.BLOCKING_OPTIONS if o.reach_deg > 0.0 and o.land_only],
        key=lambda o: ww_dir(blk_winds[o.name]),
    )
    best_up_coast = min(
        [o for o in m1t4.BLOCKING_OPTIONS if o.reach_deg > 0.0 and not o.land_only],
        key=lambda o: ww_dir(blk_winds[o.name]),
    )

    # Stage D: Unchanged Stage 1 local surface rule (NO aloft) on pairwise-matched denominators
    s1_coefs = json.loads((one.OUT / "results.json").read_text())["splits"]
    local_names = terrain.LADDER["surface"]

    def add_local(base_w, split):
        coef = np.array(list(s1_coefs[split]["coefficients"]["surface"].values()))
        return one.apply(data, base_w, local_names, coef, data["aloft_model"])

    e2e_rows = []
    d_o3_t = dir_matrix(o3, truth)
    land_f = broad(geo["land"])
    for split, test_key in (("registered", "test"), ("reverse", "fit")):
        tmask = data[test_key]
        candidates = {
            "O3": o3,
            "slow_only": slow_w,
            best_diag_opt.name: hg_base_w,
            f"{best_diag_opt.name}+{best_up_land.name}": blk_winds[best_up_land.name],
            "O3+local": add_local(o3, split),
            "slow_only+local": add_local(slow_w, split),
            f"{best_diag_opt.name}+local": add_local(hg_base_w, split),
            f"{best_diag_opt.name}+{best_up_land.name}+local": add_local(blk_winds[best_up_land.name], split),
        }
        masks_e2e = {
            "mountain edge": edge & tmask,
            "mountainous": high & tmask,
            "hill edge": data["groups"]["hill edge"] & tmask,
            "open": data["groups"]["open"] & tmask,
            "edge_inland": edge & tmask & (land_f > 0.95),
            "edge_coastal": edge & tmask & (land_f <= 0.95),
        }
        for cname, cw in candidates.items():
            d_c_t = dir_matrix(cw, truth)
            for mname, mm in masks_e2e.items():
                ok_pair = np.isfinite(d_c_t) & np.isfinite(d_o3_t)
                pd_c, pd_o, n_pair = pairwise_dir(d_c_t, d_o3_t, mm)
                e2e_rows.append(
                    dict(
                        split=split,
                        candidate=cname,
                        sample=mname,
                        tiles=int(mm.sum()),
                        pair_dirs=n_pair,
                        cell_dates=distinct_cell_dates(data, mm, ok_pair),
                        sim=sim_score(cw, truth, mm),
                        rmse=rmse_score(cw, truth, mm),
                        calm_rmse=float(np.sqrt((truth[:, :, mm] ** 2).sum(1).mean())),
                        speed_bias=speed_bias(cw, truth, mm),
                        pair_dir_o3=pd_o,
                        pair_dir=pd_c,
                    )
                )
            # Windward / lee / along on mountain edges
            for pname, pmask in pos_cuts.items():
                if pname == "all":
                    continue
                ok_p = pmask & (edge & tmask)[None, :] & np.isfinite(d_c_t) & np.isfinite(d_o3_t)
                e2e_rows.append(
                    dict(
                        split=split,
                        candidate=cname,
                        sample=f"edge_{pname}",
                        tiles=int((edge & tmask).sum()),
                        pair_dirs=int(ok_p.sum()),
                        cell_dates=0,
                        sim=None,
                        rmse=None,
                        calm_rmse=None,
                        speed_bias=None,
                        pair_dir_o3=float(np.median(d_o3_t[ok_p])) if ok_p.any() else None,
                        pair_dir=float(np.median(d_c_t[ok_p])) if ok_p.any() else None,
                    )
                )

    # Stage E: All 14 inherited atmospheric checks (exact caps + proposed +0.5 allowance)
    apply_map = {
        fam: (lambda g, s, opt=opt: m1t4.apply_high_ground(g, s, opt))
        for fam, opt in pooled_picked.items()
    }
    apply_map[f"best+{best_slope.name}"] = lambda g, s, bo=best_slope, ho=best_diag_opt: m1t4.apply_blocking(
        g, m1t4.apply_high_ground(g, s, ho), bo
    )
    apply_map[f"best+{best_up_land.name}"] = lambda g, s, bo=best_up_land, ho=best_diag_opt: m1t4.apply_blocking(
        g, m1t4.apply_high_ground(g, s, ho), bo
    )
    apply_map[f"best+{best_up_coast.name}"] = lambda g, s, bo=best_up_coast, ho=best_diag_opt: m1t4.apply_blocking(
        g, m1t4.apply_high_ground(g, s, ho), bo
    )
    exact_atm, cond_atm, cap_vals, inh_tables = run_inherited(apply_map)

    # Overall Stage B verdict
    hg_passed = {
        fam: bool(
            splits_out["registered"]["verdict"][fam]["passed"]
            and splits_out["reverse"]["verdict"][fam]["passed"]
            and exact_atm[fam]["passed"]
        )
        for fam in fam_order
    }
    hg_passed_cond = {
        fam: bool(
            splits_out["registered"]["verdict"][fam]["passed"]
            and splits_out["reverse"]["verdict"][fam]["passed"]
            and cond_atm[fam]["passed"]
        )
        for fam in fam_order
    }
    qual = [f for f in fam_order if hg_passed[f]]
    if qual:
        best_s = max(splits_out["pooled"]["verdict"][f]["sim_cand"] for f in qual)
        choice = next(f for f in qual if splits_out["pooled"]["verdict"][f]["sim_cand"] >= best_s - 0.005)
    else:
        choice = None

    OUT.mkdir(parents=True, exist_ok=True)
    for name, table in [
        ("cause_separation", cause_rows),
        ("elevation_controls", elev_rows),
        ("high_ground", hg_rows),
        ("loro", loro_rows),
        ("blocking", blk_rows),
        ("end_to_end", e2e_rows),
        ("inherited_dev", inh_tables["dev"]),
        ("inherited_jets", inh_tables["jets"]),
        ("inherited_regressions", inh_tables["regressions"]),
        ("inherited_speeds", inh_tables["speeds"]),
        ("inherited_recovery", inh_tables["recovery"]),
    ]:
        if table:
            _write_csv(OUT / f"{name}.csv", table)

    results = dict(
        high_ground_choice=choice,
        best_diagnostic=dict(family=best_diag_fam, option=asdict(best_diag_opt)),
        blocking_picks=dict(
            slope=asdict(best_slope),
            upstream_land=asdict(best_up_land),
            upstream_coast=asdict(best_up_coast),
        ),
        hg_passed_exact=hg_passed,
        hg_passed_conditional_05=hg_passed_cond,
        loro_wins=loro_wins,
        splits=splits_out,
        cap_values=cap_vals,
        atmosphere_exact=exact_atm,
        atmosphere_conditional_05=cond_atm,
    )
    t.write_json(OUT / "results.json", json.loads(json.dumps(results, default=lambda v: v.item()).replace("Infinity", "null")))

    here = Path(__file__).parent
    t.write_json(
        OUT / "manifest.json",
        dict(
            command="python3 -B -m tools.atmosphere.run_1t4",
            numpy=np.__version__,
            commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
            inputs=data["hashes"],
            reference_1t3=data["reference"]["output_sha256"],
            stage1_1t3=p.compute_sha256(one.OUT / "manifest.json"),
            code={
                n: p.compute_sha256(here / n)
                for n in ("run_1t4.py", "mountain_1t4.py", "run_1t3.py", "terrain_1t3.py", "run_1t.py")
            },
            outputs={q.name: p.compute_sha256(q) for q in sorted(OUT.iterdir()) if q.is_file()},
        ),
    )
    print("choice:", choice, "best_diag:", best_diag_opt.name)
    print("passed_exact:", hg_passed)
    print("passed_cond_05:", hg_passed_cond)
    print("loro_wins:", loro_wins)


if __name__ == "__main__":
    main()
