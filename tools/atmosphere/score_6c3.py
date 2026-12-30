# SPDX-License-Identifier: GPL-3.0-or-later
"""Score 6C-3 wind rules against the limits registered in docs/atmosphere/6c3-recalibration.md.

python -m tools.atmosphere.score_6c3 calibration NAME...   summary of each arm
python -m tools.atmosphere.score_6c3 calibration NAME full  adds cities, terrain and layers
python -m tools.atmosphere.score_6c3 verify                 control and saved 6C-2 case against their records
"""
import csv
import json
import sys
from concurrent.futures import ProcessPoolExecutor
from contextlib import redirect_stdout
from io import StringIO
from pathlib import Path
import numpy as np
from .report_6c2 import angle, spells

ROOT = Path(".local/atmosphere")
OUT = ROOT / "6c3"
GROUPS = ["mountain edge", "hill edge", "open", "coast", "mountainous"]


def cities(split):
    """Rows of one split only. The other cities are never read."""
    with (ROOT / "6c1/cities_summary.csv").open() as f:
        return {r["tile"]: r["city"] for r in csv.DictReader(f) if r["split"] == split}


def load(arm, split):
    names = cities(split)
    keys = [line.split(",") for line in (OUT / f"{arm}-{split}.txt").read_text().split("\n") if line]
    data = np.fromfile(OUT / f"{arm}-{split}.bin").reshape(len(keys), 14400, 8)
    result = {}
    for (seed, tile, passes), x in zip(keys, data):
        result.setdefault(names[tile], []).append((x, np.array(passes.split(), int)))
    return result


def runs(mask):
    edges = np.diff(np.r_[0, mask.astype(int), 0])
    return np.flatnonzero(edges < 0) - np.flatnonzero(edges > 0)


def measures(s):
    return np.array([s.mean(), 100 * (s < 3).mean(), 100 * (s >= 5).mean(), np.percentile(s, 95), spells(s < 3), spells(s >= 5),
                     np.median(abs(s[24:] - s[:-24])), np.percentile(s, 99), s.max()])


def vectors(speed, bearing, season):
    z = np.where(np.isfinite(bearing), speed * np.exp(1j * np.radians(np.nan_to_num(bearing))), 0)
    return np.array([z[season == k].mean() for k in range(4)])


