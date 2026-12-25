# SPDX-License-Identifier: GPL-3.0-or-later
"""Trace M5 seasonal continental heating through the lower pressure field."""
from dataclasses import replace
import json
from pathlib import Path
import platform

import numpy as np

from .model import prepare_grid, smooth_spherical, spherical_gradient
from .monsoon import CANDIDATE_MAP, _ramp, annual_mean, evaluate_monsoon_date
from .readers.planetsmith_tsv import compute_sha256
from .readers.real_earth import read_real_earth
from .run_1c import HIGH_GROUND_M, HEIGHTS, REF, load_reference, reference_fields, region_mask, score
from .run_1d import CFG, FREEZE, M5
from .run_1m import ARABIAN, _write_csv

OUT = Path(".local/atmosphere/1d-heating")
BINS = (0, 500, 1000, 1500, 2000, 2500, 3000, np.inf)


def distance_km(xx, yy, source, target):
    lon, lat = np.radians(xx), np.radians(yy)
    xyz = np.stack([np.cos(lat)*np.cos(lon), np.cos(lat)*np.sin(lon), np.sin(lat)], axis=-1)
    origins = xyz[source].T
    result = np.full(xx.shape, np.nan)
    points = xyz[target]
    nearest = np.concatenate([(points[i:i+256] @ origins).max(axis=1)
                              for i in range(0, len(points), 256)])
    result[target] = 6371 * np.arccos(np.clip(nearest, -1, 1))
    return result


def force_components(grid, day, state):
    lat = grid.lat_centers
    def smooth(a, sigma):
        return smooth_spherical(a, sigma, lat, CFG.grid_deg)

    def downhill(a):
        return -np.stack(spherical_gradient(a, lat, CFG.grid_deg))

    def propagate(a):
        return downhill(smooth(smooth(a, CFG.p_sfc_sigma_deg), CFG.p_low_sigma_deg))

    base = evaluate_monsoon_date(grid, day, CFG, CANDIDATE_MAP["M0_baseline"])
    shifted = evaluate_monsoon_date(grid, day, CFG, replace(M5, belt_weaken_t_c=0))
    fields = dict(
        planetary=propagate(base.p_belt_rel_hpa),
        shift=propagate(shifted.p_belt_rel_hpa - base.p_belt_rel_hpa),
        weakening=propagate(state.p_belt_rel_hpa - shifted.p_belt_rel_hpa),
        basic=propagate(base.p_therm_rel_hpa),
        extra=propagate(state.p_therm_rel_hpa - base.p_therm_rel_hpa),
        thickness=downhill(CFG.alpha_low_hpa_per_c *
                           smooth(state.t_sl_c - CFG.t_ref_c, CFG.p_low_temp_sigma_deg)),
    )
    total = downhill(state.p_low_rel_hpa)
    np.testing.assert_allclose(sum(fields.values()), total, atol=1e-12, rtol=0)
    fields.update(net=total, belt=fields["planetary"] + fields["shift"] + fields["weakening"],
                  thermal=fields["basic"] + fields["extra"])
    return fields


def activation(grid, state):
    def smooth(x, width):
        return smooth_spherical(x, width, grid.lat_centers, CFG.grid_deg)

    half = np.tanh(grid.lat_centers[:, None] / CFG.equatorial_blend_width_deg) * state.phi_nh_ocean
    water = .5 * ((1 + half)*grid.t_sl_water_summer + (1 - half)*grid.t_sl_water_winter)
    weight = 1 - grid.land_frac
    mean = np.sum(weight*water, axis=1, keepdims=True) / np.maximum(weight.sum(axis=1, keepdims=True), 1e-6)
    blend = np.clip(weight.mean(axis=1, keepdims=True) / .20, 0, 1)
    zonal = state.t_sl_c.mean(axis=1, keepdims=True)
    ref = blend*mean + (1-blend)*zonal
    gate = (_ramp(smooth(grid.land_frac, M5.land_sigma_deg), .1, .6) *
            _ramp(smooth(state.t_sl_c - ref, 5), 0, 6) *
            _ramp(smooth(state.t_sl_c - annual_mean(grid), 5), 0, 5))
    basic = -CFG.thermal_pressure_coeff * smooth(state.t_sl_c - zonal, CFG.thermal_sigma_deg)
    enhanced = -M5.thermal_pressure_coeff * smooth(state.t_sl_c - ref, M5.thermal_sigma_deg)
    np.testing.assert_allclose(basic + gate*(enhanced-basic), state.p_therm_rel_hpa, atol=1e-12, rtol=0)
    return gate


