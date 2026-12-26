# SPDX-License-Identifier: GPL-3.0-or-later
"""Independent flow diagnostics. Earth has no site rainfall budget."""
import numpy as np

from . import audit_2a as a, systems_2a as f
from .weather_2b import fetch, sea_states, sea_weights, unit


def prepare(grid, seed):
    arms, anomalies, _, _ = a.e.ladder(grid)
    states = {d: a.r1u.up.apply(grid, s, a.r1u.up.OPTIONS["FZ"])
              for d, s in arms[a.e.FROZEN].items()}
    return f.BackgroundAtmosphere(seed, grid, states), sea_states(grid, states, anomalies)


def diagnose(name, bg, seas, points, obs=None, interpolate=False):
    grid = bg.grid
    lat = grid.lat_centers[:, None]
    trade = []
    for d, state in zip(f.SAMPLE_DAYS, bg._states):
        for sign in (1, -1):
            mask = (lat*sign >= 10) & (lat*sign <= 25) & (grid.ocean_frac > .5)
            speed = state.lower.speed[mask]*f.S_LOW
            reference = np.hypot(obs[d]['u850'], obs[d]['v850'])[mask] if obs else None
            trade.append(dict(world=name, day=d, hemisphere=sign, winter=d==(50 if sign==1 else 20),
                              p95_ms=np.percentile(speed, 95), max_ms=speed.max(),
                              reference_p95_ms=np.percentile(reference, 95) if obs else None))
    daily = []
    days = np.arange(60.)
    for region, x, y in points:
        def sample(lon, lat):
            return bg.sample_point_series(days*24, lon, lat)
        s = sample(x, y)
        u, v = s['u_low'], s['v_low']
        speed = np.hypot(u, v)*f.S_LOW
        dx = (sample(x+2.5,y)['p_low']-sample(x-2.5,y)['p_low'])/(5*np.cos(np.radians(y)))
        dy = (sample(x,y+2.5)['p_low']-sample(x,y-2.5)['p_low'])/5
        i, j = int((y+90)/bg.grid_deg), int((x+180)%360/bg.grid_deg)
        q, _, ocean, _, loss = fetch(grid, seas, x, y, grid.land_elev_m[i,j], u, v, days, interpolate)
        if interpolate:
            k0, k1, w = sea_weights(days)
            local = seas[k0,i,j]*(1-w) + seas[k1,i,j]*w
        else:
            local = seas[((days+2.5)//15).astype(int)%4,i,j]
        flux = q*(.45+.55*unit(speed/9))*(1-.65*loss)
        for k in range(60):
            ref = None
            if obs and k in obs:
                ref = a._bearing_from_uv(obs[k]['u850'][i,j], obs[k]['v850'][i,j])
            daily.append(dict(world=name, region=region, lon=x, lat=y, day=k,
                              pressure=s['p_low'][k], gradient=np.hypot(dx[k],dy[k]),
                              speed_ms=speed[k], north_ms=v[k]*f.S_LOW, east_ms=u[k]*f.S_LOW,
                              wind_from=f.vec_to_bearing_from_scalar(u[k], v[k], bg.calm_threshold),
                              reference_from=ref, ocean=ocean[k], source=q[k], ridge=loss[k],
                              flux=flux[k], local_sea_c=local[k]
                              if grid.ocean_frac[i,j]>.5 else None))
    return daily, trade


def earth(interpolate=False):
    data, cache, _ = a.p.load_verified_1b_cache()
    ref = a.p.load_reference()
    grid, _, _ = a.p.build_earth_inputs(data, cache, ref)
    points = [('equatorial', 65, 0), ('Arabian', 65, 13), ('Bengal', 89, 15),
              ('south India', 77, 12), ('central India', 78, 21), ('north India', 79, 27),
              ('Timor Sea', 127, -10), ('north Australia', 132, -14), ('interior Australia', 133, -23)]
    return diagnose('Earth', *prepare(grid, 0), points, a.p.reference_fields(ref, grid),
                    interpolate)


def slope(world, site, rows, cols):
    """Compare exposure to a higher neighbour using nearby land on the far side."""
    x, y, z = (site[k] for k in ('lon_deg','lat_deg','elevation_m'))
    dx = ((world.lon_deg-x+180)%360-180)*np.cos(np.radians(y))
    dy = world.lat_deg-y
    dist = np.hypot(dx,dy)
    peaks = np.flatnonzero((dist <= 2.05) & (world.elevation_m >= z+1000))
    if not len(peaks):
        return None
    p = peaks[np.argmax(world.elevation_m[peaks])]
    across = np.hypot(dx-2*dx[p], dy-2*dy[p])
    far = (across<=1) & world.is_land & (world.elevation_m < world.elevation_m[p]-500)
    if not far.any():
        return None
    local = world.annual_rainfall_mm[(dist<=1) & world.is_land].mean()
    opposite = world.annual_rainfall_mm[far].mean()
    contrast = (local-opposite)/(local+opposite+1e-9)
    u, v = (np.array([r['total_low_'+c] for r in rows]) for c in 'uv')
    alignment = (u*dx[p]+v*dy[p])/(np.maximum(.08, np.hypot(u,v))*dist[p])
    factor = 1+.12*alignment*contrast
    raw = cols['raw']
    candidate = raw*factor
    cols.update(preference_factor=factor, preference_raw=candidate,
                flow_conflict=(alignment*contrast<0) & (raw>0))
    return dict(near_mm=local, far_mm=opposite, peak=world.tile_ids[p],
                conflicts=cols['flow_conflict'].sum(), wet=(raw>0).sum(),
                upwind_share=raw[alignment>0].sum()/max(raw.sum(),1e-12),
                candidate_share=candidate[alignment>0].sum()/max(candidate.sum(),1e-12),
                changed_wet_hours=np.count_nonzero((candidate>0)!=(raw>0)))
