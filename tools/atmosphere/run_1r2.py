# SPDX-License-Identifier: GPL-3.0-or-later
"""Score the 1R-2 consistent prescription against frozen M5 and 1R.

Run with: python3 -m tools.atmosphere.run_1r2
Writes to .local/atmosphere/1r2/ and leaves .local/atmosphere/1r/ untouched.
"""
from dataclasses import replace
import json
from pathlib import Path
import platform
import subprocess
import time

import numpy as np

from . import regional_1r2 as reg
from .geography import offshore
from .model import prepare_grid, spherical_gradient
from .monsoon import CANDIDATE_MAP, annual_mean, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import read_real_earth
from .render import CMAP_DIVERGING_PRES, CMAP_DIVERGING_TEMP, _compose_grid, _render_panel
from .render_1c import LAYERS, NAMES, _region
from .run_1a import _seam_and_geometry_checks
from .run_1c import (
    HEIGHTS,
    HIGH_GROUND_M,
    REF,
    SEASONS,
    check_reference,
    interpolate,
    load_reference,
    reference_fields,
    region_mask,
    season_mean,
)
from .run_1d import CFG, FREEZE, M5, SEAS, verify_freeze
from .run_1m import ARABIAN, _eval_earth, _evaluate_marks, _score_earth, _write_csv
from .run_1r import SST, UPWELLING_BOX, Z850, decide, pressure_checks

OUT = Path(".local/atmosphere/1r2")
SOUTH_ASIA = ("Arabian Sea", "India and Bay of Bengal")
EXTRA_SST_BOXES = {
    "Western Europe": (-20, 0, 36, 55),
    "Labrador and Newfoundland": (-65, -45, 45, 55),
    "Western Australia": (100, 116, -35, -18),
    "Global valid ocean": (-180, 180, -90, 90),
}


def prescribed_runs(world, ref, grid, system, **toggles):
    """1B plus the same three ERA5 temperature substitutions as 1M/1R."""
    data, lat, lon, days = ref

    def substituted(mask, months):
        t = interpolate(season_mean(data["t2m"], days, months), lat, lon, world.lat_deg, world.lon_deg)
        return prepare_grid(
            replace(
                world,
                winter_temp_c=np.where(mask, t, world.winter_temp_c),
                summer_temp_c=np.where(mask, t, world.summer_temp_c),
            ),
            CFG,
        )

    runs = {"1b": {d: reg.prescribe(grid, d, system, **toggles) for d in SEASONS}}
    for name, mask in (
        ("observed_land", world.is_land),
        ("observed_ocean", world.is_ocean),
        ("observed_temperature", np.ones_like(world.is_land, dtype=bool)),
    ):
        mean = annual_mean(substituted(mask, tuple(range(12))))
        runs[name] = {
            d: reg.prescribe(
                substituted(mask, months),
                d,
                system,
                annual=mean,
                observed_ocean=name != "observed_land",
                **toggles,
            )
            for d, months in SEASONS.items()
        }
    return runs


