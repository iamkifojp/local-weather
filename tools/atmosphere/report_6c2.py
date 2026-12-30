# SPDX-License-Identifier: GPL-3.0-or-later
"""Summarise the unchanged C# replay. Keep check-city model scores sealed."""
import csv
import json
from pathlib import Path
import numpy as np

from .earth_6c1 import ROOT, CITIES_DIR, EARTH_NPZ, SEASONS, _interp_periodic
from .sample_6c2 import OUT


def table(title, headings, rows):
    print(f"\n### {title}\n")
    print("| " + headings + " |")
    print("|" + "---|" * (1 + headings.count("|")))
    for row in rows:
        print("| " + " | ".join(f"{x:.2f}" if isinstance(x, float) else str(x) for x in row) + " |")


def terrain():
    data = np.loadtxt(OUT / "terrain.csv", delimiter=",", skiprows=1)
    lookup = {int(t): x for t, *x in data}
    groups = {}
    with (OUT / "sample.csv").open() as f:
        for r in csv.DictReader(f):
            groups.setdefault(r["group"], []).append([*lookup[int(r["tile"])], float(r["era"])])
    table("Terrain sample", "Group | Regional | Terrain | Final | ERA5 | Bias | SE of paired differences",
          [(key, *a.mean(0), (a[:, 2]-a[:, 3]).mean(), (a[:, 2]-a[:, 3]).std(ddof=1)/np.sqrt(len(a)))
           for key, a in ((k, np.array(g)) for k, g in groups.items())])


def angle(model, ref):
    return np.where(abs(model) < .5, 180., abs(np.angle(model * ref.conjugate(), deg=True)))


def global_map():
    fields = np.fromfile(OUT / "grid.bin", "<f8").reshape(4, 3, 72, 144)
    era = np.load(".local/atmosphere/4b/hourly.npz")
    lon, lat = np.meshgrid(np.arange(-178.75, 180, 2.5), np.arange(-88.75, 90, 2.5))
    earth = np.load(EARTH_NPZ)
    ij = (np.clip(((earth["lat_deg"]+90)/2.5).astype(int), 0, 71)*144
          + ((earth["lon_deg"]+180)/2.5).astype(int)%144)
    count = np.bincount(ij, minlength=lat.size)
    dry = np.bincount(ij, weights=earth["is_land"], minlength=lat.size)
    land = (dry >= .5 * count).reshape(lat.shape)
    populated = (count > 0).reshape(lat.shape)
    ocean = np.bincount(ij, weights=earth["is_ocean"], minlength=lat.size)
    water = populated & (ocean > .5 * count).reshape(lat.shape)
    weights = np.cos(np.radians(lat))
    ref = era["u"].mean(1) + 1j * era["v"].mean(1)
    rows = []
    for season, (u, v, change), r in zip(SEASONS, fields, ref):
        obs = (_interp_periodic(r.real, era["lat"], era["lon"], lat, lon)
               + 1j * _interp_periodic(r.imag, era["lat"], era["lon"], lat, lon))
        m = u + 1j*v
        moving = abs(obs) >= 1
        def avg(a, mask):
            return np.average(a[mask], weights=weights[mask])
        errors = [avg(angle(m, obs), moving & mask) for mask in (True, land, water)]
        arabian = (lon >= 55) & (lon <= 72) & (lat >= 8) & (lat <= 22) & water
        bengal = (lon >= 80) & (lon <= 95) & (lat >= 8) & (lat <= 22) & water
        rows.append([season, *errors, avg(abs(m), populated), avg(abs(obs), populated),
                     avg(abs(change), water), avg(u, arabian), avg(obs.real, arabian),
                     avg(u, bengal), avg(obs.real, bengal)])
    table("Seasonal surface vectors", "Season | Error ° | Land ° | Ocean ° | Model | ERA5 | Mean abs sea adjustment °C | Arabian east | ERA5 east | Bengal east | ERA5 east", rows)


def spells(mask):
    edges = np.diff(np.r_[0, mask.astype(int), 0])
    lengths = np.flatnonzero(edges < 0) - np.flatnonzero(edges > 0)
    return np.median(lengths) if len(lengths) >= 30 else np.nan


def metrics(speed, bearing, season):
    z = np.where(np.isfinite(bearing), speed * np.exp(1j*np.radians(bearing)), 0)
    vectors = np.array([z[season == k].mean() for k in range(4)])
    residual = np.sqrt(np.mean(abs(z - vectors[season])**2))
    return np.array([speed.mean(), 100*(speed < 3).mean(), 100*(speed >= 5).mean(),
                     np.percentile(speed, 95), spells(speed < 3), spells(speed >= 5),
                     abs(vectors).mean(), residual]), vectors


