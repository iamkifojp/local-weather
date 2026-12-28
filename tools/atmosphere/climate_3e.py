# SPDX-License-Identifier: GPL-3.0-or-later
"""Earth input with real temperatures, for the unchanged wind model. See docs/atmosphere/3e-earth.md."""
from dataclasses import replace

import numpy as np

from . import run_3a as a, run_3c as old, structure_3b as s, tracks_3a2 as t
from .run_1c import interpolate, season_mean

ARMS = ("mod", "sea", "all")


def temperatures(world, ref, arm):
    """Local winter and summer temperature by tile. `sea` corrects water within 30° and fades to 40°."""
    data, lat, lon, days = ref
    sst = np.load(".local/atmosphere/1d/sst.npz")["sst"]
    sst = sst-273.15 if np.nanmean(sst) > 100 else sst
    parts = []
    for months in ((11, 0, 1), (5, 6, 7)):
        air = interpolate(season_mean(data["t2m"], days, months), lat, lon, world.lat_deg, world.lon_deg)
        sea = season_mean(np.where(np.isfinite(sst), sst, data["t2m"]-(273.15 if data["t2m"].mean() > 100 else 0)), days, months)
        parts.append((air-(273.15 if air.mean() > 100 else 0), interpolate(sea, lat, lon, world.lat_deg, world.lon_deg)))
    north = world.lat_deg >= 0
    pick = lambda k: (np.where(north, parts[0][k], parts[1][k]), np.where(north, parts[1][k], parts[0][k]))
    (aw, as_), (sw, ss) = pick(0), pick(1)
    water = ~world.is_land
    if arm == "sea":
        w = np.where(water, np.clip((40-abs(world.lat_deg))/10, 0, 1), 0)
        return tuple((1-w)*m+w*r for m, r in ((world.winter_temp_c, sw), (world.summer_temp_c, ss)))
    return np.where(water, sw, aw), np.where(water, ss, as_)


def grid(arm):
    world, cache, _ = a.p.load_verified_1b_cache()
    ref = a.p.load_reference()
    if arm == "mod":
        return a.p.build_earth_inputs(world, cache, ref)[0]
    if arm == "sea":  # Keep the mod's daily-free land swing.
        swing = np.where(world.is_land, cache["seasonal_amplitude_c"]-cache["daily_amplitude_c"], 0)
        world = replace(world, winter_temp_c=np.where(world.is_land, cache["mean_temp_c"]-swing, world.winter_temp_c),
                        summer_temp_c=np.where(world.is_land, cache["mean_temp_c"]+swing, world.summer_temp_c))
    winter, summer = temperatures(world, ref, arm)
    return a.p.prepare_grid(replace(world, winter_temp_c=winter, summer_temp_c=summer), a.p.CFG)


def winds(g):
    w = t.Winds.__new__(t.Winds)
    w.flow = np.concatenate(a.fields(g), axis=1)
    w.x0, w.y0, w.step = g.lon_centers[0], g.lat_centers[0], g.config.grid_deg
    return w


def level_sea(seas, g):
    """Currents move heat along a latitude. Remove the part that cools or warms the whole belt."""
    change = s.ocean.trace.a.e.ladder(g)[1]
    out = seas.copy()
    for n, day in enumerate((5, 20, 35, 50)):
        w = g.ocean_frac
        belt = (change[day]*w).sum(1)/np.maximum(w.sum(1), 1e-9)
        out[n] -= np.convolve(np.pad(belt, 2, mode="edge"), np.ones(5)/5, "valid")[:, None]
    return out


# Fitted on Northern ocean cells against ERA5: start and full warmth in °C, westward push in m/s, share of shear removed.
UPPER = 25., 30., 5., .30


def warm_upper(flow, seas, g):
    """Over the warmest sea the 250 hPa wind turns west and shear eases. Storms only."""
    low, full, push, share = UPPER
    out = flow.copy()
    wet = s.smooth_spherical(g.ocean_frac, 4., g.lat_centers, g.config.grid_deg)
    for n in range(4):
        warm = np.clip((np.nan_to_num(seas[n], nan=0.)-low)/(full-low), 0, 1)*g.ocean_frac
        warm = np.clip(s.smooth_spherical(warm, 4., g.lat_centers, g.config.grid_deg)/np.maximum(wet, .1), 0, 1)
        lo, hi = flow[n, :2], flow[n, 2:]
        out[n, 2:] = lo+(hi-lo)*(1-share*warm)
        out[n, 2] -= push*warm
    return out


# Fitted on Northern sea cells against ERA5: share of north-south 850 hPa wind kept at the equator, latitude of full wind.
LOWER = .1, 12.


def calm_equator(flow, g):
    """Our low-level wind blows across the equator far too strongly. Storms only."""
    keep, full = LOWER
    out = flow.copy()
    out[:, 1] *= (keep+(1-keep)*np.clip(abs(g.lat_centers)/full, 0, 1))[:, None]
    return out


def environment(arm, level=False, upper=False, low=False, *, years=60):
    """Cover through the last birth plus 336 hours, including rounding to the nearest hour."""
    g = grid(arm)
    env = s.WorldEnvironment(None, earth=(g, old.EarthSurface(g), winds(g)), hours=(-40*24, years*(t.YEAR//t.HOUR)+337))
    env.weather_years = years
    if level:
        env.seas = level_sea(env.seas, g)
    if upper:
        env.winds.flow = warm_upper(env.winds.flow, env.seas, g)
    if low:
        env.winds.flow = calm_equator(env.winds.flow, g)
    return env
