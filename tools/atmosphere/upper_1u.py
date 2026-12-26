# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1U: a final correction to the 250 hPa wind of the frozen SC+M2+I model.

Runs after ``fix_1t6d.apply`` and replaces only ``state.upper``. Pressure is left alone because the frozen
surface wind over high ground reads ``p_upp_rel_hpa``. Uses latitude, season and the world's own temperature.
"""
from __future__ import annotations

from dataclasses import dataclass, replace

import numpy as np

from .contract import vec_to_bearing_from
from .model import AtmosphereDateField, LayerWindField, PreparedGrid, smooth_spherical, solve_damped_wind, spherical_gradient
from .monsoon import _ramp

FLAT_EDGE_DEG = 30.0            # upper temperature slope counts fully from here to the pole
SPIN_MS = 465.0                 # equatorial speed of an Earth-like planet
UPPER_SCALE_MS = 23.19341       # saved 1T-6d common speed scale, not refitted
OVERTURN = 0.12                 # share of the angular-momentum wind that the overturning adds
WARM_BAND_DEG = 35.0            # search band for the warmest latitude
WARM_WIDTH_C = 2.0
WARM_SMOOTH_LAT_DEG = 12.0
WARM_SMOOTH_LON_DEG = 15.0
EDGE_DEG = (30.0, 50.0)         # overturning fades out between these latitudes


@dataclass(frozen=True)
class Option:
    name: str
    flatten: bool = False
    overturn: str = ""          # "", "zonal" or "local"


OPTIONS = {o.name: o for o in (Option("frozen"), Option("F", True), Option("FZ", True, "zonal"), Option("FL", True, "local"))}


def warmest_latitude(grid: PreparedGrid, t_sl: np.ndarray, local: bool) -> np.ndarray:
    """Warmth-weighted latitude of the hottest tropical air, one value per longitude."""
    lat = grid.lat_centers
    t = smooth_spherical(t_sl, WARM_SMOOTH_LAT_DEG, lat, grid.config.grid_deg)
    if not local:
        t = np.repeat(t.mean(axis=1, keepdims=True), t.shape[1], axis=1)
    band = np.abs(lat) <= WARM_BAND_DEG
    w = np.exp((t[band] - t[band].max(axis=0)) / WARM_WIDTH_C) * np.cos(np.radians(lat[band]))[:, None]
    phi = (w * lat[band][:, None]).sum(axis=0) / w.sum(axis=0)
    if local:
        gap = np.arange(len(phi)) * grid.config.grid_deg
        k = np.exp(-0.5 * (np.minimum(gap, 360.0 - gap) / WARM_SMOOTH_LON_DEG) ** 2)
        phi = np.array([np.dot(np.roll(k, i), phi) for i in range(len(phi))]) / k.sum()
    return phi


def overturning_wind(grid: PreparedGrid, state: AtmosphereDateField, local: bool) -> np.ndarray:
    """Eastward wind in m/s from air leaving the warmest latitude aloft. Stronger towards the winter side."""
    lat = grid.lat_centers[:, None]
    source = warmest_latitude(grid, state.t_sl_c, local)[None, :]
    cos = np.cos(np.radians(lat))
    spin = SPIN_MS * (np.cos(np.radians(source)) ** 2 - cos**2) / cos
    cell = 0.5 * (1.0 - np.where(lat > source, 1.0, -1.0) * state.phi_nh_belt)
    return OVERTURN * spin * cell * (1.0 - _ramp(np.abs(lat), *EDGE_DEG))


def apply(grid: PreparedGrid, state: AtmosphereDateField, opt: Option) -> AtmosphereDateField:
    if not (opt.flatten or opt.overturn):
        return state
    cfg, lat = grid.config, grid.lat_centers
    gx, gy = spherical_gradient(state.p_upp_rel_hpa, lat, cfg.grid_deg)
    if opt.flatten:
        share = np.minimum(1.0, np.abs(np.sin(np.radians(lat))) / np.sin(np.radians(FLAT_EDGE_DEG)))[:, None]
        gx, gy = gx * share, gy * share
    wind = solve_damped_wind(gx, gy, lat, state.r_upp_eff, cfg)
    u, v = wind.u, wind.v
    if opt.overturn:
        u = u + overturning_wind(grid, state, opt.overturn == "local") / UPPER_SCALE_MS
    return replace(state, upper=LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, cfg.calm_threshold)))
