# SPDX-License-Identifier: GPL-3.0-or-later
"""Site-year weather from the neutral world contract and the shared 2A clock."""
import hashlib
import math

import numpy as np

from . import systems_2a as fronts

YEAR = 1440
HOURS = np.arange(3 * YEAR, dtype=float)
TAU = 2 * np.pi


def unit(x):
    return np.clip(x, 0., 1.)


def sea_states(grid, states, anomaly):
    """Four water-only temperature fields. Damp isolated extremes with wet neighbours."""
    hemi = np.tanh(grid.lat_centers[:, None] / grid.config.equatorial_blend_width_deg)
    wet = grid.ocean_frac
    def box(a):
        padded = np.pad(a, ((1, 1), (0, 0)), mode='edge')
        return sum(np.roll(padded[i:i+len(a)], j, axis=1) for i in range(3) for j in (-1, 0, 1))

    result = []
    for d in fronts.SAMPLE_DAYS:
        fraction = (1 + hemi * states[d].phi_nh_ocean) / 2
        field = ((1-fraction)*grid.t_sl_water_winter + fraction*grid.t_sl_water_summer
                 + anomaly[d])
        average = box(field * wet) / np.maximum(box(wet), 1e-8)
        result.append(average + np.clip(field-average, -2, 2))
    return np.stack(result)


def spell_shift(seed):
    """Where a world starts in each of the two spell cycles, as a fraction of a cycle."""
    digest = hashlib.blake2b(f"{int(seed)}|spells".encode("ascii"), digest_size=8).digest()
    return int.from_bytes(digest[:4], "big")/2**32, int.from_bytes(digest[4:], "big")/2**32


def disturbance(day, lon, lat, shift=(0., 0.)):
    """Travelling wave in absolute time. Four whole cycles close the longitude circle."""
    return .5+.3*np.sin(TAU*(day/3.7-lon/90+shift[0]))+.2*np.sin(TAU*(day/2.15+lat/73+shift[1]))


def sea_weights(day):
    """2A's cyclic seasonal bracket for an array of days: two sample indices and a weight."""
    i0, i1, w = np.array([fronts._cyclic_bracket(d) for d in np.atleast_1d(day)]).T
    return i0.astype(int), i1.astype(int), w


