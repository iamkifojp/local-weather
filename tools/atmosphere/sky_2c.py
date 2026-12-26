# SPDX-License-Identifier: GPL-3.0-or-later
"""2C clouds and sky signs. A pure function of the 2B ledger and 2A systems, with no random draw."""
import numpy as np

from . import systems_2a as f
from .weather_2b import unit, sea_weights

# Wind at each height in degrees per game hour, on 2A's compressed clock. High cloud drops the
# 1.36 speed inflation only. 2A's further factor converts to a steering level and is not used here.
HIGH_SCALE = 1/1.36
HIGH_CAP = 3.0
LAYERS = dict(low=(3, 2.), mid=(8, 5.), high=(14, 9.))   # longest age and fade time in hours
SIGNS = ('rain', 'dark_bank', 'towers', 'veil', 'streaks', 'clearing', 'wind_turn', 'puffs',
         'mist', 'grey', 'clear')
UNCERTAIN = ('dark_bank', 'towers', 'veil', 'streaks', 'wind_turn', 'puffs')


def ramp(x, a, b):
    t = unit((x-a)/(b-a))
    return t*t*(3-2*t)


def lift_at(system, k, xyz, use_strength=True):
    """2A's lift formula for one system at track steps k and unit vectors xyz (same shape)."""
    if system.kind != 'low':
        return np.zeros(len(k))
    c, t, e = system.xyz[k], system.t_hat[k], system.e_hat[k]
    dot = np.clip((c*xyz).sum(1), -1, 1)
    dist = np.degrees(np.arccos(dot))
    away = (xyz-dot[:, None]*c)/np.sqrt(np.maximum(1e-24, 1-dot*dot))[:, None]
    x, y = (away*t).sum(1)*dist, (away*e).sum(1)*dist
    strength = system.amp[k]*system.rot_factor[k]
    active = (system.amp[k] >= f.MIN_FRONT_AMP) & (system.rot_factor[k] >= f.MIN_ROT_FACTOR)
    wf_frac = getattr(system, 'wf_length_frac', f.WF_LENGTH_FRAC)
    cf_frac = getattr(system, 'cf_length_frac', f.CF_LENGTH_FRAC)
    cf_back = getattr(system, 'cf_back_frac', 0.0)
    f_str = getattr(system, 'front_strength', 1.0) if use_strength else 1.0
    fv = getattr(system, 'front_variety', False)
    out = np.zeros(len(k))
    for ray, normal, length, back, half, peak, sigma, is_cf in (
            (f.WF_RAY_ANGLE_DEG, f.WF_NORMAL_ANGLE_DEG, wf_frac, 0.0, f.WF_HALF_WIDTH_DEG, f.WF_LIFT_MAX, f.WF_LIFT_SIGMA_DEG, False),
            (f.CF_RAY_ANGLE_DEG, f.CF_NORMAL_ANGLE_DEG, cf_frac, cf_back, f.CF_HALF_WIDTH_DEG, f.CF_LIFT_MAX, f.CF_LIFT_SIGMA_DEG, True)):
        r, n = np.radians(ray), np.radians(normal)
        along, ahead = x*np.cos(r)+y*np.sin(r), x*np.cos(n)+y*np.sin(n)
        lo, hi = -back*system.radius_deg, length*system.radius_deg
        inside = active & (along >= lo) & (along <= hi) & (abs(ahead) <= 2*half)
        taper = f._cf_along_taper(along, system.radius_deg, hi, -lo) if (is_cf and fv) else 1.0
        out = np.maximum(out, inside*peak*f_str*taper*strength*np.exp(-.5*(ahead/sigma)**2))
    phi = f._compact_profile(dist/system.radius_deg)[0]
    core = .20*strength*phi*active*(abs(system.peak_dp_hpa*system.amp[k]*phi) >= f.CROSSING_APPROACH_DP_HPA)
    return np.where(out > 0, out, core)


def drift(rows):
    """Cloud motion toward, in degrees per hour, from each layer's own wind."""
    def field(key):
        return np.array([r[key] for r in rows])
    low = np.stack([field('total_low_'+a) for a in 'uv'], 1)*f.S_LOW*f.SCALE_LOW*f.K_STEER_DEG_PER_HR_PER_MS
    high = np.stack([field('total_upp_'+a) for a in 'uv'], 1)*f.S_UPP*HIGH_SCALE*f.K_STEER_DEG_PER_HR_PER_MS
    speed = np.hypot(*high.T)
    high *= np.minimum(1, HIGH_CAP/np.maximum(speed, 1e-9))[:, None]
    return dict(low=low, mid=(low+high)/2, high=high)


