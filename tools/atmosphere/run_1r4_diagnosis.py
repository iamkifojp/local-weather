# SPDX-License-Identifier: GPL-3.0-or-later
"""Diagnose the 1R-3 misses with python3 -m tools.atmosphere.run_1r4_diagnosis. Scores no new candidate."""
import csv
from dataclasses import replace
import json
from pathlib import Path
import subprocess

import numpy as np

from . import monsoon, regional_1r2, regional_1r3 as reg
from .model import prepare_grid, smooth_spherical, spherical_gradient
from .monsoon import CANDIDATE_MAP, annual_mean, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import read_real_earth
from .render import CMAP_DIVERGING_PRES, _compose_grid, _render_panel
from .run_1c import (HEIGHTS, HIGH_GROUND_M, REF, SEASONS, interpolate, load_reference,
                     reference_fields, region_mask, score, season_mean)
from .run_1d import CFG, FREEZE, M5, verify_freeze
from .run_1m import ALL_REGIONS, ARABIAN, NW_INDIA, _eval_earth, _write_csv
from .run_1r import Z850

OUT = Path(".local/atmosphere/1r4/diagnosis")
OLD = Path(".local/atmosphere/1r3")
BANDS = ((-90, -60), (-60, -30), (-30, 0), (0, 30), (30, 60), (60, 90))
# Fixed before measuring. Land temperatures are replaced inside or outside this box.
SOUTH_ASIA_LAND = (30, 100, 5, 40)
SYSTEMS = {"Southern Indian Ocean high": (45, 75, -38, -22), "Equatorial Indian Ocean": (50, 75, -5, 5),
           "Arabian Sea south": (55, 72, 8, 15), "Arabian Sea north": (55, 72, 15, 22),
           "Arabia": (40, 56, 18, 30), "Northwest India": NW_INDIA}
LADDER = {c.name[:2]: c for c in reg.LADDER}


def check(name, actual, saved, tolerance=1e-8):
    if abs(actual - float(saved)) > tolerance:
        raise ValueError(f"{name}: {actual} differs from saved {saved}")


class Frame:
    def __init__(self, grid):
        self.grid, self.lat = grid, grid.lat_centers
        self.lon2, self.lat2 = np.meshgrid(grid.lon_centers, grid.lat_centers)
        self.area = np.cos(np.radians(self.lat2))
        self.low = grid.land_elev_m * grid.land_frac <= HIGH_GROUND_M
        self.w = self.area * self.low

    def smooth(self, a, *widths):
        for s in widths:
            a = smooth_spherical(a, s, self.lat, CFG.grid_deg)
        return a

    def anomaly(self, p):
        return p - (p * self.w).sum() / self.w.sum()

    def zonal(self, p):
        """Row mean over low ground, matching the correlation mask."""
        total = self.w.sum(axis=1, keepdims=True)
        return np.broadcast_to((p * self.w).sum(axis=1, keepdims=True) / np.maximum(total, 1e-12), p.shape)

    def box(self, b):
        return region_mask(self.lat2, self.lon2, b) & self.low

    def mean(self, a, m):
        return float(np.average(a[m], weights=self.area[m]))

    def force(self, p, m):
        gx, gy = spherical_gradient(p, self.lat, CFG.grid_deg)
        return -self.mean(gx, m), -self.mean(gy, m)


def bearing(east, north):
    return float(np.degrees(np.arctan2(east, north)) % 360)