def fetch(grid, seas, lon, lat, z, u, v, day, interpolate=False, mask_sea=False):
    """Six steps against local lower flow. Integrate back from the farthest point.

    Returns supply before relief and the ridge loss still felt at the site, so that
    delivered moisture is supply * (1 - .65 * loss).
    """
    speed = np.hypot(u, v)
    moving = speed >= grid.config.calm_threshold
    divisor = np.where(moving, speed, 1.)
    steps = np.arange(1, 7)[:, None] * grid.config.grid_deg
    y = lat - steps * v / divisor
    x = lon - steps * u / divisor / np.maximum(.15, np.cos(np.radians(lat)))
    j = ((x + 180) % 360 / grid.config.grid_deg).astype(int)
    i = np.clip(((y + 90) / grid.config.grid_deg).astype(int), 0, len(grid.lat_centers)-1)
    sea = grid.ocean_frac[i, j] * moving
    heights = grid.land_elev_m[i, j] * grid.land_frac[i, j]
    if interpolate:
        k0, k1, w = sea_weights(day)
        temp = seas[k0, i, j]*(1-w) + seas[k1, i, j]*w
    else:  # 2B's nearest sample date, kept so its saved passes reproduce
        temp = seas[((day - 5 + 7.5) // 15).astype(int) % 4, i, j]
    source = .35 + .65 * unit((temp + 5) / 35)
    climb = unit((heights-z)/1800) * moving
    q = np.zeros_like(speed)          # without relief
    delivered = np.zeros_like(speed)  # depleted by ridges, recharged by later sea
    crest = np.zeros_like(speed)      # highest ridge not yet offset by later sea
    for k in reversed(range(6)):
        # Sea draws the air toward its own temperature-dependent source value.
        keep = 1 - .14*(1-sea[k]) - sea[k]
        q = q*keep + sea[k]*source[k]
        delivered = delivered*keep + sea[k]*source[k]
        crest = crest*(1-sea[k])
        higher = np.maximum(crest, climb[k])
        delivered = delivered * (1-.65*higher) / (1-.65*crest)
        crest = higher
    ratio = np.divide(delivered, q, out=np.ones_like(q), where=q > 0)
    return q, heights, sea.mean(axis=0), np.where(sea > 0, temp, -999.0) if mask_sea else temp, unit((1-ratio)/.65)


def centre(signal):
    """Smoothly subtract a baseline whose 15-day block means equal the signal means."""
    n = len(signal)//360
    t = (np.arange(len(signal))+.5)/360 - .5
    basis = np.maximum(0, 1-abs(t[:, None]-np.arange(n)))
    basis /= basis.sum(axis=1, keepdims=True)
    matrix = basis.reshape(n, 360, n).mean(axis=1)
    return signal - basis @ np.linalg.solve(matrix, signal.reshape(n, 360).mean(axis=1))


def hourly_limit(budget):
    return min(100., .10 * budget)


def year_rain_factors(seed, lon, lat, n_years=3, amp=0.18):
    """Stateless, spatially smooth yearly rainfall multipliers in [1-amp, 1+amp]."""
    out = np.ones(n_years, dtype=float)
    for y in range(n_years):
        digest = hashlib.blake2b(f"{int(seed)}|year_rain|{y}".encode("ascii"), digest_size=8).digest()
        p1 = (int.from_bytes(digest[:4], "big") / 2**32) * TAU
        p2 = (int.from_bytes(digest[4:], "big") / 2**32) * TAU
        val = 0.6 * math.sin(math.radians(lon) + p1) * math.cos(math.radians(lat)) + 0.4 * math.sin(2 * math.radians(lat) + p2)
        out[y] = 1.0 + amp * float(np.clip(val / 0.7, -1.0, 1.0))
    return out


def allocate(raw, budget):
    """Allocate proportionally within each year. Accepts scalar or per-year budget array."""
    years = raw.reshape(-1, YEAR)
    budgets = np.broadcast_to(np.asarray(budget, dtype=float), len(years))
    mm = np.zeros_like(years, dtype=float)
    scales = np.zeros(len(years))
    for i, weights in enumerate(years):
        yr_budget = float(budgets[i])
        if yr_budget <= 0:
            continue
        limit = hourly_limit(yr_budget)
        eligible = weights > 0
        remaining = yr_budget
        while eligible.any():
            scales[i] = remaining / weights[eligible].sum()
            proposed = weights * scales[i]
            saturated = eligible & (proposed > limit)
            if not saturated.any():
                mm[i, eligible] = proposed[eligible]
                break
            mm[i, saturated] = limit
            eligible[saturated] = False
            remaining = yr_budget - mm[i].sum()
    return mm.ravel(), scales


QUIET = dict(onset=.50, poleward=.6, snow_c=1., snow_dry_c=27., snow_most_c=5.,
             inland_dry=.15, drizzle=.30, monsoon_wait=1.5, sea_snow=.45)   # third correction, docs/atmosphere/2b-rain-temperature.md

# Fourth correction. Deserts keep occasional showers, and rain is shared between more hours and storms.
BALANCED = dict(QUIET, dry_ease=.40, spread=.6, shield=.5)

# Fifth correction. Cold inland summers get frequent showers, sea snow stays near the sea, and dry steppe has fewer long droughts.
COLD = dict(BALANCED, dry_ease=.45, driest=.12, dry_from=.85, dry_full=.40, short_summer=.8, dry_most=2.2, near_sea=.6)

# The same rule, with wet and quiet spells that differ between worlds.
SEEDED = dict(COLD, seeded=True)

# 2C review fixes: frontal rain shield stays in front forcing, sea snow masks land cells,
# and stratiform forcings are exposed for cloud classification.
CLEAN = dict(SEEDED, clean=True)

# Gate B revision: front variety (longer cold fronts, poleward occlusion, variable strength),
# grazing-low wf/cf clamp, and +/-18% seeded year-to-year rainfall variation.
FRONTS = dict(CLEAN, fronts=True, annual_var=0.18)


def weather(world, bg, systems, seas, site, interpolate=False, quiet=None):
    idx, = np.flatnonzero(world.tile_ids == site['tile_id'])
    lon, lat = world.lon_deg[idx], world.lat_deg[idx]
    rows = fronts.evaluate_site_series(bg, systems, lon, lat, HOURS)
    events, skipped = fronts.derive_site_crossings(systems, lon, lat, -192, HOURS.size+192)
    assert not skipped
    def field(key):
        return np.array([r[key] for r in rows])

    day = HOURS / 24
    season = np.cos(TAU*(day-20)/60) * np.sign(lat)
    warm = unit(.5+.5*season)
    baseline = world.winter_temp_c[idx]*(1-warm) + world.summer_temp_c[idx]*warm
    solar = np.cos(TAU*(field('local_solar_hour')-15)/24)
    u, v = field('total_low_u'), field('total_low_v')
    speed = field('total_low_ms')
    moving = np.hypot(u, v) >= bg.calm_threshold
    z = world.elevation_m[idx]
    supply, heights, ocean, sea_c, ridge = fetch(bg.grid, seas, lon, lat, z, u, v, day, interpolate, bool(quiet and quiet.get('clean')))
    upslope = unit((z-heights[0])/1200) * moving
    humid = unit(world.aridity_moisture[idx]/1.2)
    inland = world.continentality[idx]
    # Recycled moisture plus advected supply, limited by local dryness and intervening relief.
    flux = supply * (.45+.55*unit(speed/9)) * (1-.65*ridge)
    moisture = unit(.08+.45*humid+(.20+.33*humid)*flux)
    # Advect a smooth disturbance envelope in absolute time, independent of site category.
    wave = disturbance(day, lon, lat, spell_shift(bg.world_seed) if quiet and quiet.get('seeded') else (0., 0.))
    surge = world.monsoon_strength[idx] * warm * (.3+.7*wave) * (.55+.45*unit(speed/8))
    instability = unit((baseline+3)/28) * np.maximum(0, solar) * (.25+.75*wave)
    frontal = field('lift')
    terrain = upslope * unit(speed/8) * (.15+.35*wave)
    # In warm, humid air, separate active and suppressed spells using the
    # existing disturbance. A passing front can still lift air independently.
    susceptibility = humid * unit((baseline-5)/15)
    activity = 1 - susceptibility * (1-unit((wave-.30)/.45))
    if quiet:
        # Quiet spells in every climate. The warm, humid tropics and an active monsoon keep the old rhythm,
        # except that monsoon land waits for its warm season.
        gale = unit(world.monsoon_strength[idx])
        belt = 1-quiet['poleward']*unit((abs(lat)-10)/20)
        wait = unit(1-quiet['monsoon_wait']*gale*(1-warm))
        rhythm = susceptibility*np.maximum(belt*wait, gale*warm)
        cold_place = unit((-3-min(world.winter_temp_c[idx], world.summer_temp_c[idx]))/12)
        if 'short_summer' in quiet:
            # Where winters are bitter, the short warm season is the rainy one even if it stays cool.
            rhythm = np.maximum(rhythm, quiet['short_summer']*cold_place*unit((warm-.35)/.4))
        settled = 1-rhythm
        dry_from, dry_full = quiet.get('dry_from', .55), quiet.get('dry_full', .20)
        dry = quiet.get('dry_ease', 0)*unit((dry_from-humid)/(dry_from-dry_full)) + quiet.get('driest', 0)*unit((.2-humid)/.1)
        activity = unit((wave-.30*(1-dry)-quiet['onset']*(1-dry)*settled)/.45)
        # Weak lows in sea air under the storm belt bring frequent light rain in any season.
        belt_lows = quiet['drizzle']*unit((abs(lat)-38)/5)*unit(ocean/.4)*wave
        # Freezing air crossing warmer open sea picks up heat and moisture and brings showers of snow.
        warmer = unit((sea_c.max(axis=0)-baseline-4)/8)*unit((3-baseline)/5)*unit(ocean/.4)
        belt_lows = np.maximum(belt_lows, quiet['sea_snow']*warmer*(.4+.6*wave))
        if 'near_sea' in quiet:
            belt_lows = belt_lows*unit((quiet['near_sea']-inland)/.4)
        if quiet.get('shield'):
            # A front's rain shield reaches several hours to either side of its strongest lift.
            ends = np.pad(frontal, 10)
            near = np.max([ends[10+k:10+k+len(day)]*(1-abs(k)/10) for k in range(-9, 10)], axis=0)
            if quiet.get('clean'):
                frontal = np.maximum(frontal, quiet['shield']*near)
            else:
                belt_lows = np.maximum(belt_lows, quiet['shield']*near)
    forcing = np.stack([frontal, surge*activity, instability*activity,
                        terrain*activity, .32*wave**3*activity])
    if quiet:
        forcing[4] = np.maximum(forcing[4], belt_lows)
    cause = np.array(['front', 'monsoon', 'convection', 'upslope', 'disturbance'])[forcing.argmax(axis=0)]
    lift = 1-np.prod(1-unit(forcing), axis=0)
    threshold = .14 + .12*(1-humid)
    excess = lift * np.sqrt(moisture) - threshold
    amount = np.maximum(0, excess)
    if quiet and 'spread' in quiet:   # strong lift adds rain, but less and less
        amount = .2*(amount/.2)**quiet['spread']
    raw = moisture * amount * (1+3*surge)
    if quiet:   # Cold inland air holds little water. Amounts shift within the year and wet hours stay the same.
        raw = raw*np.exp(np.maximum(quiet['inland_dry']*inland*(baseline-baseline.max()), -quiet.get('dry_most', np.inf)))
    budget = world.annual_rainfall_mm[idx]
    if quiet and quiet.get('annual_var'):
        factors = year_rain_factors(bg.world_seed, lon, lat, len(HOURS)//YEAR, quiet['annual_var'])
        budgets = budget * factors
        mm, scales = allocate(raw, budgets)
        capped = (mm > 0) & (mm == np.repeat([hourly_limit(b) for b in budgets], YEAR))
    else:
        factors = budgets = None
        mm, scales = allocate(raw, budget)
        capped = (mm > 0) & (mm == hourly_limit(budget))
    # Air changes arrive with the shared front, then relax over approximately half a day.
    air = np.zeros_like(day)
    for event in events:
        skip_warm = (quiet and quiet.get('fronts') and event.warm_front_hour is not None
                     and event.cold_front_hour is not None and event.warm_front_hour >= event.cold_front_hour)
        for at, sign in ((None if skip_warm else event.warm_front_hour, 1), (event.cold_front_hour, -1)):
            if at is not None:
                lag = HOURS-at
                air += sign * abs(event.air_contrast_jump_c) * unit((lag+2)/4) * np.exp(-np.maximum(0, lag)/14)
    air = np.clip(air, -6, 6)
    light = 1+.32*season*np.sin(np.radians(abs(lat)))
    span = np.clip((11+6*inland+6*(1-humid))*light*(1-.35*moisture)
                   * (1-.38*unit(lift)*moisture-.10*unit(speed/10)), 3, 26)
    cooling = -3*unit(2*raw)
    anomaly = centre(.5*span*solar+air+cooling)
    temperature = baseline+anomaly
    state = np.where(mm>0, 'committed', np.where(excess>-.07, 'possible', 'dry'))
    # Snow survives a little above freezing, and further in dry air, where falling flakes cool by evaporation.
    melt = min(quiet['snow_most_c'], quiet['snow_c']+quiet['snow_dry_c']*(1-humid)**2) if quiet else 0
    phase = np.where(mm>0, np.where(temperature<=melt, 'snow', 'rain'), 'none')
    columns = dict(season=season, ocean_fraction=ocean, supply=supply, flux=flux,
                   ridge_loss=ridge, upslope=upslope, moisture=moisture, surge=surge,
                   instability=instability, activity=activity, cause=cause, combined_lift=lift, raw=raw,
                   scale=np.repeat(scales, YEAR), capped=capped,
                   mm=mm, state=state, phase=phase,
                   baseline_c=baseline, solar_range_c=span, air_c=air, cooling_c=cooling,
                   anomaly_c=anomaly, temperature_c=temperature)
    if quiet and quiet.get('clean'):
        columns.update(frontal_lift=frontal, belt_lows=belt_lows)
    if factors is not None:
        columns.update(year_factor=np.repeat(factors, YEAR), year_budget=np.repeat(budgets, YEAR))
    return rows, columns, events, budget
