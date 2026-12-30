# SPDX-License-Identifier: GPL-3.0-or-later
"""Quantify hour-by-hour effects of existing systems. No change to model parameters."""
import csv
import json
import numpy as np

from .earth_6c1 import ROOT, CITIES_DIR
from .sample_6c2 import OUT


def pct(mask):
    return 100 * np.mean(mask)


def runs(mask):
    edges = np.diff(np.r_[0, mask.astype(int), 0])
    return np.flatnonzero(edges < 0) - np.flatnonzero(edges > 0)


def main():
    with (ROOT / "cities_summary.csv").open() as f:
        cal = {int(r["tile"]): r["city"] for r in csv.DictReader(f) if r["split"] == "calibration"}
    trace = np.loadtxt(OUT / "passages.csv", delimiter=",", skiprows=1)
    saved = np.loadtxt(OUT / "cities.csv", delimiter=",", skiprows=1)
    replay = np.concatenate([saved[saved[:, 0] == tile] for tile in cal])
    if not np.array_equal(trace[:, :2], replay[:, :2]):
        raise ValueError("Trace must follow calibration CSV order and replay hours")
    print("Maximum absolute speed discrepancy, steady and regional",
          np.max(abs(trace[:, 9:11] - replay[:, [3, 5]]), axis=0))
    _, _, r, cores, _, core, front, gross, net, steady, regional, pressure = trace.T
    delta = regional - steady
    active = net >= .1
    print("Core coverage %, inside half %, multiple cores %", pct(r < 1), pct(r < .5), pct(cores >= 2))
    print("Mean m/s, core, front, gross, net, absolute speed change, signed speed change",
          *[round(x.mean(), 4) for x in (core, front, gross, net, abs(delta), delta)])
    print("Distance in radii | hours % | median effect m/s | effect >=0.1 % within band | share of total magnitude %")
    for lo, hi in zip([0, .5, .75, 1, 1.5, 2], [.5, .75, 1, 1.5, 2, np.inf]):
        m = (r >= lo) & (r < hi)
        print(lo, hi, pct(m), np.median(net[m]), pct(active[m]), 100*net[m].sum()/net.sum())
    for cutoff in [.01, .1, .5, 1, 2, 4]:
        print("m/s, net vector %, change in speed %, increases %, decreases %", cutoff,
              pct(net >= cutoff), pct(abs(delta) >= cutoff), pct(delta >= cutoff), pct(delta <= -cutoff))
    print("Outside cores but active %, inside cores but inactive %", pct((r >= 1) & active), pct((r < 1) & ~active))
    print("Median active m/s, absolute speed change, net gain", np.median(net[active]),
          abs(delta[active]).mean(), delta[active].mean())
    print("Mean signed gains and losses per hour", np.maximum(0, delta).mean(), np.minimum(0, delta).mean())
    print("Fraction of active hours outside cores", pct(r[active] >= 1))
    print("Regional speed >=5 with and without systems", pct(regional >= 5), pct(steady >= 5))
    print("Regional speed <3 with and without systems", pct(regional < 3), pct(steady < 3))
    print("Active share after analytically replacing local drag with 0.13 for passing gradients only")
    lat = np.load(ROOT / "earth_era5.npz")["lat_deg"][trace[:, 0].astype(int)]
    sin = np.sin(np.radians(lat))
    print(pct(net * np.hypot(sin, replay[:, 2]) / np.hypot(sin, .13) >= .1))
    print("City | reach % | net >=0.1 % | >=1 % | median active h | median quiet h | quiet p90 h | gain m/s")
    for tile, name in cal.items():
        m = trace[:, 0] == tile
        quiet = runs(~active[m])
        print(name, *(round(x, 3) for x in (pct(r[m]<1), pct(active[m]), pct(net[m]>=1),
              np.median(runs(active[m])), np.median(quiet), np.percentile(quiet, 90), delta[m].mean())))
    wind = json.loads((ROOT / "cities_era5.json").read_text())
    changes = []
    print("Median absolute 24h change, steady, regional, final, ERA5")
    for tile, name in cal.items():
        m = trace[:, 0] == tile
        obs = np.asarray(wind[name]["hourly"]["wind_speed_10m"])
        values = [np.median(abs(s[24:] - s[:-24])) for s in
                  (steady[m], regional[m], replay[m, 8], obs)]
        print(name, *values)
        changes.append(values)
    print("Mean of city medians", np.mean(changes, axis=0))
    observations = json.loads((CITIES_DIR / "cold_cyclone_pressure.json").read_text())
    for tile, name in cal.items():
        if name not in observations:
            continue
        obs = np.asarray(observations[name]["hourly"]["pressure_msl"])
        model = pressure[trace[:, 0] == tile]
        for label, p in [("passing only", model), ("ERA5 MSL", obs)]:
            change = abs(p[12:] - p[:-12])
            print(name, label, "12h median, mean absolute pressure change, % >=2 hPa",
                  np.median(change), change.mean(), pct(change >= 2))


if __name__ == "__main__":
    main()
