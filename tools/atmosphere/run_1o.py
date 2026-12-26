# SPDX-License-Identifier: GPL-3.0-or-later
"""Run the registered Stage 1O gyre-aware ocean currents comparison.

Usage:
    python3 -B -m tools.atmosphere.run_1o --check   # no ERA5 SST read
    python3 -B -m tools.atmosphere.run_1o           # single scoring run
"""

from __future__ import annotations

from dataclasses import asdict
import json
from pathlib import Path
import platform
import subprocess
import sys
from typing import Any

import numpy as np

from . import ocean_1o as o1o, regional_1r5b as u_reg, run_1p as p, run_1r5 as r5, run_1r5b as r5b
from .render import CMAP_DIVERGING_TEMP
from .run_1m import _write_csv

OUT = Path(".local/atmosphere/1o")
SST_NPZ = Path(".local/atmosphere/1d/sst.npz")
R5B_OUT = Path(".local/atmosphere/1r5b")

P0, P3 = r5.P0, r5.P3
O0 = o1o.LADDER[0].name
PRIMARY = r5.PRIMARY
SUMMER_SIGN = r5b.SUMMER_SIGN
SPEED_RANGE = r5b.SPEED_RANGE
JET_LIMIT = r5b.JET_LIMIT
TOLERANCE = r5b.TOLERANCE
P3_CAPPED = r5b.P3_CAPPED

PRIMARY_SST_BOXES = {
    "Japan": (140, 160, 28, 38),
    "North Atlantic": (-65, -30, 35, 48),
    "California": (-135, -120, 27, 40),
    "Atacama": (-85, -70, -28, -16),
}
PRIMARY_SST_SIGNS = {
    "Japan": 1,
    "North Atlantic": 1,
    "California": -1,
    "Atacama": -1,
}
UPWELLING_BOX = (45, 62, 5, 22)
EXTRA_SST_BOXES = {
    "Western Europe": (-20, 0, 36, 55),
    "Labrador and Newfoundland": (-65, -45, 45, 55),
    "Western Australia": (100, 116, -35, -18),
    "Global valid ocean": (-180, 180, -90, 90),
}
SST_4BOX_LIMIT = 2.40


def _local_maps(name: str, f, dates, obs, scales) -> None:
    """Render regional and SLP maps titled '1O | ...' without mutating r5.OUT."""
    for region, box in (("Asia", (45, 110, -5, 35)), ("Africa", (-25, 40, -5, 35)),
                        ("Australia", (105, 170, -40, 0))):
        panels = []
        for h, (code, label, vmax) in p.LAYERS.items():
            for d in (20, 50):
                w = getattr(dates[d], h)
                panels.append(p._region(
                    f.grid, (w.u, w.v), (obs[d]["u" + code], obs[d]["v" + code]),
                    box, f"{label} | {p.NAMES[d]}", vmax, p.HEIGHTS[h][1], p.CFG.calm_threshold,
                    scales[h], mask_high=~f.low if h == "lower" else None))
        p._compose_grid(
            panels, 2, f"1O | {name} | {region}",
            "Orange model (P3 scale), blue ERA5. Gray masks high terrain at 850 hPa.",
            OUT / "maps" / f"{name}_{region}.png")
    panels = []
    for d, st in dates.items():
        diff = f.anomaly(st.p_sfc_rel_hpa) - f.anomaly(obs[d]["msl"])
        panels.append(p._render_panel(
            np.where(f.low, diff, np.nan), f.grid.land_frac, -20, 20,
            p.CMAP_DIVERGING_PRES, p.NAMES[d], "hPa"))
    p._compose_grid(
        panels, 2, f"1O | {name} | SLP anomaly minus ERA5", "Low ground only",
        OUT / "maps" / f"{name}_pressure.png")


def _centre_sst(field: np.ndarray, valid: np.ndarray) -> np.ndarray:
    row_mean = np.where(valid, field, 0.0).sum(axis=1) / np.maximum(valid.sum(axis=1), 1)
    return np.where(valid, field - row_mean[:, None], np.nan)