def pressure_split(f, runs, reference):
    totals, bands, saved = [], [], {}
    for r in csv.DictReader((OLD / "pressure.csv").open()):
        if r["input"] == "1b":
            saved[r["candidate"][:2], int(r["day"])] = r["correlation"]
    norm = f.w.sum()
    land = f.grid.land_frac >= 0.5
    for d in SEASONS:
        obs = f.anomaly(reference[d]["msl"])
        oz = f.zonal(obs)
        for name, states in runs.items():
            p = f.anomaly(states[d].p_sfc_rel_hpa)
            pz = f.zonal(p)
            ez, ed = pz - oz, (p - pz) - (obs - oz)

            def cov(a, b):
                return float((f.w * a * b).sum() / norm)

            corr = cov(p, obs) / np.sqrt(cov(p, p) * cov(obs, obs))
            if (name, d) in saved:
                check(f"{name} day {d} correlation", corr, saved[name, d])
            totals.append(dict(run=name, day=d, correlation=corr, mse=cov(p - obs, p - obs),
                               mse_zonal=cov(ez, ez), mse_deviation=cov(ed, ed),
                               cov_zonal=cov(pz, oz), cov_deviation=cov(p - pz, obs - oz),
                               var_zonal=cov(pz, pz), var_deviation=cov(p - pz, p - pz),
                               era5_var_zonal=cov(oz, oz), era5_var_deviation=cov(obs - oz, obs - oz)))
            for lo, hi in BANDS:
                for kind, side in (("land", land), ("ocean", ~land)):
                    m = (f.lat2 > lo) & (f.lat2 < hi) & side
                    ww = f.w * m
                    bands.append(dict(run=name, day=d, south=lo, north=hi, surface=kind,
                                      weight=float(ww.sum() / norm),
                                      zonal=float((ww * ez**2).sum() / norm),
                                      deviation=float((ww * ed**2).sum() / norm),
                                      cross=float((2 * ww * ez * ed).sum() / norm),
                                      mean_zonal_error=float((ww * ez).sum() / max(ww.sum(), 1e-12))))
    return totals, bands


def correlation_location(f, runs, reference):
    """Gate correlation when only part of G3's surface pressure change is added to G0."""
    rows = []
    for d in SEASONS:
        obs = f.anomaly(reference[d]["msl"])
        a, b = (f.anomaly(runs[k][d].p_sfc_rel_hpa) for k in ("G0", "G3"))
        means = f.zonal(b - a)
        polar = f.lat2 < -60
        for part, change in (("none", 0 * means), ("deviations", b - a - means), ("latitude means", means),
                             ("latitude means south of 60S", means * polar),
                             ("latitude means north of 60S", means * ~polar), ("all", b - a)):
            p = f.anomaly(a + change)
            rows.append(dict(day=d, part=part, correlation=float(
                (f.w * p * obs).sum() / np.sqrt((f.w * p * p).sum() * (f.w * obs * obs).sum()))))
    return rows


def m5_with_capture(grid, day, annual=None):
    """Run M5 and return the inputs of its heating rule."""
    kept, original = {}, monsoon._seasonal_anomaly

    def record(g, cfg, cand, temperature, zonal, water_ref, ann):
        out = original(g, cfg, cand, temperature, zonal, water_ref, ann)
        kept.update(t=temperature, zonal=zonal, water=water_ref,
                    annual=annual_mean(g) if ann is None else ann, result=out)
        return out

    monsoon._seasonal_anomaly = record
    try:
        state = evaluate_monsoon_date(grid, day, CFG, M5, annual=annual)
    finally:
        monsoon._seasonal_anomaly = original
    return state, kept


def heating_parts(f, k):
    """M5 activation, 8 degree baseline and enhanced anomalies. Verified against M5's own result."""
    s = f.smooth
    continent = monsoon._ramp(s(f.grid.land_frac, M5.land_sigma_deg), 0.10, 0.60)
    contrast, season = s(k["t"] - k["water"], 5.0), s(k["t"] - k["annual"], 5.0)
    ratio = CFG.thermal_pressure_coeff / M5.thermal_pressure_coeff
    local = s(k["t"], CFG.thermal_sigma_deg) * ratio
    rows = -s(np.broadcast_to(k["zonal"], k["t"].shape), CFG.thermal_sigma_deg) * ratio
    enhanced = s(k["t"] - k["water"], M5.thermal_sigma_deg)
    active = continent * monsoon._ramp(contrast, 0, 6) * monsoon._ramp(season, 0, 5)
    np.testing.assert_allclose(local + rows + active * (enhanced - local - rows), k["result"], atol=1e-10)
    return dict(local=local, rows=rows, enhanced=enhanced, active=active, contrast=contrast, season=season)