def cities(wind):
    data = np.loadtxt(OUT / "cities.csv", delimiter=",", skiprows=1)
    parts, scores, diffs, angles, pairs, changes = [], [], [], [], [], []
    with (ROOT / "cities_summary.csv").open() as f:
        calibration = [r for r in csv.DictReader(f) if r["split"] == "calibration"]
    for r in calibration:
        name = r["city"]
        x = data[data[:, 0] == int(r["tile"])]
        h = wind[name]["hourly"]
        month = np.array(h["time"], dtype="datetime64[M]").astype(int) % 12
        ref, rv = metrics(np.array(h["wind_speed_10m"]), np.array(h["wind_direction_10m"]), ((month-2)%12)//3)
        model, mv = metrics(x[:, 8], x[:, 9], ((x[:, 1]/24+2.5)%60//15).astype(int))
        use = abs(rv) >= 1
        errors = angle(mv, rv)[use]
        angles.extend(errors)
        diffs.append(model-ref)
        pairs.append((model, ref))
        changes.append(x[:, 4]-x[:, 3])
        # Magnitude response of a passing gradient at local drag vs ocean drag at the same latitude.
        sin = np.sin(np.radians(float(r["tile_lat"])))
        ratio = np.hypot(sin, .13)/np.hypot(sin, x[0, 2])
        parts.append([name, ratio, *x[:, 3:9].mean(0), ref[0], x[:, 10].min(),
                      (x[:, 4]-x[:, 3]).max()])
        scores.append([name, *(f"{a:.2f} / {b:.2f}".replace("nan", "–") for a,b in zip(model,ref)),
                       np.median(errors) if len(errors) else "–"])
    parts.append(["Mean", *np.mean([row[1:] for row in parts], axis=0)])
    table("Wind components", "City | Drag ratio | Steady | With lows | With highs too | Terrain | Breeze | Final | ERA5 | Min low hPa | Max low gain", parts)
    table("Model / ERA5", "City | Mean | Calm % | Strong % | P95 | Calm h | Strong h | Seasonal vector | Residual RMS | Median error °", scores)
    a = np.array(diffs)
    print(f"\nMean absolute errors for mean, calm, strong and P95 are {', '.join(f'{v:.2f}' for v in abs(a[:, :4]).mean(0))}. "
          f"Mean speed bias {a[:,0].mean():+.2f} m/s. Median direction error {np.median(angles):.1f}° across {len(angles)} city seasons. "
          f"Median absolute spell errors {np.nanmedian(abs(a[:,4])):.1f} / {np.nanmedian(abs(a[:,5])):.1f} h, "
          f"{np.isnan(a[:,5]).sum()} strong comparisons unavailable.")
    averages = np.mean(pairs, axis=0)
    print("\nEqual-city model / ERA5 averages for seasonal vector magnitude and residual RMS are "
          f"{averages[0,6]:.2f} / {averages[1,6]:.2f} and {averages[0,7]:.2f} / {averages[1,7]:.2f} m/s.")
    delta = np.concatenate(changes)
    print(f"\nLows change speed by less than 0.1 m/s in {100*np.mean(abs(delta)<.1):.1f}% of hours. "
          f"They increase speed by at least 1 m/s in {100*np.mean(delta>=1):.1f}% and "
          f"by more than 4 m/s in {100*np.mean(delta>4):.2f}%.")


def winter(wind):
    pressure = json.loads((CITIES_DIR / "cold_cyclone_pressure.json").read_text())
    wind["Halifax"] = json.loads((CITIES_DIR / "halifax_wind.json").read_text())
    snow = json.loads(Path(".local/atmosphere/4f/snow/era5_snow.json").read_text())
    wind["Sapporo"] = next(s for s in snow if (s["latitude"], s["longitude"]) == (43, 141.25))
    rows = []
    for name, rec in pressure.items():
        w = wind[name]
        for k in ("latitude", "longitude", "utc_offset_seconds"):
            if w[k] != rec[k]:
                raise ValueError((name, k, w[k], rec[k]))
        h = rec["hourly"]
        p = np.asarray(h["pressure_msl"])
        s = np.asarray(w["hourly"]["wind_speed_10m"], dtype=float)
        if (w["hourly"]["time"] != h["time"] or w["hourly_units"]["wind_speed_10m"] != "m/s"
                or not np.isfinite(s).all() or s.shape != p.shape):
            raise ValueError(name)
        month = np.array(h["time"], dtype="datetime64[M]").astype(int) % 12
        cold = (month < 3) | (month >= 9)
        candidates = np.flatnonzero(cold & (p <= 990) & (p <= np.roll(p, 1)) & (p < np.roll(p, -1)))
        events = []
        mask = np.zeros(len(p), bool)
        for i in sorted(candidates, key=lambda i: p[i]):
            if 12 <= i < len(p)-12 and all(abs(i-j) >= 48 for j in events):
                events.append(i)
                mask[i-12:i+13] = True
        peaks = [s[i-12:i+13].max() for i in events]
        controls = [s[i-12:i+13].max() for i in range(12, len(p)-12, 24)
                    if cold[i] and not mask[i-12:i+13].any()]
        rows.append([name, len(events), int((p[events] <= 980).sum()), np.median(p[events]),
                     min(p[events]), np.median(p[cold])-np.median(p[events]), s[cold].mean(), s[mask].mean(), np.median(peaks),
                     np.median(controls), np.percentile(peaks, 90), 100*(mask & cold & (s >= 5)).sum()/(cold & (s >= 5)).sum()])
    table("Cold-season passages over ten years", "City | ≤990 | ≤980 | Median hPa | Min hPa | Median deficit hPa | Oct–Mar | Event | Peak | Control peak | P90 peak | Strong hours in windows %", rows)


if __name__ == "__main__":
    terrain()
    global_map()
    records = json.loads((ROOT / "cities_era5.json").read_text())
    cities(records)
    winter(records)