def diagnose(grid, day, state):
    lat = grid.lat_centers
    warm = ((grid.t_sl_land_summer - grid.t_sl_land_winter) *
            np.tanh(lat[:, None] / CFG.equatorial_blend_width_deg) * state.phi_nh_land)
    source = (grid.land_frac >= .5) & (warm > 0)
    midpoint = .5 * (grid.t_sl_land_winter + grid.t_sl_land_summer)
    neutral = replace(grid, t_sl_land_winter=np.where(source, midpoint, grid.t_sl_land_winter),
                      t_sl_land_summer=np.where(source, midpoint, grid.t_sl_land_summer))
    control = evaluate_monsoon_date(neutral, day, CFG, M5)
    np.testing.assert_allclose(annual_mean(grid), annual_mean(neutral), atol=1e-12, rtol=0)
    fields = force_components(grid, day, state)
    background = force_components(neutral, day, control)
    diff = {k: fields[k] - background[k] for k in fields}
    # Separate the baseline's latitude-wide reference response from direct smoothing.
    def local(temp):
        pressure = -CFG.thermal_pressure_coeff * temp
        for sigma in (CFG.thermal_sigma_deg, CFG.p_sfc_sigma_deg, CFG.p_low_sigma_deg):
            pressure = smooth_spherical(pressure, sigma, lat, CFG.grid_deg)
        return -np.stack(spherical_gradient(pressure, lat, CFG.grid_deg))

    change = state.t_sl_c - control.t_sl_c
    diff["direct"] = local(change)
    diff["zonal"] = -local(np.broadcast_to(change.mean(axis=1, keepdims=True), change.shape))
    np.testing.assert_allclose(diff["basic"], diff["direct"]+diff["zonal"], atol=1e-12, rtol=0)
    np.testing.assert_array_equal(diff["planetary"], 0)
    return fields, diff, source, activation(grid, state), background


def main():
    OUT.mkdir(exist_ok=True)
    manifest = json.loads((FREEZE / "manifest.json").read_text())
    world, audit, _ = read_real_earth()
    archive = FREEZE / "frozen_run.npz"
    if compute_sha256(archive) != manifest["frozen_run_sha256"] or M5.to_dict() != manifest["candidate"]:
        raise ValueError("M5 freeze mismatch")
    for k, h in {**audit["hashes"], REF.name: compute_sha256(REF)}.items():
        if manifest["input_files"][k] != h:
            raise ValueError(f"Input drift: {k}")
    grid = prepare_grid(world, CFG)
    xx, yy = np.meshgrid(grid.lon_centers, grid.lat_centers)
    weights = np.cos(np.radians(yy))
    box = region_mask(yy, xx, ARABIAN) & (grid.land_frac * grid.land_elev_m <= HIGH_GROUND_M)
    profiles, regional, cells = [], [], []
    for day, sign in ((20, 1), (50, -1)):
        state = evaluate_monsoon_date(grid, day, CFG, M5)
        with np.load(archive) as data:
            for name, value in (("p_low", state.p_low_rel_hpa), ("lower_u", state.lower.u),
                                ("lower_v", state.lower.v), ("p_sfc", state.p_sfc_rel_hpa)):
                np.testing.assert_array_equal(data[f"{name}_day{day}"], value)
        fields, diff, source, gate, background = diagnose(grid, day, state)
        sea = (yy*sign > 0) & (yy*sign <= 23.5) & (grid.ocean_frac >= .9)
        distance = distance_km(xx, yy, source, sea | box)
        if day == 20:
            ref = reference_fields(load_reference(), grid)[day]
            check = score(state.lower.u, state.lower.v, ref["u850"], ref["v850"], box, weights,
                          HEIGHTS["lower"][1], CFG.calm_threshold)
            np.testing.assert_allclose(check["regional_error"], manifest["deferral"]["error_deg"],
                                       rtol=0, atol=1e-10)
            for name, mask in [("all", box), ("south", box & (yy < 15)), ("north", box & (yy >= 15)),
                               *((str(y), box & (yy == y)) for y in np.unique(yy[box]))]:
                for kind, group in (("M5", fields), ("neutral", background), ("difference", diff)):
                    for axis, index in (("east", 0), ("north", 1)):
                        row = dict(region=name, case=kind, axis=axis, cells=int(mask.sum()),
                                   mean_distance=float(np.average(distance[mask], weights=weights[mask])),
                                   m5_gate=float(np.average(gate[mask], weights=weights[mask])))
                        for k in diff:
                            row[k] = np.average(group[k][index][mask], weights=weights[mask]) if k in group else None
                        regional.append(row)
        for i, j in zip(*np.where(sea | (box & (day == 20)))):
            row = dict(day=day, lat=yy[i,j], lon=xx[i,j], ocean=grid.ocean_frac[i,j],
                       distance_km=distance[i,j], m5_gate=gate[i,j], weight=weights[i,j],
                       profile=bool(sea[i,j]), arabian=bool(box[i,j] and day == 20))
            for k, vector in diff.items():
                row[k+"_east"], row[k+"_north"] = vector[:,i,j]
            cells.append(row)
        for lo, hi in zip(BINS, BINS[1:]):
            mask = sea & (distance >= lo) & (distance < hi)
            if not mask.any():
                continue
            def avg(a):
                return float(np.average(a[mask], weights=weights[mask]))
            mag = {k: avg(np.hypot(*v)) for k, v in diff.items()}
            profiles.append(dict(day=day, min_km=lo, cells=int(mask.sum()), m5_gate=avg(gate),
                                 weight=float(weights[mask].sum()), **mag))
    for name, rows in (("profiles", profiles), ("arabian", regional), ("cells", cells)):
        _write_csv(OUT / (name+".csv"), rows)
    report = dict(command="python3 -m tools.atmosphere.run_1d_heating", baseline=manifest,
                  python=platform.python_version(), numpy=np.__version__, score=check,
                  code={p.name: compute_sha256(p) for p in Path(__file__).parent.glob("*.py")},
                  outputs={p.name: compute_sha256(p) for p in OUT.glob("*.csv")})
    (OUT / "manifest.json").write_text(json.dumps(report, indent=2, allow_nan=False) + "\n")


if __name__ == "__main__":
    main()
