# SPDX-License-Identifier: GPL-3.0-or-later
"""1R-2 Earth-only consistent prescribed circulation. Leaves regional.py untouched."""
from dataclasses import dataclass, replace
import math

import numpy as np

from .contract import vec_to_bearing_from
from .geography import ocean_grid
from .model import LayerWindField, smooth_spherical, solve_damped_wind, spherical_gradient
from .monsoon import CANDIDATE_MAP, annual_mean, evaluate_monsoon_date
from .regional import SUMMER, UPWELLING, corridor, phases

REVISION = "1r-earth-consistent-v1"
HIGH_GROUND_M = 1500.0
PUSH_LAMBDA = 0.45
LOWER_PRESSURE_WEIGHT = 0.75
SURFACE_JET_FACTOR = 0.68

# (sigma degrees, anomaly Celsius, path from source to extension in lon/lat)
CURRENTS = {
    "Gulf Stream / North Atlantic": (
        5, 4.0, [(-80, 26), (-76, 34), (-64, 38), (-42, 43), (-18, 50), (-4, 58), (4, 65)]
    ),
    "Labrador": (4, -3.5, [(-62, 62), (-58, 55), (-52, 48), (-56, 44)]),
    "Kuroshio": (4, 2.2, [(123, 18), (125, 25), (132, 30), (141, 33), (156, 34), (170, 35)]),
    "Oyashio": (4, -2.5, [(162, 54), (155, 47), (147, 42), (144, 39)]),
    "California": (5, -3.0, [(-130, 48), (-127, 39), (-122, 31), (-115, 23)]),
    "Humboldt": (6, -4.0, [(-76, -44), (-75, -30), (-78, -16), (-84, -5), (-95, -3)]),
    "Agulhas": (4, 3.0, [(44, -12), (37, -23), (31, -32), (20, -38), (36, -41)]),
    "Benguela": (5, -3.0, [(14, -34), (10, -24), (9, -13)]),
    "East Australian": (4, 3.0, [(154, -23), (154, -30), (151, -38)]),
}


def gaussian_wrapped(x, y, cx, cy, sx, sy):
    dx = ((x - cx + 180.0) % 360.0) - 180.0
    return np.exp(-0.5 * ((dx / sx) ** 2 + ((y - cy) / sy) ** 2))


def solve_pushed_wind(gx, gy, lat_centers_deg, drag, cfg, lam, u_jet, v_jet):
    """Solve momentum balance with linear relaxation push toward (u_jet, v_jet).

    (drag + lam) * u - f * v = -cfg.wind_scale * gx + lam * u_jet
    f * u + (drag + lam) * v = -cfg.wind_scale * gy + lam * v_jet
    """
    f = np.sin(np.radians(lat_centers_deg))[:, None]
    r_tot = drag + lam
    rhs_x = -cfg.wind_scale * gx + lam * u_jet
    rhs_y = -cfg.wind_scale * gy + lam * v_jet
    denom = f * f + r_tot * r_tot
    u = (r_tot * rhs_x + f * rhs_y) / denom
    v = (-f * rhs_x + r_tot * rhs_y) / denom
    return LayerWindField(u, v, np.hypot(u, v), vec_to_bearing_from(u, v, cfg.calm_threshold))


def push_force(lam, u_jet, v_jet, wind, cfg):
    """Return relaxation push force in rel_hPa / deg (same units as -grad P)."""
    return lam * (u_jet - wind.u) / cfg.wind_scale, lam * (v_jet - wind.v) / cfg.wind_scale


@dataclass
class System1R2:
    persistent: np.ndarray
    upwelling: np.ndarray
    pressure_weight: np.ndarray
    summer_pressure: np.ndarray
    jet: tuple


