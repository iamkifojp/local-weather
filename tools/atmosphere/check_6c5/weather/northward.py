# SPDX-License-Identifier: GPL-3.0-or-later
"""Check 95% belts and northward-only cuts, with the single-cell veto on all 72 coastal cells."""
import numpy as np

from ...run_1c import interpolate, season_mean
from .exposure import OUT, ROOT
from .taper import save, smooth
from .tropics import COASTS, DEST as PRIOR, darwin, fields, select

DEST = OUT / "northward"
BELTS = ("baseline", "belt95", "belt80")
NORTH = ("beltnorth95", "beltnorth90", "beltnorth80", "north90", "north80", "strong25", "strong50")


def coast():
    """Assert the locks cell by cell and list every coastal change, with a monthly report."""
    data = np.genfromtxt(DEST / "fields.csv", names=True, delimiter=",", dtype=None, encoding="utf8")
    prior = np.genfromtxt(PRIOR / "fields.csv", names=True, delimiter=",", dtype=None, encoding="utf8")
    for arm in ("baseline", "belt80"):
        np.testing.assert_array_equal(data[data["arm"] == arm], prior[prior["arm"] == arm])
    ref = np.load(ROOT.parent / "1c/era5_monthly.npz")
    wind = {(a, d): data[(data["arm"] == a) & (data["day"] == d)] for a in BELTS+NORTH for d in (5, 20, 35, 50)}
    base = wind["baseline", 5]
    mixed = (base["land"]>.2)&(base["land"]<.8)
    if sum(mixed) != 72:
        raise ValueError(f"{sum(mixed)} coastal cells")
    lat, lon = base["lat"][mixed], base["lon"][mixed]
    for arm in NORTH:
        for d in (5, 20, 35, 50):
            np.testing.assert_array_equal(wind[arm, d]["u"], wind["baseline", d]["u"])
            if np.any(wind[arm, d]["v"] > wind["baseline", d]["v"]+1e-4):
                raise ValueError(f"{arm} adds northward flow")

    def error(arm, months, day):
        """Monthly calls use the model's cosine interpolation between seasonal fields and the trial ramps."""
        weight = [np.array(ref["month_days"])[m] for m in months]
        u, v = [interpolate(np.average([ref[k][m] for m in months], axis=0, weights=weight),
                            ref["lat"], ref["lon"], lat, lon) for k in ("u10", "v10")]
        start = min(int((day-5)//15), 2)
        f = .5-.5*np.cos(np.pi*((day-5)/15-start))
        a, b = 5+15*start, 20+15*start
        fade = smooth((day-12.5)/7.5)*(1-smooth((day-35)/7.5))
        out = []
        for k in ("u", "v"):
            old = (1-f)*wind["baseline", a][k][mixed]+f*wind["baseline", b][k][mixed]
            new = (1-f)*wind[arm, a][k][mixed]+f*wind[arm, b][k][mixed]
            out.append(old+fade*(new-old))
        return np.hypot(out[0]-u, out[1]-v), u, v

    cells, monthly = [], []
    for season, months, day in (("JJA", (5,6,7), 20), ("SON", (8,9,10), 35)):
        old, u, v = error("baseline", months, day)
        b = wind["baseline", day][mixed]
        for arm in (BELTS+NORTH)[1:]:
            loss = error(arm, months, day)[0]-old
            a = wind[arm, day][mixed]
            for j in np.flatnonzero(loss > 1e-9):
                cells.append(dict(season=season, arm=arm, lat=lat[j], lon=lon[j], loss=loss[j], ref_east=u[j],
                                  base_east=b["u"][j], trial_east=a["u"][j], ref_north=v[j],
                                  base_north=b["v"][j], trial_north=a["v"][j]))
    for m in range(5, 11):
        day = 15+5*(m-5)
        old = error("baseline", (m,), day)[0]
        for arm in (BELTS+NORTH)[1:]:
            loss = error(arm, (m,), day)[0]-old
            monthly.append(dict(month=m+1, arm=arm, delta_ms=np.average(loss, weights=np.cos(np.radians(lat))),
                                max_loss=max(loss), over025=sum(loss>.25), worse=sum(loss>1e-9),
                                worst_lat=lat[np.argmax(loss)], worst_lon=lon[np.argmax(loss)]))
    # Report only. The veto applies to the coastal cells.
    wide = []
    every = np.ones(len(base), dtype=bool)
    zones = {"all": every, "coast": mixed, "land": base["land"]>=.8, "water": base["land"]<=.2}
    for season, months, day in (("JJA", (5,6,7), 20), ("SON", (8,9,10), 35)):
        u, v = [interpolate(season_mean(ref[k], ref["month_days"], months), ref["lat"], ref["lon"],
                            base["lat"], base["lon"]) for k in ("u10", "v10")]
        gap = {a: np.hypot(wind[a, day]["u"]-u, wind[a, day]["v"]-v) for a in BELTS+NORTH}
        for arm in (BELTS+NORTH)[1:]:
            loss = gap[arm]-gap["baseline"]
            for zone, ix in zones.items():
                j = np.argmax(np.where(ix, loss, -np.inf))
                wide.append(dict(season=season, arm=arm, zone=zone, cells=sum(ix),
                                 delta_ms=np.average(loss[ix], weights=np.cos(np.radians(base["lat"][ix]))),
                                 worse=sum(ix & (loss>1e-9)), over025=sum(ix & (loss>.25)), max_loss=loss[j],
                                 worst_lat=base["lat"][j], worst_lon=base["lon"][j]))
    save("wide.csv", wide, DEST / "scores")
    save("cells.csv", cells, DEST / "scores")
    save("monthly.csv", monthly, DEST / "scores")


def main():
    (DEST / "scores").mkdir(exist_ok=True)
    arms = BELTS+NORTH
    coast()
    select(darwin(DEST, arms), fields(DEST, arms), DEST, arms, veto=COASTS)


if __name__ == "__main__":
    main()
