# SPDX-License-Identifier: GPL-3.0-or-later
"""Tile-scale terrain terms on the RimWorld tile graph. See docs/atmosphere/1t3-mountain-edges.md."""
import numpy as np

LADDER = {
    "none": (),
    "coast": ("coast",),
    "speed": ("coast", "rough", "exposure"),
    "steering": ("coast", "windward", "lee"),
    "slope_wind": ("coast", "slope", "slope_season"),
    "surface": ("coast", "rough", "exposure", "windward", "lee", "slope", "slope_season"),
    "aloft": ("coast", "rough", "exposure", "windward", "lee", "slope", "slope_season",
              "aloft_crest", "aloft_high"),
}


def unit(lat, lon):
    y, x = np.radians(lat), np.radians(lon)
    return np.c_[np.cos(y) * np.cos(x), np.cos(y) * np.sin(x), np.sin(y)]


def neighbours(points, reach_deg=0.40):
    """Adjacent tiles as an (n, 6) index array, -1 where a pentagon has five."""
    size = np.radians(reach_deg)
    cell = np.floor((points + 1) / size).astype(np.int64)
    base = int(cell.max()) + 3
    key = ((cell[:, 0] + 1) * base + cell[:, 1] + 1) * base + cell[:, 2] + 1
    order = key.argsort()
    ranked = key[order]
    limit = np.cos(size)
    pairs = []
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            for dz in (-1, 0, 1):
                want = key + (dx * base + dy) * base + dz
                lo, hi = np.searchsorted(ranked, want), np.searchsorted(ranked, want, "right")
                for k in range(int((hi - lo).max())):
                    i = np.where(lo + k < hi)[0]
                    j = order[lo[i] + k]
                    near = (i != j) & ((points[i] * points[j]).sum(1) > limit)
                    pairs.append(np.c_[i[near], j[near]])
    pairs = np.concatenate(pairs)
    # Tiles shrink near the twelve pentagons, so judge distance against the nearest tile.
    gap = np.linalg.norm(points[pairs[:, 0]] - points[pairs[:, 1]], axis=1)
    nearest = np.full(len(points), np.inf)
    np.minimum.at(nearest, pairs[:, 0], gap)
    pairs = pairs[gap < 1.42 * nearest[pairs[:, 0]]]
    pairs = pairs[np.lexsort((pairs[:, 1], pairs[:, 0]))]
    count = np.bincount(pairs[:, 0], minlength=len(points))
    # Exported coordinates of the four tiles at the poles are irregular. They are outside every sample.
    code = pairs[:, 0] * len(points) + pairs[:, 1]
    mirror = np.isin(pairs[:, 1] * len(points) + pairs[:, 0], code)
    inner = np.abs(points[:, 2]) < np.sin(np.radians(85))
    if ((count[inner] == 5).sum() + (count[inner] == 6).sum() != inner.sum() or (count == 5).sum() != 12
            or not mirror[inner[pairs[:, 0]]].all()):
        raise ValueError(f"Not a RimWorld tile graph: {np.unique(count, return_counts=True)}")
    out = np.full((len(points), 6), -1)
    slot = np.arange(len(pairs)) - np.repeat(np.cumsum(count) - count, count)
    out[pairs[:, 0], slot] = pairs[:, 1]
    return out


def spread(value, near):
    """Mean over a tile and its neighbours."""
    good = near >= 0
    return (value + np.where(good, value[near], 0).sum(1)) / (1 + good.sum(1))


def gradient(value, near, points, lat, lon):
    """Least-squares slope from adjacent tiles, per degree east and north."""
    y, x = np.radians(lat), np.radians(lon)
    east = np.c_[-np.sin(x), np.cos(x), np.zeros_like(x)]
    north = np.c_[-np.sin(y) * np.cos(x), -np.sin(y) * np.sin(x), np.cos(y)]
    good = near >= 0
    a = np.degrees(np.einsum("ijk,ik->ij", points[near], east)) * good
    b = np.degrees(np.einsum("ijk,ik->ij", points[near], north)) * good
    dz = (value[near] - value[:, None]) * good
    aa, bb, ab = (a * a).sum(1), (b * b).sum(1), (a * b).sum(1)
    az, bz = (a * dz).sum(1), (b * dz).sum(1)
    det = aa * bb - ab * ab
    return (bb * az - ab * bz) / det, (aa * bz - ab * az) / det