def _sst_scores(grid, ref, anomalies_by_cand: dict[str, dict[int, np.ndarray]]):
    """Score annual (day 0) and seasonal (days 5, 20, 35, 50) anomalies using 1D/1R-2 protocol."""
    _, lat, lon, days = ref
    xx, yy = np.meshgrid(grid.lon_centers, grid.lat_centers)
    weights = np.cos(np.radians(yy))
    with np.load(SST_NPZ) as data:
        if not np.array_equal(lat, data["lat"]) or not np.array_equal(lon, data["lon"]):
            raise ValueError("SST axes differ from 1C")
        monthly = data["sst"]

    all_boxes = {**PRIMARY_SST_BOXES, "Western Arabian Sea": UPWELLING_BOX, **EXTRA_SST_BOXES}
    rows: list[dict[str, Any]] = []
    annual_maps: dict[str, np.ndarray] = {}
    seasonal_o2: dict[int, np.ndarray] = {}

    for d, months in {0: tuple(range(12)), **p.SEASONS}.items():
        field = p.season_mean(monthly, days, months)
        mass = p.interpolate(np.isfinite(field).astype(float), lat, lon, yy, xx)
        observed = p.interpolate(np.nan_to_num(field), lat, lon, yy, xx) / np.maximum(mass, 1e-9)
        valid = (grid.ocean_frac >= 0.9) & (mass > 0.0)
        actual = _centre_sst(observed, valid)
        centered = {k: _centre_sst(v[d], valid) for k, v in anomalies_by_cand.items()}

        if d == 0:
            annual_maps = {"ERA5 annual SST": actual, **centered}
        else:
            seasonal_o2[d] = centered["O2_gyre_upwell"]

        for name, box in all_boxes.items():
            mask = valid if name == "Global valid ocean" else (p.region_mask(yy, xx, box) & valid)

            def avg(values: np.ndarray) -> float:
                return float(np.average(values[mask], weights=weights[mask]))

            row: dict[str, Any] = dict(
                day=d,
                region=name,
                cells=int(mask.sum()),
                observed=avg(actual),
                zero_mae=avg(np.abs(actual)),
            )
            for k, pred in centered.items():
                row[f"{k}_mean"] = avg(pred)
                row[f"{k}_mae"] = avg(np.abs(actual - pred))
            rows.append(row)

    # Render sst_annual.png (4 panels)
    ann_panels = [
        p._render_panel(annual_maps["ERA5 annual SST"], grid.land_frac, -5, 5, CMAP_DIVERGING_TEMP, "ERA5 annual SST", "deg C"),
        p._render_panel(annual_maps["O1_gyre"], grid.land_frac, -5, 5, CMAP_DIVERGING_TEMP, "O1_gyre", "deg C"),
        p._render_panel(annual_maps["O2_gyre_upwell"], grid.land_frac, -5, 5, CMAP_DIVERGING_TEMP, "O2_gyre_upwell", "deg C"),
        p._render_panel(annual_maps["O2_gyre_upwell"] - annual_maps["ERA5 annual SST"], grid.land_frac, -5, 5, CMAP_DIVERGING_TEMP, "O2_gyre_upwell minus ERA5", "deg C"),
    ]
    p._compose_grid(
        ann_panels, 2, "1O | Annual zonally-centred SST anomaly",
        "Ocean fraction >= 0.9 with finite ERA5 SST. Gray masks land and missing SST.",
        OUT / "maps" / "sst_annual.png")

    # Render sst_seasonal.png (4 panels for O2_gyre_upwell)
    seas_panels = [
        p._render_panel(seasonal_o2[d], grid.land_frac, -5, 5, CMAP_DIVERGING_TEMP, p.NAMES[d], "deg C")
        for d in p.SEASONS
    ]
    p._compose_grid(
        seas_panels, 2, "1O | O2_gyre_upwell seasonal SST anomaly",
        "Zonally centred over valid ocean. Seasonal cycle driven by Ekman upwelling.",
        OUT / "maps" / "sst_seasonal.png")

    return rows


