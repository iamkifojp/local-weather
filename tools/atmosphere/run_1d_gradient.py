# SPDX-License-Identifier: GPL-3.0-or-later
"""Diagnose the fixed JJA Arabian Sea lower-wind error, without fitting M5."""
import json
from pathlib import Path
import platform

import numpy as np

from .model import smooth_spherical, spherical_gradient, solve_damped_wind
from .monsoon import evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import read_real_earth
from .model import prepare_grid
from .run_1c import (HIGH_GROUND_M, HEIGHTS, REF, interpolate, load_reference,
                     reference_fields, region_mask, score, weighted_median)
from .run_1d import CFG, FREEZE, M5
from .run_1m import ARABIAN, _write_csv

OUT = Path(".local/atmosphere/1d-gradient")


def bearing(x, y):
    return np.where(np.hypot(x, y) > 1e-12, np.degrees(np.arctan2(x, y)) % 360, np.nan)


def delta(a, b):
    return (a - b + 180) % 360 - 180


def main():
    meta = json.loads((FREEZE / "manifest.json").read_text())
    world, audit, _ = read_real_earth()
    for name, digest in {**audit["hashes"], REF.name: compute_sha256(REF)}.items():
        if meta["input_files"][name] != digest:
            raise ValueError(f"1M input changed: {name}")
    grid = prepare_grid(world, CFG)
    lat, lon = grid.lat_centers, grid.lon_centers
    xx, yy = np.meshgrid(lon, lat)
    weights = np.cos(np.radians(yy))
    box = region_mask(yy, xx, ARABIAN) & (grid.land_frac * grid.land_elev_m <= HIGH_GROUND_M)
    state = evaluate_monsoon_date(grid, 20, CFG, M5)
    archive = FREEZE / "frozen_run.npz"
    if compute_sha256(archive) != meta["frozen_run_sha256"]:
        raise ValueError("M5 archive mismatch")
    with np.load(archive) as fields:
        for name, value in (("p_low", state.p_low_rel_hpa), ("lower_u", state.lower.u),
                            ("lower_v", state.lower.v), ("p_sfc", state.p_sfc_rel_hpa)):
            np.testing.assert_array_equal(fields[name + "_day20"], value)
    reference = load_reference()
    era = reference_fields(reference, grid)[20]
    with np.load(OUT / "z850.npz") as z:
        np.testing.assert_array_equal(z["lat"], reference[1])
        np.testing.assert_array_equal(z["lon"], reference[2])
        phi = interpolate(z["phi"], z["lat"], z["lon"], yy, xx)

    def smooth(a, width):
        return smooth_spherical(a, width, lat, CFG.grid_deg)

    def force(a):
        return -np.stack(spherical_gradient(a, lat, CFG.grid_deg))

    def propagated(a):
        return force(smooth(smooth(a, CFG.p_sfc_sigma_deg), CFG.p_low_sigma_deg))

    forces = dict(belt=propagated(state.p_belt_rel_hpa), thermal=propagated(state.p_therm_rel_hpa),
                  thickness=force(CFG.alpha_low_hpa_per_c *
                                  smooth(state.t_sl_c - CFG.t_ref_c, CFG.p_low_temp_sigma_deg)),
                  surface=force(state.p_sfc_rel_hpa), era_surface=force(era["msl"]),
                  lower=force(state.p_low_rel_hpa), era_lower=force(phi))
    m, r = forces["lower"], forces["era_lower"]
    np.testing.assert_allclose(forces["belt"] + forces["thermal"] + forces["thickness"], m, atol=1e-12)
    mm, rr = np.hypot(*m), np.hypot(*r)
    if np.any(rr[box] <= 1e-12):
        raise ValueError("Undefined reference direction")
    scale = np.average(mm[box], weights=weights[box]) / np.average(rr[box], weights=weights[box])

    def response(f):
        w = solve_damped_wind(-f[0], -f[1], lat, state.r_low_eff, CFG)
        return np.stack([w.u, w.v])

    winds = dict(M5=response(m), ERA5=np.stack([era["u850"], era["v850"]]),
                 direction_only=response(r * mm / np.maximum(rr, 1e-12)), full_reference=response(r * scale))
    np.testing.assert_allclose(winds["M5"], [state.lower.u, state.lower.v], atol=1e-12)
    vectors = {**forces, **winds}
    angles = {k: bearing(*v) for k, v in vectors.items()}
    rows = []
    for i, j in zip(*np.where(box)):
        row = dict(lat=yy[i,j], lon=xx[i,j], weight=weights[i,j])
        for k, field in vectors.items():
            row.update({k + "_east": field[0,i,j], k + "_north": field[1,i,j], k + "_to": angles[k][i,j]})
        rows.append(row)

    def summarize(mask):
        w = weights[mask]
        means = {}
        for k, value in vectors.items():
            x, y = np.average(value[:, mask], axis=1, weights=w)
            means[k] = dict(east=float(x), north=float(y), toward=float(bearing(x, y)))
        def to(k):
            return means[k]["toward"]
        turns = {k: delta(to(k), to(f)) for k, f in (("M5","lower"), ("ERA5","era_lower"))}
        scores = {k: score(*v, *winds["ERA5"], mask, weights, HEIGHTS["lower"][1], CFG.calm_threshold)
                  for k, v in winds.items() if k != "ERA5"}
        error = abs(delta(angles["lower"][mask], angles["era_lower"][mask]))
        return dict(cells=int(mask.sum()), means=means, scores=scores,
                    force_gap=delta(to("lower"), to("era_lower")),
                    surface_gap=delta(to("surface"), to("era_surface")),
                    median_force_error=float(weighted_median(error, w)),
                    turning=turns, turning_gap=delta(turns["M5"], turns["ERA5"]),
                    wind_gap=delta(to("M5"), to("ERA5")))

    result = {k: summarize(mask) for k, mask in
              (("all", box), ("south", box & (yy < 15)), ("north", box & (yy >= 15)))}
    err = result["all"]["scores"]["M5"]["regional_error"]
    if abs(err - meta["deferral"]["error_deg"]) > 1e-10:
        raise ValueError("M5 score drift")
    _write_csv(OUT / "cells.csv", rows)
    (OUT / "results.json").write_text(json.dumps(result, indent=2, allow_nan=False) + "\n")
    inputs = [archive, REF, OUT / "geopotential.blosc", OUT / "z850.npz"]
    manifest = dict(command="python3 -m tools.atmosphere.run_1d_gradient", baseline=meta,
                    python=platform.python_version(), numpy=np.__version__, normalization=float(scale),
                    hashes={p.name: compute_sha256(p) for p in inputs + [OUT / "results.json", OUT / "cells.csv"]},
                    code={p.name: compute_sha256(p) for p in Path(__file__).parent.rglob("*.py")})
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")


if __name__ == "__main__":
    main()
