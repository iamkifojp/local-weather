# SPDX-License-Identifier: GPL-3.0-or-later
"""1R Earth-only prescribed climatology. No observation arrays or fitted responses."""
from dataclasses import dataclass, replace
import math

import numpy as np

from .contract import vec_to_bearing_from
from .geography import ocean_grid
from .model import LayerWindField, smooth_spherical, solve_damped_wind, spherical_gradient
from .monsoon import CANDIDATE_MAP, annual_mean, evaluate_monsoon_date

REVISION = "1r-earth-combined-v1"
# (sigma degrees, anomaly Celsius, path from source to extension in lon/lat)
CURRENTS = {
    "Gulf Stream / North Atlantic": (5, 4, [(-80, 26), (-76, 35), (-65, 39), (-44, 44), (-20, 54), (2, 65)]),
    "Kuroshio": (4, 3, [(123, 18), (124, 25), (131, 31), (141, 35), (160, 37), (174, 39)]),
    "California": (5, -3, [(-130, 48), (-127, 39), (-122, 31), (-115, 23)]),
    "Humboldt": (6, -4, [(-76, -44), (-75, -30), (-78, -16), (-84, -5), (-95, -3)]),
    "Agulhas": (4, 3, [(44, -12), (37, -23), (31, -32), (20, -38), (36, -41)]),
    "Benguela": (5, -3, [(14, -34), (10, -24), (9, -13)]),
    "East Australian": (4, 3, [(149, -16), (155, -27), (153, -37)]),
}
UPWELLING = (3, -3, [(43, -2), (51, 10), (55, 16), (60, 22)])
# Each node gives longitude, latitude and lower-layer target speed in relative units.
SUMMER = [(65, -26, 1.2), (51, -14, 2.0), (43, -3, 3.0), (47, 5, 3.6),
          (54, 10, 4.0), (65, 13, 3.2), (76, 14, 2.1), (88, 16, 1.7), (96, 22, .9)]
WINTER = [(91, 24, .8), (81, 16, 1.1), (69, 11, 1.4), (56, 6, 1.5), (47, -4, 1.0)]


def gaussian(x, y, cx, cy, sx, sy):
    return np.exp(-.5 * (((x-cx)/sx)**2 + ((y-cy)/sy)**2))


def corridor(x, y, width, points):
    """Smooth local tangents, interpolated speeds and Gaussian cross-track weights."""
    min_sq = np.full_like(x, np.inf)
    u, v, total = (np.zeros_like(x) for _ in range(3))
    for a, b in zip(points, points[1:]):
        scale = math.cos(math.radians(.5 * (a[1]+b[1])))
        dx, dy = (b[0]-a[0])*scale, b[1]-a[1]
        length = math.hypot(dx, dy)
        ox = ((x-a[0]+180) % 360-180)*scale
        oy = y-a[1]
        t = np.clip((ox*dx + oy*dy) / length**2, 0, 1)
        sq = (ox-t*dx)**2 + (oy-t*dy)**2
        min_sq = np.minimum(min_sq, sq)
        if len(a) == 3:
            w = np.exp(-.5 * sq / 4**2)
            speed = a[2] + t*(b[2]-a[2])
            u += w * speed * dx / length
            v += w * speed * dy / length
            total += w
    influence = np.exp(-.5 * min_sq / width**2)
    return influence, u / np.maximum(total, 1e-30), v / np.maximum(total, 1e-30)


@dataclass
class System:
    persistent: np.ndarray
    upwelling: np.ndarray
    pressure_weight: np.ndarray
    summer_pressure: np.ndarray
    winter_pressure: np.ndarray
    jet: tuple
    return_flow: tuple


def prepare(world, grid):
    if world.source_name != "primor.realearth":
        raise ValueError("Earth-only research prescription")
    x, y = np.meshgrid(grid.lon_centers, grid.lat_centers)
    def route(spec):
        width, degrees, path = spec
        return degrees * corridor(x, y, width, path)[0] * (grid.ocean_frac >= .5)

    persistent = sum(route(spec) for spec in CURRENTS.values())
    # Smoothly taper a regional target into M5 at basin edges.
    window = .90 * np.exp(-.5 * (((x-68)/28)**4 + ((y-1)/34)**4))
    summer = (10*gaussian(x,y,62,-31,23,12) - 13*gaussian(x,y,73,28,17,11)
              - 5*gaussian(x,y,91,23,12,9))
    winter = 8*gaussian(x,y,79,31,22,14) - 5*gaussian(x,y,75,-11,22,11)
    return System(persistent, route(UPWELLING), window, summer, winter,
                  corridor(x,y,6,SUMMER), corridor(x,y,6,WINTER))


def phases(day):
    peak = math.cos(2*math.pi*(day-20)/60)
    return max(peak, 0)**2, max(-peak, 0)**2


def sst(system, day):
    return system.persistent + phases(day)[0] * system.upwelling


def prescribe(grid, day, system, *, annual=None, observed_ocean=False):
    """Apply the one combined system. Substituted ocean air already includes currents."""
    cfg = grid.config
    lat = grid.lat_centers
    summer, winter = phases(day)
    air = grid if observed_ocean else ocean_grid(grid, sst(system, day))
    if not observed_ocean:
        # The annual mean of max(cos, 0)^2 is one quarter.
        base = annual_mean(grid) if annual is None else annual
        annual = base + .5*grid.ocean_frac*(system.persistent + .25*system.upwelling)
    state = evaluate_monsoon_date(air, day, cfg, CANDIDATE_MAP["M5_heat"], annual=annual)
    area = np.broadcast_to(np.cos(np.radians(lat[:, None])), grid.land_frac.shape)
    mean = np.average(state.p_sfc_rel_hpa, weights=area)
    target = summer * system.summer_pressure + winter * system.winter_pressure
    adjustment = system.pressure_weight * (target - (summer+winter)*(state.p_sfc_rel_hpa-mean))
    def smooth(sigma):
        return smooth_spherical(adjustment, sigma, lat, cfg.grid_deg)

    surface = state.p_sfc_rel_hpa + adjustment
    lower = state.p_low_rel_hpa + smooth(cfg.p_low_sigma_deg)
    upper = state.p_upp_rel_hpa + smooth(cfg.p_upp_sigma_deg)

    def response(pressure, drag, surface_layer=False):
        gx, gy = spherical_gradient(pressure, lat, cfg.grid_deg)
        raw = solve_damped_wind(gx, gy, lat, drag, cfg)
        u, v = raw.u, raw.v
        for phase, (weight, east, north) in ((summer, system.jet), (winter, system.return_flow)):
            mix = .9 * phase * weight
            if surface_layer:
                # Turn toward the low on the local side of the equator.
                angle = np.radians(16) * np.tanh(lat[:, None]/5)
                east, north = (.68*(east*np.cos(angle) - north*np.sin(angle)),
                               .68*(east*np.sin(angle) + north*np.cos(angle)))
            u = (1-mix)*u + mix*east
            v = (1-mix)*v + mix*north
        return LayerWindField(u, v, np.hypot(u,v), vec_to_bearing_from(u,v,cfg.calm_threshold))

    gx, gy = spherical_gradient(upper, lat, cfg.grid_deg)
    return replace(state, p_sfc_rel_hpa=surface, p_low_rel_hpa=lower, p_upp_rel_hpa=upper,
                   surface=response(surface, state.r_sfc_eff, True), lower=response(lower, state.r_low_eff),
                   upper=solve_damped_wind(gx, gy, lat, state.r_upp_eff, cfg))