def _evaluate_sst_marks(name: str, sst_rows: list[dict[str, Any]]) -> dict[str, Any]:
    if name in (P0, P3, O0):
        return dict(applicable=False)
    ann = {r["region"]: r for r in sst_rows if r["day"] == 0}
    mae_4box = float(np.mean([ann[b][f"{name}_mae"] for b in PRIMARY_SST_BOXES]))
    zero_4box = float(np.mean([ann[b]["zero_mae"] for b in PRIMARY_SST_BOXES]))

    primary_signs = {
        b: (ann[b][f"{name}_mean"] * sign > 0.0)
        for b, sign in PRIMARY_SST_SIGNS.items()
    }
    lab_ok = (ann["Labrador and Newfoundland"][f"{name}_mean"] < 0.0) and (
        ann["Labrador and Newfoundland"][f"{name}_mae"] < ann["Labrador and Newfoundland"]["zero_mae"]
    )
    eur_ok = (ann["Western Europe"][f"{name}_mean"] > 0.0) and (
        ann["Western Europe"][f"{name}_mae"] < ann["Western Europe"]["zero_mae"]
    )
    glob_mae = ann["Global valid ocean"][f"{name}_mae"]
    glob_zero = ann["Global valid ocean"]["zero_mae"]

    return dict(
        applicable=True,
        sst_4box_mae=mae_4box,
        zero_4box_mae=zero_4box,
        sst_4box=mae_4box <= SST_4BOX_LIMIT,
        primary_signs=primary_signs,
        labrador_fixed=lab_ok,
        western_europe_fixed=eur_ok,
        sst_signs=all(primary_signs.values()) and (lab_ok or eur_ok),
        global_mae=glob_mae,
        global_zero_mae=glob_zero,
        sst_global=glob_mae < glob_zero,
    )


def _base_fields(dates: dict[int, tuple[Any, np.ndarray]]):
    p0_states, p3_states, u2_states = {}, {}, {}
    for day, (g, annual) in dates.items():
        p0_states[day] = p.evaluate_date(g, day, p.CFG)
        base = p.p1p.evaluate_1p_date(g, day, p.CFG, o1o.P3, annual=annual)
        p3_states[day] = base
        u2_states[day] = u_reg.apply(g, base, annual, o1o.U2)
    return p0_states, p3_states, u2_states


def _check_only() -> None:
    """Structural and numerical verification on 1b_seasonal and 11-dev WITHOUT reading ERA5 SST."""
    world, fields_1b, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    _, inputs, _ = p.build_earth_inputs(world, fields_1b, ref)

    w11, _ = p.read_planetsmith_tsv(Path(p.DEV_WORLDS[0]))
    g11 = p.prepare_grid(w11, p.CFG)
    ann11 = p.annual_mean(g11)

    for label, dates in (("1b_seasonal", inputs[PRIMARY]), ("11-dev", {d: (g11, ann11) for d in p.SEASONS})):
        _, _, u2 = _base_fields(dates)
        g0 = dates[20][0]
        for c in o1o.LADDER:
            states, anomalies, sdiag = o1o.evaluate_ocean_coupled(dates, u2, c, p.CFG)
            # Zero land/lake temperature modification check
            g_mod = o1o.apply_ocean_grid(g0, anomalies[0], c.alpha_air)
            land_diff = float(max(
                np.max(np.abs(g_mod.t_sl_land_winter - g0.t_sl_land_winter)),
                np.max(np.abs(g_mod.t_sl_land_summer - g0.t_sl_land_summer)),
            ))
            lake_mask = (g0.ocean_frac == 0.0) & (g0.land_frac < 1.0)
            lake_diff = float(max(
                np.max(np.abs(g_mod.t_sl_water_winter[lake_mask] - g0.t_sl_water_winter[lake_mask])),
                np.max(np.abs(g_mod.t_sl_water_summer[lake_mask] - g0.t_sl_water_summer[lake_mask])),
            )) if lake_mask.any() else 0.0
            if land_diff != 0.0 or lake_diff != 0.0:
                raise AssertionError(f"{label}/{c.name}: land_diff={land_diff}, lake_diff={lake_diff}")

            for d in p.SEASONS:
                st = states[d]
                hinfo = p.health(g0, st)
                if hinfo["nonfinite"] != 0 or hinfo["seams"] != 0:
                    raise AssertionError(f"{label}/{c.name}/d{d}: health={hinfo}")
                if not np.all(np.isfinite(anomalies[d])):
                    raise AssertionError(f"{label}/{c.name}/d{d}: non-finite SST anomaly")
            if c.gyre:
                print(f"[check] {label:12s} {c.name:15s} stommel_res={sdiag['stommel']['rel_res']:.2e} "
                      f"land_diff={land_diff:.1f} lake_diff={lake_diff:.1f} OK")
            else:
                print(f"[check] {label:12s} {c.name:15s} control OK")
    print("Stage 1O --check passed (zero ERA5 SST read).")


