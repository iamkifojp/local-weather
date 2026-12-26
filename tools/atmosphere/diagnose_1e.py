# SPDX-License-Identifier: GPL-3.0-or-later
"""Read-only follow-up to 1E: where the reserved miss sits, and Earth winds that later phases will use."""
from __future__ import annotations

from concurrent.futures import ProcessPoolExecutor
import json
from pathlib import Path

import numpy as np

from . import run_1e as e

p, t, c, r5 = e.p, e.t, e.c, e.r5
OUT = Path(".local/atmosphere/1e-diagnosis")
CASES = {"parity-beta": (e.RESERVED[0], 50), "parity-beta-earth40": (e.RESERVED[2], 50), "11-dev": (Path(p.DEV_WORLDS[0]), 20)}
BASINS = {"NW Pacific": (110, 160, 5, 25, (20, 35)), "NE Pacific": (-130, -95, 8, 22, (20, 35)),
          "N Atlantic": (-75, -25, 8, 25, (20, 35)), "N Indian": (55, 95, 5, 20, (5, 35)),
          "SW Indian": (45, 90, -22, -8, (50, 5)), "Australia / SW Pacific": (110, 180, -22, -8, (50, 5))}


def miss():
    rows = []
    for label, (path, day) in CASES.items():
        world, grid, _ = e.load_world(path)
        states = e.ladder(grid)[0]
        lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
        area = np.cos(np.radians(lat))
        target = p.vec_to_bearing_from(*p.planetsmith_prevailing_wind(lon, lat, world.storm_track_north, world.storm_track_south), .1)
        coast = t.r5b.monsoon_coast(grid, states["P3_belts"][day], p.annual_mean(grid), day)
        away = (grid.land_frac < .1) & ~coast & (np.abs(lat) >= 5) & (np.abs(lat) <= 75)
        s = 1 if day == 20 else -1
        y = s * lat
        for name, (lo, hi) in {"all": (-75, 75), "winter side 5-30": (-30, -5), "winter side 30-60": (-60, -30),
                               "winter side 60-75": (-75, -60), "summer side 5-30": (5, 30),
                               "summer side 30-60": (30, 60), "summer side 60-75": (60, 75)}.items():
            m = away & (y >= lo) & (y < hi)
            if not m.any():
                continue
            row = dict(world=label, day=day, band=name, cells=int(m.sum()), share=float(area[m].sum() / area[away].sum()))
            for arm in (e.ORIGINAL, "P3_belts", "U2_broad", e.FROZEN):
                w = states[arm][day].lower
                q = m & (w.speed >= p.CFG.calm_threshold)
                err = p.angular_diff_deg(w.source_bearing_deg, target)
                row[arm + "_err"] = c.weighted_median(err[q], area[q])
                row[arm + "_over90"] = float(area[q & (err > 90)].sum() / area[q].sum())
                row[arm + "_speed"] = float(np.average(w.speed[m], weights=area[m]))
                row[arm + "_calm"] = float(area[m & ~q].sum() / area[m].sum())
            rows.append(row)
    return rows


def earth(scales):
    world, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, _, _ = p.build_earth_inputs(world, cache, ref)
    st = e.ladder(grid)[0]
    obs = p.reference_fields(ref, grid)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area, sea = np.cos(np.radians(lat)), grid.land_frac <= .5

    def field(source, h):
        if source == "ERA5":
            return np.array([[obs[k][q + e.WIND_CODE[h]] for q in "uv"] for k in e.DAYS])
        return np.array([[getattr(getattr(st[source][k], h), q) * scales[h] for q in "uv"] for k in e.DAYS])

    basins, trades = [], []
    for name, (a, b, lo, hi, days) in BASINS.items():
        m = sea & p.region_mask(lat, lon, (a, b, lo, hi))
        for day in days:
            k = e.DAYS.index(day)
            for h in ("lower", "upper", "mean of both"):
                get = lambda s: (field(s, h) if h != "mean of both" else .5 * (field(s, "lower") + field(s, "upper")))[k]
                truth = get("ERA5")
                for arm in st:
                    w = get(arm)
                    z = r5.score(w[None], truth[None], m, area, [0])
                    uv = lambda f: [float(np.average(f[i][m], weights=area[m])) for i in (0, 1)]
                    basins.append(dict(basin=name, season=e.SEASON[k], height=h, model=arm, within45=z["within45"], opposed=z["opposed"],
                                       mean_u=uv(w)[0], mean_v=uv(w)[1], era5_u=uv(truth)[0], era5_v=uv(truth)[1]))
    for h in e.HEIGHTS:
        for lo, hi in ((-60, -40), (-20, -5), (5, 20), (40, 60)):
            m = sea & (lat >= lo) & (lat < hi)
            for k, season in enumerate(e.SEASON):
                sp = {s: np.hypot(*field(s, h)[k])[m] for s in ("ERA5", e.ORIGINAL, e.FROZEN)}
                trades.append(dict(height=h, band=f"{lo} to {hi}", season=season,
                                   **{f"{s}_mean": float(np.average(v, weights=area[m])) for s, v in sp.items()},
                                   **{f"{s}_p95": float(np.percentile(v, 95)) for s, v in sp.items()}))
    return basins, trades