def sst_table_extended(grid, ref, fields):
    """1D zonal centring, mask and weights for 5 standard boxes + 4 audit boxes."""
    _, lat, lon, days = ref
    xx, yy = np.meshgrid(grid.lon_centers, grid.lat_centers)
    weights = np.cos(np.radians(yy))
    with np.load(SST) as data:
        if not np.array_equal(lat, data["lat"]) or not np.array_equal(lon, data["lon"]):
            raise ValueError("SST axes differ from 1C")
        monthly = data["sst"]
    all_boxes = {**SEAS, "Western Arabian Sea": UPWELLING_BOX, **EXTRA_SST_BOXES}
    rows, annual_maps = [], {}
    for d, months in {0: tuple(range(12)), **SEASONS}.items():
        field = season_mean(monthly, days, months)
        mass = interpolate(np.isfinite(field).astype(float), lat, lon, yy, xx)
        observed = interpolate(np.nan_to_num(field), lat, lon, yy, xx) / np.maximum(mass, 1e-9)
        valid = (grid.ocean_frac >= 0.9) & (mass > 0)

        def centre(a):
            mean = np.where(valid, a, 0).sum(axis=1) / np.maximum(valid.sum(axis=1), 1)
            return np.where(valid, a - mean[:, None], np.nan)

        actual = centre(observed)
        predicted = {k: centre(v[d]) for k, v in fields.items()}
        if d == 0:
            annual_maps = {"ERA5 annual SST": actual, **predicted}
        for name, box in all_boxes.items():
            mask = valid if name == "Global valid ocean" else (region_mask(yy, xx, box) & valid)

            def avg(values):
                return float(np.average(values[mask], weights=weights[mask]))

            row = dict(day=d, region=name, cells=int(mask.sum()), observed=avg(actual), zero_mae=avg(abs(actual)))
            for k, p in predicted.items():
                row[k + "_mean"], row[k + "_mae"] = avg(p), avg(abs(actual - p))
            rows.append(row)
    return rows, annual_maps


def push_diagnostics(grid, system, full_d20, no_push_d20, ref_d20):
    """Quantify momentum push vs pressure-gradient force on day 20 (June-August)."""
    xx, yy = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(yy))
    low = grid.land_elev_m * grid.land_frac <= HIGH_GROUND_M
    weight, east, north = system.jet
    summer, _ = reg.phases(20)
    lam = reg.PUSH_LAMBDA * summer * weight

    masks = {
        "Arabian Sea": region_mask(yy, xx, ARABIAN),
        "India and Bay of Bengal": region_mask(yy, xx, (75, 95, 8, 24)),
        "Corridor core (w>=0.5)": weight >= 0.5,
    }
    out = {}
    for height, factor, p_field in (
        ("surface", reg.SURFACE_JET_FACTOR, full_d20.p_sfc_rel_hpa),
        ("lower", 1.0, full_d20.p_low_rel_hpa),
    ):
        gx, gy = spherical_gradient(p_field, grid.lat_centers, CFG.grid_deg)
        pg_mag = np.hypot(gx, gy)
        w_full = getattr(full_d20, height)
        fx, fy = reg.push_force(lam, factor * east, factor * north, w_full, CFG)
        pf_mag = np.hypot(fx, fy)
        base_m = low if height == "lower" else np.ones_like(low)
        out[height] = {}
        for name, box in masks.items():
            m = box & base_m
            w = area[m]
            rms_pg = float(np.sqrt(np.average(pg_mag[m] ** 2, weights=w)))
            rms_pf = float(np.sqrt(np.average(pf_mag[m] ** 2, weights=w)))
            out[height][name] = dict(
                cells=int(m.sum()),
                mean_lambda=float(np.average(lam[m], weights=w)),
                rms_pressure_force=rms_pg,
                rms_push_force=rms_pf,
                push_to_pressure_ratio=rms_pf / max(rms_pg, 1e-12),
                mean_speed_no_push=float(np.average(getattr(no_push_d20, height).speed[m], weights=w)),
                mean_speed_full=float(np.average(w_full.speed[m], weights=w)),
            )
    return out


def timings(grid, system, repeats=30):
    """Interleaved four-date cost on prepared grids. Offline Python only."""
    samples = {"M5": [], "1R-2": []}
    for n in range(repeats + 1):
        for name, run in (
            ("M5", lambda d: evaluate_monsoon_date(grid, d, CFG, M5)),
            ("1R-2", lambda d: reg.prescribe(grid, d, system)),
        ):
            start = time.perf_counter()
            for d in SEASONS:
                run(d)
            if n:
                samples[name].append(1000 * (time.perf_counter() - start))
    return {
        k: dict(median_ms=float(np.median(v)), p95_ms=float(np.percentile(v, 95)), samples=repeats)
        for k, v in samples.items()
    }