def _development(hashes: dict[str, str], scale_lower: float):
    rows, jets, dev_diags, dev_sst_panels = [], [], {}, []
    for path in map(Path, p.DEV_WORLDS):
        p._guard_not_reserved(path)
        hashes[str(path)] = p.compute_sha256(path)
        world, _ = p.read_planetsmith_tsv(path)
        g = p.prepare_grid(world, p.CFG)
        annual = p.annual_mean(g)
        dates = {d: (g, annual) for d in p.SEASONS}
        p0_s, p3_s, u2_s = _base_fields(dates)

        states: dict[str, Any] = {P0: p0_s, P3: p3_s}
        label = path.stem.removeprefix("full-local-weather-")
        dev_diags[label] = {}
        for c in o1o.LADDER:
            st_c, anom_c, sdiag = o1o.evaluate_ocean_coupled(dates, u2_s, c, p.CFG)
            states[c.name] = st_c
            if sdiag:
                dev_diags[label][c.name] = sdiag
            if c.name == "O2_gyre_upwell":
                valid = g.ocean_frac >= 0.5
                dev_sst_panels.append(p._render_panel(
                    _centre_sst(anom_c[0], valid), g.land_frac, -5, 5,
                    CMAP_DIVERGING_TEMP, f"{label} | O2 annual SST", "deg C"))

        lon, lat = np.meshgrid(g.lon_centers, g.lat_centers)
        target = p.vec_to_bearing_from(*p.planetsmith_prevailing_wind(
            lon, lat, world.storm_track_north, world.storm_track_south), 0.1)
        ocean, full = g.land_frac < 0.1, np.ones_like(g.land_frac, bool)

        for day in p.SEASONS:
            coast = r5b.monsoon_coast(g, p3_s[day], annual, day)
            controls = {}
            for name, dmap in states.items():
                st = dmap[day]
                row = dict(candidate=name, world=label, day=day, excluded_cells=int(coast.sum()), **p.health(g, st))
                for h in p.BELTS:
                    w = getattr(st, h)
                    for key, uv, mask in (("ann", p._annual_wind_layer(dmap, h), full),
                                          ("ocn", (w.u, w.v), ocean),
                                          ("away", (w.u, w.v), ocean & ~coast),
                                          ("coast", (w.u, w.v), coast),
                                          ("full", (w.u, w.v), full)):
                        moving = (mask & (np.hypot(*uv) >= p.CFG.calm_threshold)
                                  & (np.abs(lat) >= 5) & (np.abs(lat) <= 75))
                        row[f"{h}_{key}"] = (p._belt_median_masked(*uv, g, target, mask)
                                             if moving.any() else None)
                controls[name] = row
                rows.append(row)
                if day in SUMMER_SIGN:
                    jets.append(dict(candidate=name, world=label, day=day,
                                     added_easterly_ms=r5b.jet(g, p3_s[day], st, day, scale_lower)))
            for row in controls.values():
                for h in p.BELTS:
                    for kind in ("ann", "ocn", "away", "coast", "full"):
                        col = f"{h}_{kind}"
                        for ref_name, suffix in ((P0, "_delta"), (P3, "_vs_p3"), (O0, "_vs_u2")):
                            a, b = row[col], controls[ref_name][col]
                            row[col + suffix] = None if None in (a, b) else a - b

        if label == "11-dev":
            for c in o1o.LADDER:
                dmap = states[c.name]
                panels = [p._render_panel(
                    getattr(dmap[d], h).speed, g.land_frac, 0, 2.5, p.CMAP_SPEED,
                    f"{h} | day {d}", "relative", u=getattr(dmap[d], h).u,
                    v=getattr(dmap[d], h).v, calm_threshold=p.CFG.calm_threshold,
                    arrow_ref_speed=1.5)
                    for h in p.BELTS for d in (20, 50)]
                p._compose_grid(panels, 2, f"1O | 11-dev | {c.name}", "Relative speed and flow",
                                OUT / "maps" / f"{c.name}_dev.png")

    p._compose_grid(
        dev_sst_panels, 3, "1O | Development worlds | O2_gyre_upwell annual SST anomaly",
        "Zonally centred over ocean fraction >= 0.5.",
        OUT / "maps" / "sst_dev_worlds.png")
    return rows, jets, dev_diags


