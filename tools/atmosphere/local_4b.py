# SPDX-License-Identifier: GPL-3.0-or-later
"""Local winds: the ground within three tiles changes a regional wind. See docs/atmosphere/4b-local-winds.md.

Bearings are east/north unit vectors. A place is described by its neighbours only, so the game can read one colony.
"""
from dataclasses import dataclass

import numpy as np

RELIEF_M = np.array([0., 0., 100., 250., 600., 1000.])  # by RimWorld hilliness: unset, flat, small, large, mountainous, impassable
RING = np.array([1., .7, .4])
HALF_BARRIER_M, HALF_SLOPE_M = 400., 120.
GAP_ONE, GAP_BOTH = .4, .8
CONE = .8  # cosine of the angle, about 37 degrees, beyond which ground is not in the wind's way
FADE_MS = 8.


@dataclass(frozen=True)
class Option:
    name: str
    shelter: float
    turning: float
    breeze_ms: float
    ahead: float = .3  # slowing by a mountain the wind blows into, as a share of shelter


SHELTER, TURNING, BREEZE = (.55, .62, .70), (0., .6), (2.5, 3.5, 4.5)

REVISED = Option("s0.62_t0.6_b2.5_a0.8", .62, .6, 2.5, .8)


def rings(near, tiles):
    """Every tile within three steps as (n, 36) ids and ring numbers 0-2. Id -1 fills short rows."""
    steps = [near[tiles]]
    for _ in range(2):
        last = steps[-1]
        steps.append(np.where(last[..., None] >= 0, near[last], -1).reshape(len(tiles), -1))
    ids = np.concatenate(steps, 1)
    ring = np.concatenate([np.full(s.shape[1], k) for k, s in enumerate(steps)])
    order = np.argsort(ids, axis=1, kind="stable")  # the nearest ring comes first among equals
    ids, ring = np.take_along_axis(ids, order, 1), ring[order]
    drop = (ids < 0) | (ids == tiles[:, None])
    drop[:, 1:] |= ids[:, 1:] == ids[:, :-1]
    order = np.argsort(drop, axis=1, kind="stable")[:, :36]
    drop = np.take_along_axis(drop, order, 1)
    return np.where(drop, -1, np.take_along_axis(ids, order, 1)), np.where(drop, 0, np.take_along_axis(ring, order, 1))


def bearings(points, lat, lon, tiles, ids):
    y, x = np.radians(lat[tiles]), np.radians(lon[tiles])
    east = np.c_[-np.sin(x), np.cos(x), 0 * x]
    north = np.c_[-np.sin(y) * np.cos(x), -np.sin(y) * np.sin(x), np.cos(y)]
    e = np.einsum("ijk,ik->ij", points[ids], east)
    n = np.einsum("ijk,ik->ij", points[ids], north)
    size = np.maximum(np.hypot(e, n), 1e-12)
    return e / size, n / size


class Ground:
    """What the rule needs to know of each place, from arrays of (places, neighbours)."""

    def __init__(self, height, hill, near_height, near_hill, near_water, ring, there, east, north, frozen):
        # A colony stands on its tile's ground, part of the way up its hills.
        own = np.maximum(height, 0) + .5 * RELIEF_M[hill]
        z = np.where(near_water, 0., np.maximum(near_height, 0) + RELIEF_M[near_hill])
        w = RING[ring] * there
        rise = z - own[:, None]
        self.e, self.n = east, north
        self.wall, self.weight = np.maximum(rise, 0) * w, w
        above = np.maximum(-(rise * w).sum(1) / w.sum(1), 0)
        self.exposed = above / (above + HALF_BARRIER_M)
        self.up, self.slope = self._toward(rise * w / w.sum(1)[:, None])
        self.slope = self.slope / (self.slope + HALF_SLOPE_M) * ~frozen
        self.inland, sea = self._toward(-w * near_water / w.sum(1)[:, None])
        self.coast = np.minimum(1, sea / .25)

    def _toward(self, weight):
        e, n = (weight * self.e).sum(1), (weight * self.n).sum(1)
        size = np.hypot(e, n)
        return (e / np.maximum(size, 1e-12), n / np.maximum(size, 1e-12)), size

    def barrier(self, e, n):
        """How far the skyline blocks one direction: 0 open to 1."""
        facing = np.clip(((self.e * e[:, None] + self.n * n[:, None]) - CONE) / (1 - CONE), 0, 1)
        b = (self.wall * facing).sum(1) / np.maximum((self.weight * facing).sum(1), 1e-12)
        b = b / (b + HALF_BARRIER_M)
        # A broken skyline lets most of the wind through. A full wall of mountains (0.6) is unchanged.
        return b * np.sqrt(b / .6)

    def terrain(self, u, v, o):
        """The regional wind after shelter, gaps and turning."""
        speed = np.hypot(u, v)
        e, n = u / np.maximum(speed, 1e-9), v / np.maximum(speed, 1e-9)
        behind, ahead, left, right = (self.barrier(*d) for d in ((-e, -n), (e, n), (-n, e), (n, -e)))
        gap = np.maximum(1 - 1.6 * behind, 0) * (1 - ahead) * (GAP_ONE * np.maximum(left, right) + GAP_BOTH * np.minimum(left, right))
        factor = np.maximum(1 - o.shelter * behind - o.ahead * o.shelter * ahead + gap + .5 * self.exposed, .1)
        if o.turning:
            # The part of the wind that blows into the wall ahead is bent along it.
            facing = np.maximum(self.e * e[:, None] + self.n * n[:, None], 0)
            (we, wn), _ = self._toward(self.wall * facing)
            into = o.turning * ahead * np.maximum(e * we + n * wn, 0)
            e, n = e - into * we, n - into * wn
            size = np.maximum(np.hypot(e, n), 1e-9)
            e, n = e / size, n / size
        return speed * factor * e, speed * factor * n

    def breeze(self, speed, hour, noon_sun, cover, warmer, o):
        """Slope wind and sea breeze. Hour is local solar time, warmer is afternoon land minus sea in degrees C."""
        beat = np.cos(2 * np.pi * (hour - 15) / 24)
        day = np.maximum(beat, 0) * np.clip(noon_sun / .8, 0, 1)
        night = np.maximum(-beat, 0)
        size = o.breeze_ms * (1 - .8 * cover) * np.clip(1 - speed / FADE_MS, 0, 1)
        slope = size * self.slope * (day - .7 * night)
        sea = .9 * size * self.coast * (day * np.clip(warmer / 6, 0, 1) - .4 * night)
        return (slope * self.up[0] + sea * self.inland[0], slope * self.up[1] + sea * self.inland[1])


def noon_sun(lat, day):
    tilt = np.radians(23.4) * np.cos(2 * np.pi * (day - 20) / 60)
    return np.maximum(np.cos(np.radians(lat) - tilt), 0)