def lower_terms(f, state, parts):
    """Additive 850 hPa pressure terms. G0 is the first five, G3 scales extra and adds the last two."""
    s, c = f.smooth, -M5.thermal_pressure_coeff
    sfc, low = CFG.p_sfc_sigma_deg, CFG.p_low_sigma_deg
    base = parts["local"] + parts["rows"]
    extra = c * parts["active"] * (parts["enhanced"] - base)
    terms = dict(belt=s(state.p_belt_rel_hpa, sfc, low), baseline_local=s(c * parts["local"], sfc, low),
                 baseline_rows=s(c * parts["rows"], sfc, low), extra=s(extra, sfc, low),
                 thickness=state.p_low_rel_hpa - s(state.p_sfc_rel_hpa, low))
    np.testing.assert_allclose(sum(terms.values()), state.p_low_rel_hpa, atol=1e-9)
    t = state.t_sl_c
    regional = -CFG.thermal_pressure_coeff * s(t - s(t, reg.REFERENCE_DEG), CFG.thermal_sigma_deg)
    change = s(regional - c * base, sfc, low)
    rows = np.broadcast_to(change.mean(axis=1, keepdims=True), change.shape)
    terms.update(reference_rows=rows, reference_deviation=change - rows)
    return terms


def arabian(f, inputs, reference, phi):
    sea = f.box(ARABIAN)
    parts_of = {"whole": sea, "south": sea & (f.lat2 < 15), "north": sea & (f.lat2 >= 15)}
    code, calm = HEIGHTS["lower"]
    ru, rv = (reference[20][c + code] for c in "uv")
    winds, terms, heat = [], [], []
    for label, (state, kept) in inputs.items():
        parts = heating_parts(f, kept)
        lower = lower_terms(f, state, parts)
        g3 = reg.apply(f.grid, state, LADDER["G3"], M5)
        np.testing.assert_allclose(sum(lower.values()) - 0.25 * lower["extra"], g3.p_low_rel_hpa, atol=1e-9)
        for place, m in {**parts_of, "Northwest India": f.box(NW_INDIA),
                         "Arabia": f.box(SYSTEMS["Arabia"])}.items():
            heat.append(dict(input=label, place=place, temperature=f.mean(state.t_sl_c, m),
                             water_reference=f.mean(np.broadcast_to(kept["water"], f.area.shape), m),
                             zonal_mean=f.mean(np.broadcast_to(kept["zonal"], f.area.shape), m),
                             contrast=f.mean(parts["contrast"], m), season=f.mean(parts["season"], m),
                             activation=f.mean(parts["active"], m)))
        for name, st in (("G0", state), ("G3", g3)):
            for part, m in parts_of.items():
                s = score(st.lower.u, st.lower.v, ru, rv, m, f.area, calm, CFG.calm_threshold)
                fe, fn = f.force(st.p_low_rel_hpa, m)
                winds.append(dict(run=name, input=label, part=part, cells=s["cells"],
                                  force_east=fe, force_north=fn, force_to=bearing(fe, fn),
                                  era5_force_to=bearing(*f.force(phi, m)),
                                  wind_from=s["model_from"], era5_from=s["ref_from"],
                                  wind_error=s["regional_error"], within_45=s["within_45"],
                                  mean_vector_speed=float(np.hypot(f.mean(st.lower.u, m), f.mean(st.lower.v, m))),
                                  mean_cell_speed=f.mean(st.lower.speed, m)))
        for term, p in lower.items():
            for part, m in parts_of.items():
                fe, fn = f.force(p, m)
                terms.append(dict(input=label, term=term, part=part, east=fe, north=fn))
    return winds, terms, heat


def activation_test(f, inputs):
    """Swap only M5's extra heating between 1B and observed land. Regional mean northward force."""
    sea = f.box(ARABIAN)
    a, b = (heating_parts(f, inputs[k][1]) for k in ("1b", "observed_land"))
    rows = []
    for name, active, x in (("1b", a, a), ("observed activation, 1b temperature", b, a),
                            ("1b activation, observed temperature", a, b), ("observed_land", b, b)):
        extra = -M5.thermal_pressure_coeff * active["active"] * (x["enhanced"] - x["local"] - x["rows"])
        fe, fn = f.force(f.smooth(extra, CFG.p_sfc_sigma_deg, CFG.p_low_sigma_deg), sea)
        rows.append(dict(case=name, east=fe, north=fn))
    return rows