def _evaluate(name: str, scores, dev, tables, scales, sst_rows):
    sc = scores[name]
    mine = [r for r in dev if r["candidate"] == name]
    summary = {f"{k}_{h}_max_delta": max(r[f"{h}_{k}_delta"] for r in mine)
               for k in ("ann", "ocn", "away", "full") for h in p.BELTS}
    raw = p._evaluate_gates(name, sc, scores[P0], dev, summary)
    b, fixed, current = [r5.index(scores[n], PRIMARY) for n in (P0, P3, name)]

    failures = []
    for key, before in b.items():
        if before["label"] != "agrees":
            continue
        limit = (fixed[key]["regional_error"] + TOLERANCE if key in P3_CAPPED
                 else before["regional_error"] + 10.0)
        row = current[key]
        if row["label"] != "agrees" or row["regional_error"] > limit:
            failures.append(dict(**row, p0=before["regional_error"],
                                 p3=fixed[key]["regional_error"], limit=limit))
    tables["regressions"].extend(failures)

    recovered = []
    for key in r5.RECOVERY:
        row, summer = current[key], key[2] == 20
        reference = O0 if summer else P0
        limit = 45.0 if summer else fixed[key]["regional_error"] + TOLERANCE
        err = row["regional_error"]
        ok = err is not None and err <= limit
        recovered.append(ok)
        tables["recovery"].append(dict(
            **row, p3=fixed[key]["regional_error"],
            u2=r5.index(scores[O0], PRIMARY)[key]["regional_error"],
            limit=limit, passed=ok))

    speeds = []
    for region in (r5.SEA, r5.INDIA):
        for h in ("lower", "upper"):
            row = current[region, h, 20]
            model = row["model_speed"] * scales[h]
            ratio = model / row["ref_speed_ms"]
            ok = SPEED_RANGE[0] <= ratio <= SPEED_RANGE[1]
            speeds.append(ok)
            tables["speeds"].append(dict(
                candidate=name, region=region, height=h, model_ms=model,
                era5_ms=row["ref_speed_ms"], ratio=ratio, passed=ok))

    reversal = {}
    for region in (r5.SEA, r5.INDIA, r5.WEST, r5.NORTH):
        a, z = [current[region, "surface", d] for d in (20, 50)]
        turn = None if None in (a["model_from"], z["model_from"]) else float(
            p.angular_diff_deg(a["model_from"], z["model_from"]))
        direction = all(r["label"] == "agrees" for r in (a, z) if r["ref_from"] is not None)
        reversal[region] = dict(turn=turn, jja=a["label"], djf=z["label"],
                                passed=turn is not None and turn >= 90.0 and direction)

    jets = [r["added_easterly_ms"] for r in tables["jets"] if r["candidate"] == name]
    atm_checks = {k: v for k, v in raw["gates"].items() if k not in ("midlat_non_regression", "dev_belts")}
    atm_checks.update(
        annual_belts=max(summary[f"ann_{h}_max_delta"] for h in p.BELTS) <= 10.0,
        ocean_away_from_monsoon=max(summary[f"away_{h}_max_delta"] for h in p.BELTS) <= 10.0,
        regional_limits=not failures,
        regional_rows=all(recovered),
        speeds=all(speeds),
        false_jet=max(jets) <= JET_LIMIT,
        pressure_limit=all(r["correlation"] >= q["correlation"] - 0.02
                           for r, q in zip(sc["pressure"], scores[P0]["pressure"], strict=True)
                           if r["input"] == PRIMARY),
        south_asia=all(reversal[k]["passed"] and current[k, "lower", 20]["label"] == "agrees"
                       for k in (r5.SEA, r5.INDIA)),
        other_reversals=all(reversal[k]["passed"] for k in (r5.WEST, r5.NORTH)),
    )
    sst_info = _evaluate_sst_marks(name, sst_rows)
    atm_passed = all(atm_checks.values())
    if sst_info.get("applicable"):
        sst_passed = bool(sst_info["sst_4box"] and sst_info["sst_signs"] and sst_info["sst_global"])
        overall = atm_passed and sst_passed
    else:
        sst_passed = None
        overall = atm_passed

    return dict(
        original_1p=raw,
        atm_checks=atm_checks,
        atm_passed=atm_passed,
        sst_checks=sst_info,
        sst_passed=sst_passed,
        regional_rows=sum(recovered),
        reversals=reversal,
        max_jet_ms=max(jets),
        violations=len(failures),
        passed=overall,
    )