def carried(systems, lon, lat, hours, motion, longest, fade, use_strength=True):
    """Cloud formed by moving lift upwind, carried here and fading with age."""
    site = f._unit_xyz(lon, lat)
    east, north = f._tangent_basis(site)
    speed = np.hypot(*motion.T)
    toward = (motion[:, :1]*east+motion[:, 1:]*north)/np.maximum(speed, 1e-9)[:, None]
    reach = np.cos(np.radians(np.minimum(179, longest*speed.max()+1)))
    best = np.zeros(len(hours))
    start = int(round(hours[0]))
    for system in systems:
        first = int(round(system.hours[0]))
        if (system.kind != 'low' or first > hours[-1] or system.hours[-1]+longest < hours[0]
                or np.degrees(np.arccos(np.clip(system.center_xyz@site, -1, 1)))
                > system.bound_radius_deg+np.degrees(np.arccos(reach))):
            continue
        for age in range(longest+1):
            k = np.arange(len(system.hours))
            i = first+k+age-start
            keep = (i >= 0) & (i < len(hours))
            k, i = k[keep], i[keep]
            if not len(k):
                continue
            angle = np.radians(age*speed[i])[:, None]
            source = np.cos(angle)*site-np.sin(angle)*toward[i]
            np.maximum.at(best, i, lift_at(system, k, source, use_strength)*np.exp(-age/fade))
    return best


def withheld(grid, seas, lon, lat, hours, high_ms):
    """Where 1U found the upper wind unreliable, in terms any world can supply.

    Near the equator. On the warm western side of a tropical ocean. Anywhere the upper flow is weak.
    """
    k0, k1, w = sea_weights(hours/24)
    step = grid.config.grid_deg
    i = min(int((lat+90)/step), len(grid.lat_centers)-1)
    j = (int(((lon+180) % 360)/step)+np.arange(int(25/step))) % grid.ocean_frac.shape[1]
    wet = grid.ocean_frac[i, j]
    warm = np.zeros(len(hours))
    if wet.sum() > 0:
        knots = (seas[:, i, j]*wet).sum(1)/wet.sum()
        warm = knots[k0]*(1-w)+knots[k1]*w
    margin = (5 <= abs(lat) <= 30) & (wet.mean() >= .6) & (warm >= 26)
    return (abs(lat) < 10) | margin | (high_ms < 8)