def prepare(world, grid):
    if world.source_name != "primor.realearth":
        raise ValueError("Earth-only research prescription")
    x, y = np.meshgrid(grid.lon_centers, grid.lat_centers)

    def route(spec):
        width, degrees, path = spec
        return degrees * corridor(x, y, width, path)[0] * (grid.ocean_frac >= 0.5)

    persistent = sum(route(spec) for spec in CURRENTS.values())
    dx_win = ((x - 64.0 + 180.0) % 360.0) - 180.0
    window = 0.85 * np.exp(-0.5 * ((dx_win / 34.0) ** 4 + ((y + 2.0) / 38.0) ** 4))
    summer = (
        11.5 * gaussian_wrapped(x, y, 60.0, -30.0, 24.0, 12.0)
        - 7.5 * gaussian_wrapped(x, y, 48.0, 24.0, 16.0, 10.0)
        - 8.5 * gaussian_wrapped(x, y, 72.0, 28.0, 15.0, 10.0)
        - 4.5 * gaussian_wrapped(x, y, 90.0, 21.0, 12.0, 9.0)
    )
    return System1R2(persistent, route(UPWELLING), window, summer, corridor(x, y, 6, SUMMER))


def sst(system, day, *, use_currents=True, use_upwelling=True):
    base = system.persistent if use_currents else np.zeros_like(system.persistent)
    upw = phases(day)[0] * system.upwelling if use_upwelling else np.zeros_like(system.upwelling)
    return base + upw


def prescribe(
    grid,
    day,
    system,
    *,
    annual=None,
    observed_ocean=False,
    use_currents=True,
    use_upwelling=True,
    use_pressure=True,
    use_push=True,
):
    """Apply 1R-2 summer-only consistent prescription with optional component toggles."""
    cfg = grid.config
    lat = grid.lat_centers
    summer, _ = phases(day)
    if observed_ocean:
        air = grid
    else:
        air = ocean_grid(grid, sst(system, day, use_currents=use_currents, use_upwelling=use_upwelling))
        # Annual mean of max(cos, 0)^2 is one quarter.
        base = annual_mean(grid) if annual is None else annual
        pers = system.persistent if use_currents else 0.0
        upw = 0.25 * system.upwelling if use_upwelling else 0.0
        annual = base + 0.5 * grid.ocean_frac * (pers + upw)
    state = evaluate_monsoon_date(air, day, cfg, CANDIDATE_MAP["M5_heat"], annual=annual)

    if use_pressure:
        area = np.broadcast_to(np.cos(np.radians(lat[:, None])), grid.land_frac.shape)
        low = grid.land_elev_m * grid.land_frac <= HIGH_GROUND_M
        mean = np.average(state.p_sfc_rel_hpa[low], weights=area[low])
        adjustment = system.pressure_weight * summer * (
            system.summer_pressure - (state.p_sfc_rel_hpa - mean)
        )
        surface_p = state.p_sfc_rel_hpa + adjustment
        lower_p = state.p_low_rel_hpa + LOWER_PRESSURE_WEIGHT * smooth_spherical(
            adjustment, cfg.p_low_sigma_deg, lat, cfg.grid_deg
        )
        # Shallow heat low does not propagate to 250 hPa.
        upper_p = state.p_upp_rel_hpa
    else:
        surface_p = state.p_sfc_rel_hpa
        lower_p = state.p_low_rel_hpa
        upper_p = state.p_upp_rel_hpa

    weight, east, north = system.jet
    lam = PUSH_LAMBDA * summer * weight if use_push else np.zeros_like(weight)

    gx_s, gy_s = spherical_gradient(surface_p, lat, cfg.grid_deg)
    gx_l, gy_l = spherical_gradient(lower_p, lat, cfg.grid_deg)
    gx_u, gy_u = spherical_gradient(upper_p, lat, cfg.grid_deg)

    if use_push:
        surface_w = solve_pushed_wind(
            gx_s, gy_s, lat, state.r_sfc_eff, cfg, lam, SURFACE_JET_FACTOR * east, SURFACE_JET_FACTOR * north
        )
        lower_w = solve_pushed_wind(gx_l, gy_l, lat, state.r_low_eff, cfg, lam, east, north)
    else:
        surface_w = solve_damped_wind(gx_s, gy_s, lat, state.r_sfc_eff, cfg)
        lower_w = solve_damped_wind(gx_l, gy_l, lat, state.r_low_eff, cfg)
    upper_w = solve_damped_wind(gx_u, gy_u, lat, state.r_upp_eff, cfg)

    return replace(
        state,
        p_sfc_rel_hpa=surface_p,
        p_low_rel_hpa=lower_p,
        p_upp_rel_hpa=upper_p,
        surface=surface_w,
        lower=lower_w,
        upper=upper_w,
    )