class Broad:
    """2.5 degree cell means and their bilinear return to tiles, as the model samples them."""

    def __init__(self, lat, lon, step=2.5):
        self.shape = (round(180 / step), round(360 / step))
        i = np.clip(np.floor((lat + 90) / step).astype(int), 0, self.shape[0] - 1)
        j = np.floor(((lon + 180) % 360) / step).astype(int) % self.shape[1]
        self.flat = i * self.shape[1] + j
        self.count = np.bincount(self.flat, minlength=np.prod(self.shape))
        y = np.clip((lat + 90) / step - .5, 0, self.shape[0] - 1)
        x = ((lon + 180) / step - .5) % self.shape[1]
        self.i0 = np.minimum(np.floor(y).astype(int), self.shape[0] - 2)
        self.j0 = np.floor(x).astype(int) % self.shape[1]
        self.ty, self.tx = y - self.i0, x - np.floor(x)

    def cells(self, value):
        total = np.bincount(self.flat, value, minlength=np.prod(self.shape))
        return np.divide(total, self.count, out=np.zeros(total.shape), where=self.count > 0).reshape(self.shape)

    def sample(self, field):
        j1 = (self.j0 + 1) % self.shape[1]
        a = field[self.i0, self.j0] * (1 - self.tx) + field[self.i0, j1] * self.tx
        b = field[self.i0 + 1, self.j0] * (1 - self.tx) + field[self.i0 + 1, j1] * self.tx
        return a * (1 - self.ty) + b * self.ty

    def __call__(self, value):
        return self.sample(self.cells(value))


def geometry(lat, lon, land, elevation, near, points, broad):
    z = np.where(land, np.maximum(elevation, 0), 0.)
    near_mean = spread(z, near)
    smooth = spread(spread(near_mean, near), near)
    gx, gy = gradient(smooth, near, points, lat, lon)
    g = np.hypot(gx, gy)
    d = near_mean - broad(near_mean)
    s = np.sqrt(np.maximum(spread(z * z, near) - near_mean**2, 0))
    return dict(land=land.astype(float), z=z, nx=gx / np.maximum(g, 1e-9), ny=gy / np.maximum(g, 1e-9),
                slope=g, w=g / (g + 500), x=d / (np.abs(d) + 500), r=s / (s + 300))


def terms(geo, broad, u, v, winter, names, aloft=None):
    """Return (tiles, 2, terms). Each term is reduced to its detail inside the broad cell."""
    q = u * geo["nx"] + v * geo["ny"]
    w, nx, ny = geo["w"], geo["nx"], geo["ny"]
    out = []
    for name in names:
        if name == "coast":
            a = geo["land"]; f = a * u, a * v
        elif name == "rough":
            a = -geo["r"]; f = a * u, a * v
        elif name == "exposure":
            a = geo["x"]; f = a * u, a * v
        elif name in ("windward", "lee"):
            a = -w * (np.maximum(q, 0) if name == "windward" else np.minimum(q, 0)); f = a * nx, a * ny
        elif name in ("slope", "slope_season"):
            a = -w * (1 if name == "slope" else winter); f = a * nx, a * ny
        elif name in ("aloft_crest", "aloft_high"):
            a = np.maximum(geo["x"], 0) if name == "aloft_crest" else np.minimum(geo["z"] / 3000, 1)
            f = a * (aloft[0] - u), a * (aloft[1] - v)
        else:
            raise ValueError(name)
        out.append([c - broad(c) for c in f])
    return np.array(out).transpose(2, 1, 0) if out else np.zeros((len(u), 2, 0))
