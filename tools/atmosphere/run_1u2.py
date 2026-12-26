# SPDX-License-Identifier: GPL-3.0-or-later
"""One registered 1U-2 round on Earth and development worlds only."""
import json
from pathlib import Path

import numpy as np

from . import run_1u as r, steering_1u2 as trial
from .diagnose_1e import BASINS

e, p = r.e, r.p
OUT = Path(".local/atmosphere/1u2")
EQUATOR = ("Equatorial Pacific", "Equatorial Atlantic")
AUSTRALIA = "Australia / SW Pacific"


def wind(state, layer):
    field = getattr(state, layer)
    return np.array([field.u, field.v]) * r.SCALES[layer]


def evaluate(label, grid, tables):
    base = e.frozen(grid)
    states = {n: {} for n in trial.OPTIONS}
    panels = []
    for k, season in zip(e.DAYS, e.SEASON):
        control = r.up.apply(grid, base[k], r.up.OPTIONS["FZ"])
        original = e.arrays(base[k])
        for n in trial.OPTIONS:
            state = trial.apply(grid, control, n)
            states[n][k] = state
            for key, value in e.arrays(state).items():
                if not key.startswith("upper") and not np.array_equal(value, original[key]):
                    raise ValueError((label, n, season, key))
            delta = wind(state, "upper") - wind(control, "upper")
            drift = float(abs(delta.mean(axis=-1)).max())
            if drift > 1e-12:
                raise ValueError((label, n, season, drift))
            speed = np.hypot(*delta)
            i, j = np.unravel_index(speed.argmax(), speed.shape)
            tables["health"].append(dict(world=label, model=n, season=season, drift=drift,
                added_ms=speed[i, j], lat=grid.lat_centers[i], lon=grid.lon_centers[j], **p.health(grid, state)))
            if n != "FZ":
                panels.append(e._render_panel(speed, grid.land_frac, 0, 12, e.CMAP_SPEED,
                    f"{n} | {season}", "m/s", u=delta[0], v=delta[1], arrow_ref_speed=6))
    e._compose_grid(panels, 2, f"1U-2 | {label} | Change from FZ at 250 hPa",
                    "Northern seasons. Arrows show the added wind.", OUT / f"{label}.png")
    for n, dates in states.items():
        tables["bands"].extend(r.zonal(label, n, grid.lat_centers,
                                      {k: wind(s, "upper")[0] for k, s in dates.items()}))
    return states


def earth(grid, ref, states, tables):
    obs = p.reference_fields(ref, grid)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area, sea = np.cos(np.radians(lat)), grid.land_frac <= .5
    masks = e.six._ranking_masks(lat, lon, sea, ~sea)
    truth = {h: np.array([[obs[k][q + e.WIND_CODE[h]] for q in "uv"] for k in e.DAYS])
             for h in ("upper", "lower")}
    for n, dates in states.items():
        upper = np.array([wind(dates[k], "upper") for k in e.DAYS])
        lower = np.array([wind(dates[k], "lower") for k in e.DAYS])
        for name, mask in [("world", np.ones_like(sea)), *((s, masks[s]) for s in EQUATOR)]:
            for season, ks in [("all", range(4)), *((s, [i]) for i, s in enumerate(e.SEASON))]:
                tables["regions"].append(dict(model=n, region=name, season=season,
                    **r.r5.score(upper, truth["upper"], mask, area, ks)))
        for basin, (a, b, lo, hi, days) in BASINS.items():
            mask = sea & p.region_mask(lat, lon, (a, b, lo, hi))
            for day in days:
                i = e.DAYS.index(day)
                for layer, model, target in (("upper", upper, truth["upper"]),
                        ("blend", (upper + lower)/2, (truth["upper"] + truth["lower"])/2)):
                    tables["basins"].append(dict(model=n, basin=basin, season=e.SEASON[i], layer=layer,
                        **r.r5.score(model, target, mask, area, [i])))


def verdict(n, tables):
    marks = r.marks(n, None, tables["bands"], None, None, tables["health"])
    regions = {(x["model"], x["region"], x["season"]): x for x in tables["regions"]}
    def score(model, region, key):
        return regions[model, region, "all"][key]

    def error(model):
        return float(np.mean([regions[model, "world", s]["rmse"] for s in e.SEASON]))

    pac, atl = EQUATOR
    marks.update(world=score(n, "world", "within45") >= score("FZ", "world", "within45"),
                 error=error(n) <= error("FZ"),
                 pacific=score(n, pac, "opposed") < score("FZ", pac, "opposed"),
                 atlantic=(score(n, atl, "opposed") <= score("FZ", atl, "opposed") and
                           score(n, atl, "within45") >= score("FZ", atl, "within45")))
    blends = {(x["model"], x["basin"], x["season"]): x for x in tables["basins"] if x["layer"] == "blend"}
    for basin, (*_, days) in BASINS.items():
        for day in days:
            s = e.SEASON[e.DAYS.index(day)]
            a, b = blends[n, basin, s], blends["FZ", basin, s]
            if basin == "NW Pacific":
                ok = a["within45"] >= .50 and a["opposed"] <= .25
            elif basin == AUSTRALIA and s == "DJF":
                ok = a["within45"] > b["within45"] and a["opposed"] < b["opposed"]
            else:
                ok = a["within45"] >= b["within45"] - .05 and a["opposed"] <= b["opposed"] + .05
            marks[f"{basin} {s}"] = ok
    return dict(error_ms=error(n), misses=[name for name, passed in marks.items() if not passed])


def main():
    OUT.mkdir(parents=True, exist_ok=True)
    tables = {key: [] for key in ("bands", "health", "regions", "basins")}
    data, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid = p.build_earth_inputs(data, cache, ref)[0]
    earth(grid, ref, evaluate("Earth", grid, tables), tables)
    for path in r.DEV:
        evaluate(path.stem.removeprefix("full-local-weather-"), e.load_world(path)[1], tables)
    for name, rows in tables.items():
        keys = list(dict.fromkeys(k for row in rows for k in row))
        e._write_csv(OUT / f"{name}.csv", [{k: row.get(k) for k in keys} for row in rows])
    results = {n: verdict(n, tables) for n in trial.OPTIONS}
    passing = [n for n in trial.OPTIONS[1:] if not results[n]["misses"]]
    results["choice"] = min(passing, key=lambda n: results[n]["error_ms"], default="FZ")
    e.t.write_json(OUT / "results.json", results)
    files = [Path(__file__), Path(trial.__file__), Path(r.__file__), Path(r.up.__file__),
             OUT / "results.json", *sorted(OUT.glob("*.csv")), *sorted(OUT.glob("*.png"))]
    e.t.write_json(OUT / "manifest.json", {f.name: p.compute_sha256(f) for f in files})
    print(json.dumps(results, indent=2))


if __name__ == "__main__":
    main()