def sky(world, bg, seas, systems, site, rows, c, *, scale_upper=False):
    idx, = np.flatnonzero(world.tile_ids == site['tile_id'])
    lon, lat = world.lon_deg[idx], world.lat_deg[idx]

    def field(key):
        return np.array([r[key] for r in rows])
    hours, local = field('abs_hour'), field('local_solar_hour')
    moist, lift = c['moisture'], c['combined_lift']
    threshold = .14+.12*(1-unit(world.aridity_moisture[idx]/1.2))
    # 1 is exactly 2B's rain threshold, so rain and its cloud come from one decision.
    ascent = lift*np.sqrt(moist)/threshold
    heat = c['instability']*c['activity']
    other = np.maximum.reduce([c.get('frontal_lift', field('lift')), c['surge'], c['upslope'], c.get('belt_lows', np.zeros_like(lift))])
    heaped = heat/(heat+other+.05)          # heaped by daytime heating, or a layer
    motion = drift(rows)
    gate = .35+.65*ramp(moist, .1, .6)
    aloft = {k: gate*ramp(carried(systems, lon, lat, hours, motion[k], *LAYERS[k], use_strength=(scale_upper or k == 'low')), .03, .40) for k in LAYERS}
    sinking = unit(field('pass_p_sfc')/6)*unit(2*(1-ascent))
    layer = .95*ramp(ascent, .35, 1.)
    heaps = .50*ramp(ascent, .25, 1.)+.40*ramp(ascent, 1., 2.2)
    low = np.maximum((1-heaped)*layer+heaped*heaps, .6*aloft['low'])*(1-.5*sinking)
    depth = unit((ascent-.35)/1.5)*(.55+.45*heaped)
    dark = ramp(ascent, .6, 1.3)
    mid = np.maximum(.85*aloft['mid'], .5*(1-heaped)*ramp(ascent, .7, 1.3))
    # Tall shower tops spread at height and blow away with the upper wind.
    tops, linger = .6*heaped*ramp(depth, .55, .95), np.hypot(*motion['high'].T)/3+.15
    anvil = tops.copy()
    for i in range(1, len(anvil)):
        anvil[i] = max(tops[i], anvil[i-1]*np.exp(-linger[i]))
    high = np.maximum(.9*aloft['high'], anvil)
    turn = np.radians((local-12)*15)
    tilt = np.radians(23.44)*np.cos(2*np.pi*(hours/24-20)/60)
    sun = np.sin(np.radians(lat))*np.sin(tilt)+np.cos(np.radians(lat))*np.cos(tilt)*np.cos(turn)
    mist = (ramp(moist, .50, .80)*(1-ramp(field('total_sfc_ms'), 1., 4.))*(1-ramp(sun, .05, .45))
            * ramp(-np.cos(np.radians((local-5)*15)), .3, -.7)*(1-ramp(low, .5, .9)))
    light = unit(sun)*(1-.75*low*(.4+.6*dark))*(1-.45*mid)*(1-.2*high)*(1-.3*mist)
    mask = withheld(bg.grid, seas, lon, lat, hours, field('total_upp_ms')*HIGH_SCALE)
    out = dict(ascent=ascent, heaped=heaped, low=low, mid=mid, high=high, high_withheld=mask, depth=depth,
               dark=dark, mist=mist, sun=sun, light=light, sinking=sinking)
    for k, v in motion.items():
        out[k+'_toward'] = np.degrees(np.arctan2(v[:, 0], v[:, 1])) % 360
        out[k+'_deg_h'] = np.hypot(*v.T)
    out.update(seen(out, c['mm'], c['phase'], field('total_sfc_from_deg'), field('total_sfc_ms')))
    return out


def before(x, n):
    """Value n hours ago. The first hours repeat the first value."""
    return np.concatenate([np.repeat(x[:1], n), x[:-n]])


def seen(s, mm, phase, wind_from, wind_ms):
    """What someone standing outside can notice, from this hour and earlier hours only."""
    day = s['sun'] > .02
    open_sky = 1-s['low']
    high = np.where(s['high_withheld'], 0, s['high'])*day*ramp(open_sky, .15, .45)
    mid = s['mid']*day*ramp(open_sky, .1, .4)
    cover = 1-(1-s['low'])*(1-.7*s['mid'])
    wet = mm > 0
    lately = wet.copy()
    for n in range(1, 7):
        lately |= before(wet, n)
    direction = np.array([np.nan if v is None else v for v in wind_from], float)
    change = np.abs((direction-before(direction, 5)+180) % 360-180)
    turned = (change >= 60) & (wind_ms >= 2) & (before(wind_ms, 5) >= 1)
    tests = dict(
        rain=wet,
        dark_bank=day & (s['low'] >= .60) & (s['dark'] >= .25) & (s['heaped'] < .6),
        towers=day & (s['heaped'] >= .6) & (s['depth'] >= .28) & (s['depth'] > before(s['depth'], 2)),
        veil=(high >= .35) | (mid >= .25),
        streaks=high >= .12,
        clearing=lately & (cover < .45) & (cover <= before(cover, 3)),
        wind_turn=turned,
        puffs=day & (s['low'] >= .06) & (s['low'] < .60) & (s['heaped'] >= .5),
        mist=s['mist'] >= .3,
        grey=cover >= .5,
        clear=np.ones(len(wet), bool))
    sign = np.select(list(tests.values()), list(tests), 'clear')
    return dict(seen_high=high, seen_mid=mid, cover=cover, turned=turned, sign=sign)


def episodes(sign, mm, within=12):
    """First hour of each dry sign and whether anything fell within the next hours."""
    out = []
    for i in range(1, len(sign)-within):
        if sign[i] != sign[i-1] and sign[i] in UNCERTAIN:
            out.append((sign[i], i, bool((mm[i:i+within+1] > 0).any())))
    return out