def upper_losses(f, runs):
    """Split the 250 hPa force for the three M5 agreements lost by G3."""
    rows = []
    for place, d in (("West Africa", 50), ("India and Bay of Bengal", 5), ("Northern Australia", 35)):
        m = region_mask(f.lat2, f.lon2, ALL_REGIONS[place])
        a, b = runs["G0"][d].p_upp_rel_hpa, runs["G3"][d].p_upp_rel_hpa
        shallow = runs["G1"][d].p_upp_rel_hpa - a
        change = b - a - shallow
        zonal = np.broadcast_to(change.mean(axis=1, keepdims=True), change.shape)
        for term, p in dict(G0=a, shallow=shallow, reference_rows=zonal,
                            reference_deviation=change - zonal, G3=b).items():
            fe, fn = f.force(p, m)
            rows.append(dict(place=place, day=d, term=term, east=fe, north=fn))
    return rows


def systems(f, runs, reference):
    fields = {"ERA5": reference[20]["msl"], **{k: s[20].p_sfc_rel_hpa for k, s in runs.items()}}
    means, profile = [], []
    for k, p in fields.items():
        a = f.anomaly(p)
        row = dict(run=k, **{n: f.mean(a, f.box(b)) for n, b in SYSTEMS.items()})
        for tag, b, pick in (("high", (-20, 110, -45, -15), np.argmax), ("low", (-20, 95, 5, 40), np.argmin)):
            m = f.box(b)
            i = pick(a[m])
            row.update({f"{tag}_value": float(a[m][i]), f"{tag}_lon": float(f.lon2[m][i]),
                        f"{tag}_lat": float(f.lat2[m][i])})
        means.append(row)
        _, gy = spherical_gradient(p, f.lat, CFG.grid_deg)
        for lat in f.lat[(f.lat > -40) & (f.lat < 32)]:
            m = f.box((55, 72, -40, 32)) & (f.lat2 == lat)
            if m.any():
                profile.append(dict(run=k, lat=float(lat), pressure=f.mean(a, m), force_north=-f.mean(gy, m)))
    return means, profile