def _verify_o0_matches_1r5b() -> None:
    """Confirm O0_off reproduces 1R-5b's U2_broad exactly on overlapping tables."""
    import csv
    old_reg = {(r["input"], r["region"], r["height"], r["day"]): r
               for r in csv.DictReader((R5B_OUT / "regions.csv").open())
               if r["candidate"] == "U2_broad"}
    new_reg = {(r["input"], r["region"], r["height"], r["day"]): r
               for r in csv.DictReader((OUT / "regions.csv").open())
               if r["candidate"] == O0}
    diffs = 0
    for k, old in old_reg.items():
        cur = new_reg[k]
        for col in ("model_from", "ref_from", "regional_error", "label", "model_speed", "median_cell_error", "within_45", "calm_share"):
            if old[col] != cur[col]:
                diffs += 1
    if diffs or len(old_reg) == 0:
        raise AssertionError(f"O0_off vs 1R-5b U2_broad mismatch: {diffs} diffs across {len(old_reg)} rows")


def main() -> None:
    if "--check" in sys.argv[1:]:
        _check_only()
        return

    if OUT.exists():
        raise FileExistsError(OUT)

    # Pre-flight hash checks against 1R-5b manifest
    manifest_5b = json.loads((R5B_OUT / "manifest.json").read_text())
    here = Path(__file__).parent
    for file, digest in manifest_5b["code"].items():
        if p.compute_sha256(here / file) != digest:
            raise ValueError(f"Code changed since 1R-5b: {file}")
    scales = json.loads((R5B_OUT / "results.json").read_text())["p3_scales"]

    world, fields_1b, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    checks = p.check_reference(*ref)
    grid, inputs, swing = p.build_earth_inputs(world, fields_1b, ref)
    f, obs = p.Frame(grid), p.reference_fields(ref, grid)
    hashes[str(p.Z850)] = p.compute_sha256(p.Z850)
    with np.load(p.Z850) as z:
        phi = p.interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)

    (OUT / "maps").mkdir(parents=True)
    dev, jets, dev_diags = _development(hashes, scales["lower"])
    if hashes != manifest_5b["inputs"]:
        raise ValueError("Inputs differ from 1R-5b")
    hashes[str(SST_NPZ)] = p.compute_sha256(SST_NPZ)

    # Compute Earth states across both inputs (1b_seasonal & observed_temperature)
    earth: dict[str, dict[str, Any]] = {}
    earth_diags: dict[str, Any] = {}
    anomalies_primary: dict[str, dict[int, np.ndarray]] = {}
    for inp_name, dates in inputs.items():
        p0_s, p3_s, u2_s = _base_fields(dates)
        earth[inp_name] = {P0: p0_s, P3: p3_s}
        for c in o1o.LADDER:
            st_c, anom_c, sdiag = o1o.evaluate_ocean_coupled(
                dates, u2_s, c, p.CFG, observed_ocean=(inp_name != PRIMARY))
            earth[inp_name][c.name] = st_c
            if inp_name == PRIMARY:
                anomalies_primary[c.name] = anom_c
                if sdiag:
                    earth_diags[c.name] = sdiag

    for day in SUMMER_SIGN:
        g, _ = inputs[PRIMARY][day]
        for name, dates in earth[PRIMARY].items():
            jets.append(dict(
                candidate=name, world="Earth", day=day,
                added_easterly_ms=r5b.jet(g, earth[PRIMARY][P3][day], dates[day], day, scales["lower"])))

    sst_rows = _sst_scores(grid, ref, anomalies_primary)
    tables: dict[str, list[dict[str, Any]]] = dict(sst=sst_rows, dev=dev, jets=jets, recovery=[], regressions=[], speeds=[])
    scores = {}
    for name in earth[PRIMARY]:
        sc = scores[name] = p._score_candidate(name, {k: s[name] for k, s in earth.items()}, f, obs, phi)
        for k, rows in sc.items():
            if k != "scales":
                tables.setdefault(k, []).extend(rows)

    if scores[P3]["scales"] != scales:
        raise ValueError("P3 scales differ from 1R-5b")

    # Add *_vs_p3 and *_vs_u2 delta columns
    for table, metrics in (
        ("pressure", ("correlation", "tropics", "bias_60_75s", "bias_60_75n")),
        ("turning", ("model_deg",)),
        ("regions", ("regional_error",)),
    ):
        for name, sc in scores.items():
            for row, p3_r, u2_r in zip(sc[table], scores[P3][table], scores[O0][table], strict=True):
                for key in metrics:
                    a, bp3, bu2 = row[key], p3_r[key], u2_r[key]
                    row[f"{key}_vs_p3"] = None if None in (a, bp3) else a - bp3
                    row[f"{key}_vs_u2"] = None if None in (a, bu2) else a - bu2

    results = {}
    for name in (P0, P3, *(c.name for c in o1o.LADDER)):
        results[name] = _evaluate(name, scores, dev, tables, scales, sst_rows)
        if name not in (P0, P3):
            _local_maps(name, f, earth[PRIMARY][name], obs, scales)

    for k, rows in tables.items():
        if rows:
            _write_csv(OUT / f"{k}.csv", rows)

    _verify_o0_matches_1r5b()

    winner = next((c.name for c in o1o.LADDER[1:] if results[c.name]["passed"]), None)
    (OUT / "results.json").write_text(json.dumps(
        dict(recommendation=winner, candidates=results, p3_scales=scales),
        indent=2, allow_nan=False, default=lambda v: v.item()) + "\n")

    record = dict(
        command="python3 -B -m tools.atmosphere.run_1o",
        revision="1o-v1",
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        inputs=hashes,
        checks=checks,
        swing=swing,
        model=p.CFG.to_dict(),
        p3=p.p1p.parameters_dict(),
        ocean=o1o.parameters_dict(),
        ladder=[asdict(c) for c in o1o.LADDER],
        solver_diagnostics=dict(earth=earth_diags, dev=dev_diags),
        python=platform.python_version(),
        numpy=np.__version__,
        code={str(q.relative_to(here)): p.compute_sha256(q) for q in sorted(here.rglob("*.py"))},
        outputs={str(q.relative_to(OUT)): p.compute_sha256(q) for q in sorted(OUT.rglob("*")) if q.is_file()},
    )
    (OUT / "manifest.json").write_text(json.dumps(record, indent=2, allow_nan=False) + "\n")
    print("Recommendation:", winner)


if __name__ == "__main__":
    main()