def reference(split):
    names = set(cities(split).values())
    records = json.loads((ROOT / "6c1/cities_era5.json").read_text())
    out = {}
    for n in names:
        h = records[n]["hourly"]
        month = np.array(h["time"], dtype="datetime64[M]").astype(int) % 12
        s = np.array(h["wind_speed_10m"], float)
        out[n] = measures(s), vectors(s, np.array(h["wind_direction_10m"], float), ((month - 2) % 12) // 3)
    return out


def terrain(arm):
    lookup = {int(float(r.split(",")[0])): [float(x) for x in r.split(",")[1:]] for r in (OUT / f"{arm}-terrain.csv").read_text().split()}
    groups = {}
    with (ROOT / "6c2/sample.csv").open() as f:
        for r in csv.DictReader(f):
            groups.setdefault(r["group"], []).append([*lookup[int(r["tile"])], float(r["era"])])
    return {g: np.array(groups[g]) for g in GROUPS}


def score(arm, split, ref, column=3):
    """Per city: measures averaged over seeds, bearing errors and rain."""
    season = ((np.arange(14400) / 24 + 2.5) % 60 // 15).astype(int)
    rows = {}
    for name, series in load(arm, split).items():
        m = np.nanmean([measures(x[:, column]) for x, _ in series], 0)
        mv = np.mean([vectors(x[:, 3], x[:, 4], season) for x, _ in series], 0)
        rv = ref[name][1]
        use = abs(rv) >= 1
        rain = np.concatenate([x[:, 5] for x, _ in series])
        cover = np.mean([x[:, 7].mean() for x, _ in series])
        change = np.concatenate([runs(abs(x[:, 1] - x[:, 0]) >= 1) for x, _ in series])
        rows[name] = dict(m=m, angle=angle(mv, rv)[use], wet=100 * (rain >= .1).mean(), dry=np.median(runs(rain < .1)),
                          longest=np.percentile(runs(rain < .1), 95), passes=np.mean([p for _, p in series]),
                          empty=100 * np.mean([p == 0 for _, p in series]), run=np.median(change) if len(change) else np.nan, cover=cover, annual=rain.sum() / 30)
    return rows


LIMITS = "bias .3 | mean .6 | calm% 10 | >=5% 8 | P95 1.5 | calm h 3 | strong h 3 | day change >=.6 | angle 35"


def summary(arm, split, ref):
    line = []
    final_missing = None
    final_m = None
    for column in (3, 2):
        rows = {n: r for n, r in score(arm, split, ref, column).items() if n != "Casey Station"}
        d = np.array([r["m"] - ref[n][0] for n, r in rows.items()])
        m = np.array([r["m"] for r in rows.values()])
        missing = [n for n, r in rows.items() if np.isnan(r["m"][5]) and not np.isnan(ref[n][0][5])]
        if column == 3:
            final_missing = missing
            final_m = m
        line.append([d[:, 0].mean(), *abs(d[:, :4]).mean(0), *np.nanmedian(abs(d[:, 4:6]), 0), m[:, 6].mean(),
                     np.median(np.concatenate([r["angle"] for r in rows.values()]))])
    print(f"{arm:12} final    ", *(f"{v:6.2f}" for v in line[0]), "| missing strong spells", final_missing or "none")
    print(f"{'':12} ordinary ", *(f"{v:6.2f}" for v in line[1][:-1]))
    if split == "calibration":
        t = terrain(arm)
        print(f"{'':12} terrain bias ", *(f"{g} {(a[:, 2] - a[:, 3]).mean():+.2f}," for g, a in t.items()))
    extra = [np.mean([r[k] for r in rows.values()]) for k in ("wet", "dry", "longest", "passes", "empty", "cover", "annual")]
    print(f"{'':12} wet h % {extra[0]:.1f}, dry spell {extra[1]:.1f} h, P95 {extra[2]:.0f} h, passages/yr {extra[3]:.1f}, empty yrs {extra[4]:.0f}%, "
          f"cover {extra[5]:.2f}, mm {extra[6]:.0f}, P99 {final_m[:, 7].mean():.1f}, max {final_m[:, 8].max():.1f}")


def full(arm, split, ref):
    print("city | mean | calm % | >=5 % | P95 | calm h | strong h | day change | P99 | max | angle   (model / ERA5)")
    for n, r in score(arm, split, ref).items():
        print(f"{n} |", " | ".join(f"{a:.2f} / {b:.2f}" for a, b in zip(r["m"], ref[n][0])), "|", np.round(r["angle"], 0),
              f"| wet {r['wet']:.1f} passes {r['passes']:.1f} empty {r['empty']:.0f}")
    if split != "calibration":
        return
    for g, a in terrain(arm).items():
        print(f"{g:14} regional {a[:, 0].mean():.2f} ordinary {a[:, 1].mean():.2f} final {a[:, 2].mean():.2f} ERA5 {a[:, 3].mean():.2f}")
    if (OUT / f"{arm}-layers.bin").exists():
        layers(arm)


def layers(arm):
    """Compared with the ERA5 rows of 6c2/layers/results.txt, using the same method."""
    from .layers_6c2 import describe, points, seasonal
    pts = points()
    z = np.fromfile(OUT / f"{arm}-layers.bin").reshape(len(pts), -1, 3, 2)
    z = (z[..., 0] + 1j * z[..., 1]).transpose(2, 1, 0)
    dev = z - seasonal(z, 240)
    s, y, glob = describe(z, dev), abs(pts[:, 1]), np.arange(len(pts)) >= 11
    for g, mask in {"cities": ~glob, "globe": glob, "0-20": glob & (y < 20), "20-35": glob & (y >= 20) & (y < 35),
                    "35-60": glob & (y >= 35) & (y < 60), "60-75": glob & (y >= 60)}.items():
        p = (abs(dev[0][:, mask]) ** 2).mean(0)
        keep = [round(float(((dev[0][q:, mask] * dev[0][:-q, mask].conj()).real.mean(0) / p).mean()), 2) for q in (1, 2, 4, 8)]
        print(f"{g:7}", *(f"{k} {s[k][:, mask].mean(1).round(2)}" for k in ("speed", "departure", "median", "quiet")), "same place 6-48 h", keep)


def report(job):
    """One arm as text, so that arms can be scored side by side and still print in order."""
    arm, split, ref, everything = job
    text = StringIO()
    with redirect_stdout(text):
        summary(arm, split, ref)
        if everything:
            full(arm, split, ref)
    return text.getvalue()


def verify():
    old = np.loadtxt(ROOT / "6c2/cities.csv", delimiter=",", skiprows=1)
    names = {v: k for k, v in cities("calibration").items()}
    data = load("control", "calibration")
    for n, series in data.items():
        a = old[old[:, 0] == int(names[n])]
        np.testing.assert_allclose(series[0][0][:, 1], a[:, 5], rtol=0, atol=1e-10)
        np.testing.assert_allclose(series[0][0][:, 3], a[:, 8], rtol=0, atol=1e-5)
    a = np.loadtxt(ROOT / "6c2/terrain.csv", delimiter=",", skiprows=1)
    b = np.loadtxt(OUT / "control-terrain.csv", delimiter=",")
    np.testing.assert_allclose(b[:, [0, 1, 3]], a[:, [0, 1, 3]], rtol=0, atol=1e-5)
    x = [s[0] for v in load("slow2", "calibration").values() for s in v]
    print("Control matches 158,400 regional and final hours and 320 terrain means.")
    print("Twice the systems, slower. Saved 2.37 m/s, 0.22 m/s, 15.8 h. Now",
          np.round([np.mean([s[:, 2].mean() for s in x]), np.mean([np.median(abs(s[24:, 2] - s[:-24, 2])) for s in x]),
                    np.mean([np.median(runs(abs(s[:, 1] - s[:, 0]) >= 1)) for s in x])], 2))


if __name__ == "__main__":
    if sys.argv[1] == "verify":
        verify()
    else:
        split = sys.argv[1]
        ref = reference(split)
        arms = [a for a in sys.argv[2:] if a != "full"]
        print("limits:", LIMITS)
        with ProcessPoolExecutor(5) as pool:
            print(*pool.map(report, [(arm, split, ref, "full" in sys.argv) for arm in arms]), sep="", end="")