def largest_step(i):
    """Largest one-day wind change per height, and whether it builds evenly over 20 parts of that day."""
    scales = json.loads((e.OUT / "results.json").read_text())["scales"]
    _, grid, _ = e.load_world(e.RESERVED[i])
    _, anomalies, annual, _ = e.ladder(grid)
    rows = []
    wind = lambda x: {h: np.array([getattr(getattr(st, h), q) for q in "uv"]) for st in [e.any_day(grid, anomalies, annual, x)]
                      for h in e.HEIGHTS}
    year = [wind(float(x)) for x in range(60)]
    for h in e.HEIGHTS:
        steps = [np.hypot(*(year[(x + 1) % 60][h] - year[x][h])) for x in range(60)]
        day = int(np.argmax([x.max() for x in steps]))
        cell = np.unravel_index(steps[day].argmax(), steps[day].shape)
        fine = [wind(day + j / 20)[h] for j in range(21)]
        part = [float(np.hypot(*(b - a))[cell]) for a, b in zip(fine, fine[1:])]
        rows.append(dict(world=e.RESERVED[i].stem, height=h, day=day, largest_ms=float(steps[day].max() * scales[h]),
                         largest_twentieth=max(part) / float(steps[day][cell])))
    return rows


def jet_row(label, source, lat, u):
    """Latitude and strength of the strongest zonal-mean 250 hPa westerly in the winter hemisphere."""
    out = []
    for k, season, sign in ((20, "JJA", -1), (50, "DJF", 1)):
        z = u[k].mean(axis=1)
        side = np.flatnonzero(sign * lat > 0)
        i = side[z[side].argmax()]
        at = lambda y: float(np.interp(y, (sign * lat[side])[::sign], z[side][::sign]))
        out.append(dict(world=label, source=source, season=season, jet_lat=float(lat[i]), jet_ms=float(z[i]),
                        at_15_ms=at(15), at_35_ms=at(35)))
    return out


def jets(path):
    """One generated world, original and frozen."""
    scale = json.loads((e.OUT / "results.json").read_text())["scales"]["upper"]
    _, grid, _ = e.load_world(path)
    st = e.ladder(grid)[0]
    return [r for arm in (e.ORIGINAL, e.FROZEN) for r in jet_row(
        path.stem.removeprefix("full-local-weather-"), arm, grid.lat_centers, {k: st[arm][k].upper.u * scale for k in (20, 50)})]


def edges_and_earth_jet():
    """Direction on the 1T-3 playable mountain-edge tiles, scored as 1T-4 did, plus Earth's own jet rows."""
    from . import run_1t3 as one, run_1t4 as four
    data = one.load()
    grid, scales = data["grid"], data["scales"]
    st = e.ladder(grid)[0]
    lat, area = data["lat"], np.cos(np.radians(data["lat"]))
    rows = []
    for group in ("mountain edge", "mountainous"):
        tiles = data["groups"][group] & data["study"]
        for band, m in (("all", tiles), ("within 30 degrees", tiles & (np.abs(lat) <= 30)), ("beyond 30 degrees", tiles & (np.abs(lat) > 30))):
            for arm in st:
                wind = four.wind_from_states(data["broad"], scales["surface"], st[arm])
                err = four.dir_matrix(wind, data["season"])[:, m]
                w, ok = np.broadcast_to(area[m], err.shape), np.isfinite(err)
                rows.append(dict(group=group, band=band, model=arm, tiles=int(m.sum()), median=c.weighted_median(err[ok], w[ok]),
                                 within45=float(w[ok & (err <= 45)].sum() / w[ok].sum()),
                                 over90=float(w[ok & (err > 90)].sum() / w[ok].sum()), scored=float(ok.mean())))
    obs = p.reference_fields(p.load_reference(), grid)
    jet = jet_row("Earth", "ERA5", grid.lat_centers, {k: obs[k]["u250"] for k in (20, 50)})
    for arm in (e.ORIGINAL, e.FROZEN):
        jet += jet_row("Earth", arm, grid.lat_centers, {k: st[arm][k].upper.u * scales["upper"] for k in (20, 50)})
    return rows, jet


def main():
    scales = json.loads((e.OUT / "results.json").read_text())["scales"]
    OUT.mkdir(parents=True, exist_ok=True)
    rows = miss()
    basins, trades = earth(scales)
    with ProcessPoolExecutor(6) as pool:
        edge = pool.submit(edges_and_earth_jet)
        generated = [r for x in pool.map(jets, [*map(Path, p.DEV_WORLDS), *e.RESERVED]) for r in x]
        edges, jet = edge.result()
        jet += generated
        steps = [r for rows_ in pool.map(largest_step, range(len(e.RESERVED))) for r in rows_]
    for name, data in (("daily_steps", steps), ("mountain_edges", edges), ("jets", jet), ("miss", rows), ("storm_basins", basins), ("ocean_speeds", trades)):
        e._write_csv(OUT / f"{name}.csv", data)
    for r in edges + jet:
        print(*(f"{v:.2f}" if isinstance(v, float) else v for v in r.values()))
    # The follow-up and cost files were written after the 1E manifest, so record their hashes here.
    files = [e.OUT / "cost.json", e.OUT / "manifest.json", *sorted(OUT.glob("*.csv"))]
    code = [Path(__file__), Path(__file__).with_name("cost_1e.py")]
    t.write_json(OUT / "manifest.json", {str(x.name): p.compute_sha256(x) for x in (*files, *code)})


if __name__ == "__main__":
    main()
