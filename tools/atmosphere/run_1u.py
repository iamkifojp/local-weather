# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1U runner. See docs/atmosphere/1u-upper-wind.md.

``--check`` tests the plumbing without scoring a candidate. No flag scores Earth and the development worlds.
``--confirm NAME`` measures one chosen candidate on the reserved family, once.
"""
from __future__ import annotations

from concurrent.futures import ProcessPoolExecutor
import json
from pathlib import Path
import sys

import numpy as np

from . import run_1e as e, run_1p as r1p, upper_1u as up
from .run_1c import score as region_score

p, c, r5, t, six = e.p, e.c, e.r5, e.t, e.six
OUT = Path(".local/atmosphere/1u")
SCALES = json.loads((e.OUT / "results.json").read_text())["scales"]
DEV = tuple(map(Path, p.DEV_WORLDS))
JET_BAND, RATIO_LIMIT = (22.0, 42.0), 0.6
LATS = (10, 15, 20, 30, 45, 60)


def corrected(grid):
    base = e.ladder(grid)[0]
    states = {n: {k: up.apply(grid, base[e.FROZEN][k], o) for k in e.DAYS} for n, o in up.OPTIONS.items()}
    for n in states:
        for k in e.DAYS:
            a, b = e.arrays(base[e.FROZEN][k]), e.arrays(states[n][k])
            if any(not np.array_equal(a[q], b[q]) for q in a if not q.startswith("upper")):
                raise ValueError(f"{n} changed something other than the 250 hPa wind")
    return states, base


def zonal(label, source, lat, u):
    """Winter-hemisphere jet and tropical limit from zonal-mean eastward wind, m/s."""
    rows = []
    for k, season in zip(e.DAYS, e.SEASON):
        z = u[k].mean(axis=1)
        # Largest eastward wind that air rising at the equator could carry, without friction.
        limit = up.SPIN_MS * np.sin(np.radians(lat)) ** 2 / np.cos(np.radians(lat))
        band = (np.abs(lat) >= 10) & (np.abs(lat) <= 30)
        row = dict(world=label, model=source, season=season, over_limit=float((z - limit)[band].max()))
        if k in (20, 50):
            sign = -1 if k == 20 else 1
            i = np.argmax(np.where(sign * lat > 0, z, -np.inf))
            at = {y: float(np.interp(sign * y, lat, z)) for y in LATS}
            row.update(jet_lat=float(abs(lat[i])), jet_ms=float(z[i]), ratio_15_30=at[15] / at[30],
                       **{f"at_{y}": a for y, a in at.items()})
        rows.append(row)
    return rows


def world(path):
    label = path.stem.removeprefix("full-local-weather-")
    grid = e.load_world(path)[1]
    states, base = corrected(grid)
    rows, health = [], []
    for n, s in {e.ORIGINAL: base[e.ORIGINAL], **states}.items():
        rows += zonal(label, n, grid.lat_centers, {k: s[k].upper.u * SCALES["upper"] for k in e.DAYS})
        health += [dict(world=label, model=n, season=q, max_ms=float(s[k].upper.speed.max() * SCALES["upper"]), **p.health(grid, s[k]))
                   for k, q in zip(e.DAYS, e.SEASON)]
    sets = {n: (lambda k, h, n=n: tuple(getattr(states[n][k].upper, q) * SCALES[h] for q in "uv")) for n in states}
    return rows, health, (label, grid, sets)


def earth():
    data, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid = p.build_earth_inputs(data, cache, ref)[0]
    states, base = corrected(grid)
    states = {e.ORIGINAL: base[e.ORIGINAL], **states}
    obs = p.reference_fields(ref, grid)
    lat = grid.lat_centers
    lon, lat2 = np.meshgrid(grid.lon_centers, lat)
    area, sea = np.cos(np.radians(lat2)), grid.land_frac <= .5
    get = lambda n, h: (np.array([[obs[k][q + e.WIND_CODE[h]] for q in "uv"] for k in e.DAYS]) if n == "ERA5" else
                        np.array([[getattr(getattr(states[n][k], h), q) * SCALES[h] for q in "uv"] for k in e.DAYS]))
    truth = get("ERA5", "upper")
    masks = {"world": np.ones_like(sea), "tropics 30": np.abs(lat2) <= 30, "midlatitude 30-60": (np.abs(lat2) > 30) & (np.abs(lat2) <= 60),
             "polar": np.abs(lat2) > 60, **six._ranking_masks(lat2, lon, sea, ~sea), **six._region_masks(lat2, lon, sea, ~sea)}
    west_pacific = sea & p.region_mask(lat2, lon, (110, 160, 5, 25))
    regions, bands, blend, trades = [], zonal("Earth", "ERA5", lat, {k: obs[k]["u250"] for k in e.DAYS}), [], {}
    for n in states:
        wind = get(n, "upper")
        for name, m in masks.items():
            for season, ks in [("all", range(4)), *((s, [i]) for i, s in enumerate(e.SEASON))]:
                if (np.hypot(*np.moveaxis(truth[list(ks)][:, :, m], 1, 0)) >= 1).any():
                    regions.append(dict(model=n, region=name, season=season, **r5.score(wind, truth, m, area, ks)))
        mine = zonal("Earth", n, lat, {k: wind[i, 0] for i, k in enumerate(e.DAYS)})
        for i, row in enumerate(mine):
            d = wind[i] - truth[i]
            row["zonal_rmse"] = float(np.sqrt(np.average(d[0].mean(axis=1) ** 2, weights=np.cos(np.radians(lat)))))
            row["vector_rmse"] = float(np.sqrt(np.average((d**2).sum(axis=0), weights=area)))
        bands += mine
        for i in (1, 2):
            both = lambda w, l: .5 * (w[i] + l[i])
            a, b = both(wind, get(n, "lower")), both(truth, get("ERA5", "lower"))
            z = r5.score(a[None], b[None], west_pacific, area, [0])
            blend.append(dict(model=n, season=e.SEASON[i], within45=z["within45"], opposed=z["opposed"],
                              mean_u=float(np.average(a[0][west_pacific], weights=area[west_pacific])),
                              era5_u=float(np.average(b[0][west_pacific], weights=area[west_pacific]))))
        # 1P's own trade-wind gate at 250 hPa, same regions, calm rules and label.
        f = p.Frame(grid)
        trades[n] = sum(region_score(states[n][k].upper.u, states[n][k].upper.v, obs[k]["u250"], obs[k]["v250"],
                                     p.region_mask(f.lat2, f.lon2, p.ALL_REGIONS[r]), f.area, r1p.HEIGHTS["upper"][1],
                                     e.CFG.calm_threshold)["label"] == "opposes" for r in r1p.TRADE_REGIONS for k in e.DAYS)
    health = [dict(world="Earth", model=n, season=q, max_ms=float(s[k].upper.speed.max() * SCALES["upper"]), **p.health(grid, s[k]))
              for n, s in states.items() for k, q in zip(e.DAYS, e.SEASON)]
    sets = {"ERA5": lambda k, h: tuple(obs[k][q + "250"] for q in "uv"),
            **{n: (lambda k, h, n=n: tuple(getattr(states[n][k].upper, q) * SCALES[h] for q in "uv")) for n in up.OPTIONS}}
    return regions, bands, blend, trades, health, ("Earth", grid, sets)


def marks(name, regions, bands, blend, trades, health):
    """The registered pass marks. ``regions`` is None for worlds without observed winds."""
    mine = [r for r in bands if r["model"] == name]
    winter = [r for r in mine if "jet_lat" in r]
    out = dict(
        finite_no_seams=not any(r["model"] == name and any(r[k] for k in ("nonfinite", "seams", "wrap_wind", "wrap_pressure")) for r in health),
        jet_latitude=all(JET_BAND[0] <= r["jet_lat"] <= JET_BAND[1] for r in winter),
        tropical_share=all(r["ratio_15_30"] <= RATIO_LIMIT for r in winter),
        spin_limit=all(r["over_limit"] <= 0 for r in mine))
    if regions is not None:
        hit = lambda n, area: next(r["within45"] for r in regions if (r["model"], r["region"], r["season"]) == (n, area, "all"))
        rmse = lambda n: np.mean([r["vector_rmse"] for r in bands if r["world"] == "Earth" and r["model"] == n])
        wp = [r for r in blend if r["model"] == name]
        out.update(earth_world=hit(name, "world") >= hit("frozen", "world"),
                   earth_midlatitude=hit(name, "midlatitude 30-60") >= hit("frozen", "midlatitude 30-60") - .01,
                   earth_tropics=hit(name, "tropics 30") > hit("frozen", "tropics 30"),
                   earth_strength=bool(rmse(name) < rmse("frozen")),
                   earth_trades=trades[name] <= 3,
                   nw_pacific_steering=all(r["within45"] >= .5 and r["opposed"] <= .25 for r in wp))
    return out


def draw(item, folder):
    label, grid, sets = item
    folder.mkdir(parents=True, exist_ok=True)
    panels = []
    for k, season in zip(e.DAYS, e.SEASON):
        for name, wind in sets.items():
            u, v = wind(k, "upper")
            panels.append(e._render_panel(np.hypot(u, v), grid.land_frac, 0, 50, e.CMAP_SPEED, f"{name} | {season}", "m/s", u=u, v=v,
                                          calm_threshold=e.CFG.calm_threshold * SCALES["upper"], arrow_ref_speed=25, arrow_color=(250, 250, 252)))
    e._compose_grid(panels, len(sets), f"1U | {label} | 250 hPa", "Seasons are northern. Speeds use the common Earth scale.",
                    folder / f"{label}_upper.png")


def save(folder, tables, result):
    folder.mkdir(parents=True, exist_ok=True)
    for name, rows in tables.items():
        keys = list(dict.fromkeys(k for r in rows for k in r))
        e._write_csv(folder / f"{name}.csv", [{k: r.get(k) for k in keys} for r in rows])
    p1 = [Path(__file__), Path(up.__file__), e.OUT / "results.json"]
    t.write_json(folder / "results.json", result)
    t.write_json(folder / "manifest.json", {str(x.name if x.parent != folder else x.relative_to(folder)): p.compute_sha256(x)
                                             for x in (*p1, *sorted(folder.glob("*.csv")))})


def check():
    """Synthetic behaviour plus frozen parity. Prints no candidate score."""
    grid = e.load_world(DEV[0])[1]
    states, base = corrected(grid)
    for k in e.DAYS:
        assert e.max_diff(states["frozen"][k], base[e.FROZEN][k]) == 0
        for n in ("F", "FZ", "FL"):
            assert np.isfinite(states[n][k].upper.u).all() and e.max_diff(states[n][k], base[e.FROZEN][k]) > 0
            assert e.max_diff(states[n][k], up.apply(grid, base[e.FROZEN][k], up.OPTIONS[n])) == 0
        far = np.abs(grid.lat_centers) >= 50
        for n in ("F", "FZ", "FL"):
            assert np.allclose(states[n][k].upper.u[far], base[e.FROZEN][k].upper.u[far], atol=1e-12)
    # A warm band centred on 10 N must be found there at every longitude, and mirrored worlds must mirror.
    lat = grid.lat_centers
    warm = np.repeat((25 - ((lat - 10) / 12) ** 2)[:, None], grid.land_frac.shape[1], axis=1)
    for local in (False, True):
        n, s = up.warmest_latitude(grid, warm, local), up.warmest_latitude(grid, warm[::-1], local)
        assert np.ptp(n) < 1e-9 and 6 < n[0] < 14 and np.allclose(n, -s)
    print("check passed: only the 250 hPa wind changes, frozen arm exact, poleward of 50 degrees unchanged")


def main():
    with ProcessPoolExecutor(4) as pool:
        first, others = pool.submit(_earth_job), list(pool.map(_world_job, [(x, "maps") for x in DEV]))
        regions, bands, blend, trades, health = first.result()
    for a, b in others:
        bands, health = bands + a, health + b
    verdicts = {n: marks(n, regions, bands, blend, trades, health) for n in up.OPTIONS}
    save(OUT, dict(regions=regions, bands=bands, blend=blend, health=health), dict(marks=verdicts, trades=trades, scales=SCALES))
    show(verdicts, bands, trades)
    for r in blend:
        print("NW Pacific blend", *_fmt(r))
    for r in regions:
        if r["season"] == "all":
            print(*_fmt({k: r[k] for k in ("model", "region", "within45", "opposed", "speed")}))


def _earth_job():
    *rows, item = earth()
    draw(item, OUT / "maps")
    return rows


def _world_job(args):
    path, folder = args
    rows, health, item = world(path)
    draw(item, OUT / folder)
    return rows, health


def _fmt(row):
    return [f"{v:.2f}" if isinstance(v, float) else v for v in row.values() if v is not None]


def show(verdicts, bands, trades=None):
    for n, m in verdicts.items():
        print(n, f"{sum(m.values())}/{len(m)}", "misses:", [k for k, v in m.items() if not v], trades and trades[n])
    for r in bands:
        if "jet_lat" in r:
            print(*_fmt(r))


def confirm(name):
    folder = OUT / "reserved"
    if (folder / "results.json").exists():
        raise SystemExit("The reserved family has already been measured")
    with ProcessPoolExecutor(4) as pool:
        done = list(pool.map(_world_job, [(x, "reserved/maps") for x in e.RESERVED]))
    bands, health = [r for a, _ in done for r in a], [r for _, b in done for r in b]
    verdicts = {f"{w}": marks(name, None, [r for r in bands if r["world"] == w], None, None, [r for r in health if r["world"] == w])
                for w in dict.fromkeys(r["world"] for r in bands)}
    save(folder, dict(bands=bands, health=health), dict(candidate=name, marks=verdicts))
    show(verdicts, [r for r in bands if r["model"] in (name, "frozen")])


if __name__ == "__main__":
    if "--check" in sys.argv:
        check()
    elif "--confirm" in sys.argv:
        confirm(sys.argv[sys.argv.index("--confirm") + 1])
    else:
        main()