def figure(f, runs, reference):
    panels = []
    for d, label in ((20, "Jun-Aug"), (35, "Sep-Nov")):
        obs = f.anomaly(reference[d]["msl"])
        a, b = (f.anomaly(runs[k][d].p_sfc_rel_hpa) for k in ("G0", "G3"))
        change = b - a
        for title, p in ((f"G0 minus ERA5 | {label}", a - obs), (f"G3 minus ERA5 | {label}", b - obs),
                         (f"G3 change, latitude means | {label}", f.zonal(change)),
                         (f"G3 change, deviations | {label}", change - f.zonal(change))):
            panels.append(_render_panel(np.where(f.low, p, np.nan), f.grid.land_frac, -25, 25,
                                        CMAP_DIVERGING_PRES, title, "relative hPa"))
    _compose_grid(panels, 4, "1R-4 diagnosis | Sea-level pressure", "Gray excludes high ground.",
                  OUT / "pressure.png")


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    frozen = json.loads((FREEZE / "manifest.json").read_text())
    world, audit, _ = read_real_earth()
    if any(frozen["input_files"][k] != v for k, v in {**audit["hashes"], REF.name: compute_sha256(REF)}.items()):
        raise ValueError("Earth inputs differ from frozen M5")
    ref = load_reference()
    grid, m5, controls = _eval_earth(world, ref, CFG, M5)
    verify_freeze(grid, m5, frozen)
    reference = reference_fields(ref, grid)
    _, base, _ = _eval_earth(world, ref, CFG, CANDIDATE_MAP["M0_baseline"])
    f = Frame(grid)
    with np.load(Z850) as z:
        phi = interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)
    system = regional_1r2.prepare(world, grid)
    runs = {"1C": base, **{k: {d: reg.apply(grid, s, c, M5) for d, s in m5.items()} for k, c in LADDER.items()},
            "1R-2 no push": {d: regional_1r2.prescribe(grid, d, system, use_push=False) for d in SEASONS}}
    for d in SEASONS:
        for a, b in (("G0", "G4"), ("G3", "G5")):
            if not np.array_equal(runs[a][d].p_sfc_rel_hpa, runs[b][d].p_sfc_rel_hpa):
                raise ValueError(f"{a} and {b} surface pressures differ")

    data, lat, lon, days = ref

    def substituted(mask):
        def prepared(months):
            t = interpolate(season_mean(data["t2m"], days, months), lat, lon, world.lat_deg, world.lon_deg)
            return prepare_grid(replace(world, winter_temp_c=np.where(mask, t, world.winter_temp_c),
                                        summer_temp_c=np.where(mask, t, world.summer_temp_c)), CFG)
        return m5_with_capture(prepared(SEASONS[20]), 20, annual_mean(prepared(tuple(range(12)))))

    land = world.is_land
    near = region_mask(world.lat_deg, world.lon_deg, SOUTH_ASIA_LAND)
    inputs = {"1b": m5_with_capture(grid, 20), "observed_land": substituted(land),
              "observed_ocean": substituted(world.is_ocean),
              "observed_temperature": substituted(np.ones_like(land)),
              "observed_land_near": substituted(land & near), "observed_land_far": substituted(land & ~near)}
    for k, (state, _) in inputs.items():
        same = m5 if k == "1b" else controls.get(k)
        if same is not None and not np.array_equal(state.p_low_rel_hpa, same[20].p_low_rel_hpa):
            raise ValueError(f"{k} does not reproduce the 1R-3 input")

    totals, bands = pressure_split(f, runs, reference)
    winds, terms, heat = arabian(f, inputs, reference, phi)
    saved = json.loads((OLD / "results.json").read_text())["candidates"]
    regions = {(r["candidate"][:2], r["input"]): r for r in csv.DictReader((OLD / "regions.csv").open())
               if (r["region"], r["height"], r["day"]) == ("Arabian Sea", "lower", "20")}
    for r in winds:
        key = r["run"], r["input"]
        if r["part"] == "whole" and key in regions:
            check(f"{key} wind error", r["wind_error"], regions[key]["regional_error"])
            check(f"{key} coverage", r["within_45"], regions[key]["within_45"])
        if r["input"] == "1b":
            part = {"whole": "all"}.get(r["part"], r["part"])
            old = saved[LADDER[r["run"]].name]["pressure"]["lower_force"][part]
            check(f"{key} {part} force", r["force_to"], old["model_to"])
            check(f"{part} ERA5 force", r["era5_force_to"], old["era5_to"])
    prescribed = json.loads(Path(".local/atmosphere/1r2/results.json").read_text())["pressure"]["no_push"]
    check("1R-2 no-push force", bearing(*f.force(runs["1R-2 no push"][20].p_low_rel_hpa, f.box(ARABIAN))),
          prescribed["lower_force"]["all"]["model_to"])
    means, profile = systems(f, runs, reference)
    tables = dict(pressure_totals=totals, pressure_bands=bands,
                  correlation_location=correlation_location(f, runs, reference), arabian_winds=winds, arabian_terms=terms,
                  heating=heat, activation=activation_test(f, inputs), upper_losses=upper_losses(f, runs),
                  systems=means, profile=profile)
    for name, rows in tables.items():
        _write_csv(OUT / f"{name}.csv", rows)
    figure(f, runs, reference)
    here = Path(__file__)
    code = [here, *(here.with_name(n) for n in ("regional_1r3.py", "regional_1r2.py", "monsoon.py", "model.py"))]
    (OUT / "manifest.json").write_text(json.dumps(dict(
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        command="python3 -m tools.atmosphere.run_1r4_diagnosis", numpy=np.__version__,
        inputs={**audit["hashes"], REF.name: compute_sha256(REF), str(Z850): compute_sha256(Z850)},
        code={p.name: compute_sha256(p) for p in code},
        outputs={p.name: compute_sha256(p) for p in sorted([*OUT.glob("*.csv"), OUT / "pressure.png"])}),
        indent=2) + "\n")
    print("Reproduced the saved 1R-3 correlations, winds, coverage and forces, and the 1R-2 no-push force")


if __name__ == "__main__":
    main()
