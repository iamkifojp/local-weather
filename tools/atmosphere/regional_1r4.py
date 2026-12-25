# SPDX-License-Identifier: GPL-3.0-or-later
"""Regional pressure corrections added to a prepared M5 state before solving winds."""
from dataclasses import dataclass, replace

import numpy as np

from .model import phi_nh, smooth_spherical, solve_damped_wind, spherical_gradient
from .monsoon import _ramp, annual_mean


@dataclass(frozen=True)
class Candidate:
    name: str
    tier: int
    rows: str = "keep"  # latitude means of the correction: keep, remove or fade
    active: bool = False


LADDER = (
    Candidate("H0_control", 0),
    Candidate("H1_reference", 1),
    Candidate("H2_no_rows", 1, rows="remove"),
    Candidate("H3_active", 2, active=True),
    Candidate("H4_active_no_rows", 3, rows="remove", active=True),
    Candidate("H5_faded_rows", 2, rows="fade"),
)
REFERENCE_DEG = 30.0
FADE_START_DEG = 45.0
FADE_WIDTH_DEG = 15.0


def fade(lat):
    return 1.0 - _ramp(np.abs(lat), FADE_START_DEG, FADE_START_DEG + FADE_WIDTH_DEG)


def activation(grid, state, m5, annual=None):
    """M5's own seasonal heating weight, 0 to 1. The grid must hold the temperatures behind the state."""
    cfg, lat = grid.config, grid.lat_centers

    def smooth(a, sigma):
        return smooth_spherical(a, sigma, lat, cfg.grid_deg)

    phase = phi_nh(state.day_of_year, cfg.ocean_lag_days, cfg)
    side = np.tanh(lat / cfg.equatorial_blend_width_deg)[:, None]
    water = 0.5 * (grid.t_sl_water_winter + grid.t_sl_water_summer) + 0.5 * (
        grid.t_sl_water_summer - grid.t_sl_water_winter) * side * phase
    share = 1.0 - grid.land_frac
    mean = state.t_sl_c.mean(axis=1, keepdims=True)
    ocean = (water * share).sum(axis=1, keepdims=True) / np.maximum(share.sum(axis=1, keepdims=True), 1e-6)
    blend = np.clip(share.mean(axis=1, keepdims=True) / 0.20, 0.0, 1.0)
    reference = blend * ocean + (1.0 - blend) * mean
    continent = _ramp(smooth(grid.land_frac, m5.land_sigma_deg), 0.10, 0.60)
    contrast = smooth(state.t_sl_c - reference, 5.0)
    season = smooth(state.t_sl_c - (annual_mean(grid) if annual is None else annual), 5.0)
    return continent * _ramp(contrast, 0, 6) * _ramp(season, 0, 5)


def corrections(grid, state, candidate, m5, annual=None):
    """Pressure added to M5 at the surface, 850 and 250 hPa."""
    cfg, lat = grid.config, grid.lat_centers

    def smooth(a, sigma):
        return smooth_spherical(a, sigma, lat, cfg.grid_deg)

    t = state.t_sl_c
    raw = -cfg.thermal_pressure_coeff * smooth(
        t.mean(axis=1, keepdims=True) - smooth(t, REFERENCE_DEG), cfg.thermal_sigma_deg)
    if candidate.active:
        raw = activation(grid, state, m5, annual) * raw
    surface = smooth(raw, cfg.p_sfc_sigma_deg)
    fields = surface, smooth(surface, cfg.p_low_sigma_deg), smooth(surface, cfg.p_upp_sigma_deg)
    if candidate.rows == "keep":
        return fields
    weight = np.zeros(lat.size) if candidate.rows == "remove" else fade(lat)
    return tuple(d + (weight[:, None] - 1.0) * d.mean(axis=1, keepdims=True) for d in fields)


def apply(grid, state, candidate, m5, annual=None):
    """Keep every M5 term and drag. Add the correction, then solve the three winds."""
    if candidate == LADDER[0]:
        return state
    cfg, lat = grid.config, grid.lat_centers
    pressure = [p + d for p, d in zip(
        (state.p_sfc_rel_hpa, state.p_low_rel_hpa, state.p_upp_rel_hpa),
        corrections(grid, state, candidate, m5, annual))]
    winds = [solve_damped_wind(*spherical_gradient(p, lat, cfg.grid_deg), lat, drag, cfg)
             for p, drag in zip(pressure, (state.r_sfc_eff, state.r_low_eff, state.r_upp_eff))]
    # The unused shared-flow controls stay at their M5 values.
    return replace(state, p_sfc_rel_hpa=pressure[0], p_low_rel_hpa=pressure[1], p_upp_rel_hpa=pressure[2],
                   surface=winds[0], lower=winds[1], upper=winds[2])