def maps(grid, runs, reference, scales, sst_maps):
    out = OUT / "maps"
    out.mkdir(parents=True, exist_ok=True)
    high = grid.land_elev_m * grid.land_frac > HIGH_GROUND_M
    for name, box in (("Indian_Ocean", (35, 110, -35, 35)), ("East_Asia", (100, 165, 10, 58))):
        panels = [
            _region(
                grid,
                (getattr(states[d], h).u, getattr(states[d], h).v),
                (reference[d]["u" + LAYERS[h][0]], reference[d]["v" + LAYERS[h][0]]),
                box,
                f"{k} | {NAMES[d]} | {LAYERS[h][1]}",
                LAYERS[h][2],
                1,
                CFG.calm_threshold,
                scales[h],
                mask_high=high if h == "lower" else None,
            )
            for k, states in runs.items()
            for d in (20, 50)
            for h in ("surface", "lower")
        ]
        _compose_grid(
            panels,
            4,
            "Stage 1R-2 | " + name.replace("_", " "),
            "Orange model, blue ERA5. Shared M5 scales. Gray excludes high ground at 850 hPa.",
            out / (name + ".png"),
        )
    area = np.cos(np.radians(grid.lat_centers))[:, None] * np.ones_like(grid.land_frac)
    panels = []
    for d in (20, 50):
        for k, p in (*((k, s[d].p_sfc_rel_hpa) for k, s in runs.items()), ("ERA5", reference[d]["msl"])):
            anomaly = p - np.average(p[~high], weights=area[~high])
            panels.append(
                _render_panel(
                    np.where(high, np.nan, anomaly),
                    grid.land_frac,
                    -25,
                    25,
                    CMAP_DIVERGING_PRES,
                    f"{k} | {NAMES[d]}",
                    "hPa from global mean",
                )
            )
    _compose_grid(panels, 3, "Stage 1R-2 | Sea-level pressure", "Gray excludes high ground.", out / "pressure.png")
    panels = [
        _render_panel(a, grid.land_frac, -5, 5, CMAP_DIVERGING_TEMP, k, "deg C from zonal mean")
        for k, a in sst_maps.items()
    ]
    _compose_grid(
        panels,
        3,
        "Stage 1R-2 | Annual offshore temperature",
        "Gray excludes land and missing SST.",
        out / "sst.png",
    )


