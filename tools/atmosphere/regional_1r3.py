# SPDX-License-Identifier: GPL-3.0-or-later
"""General atmospheric changes applied to a prepared M5 state."""
from dataclasses import dataclass, replace

import numpy as np

from .contract import vec_to_bearing_from
from .model import LayerWindField, smooth_spherical, solve_damped_wind, spherical_gradient


@dataclass(frozen=True)
class Candidate:
    name: str
    tier: int
    shallow: bool = False
    drag: bool = False
    regional: bool = False
    upwind: bool = False


LADDER = (
    Candidate("G0_control", 0),
    Candidate("G1_shallow", 1, shallow=True),
    Candidate("G2_drag", 1, drag=True),
    Candidate("G3_regional_ref", 2, shallow=True, drag=True, regional=True),
    Candidate("G4_upwind", 2, shallow=True, drag=True, upwind=True),
    Candidate("G5_combo", 3, shallow=True, drag=True, regional=True, upwind=True),
)
REFERENCE_DEG = 30.0
EQ_LOW = 0.15
RETENTION = 0.05
REACH_DEG = 7.5


def _upstream(flow, grid):
    """One bilinear backtrace. Taper the distance at high latitudes and low speed."""
    rows, cols = flow.speed.shape
    y, x = np.indices((rows, cols))
    cos = np.cos(np.radians(grid.lat_centers))[:, None]
    step = REACH_DEG / grid.config.grid_deg / np.maximum(flow.speed, 0.5)
    sx = (x - step * flow.u) % cols
    sy = np.clip(y - step * cos * flow.v, 0, rows - 1)
    i, j = np.floor(sx).astype(int), np.floor(sy).astype(int)
    dx, dy = sx - i, sy - j

    def sample(a):
        def row(k):
            return (1 - dx) * a[k, i % cols] + dx * a[k, (i + 1) % cols]
        return (1 - dy) * row(j) + dy * row(np.minimum(j + 1, rows - 1))

    return sample(flow.u), sample(flow.v)


def apply(grid, state, candidate, m5):
    """Keep the belt and thickness fields fixed. Change only the specified terms."""
    if candidate == LADDER[0]:
        return state
    cfg, lat = grid.config, grid.lat_centers

    def smooth(a, sigma):
        return smooth_spherical(a, sigma, lat, cfg.grid_deg)

    t = state.t_sl_c
    thermal = state.p_therm_rel_hpa
    surface, lower, upper = state.p_sfc_rel_hpa, state.p_low_rel_hpa, state.p_upp_rel_hpa
    if candidate.shallow:
        baseline = -cfg.thermal_pressure_coeff * smooth(t - t.mean(axis=1, keepdims=True), cfg.thermal_sigma_deg)
        # Separate the seasonal enhancement before changing its underlying reference.
        extra = smooth(thermal - baseline, cfg.p_sfc_sigma_deg)
        change = np.zeros_like(extra)
        if candidate.regional:
            regional = -cfg.thermal_pressure_coeff * smooth(t - smooth(t, REFERENCE_DEG), cfg.thermal_sigma_deg)
            change = smooth(regional - baseline, cfg.p_sfc_sigma_deg)
            thermal = thermal + (regional - baseline)
        surface = surface + change
        lower = lower + smooth(change - 0.25 * extra, cfg.p_low_sigma_deg)
        upper = upper + smooth(change - extra, cfg.p_upp_sigma_deg)

    rs, rl = state.r_sfc_eff, state.r_low_eff
    if candidate.drag:
        eq = np.exp(-(lat[:, None] / cfg.eq_damping_width_deg) ** 2)
        elevation = np.clip(grid.land_elev_m / cfg.r_sfc_elev_norm_m, 0, 1)
        rough = np.clip(grid.elev_std_m / cfg.r_sfc_rough_norm_m, 0, 1)
        land = grid.land_frac
        rs = np.hypot(cfg.r_sfc_ocean * (1 - land) + cfg.r_sfc_land * land
                      + cfg.r_sfc_elev_coeff * elevation + cfg.r_sfc_rough_coeff * land * rough,
                      cfg.r_eq_sfc * eq)
        rl = np.hypot(cfg.r_low_base + cfg.r_low_land_coeff * land + cfg.r_low_elev_coeff * elevation,
                      EQ_LOW * eq)

    def solve(p, drag, retain):
        gx, gy = spherical_gradient(p, lat, cfg.grid_deg)
        flow = solve_damped_wind(gx, gy, lat, drag, cfg)
        if not retain:
            return flow
        u, v = _upstream(flow, grid)
        k = RETENTION / cfg.wind_scale
        return solve_damped_wind(gx - k * u, gy - k * v, lat, drag + RETENTION, cfg)

    low = solve(lower, rl, candidate.upwind)

    def shared(scale):
        u, v = low.u * scale, low.v * scale
        return LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, cfg.calm_threshold))

    return replace(
        state, p_therm_rel_hpa=thermal, t_anom_c=-thermal / m5.thermal_pressure_coeff,
        p_sfc_rel_hpa=surface, p_low_rel_hpa=lower, p_upp_rel_hpa=upper,
        r_sfc_eff=rs, r_low_eff=rl, surface=solve(surface, rs, candidate.upwind),
        lower=low, upper=solve(upper, state.r_upp_eff, False),
        shared_ctrl_surface=shared(cfg.shared_ctrl_sfc_mult),
        shared_ctrl_lower=shared(cfg.shared_ctrl_low_mult),
        shared_ctrl_upper=shared(cfg.shared_ctrl_upp_mult),
    )
