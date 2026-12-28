# SPDX-License-Identifier: GPL-3.0-or-later
"""Does real wind drop behind mountains, judged by surface or 850 hPa direction? Made after scoring. Selects nothing."""
import numpy as np

from . import run_4b as R
from .local_4b import Option

d = R.load()
r, g, ground = d["region"], d["groups"], d["ground"]
o = Option("closest", .62, .6, 0.)
speed = d["truth"]["speed"].mean(1)
ratio = speed / np.maximum(r["speed"], .1)
steady = np.hypot(r["u"], r["v"]) / np.maximum(r["speed"], .1)
levels = np.load(".local/atmosphere/1t3/levels.npz")
aloft = np.array([[R.p.interpolate(levels[f"{c}850"][k], levels["lat"], levels["lon"], d["lat"], d["lon"]) for k in range(4)] for c in "uv"])
turn = R.angle((r["u"], r["v"]), aloft, .3, 1)
edge = g["edge"] & d["inland"]
print("inland mountain-edge tiles", edge.sum(), "| surface and 850 hPa direction differ by", round(float(np.nanmedian(turn[:, edge & (d["height"] < 1200)])), 1), "deg, middle case below 1,200 m")


def look(name, u, v, where):
    size = np.maximum(np.hypot(u, v), 1e-9)
    e, n = u / size, v / size
    behind = np.array([ground.barrier(-e[k], -n[k]) for k in range(4)])
    ahead = np.array([ground.barrier(e[k], n[k]) for k in range(4)])
    factor = np.array([np.hypot(*ground.terrain(e[k], n[k], o)) for k in range(4)])
    ok = where & (size > .5)
    lee, wind = ok & (behind > .3) & (ahead < .15), ok & (ahead > .3) & (behind < .15)
    none = ok & (ahead < .15) & (behind < .15)
    f = lambda m: f"{ratio[m].mean():.2f} (rule {factor[m].mean():.2f}, n {m.sum()}, {len(np.unique((np.nonzero(m)[0], d['lat'][np.nonzero(m)[1]] // 5, d['lon'][np.nonzero(m)[1]] // 5), axis=1).T)} areas)"
    print(f"  {name:8s} mountain behind {f(lee)} | ahead {f(wind)} | neither {f(none)} | corr {np.corrcoef(factor[ok], ratio[ok])[0, 1]:.2f}")
    # The same tile in seasons when it lies on either side, so ground and roughness cancel.
    both = lee.any(0) & wind.any(0)
    mean = lambda m: np.where(m, ratio, 0).sum(0)[both] / m.sum(0)[both]
    gap = mean(lee) - mean(wind)
    if both.sum() > 20:
        _, area = np.unique(d["lat"][both] // 5 * 1000 + d["lon"][both] // 5, return_inverse=True)
        total, count = np.bincount(area, gap), np.bincount(area)
        pick = np.random.default_rng(13).multinomial(len(count), np.full(len(count), 1 / len(count)), 2000)
        low, high = np.percentile(pick @ total / (pick @ count), (2.5, 97.5))
        rule = np.where(lee, factor, 0).sum(0)[both] / lee.sum(0)[both] - np.where(wind, factor, 0).sum(0)[both] / wind.sum(0)[both]
        print(f"           same tile, behind minus ahead {gap.mean():+.3f} [{low:+.3f}, {high:+.3f}] rule {rule.mean():+.2f}, tiles {both.sum()}, areas {len(count)}")


for least in (0., .5, .7):
    for label, m in (("all heights", edge), ("below 1,200 m", edge & (d["height"] < 1200))):
        where = m & (steady >= least)
        print(f"steadiness at least {least}, {label}")
        look("surface", r["u"], r["v"], where)
        if label != "all heights":
            look("850 hPa", *aloft, where)