def git_head_short():
    try:
        return subprocess.check_output(["git", "rev-parse", "--short", "HEAD"], text=True).strip()
    except Exception:
        return "unknown"


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    frozen = json.loads((FREEZE / "manifest.json").read_text())
    world, audit, _ = read_real_earth()
    if (
        any(frozen["input_files"][k] != v for k, v in audit["hashes"].items())
        or compute_sha256(REF) != frozen["input_files"][REF.name]
    ):
        raise ValueError("Earth inputs changed since M5")
    ref = load_reference()
    checks = check_reference(*ref)
    grid, off, controls = _eval_earth(world, ref, CFG, M5)
    verify_freeze(grid, off, frozen)
    reference = reference_fields(ref, grid)
    _, baseline, baseline_controls = _eval_earth(world, ref, CFG, CANDIDATE_MAP["M0_baseline"])
    system = reg.prepare(world, grid)

    full = prescribed_runs(world, ref, grid, system)
    no_push_1b = {d: reg.prescribe(grid, d, system, use_push=False) for d in SEASONS}
    monsoon_only_1b = {d: reg.prescribe(grid, d, system, use_currents=False) for d in SEASONS}
    ocean_only_1b = {
        d: reg.prescribe(grid, d, system, use_upwelling=False, use_pressure=False, use_push=False) for d in SEASONS
    }

    inputs = {"M0": {"1b": baseline, **baseline_controls}, "M5": {"1b": off, **controls}, "1R": full}
    runs = {k: v["1b"] for k, v in inputs.items()}
    scores = {k: _score_earth(grid, v, reference, CFG) for k, v in inputs.items()}
    marks = {k: _evaluate_marks(s, scores["M0"]) for k, s in scores.items()}
    versus_m5 = _evaluate_marks(scores["1R"], scores["M5"])["mark2_non_regression"]

    diag_scores = {
        "no_push": _score_earth(grid, {"1b": no_push_1b}, reference, CFG),
        "monsoon_only": _score_earth(grid, {"1b": monsoon_only_1b}, reference, CFG),
        "ocean_only": _score_earth(grid, {"1b": ocean_only_1b}, reference, CFG),
    }

    xx, yy = np.meshgrid(grid.lon_centers, grid.lat_centers)
    with np.load(Z850) as z:
        phi = interpolate(z["phi"], z["lat"], z["lon"], yy, xx)
    pressure = {k: pressure_checks(grid, s, reference, phi) for k, s in runs.items()}
    pressure["no_push"] = pressure_checks(grid, no_push_1b, reference, phi)
    pressure["monsoon_only"] = pressure_checks(grid, monsoon_only_1b, reference, phi)

    inferred = offshore(grid, off)
    sst, sst_maps = sst_table_extended(
        grid,
        ref,
        {
            "1D": {d: inferred for d in (0, *SEASONS)},
            "1R": {
                0: system.persistent + 0.25 * system.upwelling,
                **{d: reg.sst(system, d) for d in SEASONS},
            },
        },
    )

    # Check seams across ALL four input variants (addressing 1R review note).
    health = {
        k: dict(
            nonfinite=sum(
                int((~np.isfinite(a)).sum())
                for states in v.values()
                for s in states.values()
                for a in (
                    s.p_sfc_rel_hpa,
                    s.p_low_rel_hpa,
                    s.p_upp_rel_hpa,
                    *(getattr(getattr(s, h), c) for h in HEIGHTS for c in "uv"),
                )
            ),
            seams=sum(
                _seam_and_geometry_checks(s, grid)["seam_flagged_rows"]
                for states in v.values()
                for s in states.values()
            ),
        )
        for k, v in inputs.items()
    }
    # Reuse 1R's exact decide() contract (expects key "1R" for the candidate).
    gates, area, mae = decide(marks, scores, pressure, sst, health)

    # Rename keys in serialized output for clarity while keeping decide() identical.
    out_marks = {"M0": marks["M0"], "M5": marks["M5"], "1R-2": marks["1R"]}
    out_pressure = {
        "M0": pressure["M0"],
        "M5": pressure["M5"],
        "1R-2": pressure["1R"],
        "no_push": pressure["no_push"],
        "monsoon_only": pressure["monsoon_only"],
    }
    out_health = {"M0": health["M0"], "M5": health["M5"], "1R-2": health["1R"]}

    # Diagnostic summary for no_push, monsoon_only, ocean_only (South Asia + Northern Australia SON).
    def diag_extract(sc):
        lk = {(r["region"], r["height"], r["day"]): r for r in sc["regions"]}
        return dict(
            arabian_jja_sfc=lk["Arabian Sea", "surface", 20]["regional_error"],
            arabian_jja_low=lk["Arabian Sea", "lower", 20]["regional_error"],
            arabian_jja_upp=lk["Arabian Sea", "upper", 20]["regional_error"],
            india_jja_sfc=lk["India and Bay of Bengal", "surface", 20]["regional_error"],
            india_jja_low=lk["India and Bay of Bengal", "lower", 20]["regional_error"],
            india_jja_upp=lk["India and Bay of Bengal", "upper", 20]["regional_error"],
            arabian_djf_sfc=lk["Arabian Sea", "surface", 50]["regional_error"],
            arabian_djf_low=lk["Arabian Sea", "lower", 50]["regional_error"],
            arabian_djf_upp=lk["Arabian Sea", "upper", 50]["regional_error"],
            n_australia_son_sfc=lk["Northern Australia", "surface", 35]["regional_error"],
        )

    def diag_nonreg(sc, base_sc):
        lk = {(r["input"], r["region"], r["height"], r["day"]): r for r in sc["regions"]}
        bl = {(r["input"], r["region"], r["height"], r["day"]): r for r in base_sc["regions"]}
        violations = []
        worst_delta = {"surface": -999.0, "lower": -999.0, "upper": -999.0}
        for reg_name in (
            "Japan", "Arabian Sea", "India and Bay of Bengal",
            "North Atlantic westerlies", "North Pacific westerlies",
            "North Pacific trades", "North Atlantic trades",
            "South Pacific trades", "South Atlantic trades",
            "Southern Indian Ocean westerlies", "South Pacific westerlies",
            "Northern Australia",
        ):
            for h in HEIGHTS:
                for d in SEASONS:
                    b = bl["1b", reg_name, h, d]
                    c = lk["1b", reg_name, h, d]
                    if b["label"] != "agrees":
                        continue
                    delta = None if c["regional_error"] is None else float(c["regional_error"] - b["regional_error"])
                    if delta is not None and delta > worst_delta[h]:
                        worst_delta[h] = delta
                    if c["label"] != "agrees" or delta is None or delta > 10.0:
                        violations.append(
                            dict(
                                region=reg_name, height=h, day=d,
                                base_err=b["regional_error"], cand_err=c["regional_error"],
                                cand_label=c["label"], delta=delta,
                            )
                        )
        bp = {(r["input"], r["day"]): r["correlation"] for r in base_sc["pressure"]}
        cp = {(r["input"], r["day"]): r["correlation"] for r in sc["pressure"]}
        p_deltas = {str(d): float(cp["1b", d] - bp["1b", d]) for d in SEASONS}
        min_p_delta = min(p_deltas.values())
        return dict(
            passed=(len(violations) == 0) and (min_p_delta >= -0.02),
            violations=violations,
            worst_delta_by_height=worst_delta,
            pressure_corr_deltas=p_deltas,
            min_pressure_corr_delta=min_p_delta,
        )

    for name in ("regions", "pressure", "gradients", "centres"):
        _write_csv(
            OUT / (name + ".csv"),
            [dict(run="1R-2" if k == "1R" else k, **r) for k, s in scores.items() for r in s[name]],
        )
    _write_csv(OUT / "sst.csv", sst)
    maps(grid, {"M5": runs["M5"], "1R-2": runs["1R"]}, reference, scores["M5"]["scale_ms_per_rel"], sst_maps)

    result = dict(
        revision=reg.REVISION,
        protocol_commit=git_head_short(),
        all_passed=all(gates.values()),
        gates=gates,
        within_45=area,
        annual_sst_mae=mae,
        marks=out_marks,
        regression_vs_m5=versus_m5,
        pressure=out_pressure,
        push_diagnostics=push_diagnostics(grid, system, full["1b"][20], no_push_1b[20], reference[20]),
        diagnostics={k: diag_extract(s) for k, s in diag_scores.items()},
        diagnostic_nonreg_vs_1c={
            k: diag_nonreg(s, scores["M0"]) for k, s in diag_scores.items()
        },
        health=out_health,
        timings=timings(grid, system),
    )
    (OUT / "results.json").write_text(json.dumps(result, indent=2, allow_nan=False) + "\n")

    here = Path(__file__).parent
    outputs = [*OUT.glob("*.csv"), OUT / "results.json", *OUT.glob("maps/*.png")]
    manifest = dict(
        protocol_commit=result["protocol_commit"],
        command="python3 -m tools.atmosphere.run_1r2",
        python=platform.python_version(),
        numpy=np.__version__,
        platform=platform.platform(),
        checks=checks,
        freeze=frozen,
        references={str(p): compute_sha256(p) for p in (REF, SST, Z850)},
        code={str(p.relative_to(here)): compute_sha256(p) for p in sorted(here.rglob("*.py"))},
        outputs={str(p.relative_to(OUT)): compute_sha256(p) for p in sorted(outputs)},
    )
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
    for name, passed in gates.items():
        print("PASS" if passed else "FAIL", name)


if __name__ == "__main__":
    main()
