# SPDX-License-Identifier: GPL-3.0-or-later
"""Score two independent windows with the frozen taper and trace tropical winds."""
import numpy as np

from ...run_1c import interpolate, season_mean
from .exposure import OUT, ROOT, SOURCE, YEAR, p95, read
from .taper import METRICS, save, trial

DEST = OUT / "validation"


def validate():
    if (DEST / "fixed.csv").read_bytes() != (OUT / "bands/27-60.csv").read_bytes():
        raise ValueError("Track export changed")
    coast = {r["city"] for r in read(OUT / "ocean/terrain.csv") if float(r["ocean"]) >= .05}
    refs = {r["city"]: r for r in read(SOURCE / "cities_summary.csv")}
    results, summary = [], []
    for city, ref in refs.items():
        tile = ref["tile"]
        times = np.loadtxt(DEST / f"{tile}.csv", delimiter=",", skiprows=1, usecols=0)
        np.testing.assert_array_equal(times, np.arange(60*YEAR, 80*YEAR))
        for arm, local, storm in trial(tile, DEST, validate=True):
            for start in (60, 70):
                ix = (times >= start*YEAR) & (times < (start+10)*YEAR)
                x, w = local[ix], storm[ix]
                results.append(dict(start=start, city=city, arm=arm, reference=float(ref["p95_ms"]),
                                    p95_ms=p95(x), mean_ms=x.mean(), at_least_5_pct=100*np.mean(x>=5),
                                    below_3_pct=100*np.mean(x<3), h5=sum(w>=5), h12=sum(w>=12),
                                    gale=sum(w>=17.5), peak_ms=max(w)))
    for start in (60, 70):
        for group in ("coastal", "check", "all"):
            for arm in ("baseline", "250-1000-100%"):
                rows = [r for r in results if r["arm"] == arm and r["start"] == start and
                        (group == "all" or group == refs[r["city"]]["split"] or
                         (group == "coastal" and r["city"] in coast))]
                if len(rows) != {"coastal": 16, "check": 7, "all": 18}[group]:
                    raise ValueError(group)
                errors = {k: np.mean([abs(r[k]-float(refs[r["city"]][k])) for r in rows]) for k in METRICS}
                counts = {k: sum(r[k] for r in rows) for k in ("h5", "h12", "gale")}
                summary.append(dict(start=start, group=group, arm=arm, **errors, **counts))
            before, after = summary[-2:]
            delta = after["p95_ms"] - before["p95_ms"]
            print(start, group, "pass" if delta < 0 or (group == "check" and delta == 0) else "miss")
    save("sites.csv", results, DEST)
    save("errors.csv", summary, DEST)


def trace():
    data = np.genfromtxt(DEST / "trace.csv", names=True, delimiter=",", dtype=None, encoding="utf8")
    prior = np.genfromtxt(OUT / "taper/north.csv", names=True, delimiter=",")
    ref = np.load(ROOT.parent / "1c/era5_monthly.npz")
    results = []
    for day, season, months in ((5,"MAM",(2,3,4)), (20,"JJA",(5,6,7)),
                                (35,"SON",(8,9,10)), (50,"DJF",(11,0,1))):
        cells = prior[prior["day"] == day]
        lat, lon, land = cells["lat"], cells["lon"], cells["land"]
        def field(key, y=lat, x=lon):
            return interpolate(season_mean(ref[key], ref["month_days"], months),
                               ref["lat"], ref["lon"], y, x)
        # Match AtmosphereGrid.Slope on the interpolated 2.5-degree grid.
        dx = (field("msl", lat, lon+2.5)-field("msl", lat, lon-2.5))/(5*np.cos(np.radians(lat)))
        dy = (field("msl", lat+2.5)-field("msl", lat-2.5))/5
        truth = np.array([dx, dy, field("u10"), field("v10")])
        fields = {"ERA5": truth}
        for stage in ("belts", "thermal", "monsoon", "timing", "level", "drag", "transport"):
            subset = data[(data["day"] == day) & (data["stage"] == stage)]
            for key in ("lat", "lon", "land"):
                np.testing.assert_array_equal(cells[key], subset[key])
            fields[stage] = np.array([subset[k] for k in ("dx","dy","u","v")])
        np.testing.assert_array_equal(fields["transport"][2:], [cells["u"], cells["v"]])
        for zone, ix in (("all", land>=0), ("land", land>=.8), ("mixed", (land>.2)&(land<.8)),
                         ("water", land<=.2), ("Darwin area", (abs(lon-130.903)<2.5)&(abs(lat+12.479)<2.5))):
            def avg(x):
                return np.average(x[ix], weights=np.cos(np.radians(lat[ix])))
            for stage, values in fields.items():
                px, py, u, v = map(avg, values)
                ex, ey, eu, ev = values-truth
                results.append(dict(season=season, zone=zone, cells=sum(ix), stage=stage,
                                    east_slope=px, north_slope=py, east_ms=u, north_ms=v,
                                    gradient_error=avg(np.hypot(ex,ey)), wind_error_ms=avg(np.hypot(eu,ev))))
    save("pressure.csv", results, DEST)


if __name__ == "__main__":
    validate()
    trace()
