# SPDX-License-Identifier: GPL-3.0-or-later
"""Isolated corrections to the steering target. Never mutate frozen winds."""
from collections import defaultdict
from math import acos, cos, degrees, floor, hypot, radians, sin, sqrt, tau

import numpy as np

from . import systems_2a as systems
from .tracks_3a2 import DAY, HOUR, Winds, a


def intervals(ocean):
    """Circular runs of water along a belt, including oceans across the seam."""
    n = len(ocean)
    if ocean.all():
        yield 0, n
    else:
        for i in np.flatnonzero(ocean & ~np.roll(ocean, 1)):
            width = 1
            while ocean[(i+width) % n]:
                width += 1
            yield i, width


class Highs(Winds):
    def __init__(self, grid, seed):
        self.step = grid.config.grid_deg
        self.x0, self.y0 = grid.lon_centers[0], grid.lat_centers[0]
        self.phase = (seed % 10007)/10007
        belt = grid.belt_lat_grid
        lon = grid.lon_centers
        self.flow = np.zeros((4, 4, *belt.shape))
        for i, shift in enumerate((0, 4, 0, -4)):
            for sign in (-1, 1):
                target = sign*28+shift
                rows = np.argmin(abs(belt-target), axis=0)
                wet = grid.ocean_frac[rows, np.arange(len(lon))] > .5
                dy = (belt-target)/10
                for first, length in intervals(wet):
                    width = length*self.step
                    if width < 20:
                        continue
                    centre = lon[first]+(width-self.step)/2
                    for offset, channel, factor in ((0, 0, 1), (4, 2, .65), (-4, 2, -.35)):
                        dx = ((lon-centre-offset+180) % 360-180)/(width/4)
                        speed = sign*3*factor*np.exp((1-dx*dx-dy*dy)/2)
                        self.flow[i, channel] += speed*dy
                        self.flow[i, channel+1] -= speed*dx

    def at(self, x, y, tick, wobble, season=None):
        # Earth observations use their seasonal snapshot for the base and perturbation.
        u, v, du, dv = self(x, y, tick if season is None else a.e.DAYS[season]*DAY)
        f = sin(tau*(tick/(11*DAY)+self.phase)) if wobble else 0
        return u+du*f, v+dv*f


class Moving:
    """Hourly 2A core gradients, excluding frontal troughs and attached fronts."""
    def __init__(self, grid, seed):
        self.bg = systems.BackgroundAtmosphere(seed, grid)
        self.by_hour = defaultdict(list)
        tracks = systems.generate_systems(self.bg, -337, 3*1440+337,
                                          systems.TRANSPORT_MODES["blend_bounded"], front_variety=True)
        for t in tracks:
            for h, point, amp in zip(t.hours, t.xyz, t.amp):
                self.by_hour[int(h)].append((*map(float, point), t.radius_deg,
                                             cos(radians(t.radius_deg)), t.peak_dp_hpa*amp))

    def hourly(self, x, y, h):
        sl, cl = sin(radians(x)), cos(radians(x))
        f, c = sin(radians(y)), cos(radians(y))
        gx = gy = 0.
        for px, py, pz, radius, cutoff, pressure in self.by_hour.get(h, ()):
            xy = px*cl+py*sl
            dot = xy*c+pz*f
            if dot <= cutoff or dot >= 1:
                continue
            r = degrees(acos(dot))/radius
            # Project 2A's centre-to-site tangent onto the site's east and north.
            grad = pressure*(-12*r*(1-r)**2)/radius
            k = -dot*grad/sqrt(1-dot*dot)
            gx += k*(py*cl-px*sl)
            gy += k*(pz*c-xy*f)
        if gx == gy == 0:
            return (0.,)*4

        def layer(stack, scale):
            drag = self.bg._interp_scalar(stack, h, x, y)
            gain = scale*self.bg.grid.config.wind_scale/(f*f+drag*drag)
            return gain*(-drag*gx-f*gy), gain*(f*gx-drag*gy)
        return (*layer(self.bg._r_low, .75*a.r.SCALES["lower"]),
                *layer(self.bg._r_upp, .35*a.r.SCALES["upper"]))

    def at(self, x, y, tick):
        h = tick/HOUR
        i = floor(h)
        first, last = self.hourly(x, y, i), self.hourly(x, y, i+1)
        return tuple(u+(v-u)*(h-i) for u, v in zip(first, last))


def correction(kind, highs, moving):
    def delta(flow, x, y, tick, w):
        u, v, a_u, a_v = flow
        if kind == "scaled":
            return w*(1/1.36-1)*a_u, w*(1/1.36-1)*a_v
        if kind == "shear":
            dw = w/(1+hypot(a_u-u, a_v-v)/20)-w
            return dw*(a_u-u), dw*(a_v-v)
        if kind == "moving":
            l, m, p, q = moving.at(x, y, tick)
            return l+w*(p-l), m+w*(q-m)
        if kind in ("highs", "wobble"):
            return highs.at(x, y, tick, kind == "wobble")
        raise ValueError(kind)
    return None if kind == "base" else delta
