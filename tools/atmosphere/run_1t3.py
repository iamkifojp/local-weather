# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1T-3. See docs/atmosphere/1t3-mountain-edges.md for the registered rules."""
import csv
import json
from pathlib import Path
import subprocess
import xml.etree.ElementTree as ET

import numpy as np

from . import run_1t as t, terrain_1t3 as terrain
from .planetary_1p import LADDER, evaluate_1p_date
from .readers.real_earth import DEFAULT_PRESET, _decode
from .run_1m import _write_csv

p = t.p
OUT = Path(".local/atmosphere/1t3")
DAYS = (5, 20, 35, 50)
RANGES = {  # lon0, lon1, lat0, lat1
    "Rockies": (-125, -104, 35, 60), "Alaska and Yukon": (-160, -130, 58, 69), "Mexico": (-108, -96, 16, 30),
    "Alps": (5, 16, 44, 48), "Scandinavia": (5, 20, 59, 69), "Caucasus and Anatolia": (28, 50, 36, 44),
    "Zagros": (44, 58, 27, 37), "Atlas": (-10, 10, 29, 37), "East Africa": (28, 44, -12, 15),
    "Northern Andes": (-80, -70, -15, 11), "Southern Andes": (-75, -65, -55, -15),
    "Himalaya and Tibet": (72, 104, 26, 38), "Tian Shan and Altai": (68, 100, 39, 52),
    "East Siberia": (125, 170, 55, 69), "Japan and Korea": (125, 146, 31, 46), "Taiwan": (119, 123, 21, 26),
    "New Guinea": (130, 151, -11, 0), "New Zealand": (165, 179, -48, -34),
}
NOMINAL = {925: 760., 850: 1460., 700: 3010.}


def wind_error(u, v, a, b):
    return np.hypot(u - a, v - b)


def direction(u, v, a, b):
    """Absolute angle, blank where either wind is too light to have one."""
    ok = (np.hypot(a, b) >= 1) & (np.hypot(u, v) >= .3)
    angle = np.degrees(np.abs(np.arctan2(u * b - v * a, u * a + v * b)))
    return np.where(ok, angle, np.nan)


def groups(land, hill, near):
    good = near >= 0
    touch = lambda mask: (mask[near] & good).any(1)
    mountain, hills = land & (hill == 4), land & ((hill == 2) | (hill == 3))
    edge = land & ~mountain & touch(mountain)
    flat = land & (hill == 1)
    rough = mountain | hills
    close = touch(rough)
    return {"mountain edge": edge, "mountainous": mountain, "hill edge": flat & touch(hills) & ~edge,
            "open": flat & ~close & ~touch(close)}


def load():
    manifest = json.loads((OUT / "reference.json").read_text())
    for name, digest in manifest["output_sha256"].items():
        if p.compute_sha256(OUT / name) != digest:
            raise ValueError(name)
    world, cache, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    terrain_xml = DEFAULT_PRESET / "TerrainData.xml"
    hill = _decode(ET.parse(terrain_xml).getroot(), "tileHilliness", "u1")
    hashes["TerrainData.xml (now)"] = p.compute_sha256(terrain_xml)
    lat, lon = world.lat_deg, world.lon_deg
    points = terrain.unit(lat, lon)
    near = terrain.neighbours(points)
    broad = terrain.Broad(lat, lon)
    geo = terrain.geometry(lat, lon, world.is_land, world.elevation_m, near, points, broad)
    fine, levels = np.load(OUT / "fine.npz"), np.load(OUT / "levels.npz")
    at = lambda data, name, k: p.interpolate(data[name][k], data["lat"], data["lon"], lat, lon)
    truth = np.array([[at(fine, c, k) for c in ("u10", "v10")] for k in range(4)])
    ground = broad(geo["z"])
    level = np.where(ground <= NOMINAL[925] - 300, 0, np.where(ground <= NOMINAL[850] - 300, 1, 2))
    stack = np.array([[[at(levels, f"{c}{h}", k) for c in "uv"] for k in range(4)] for h in NOMINAL])
    aloft = np.take_along_axis(stack, level[None, None, None], axis=0)[0]
    # No cached level clears the ground by 300 m here, so the aloft terms stay off.
    buried = ground > NOMINAL[700] - 300
    p0, p3, u2 = t.o._base_fields(inputs[t.PRIMARY])
    o3, _, _ = t.o.o1o.evaluate_ocean_coupled(inputs[t.PRIMARY], u2, t.O3, p.CFG)
    scales = json.loads((t.OUT / "results.json").read_text())["common_scales"]
    dates = inputs[t.PRIMARY]
    ladder = dict(P0=p0, **{n: {d: evaluate_1p_date(g, d, p.CFG, LADDER[k], annual=a) for d, (g, a) in dates.items()}
                            for k, n in ((1, "P1"), (2, "P2"))}, P3=p3, U2=u2, O3=o3)
    stages = {n: np.array([[broad.sample(c) * scales["surface"] for c in (s[d].surface.u, s[d].surface.v)] for d in DAYS])
              for n, s in ladder.items()}
    model = stages["O3"]
    lower = np.array([[broad.sample(c) * scales["lower"] for c in (o3[d].lower.u, o3[d].lower.v)] for d in DAYS])
    parent = np.array([[broad(c) for c in s] for s in truth])
    coarse, dlat, dlon, days = ref
    season = np.array([[broad(p.interpolate(p.season_mean(coarse[c], days, p.SEASONS[d]), dlat, dlon, lat, lon))
                        for c in ("u10", "v10")] for d in DAYS])
    drag = broad.sample(o3[20].r_sfc_eff)
    study = world.is_land & (lat > -60) & (lat < 70)
    west = (lon < 60) & ((lat >= 13) | (lon > -30))
    winter = np.array([s * np.sin(np.radians(lat)) for s in (0, -1, 0, 1)])
    return dict(world=world, grid=grid, lat=lat, lon=lon, near=near, broad=broad, geo=geo, truth=truth,
                aloft=np.where(buried, parent, aloft), aloft_model=np.where(buried, model, lower), buried=buried,
                stack=stack, level=level, model=model, stages=stages, lower=lower, parent=parent, season=season,
                drag=drag, ground=ground, study=study,
                fit=study & west, test=study & ~west, winter=winter, hill=hill, o3=o3, scales=scales,
                hashes=hashes, reference=manifest, groups=groups(world.is_land, hill, near),
                block=(np.floor(lat / 5) * 1000 + np.floor(lon / 5)).astype(int))


def normal_equations(data, drive, mask, names):
    n = len(names)
    a, b = np.zeros((n, n)), np.zeros(n)
    for k in range(4):
        f = terrain.terms(data["geo"], data["broad"], *drive[k], data["winter"][k], names, data["aloft"][k])[mask]
        y = (data["truth"][k] - drive[k]).T[mask]
        a += np.einsum("tci,tcj->ij", f, f)
        b += np.einsum("tci,tc->i", f, y)
    return a, b


def apply(data, drive, names, coef, aloft):
    """Add the local rule to a broad wind in m/s. Aloft must come from the same source as the drive."""
    out = drive.copy()
    if len(names):
        for k in range(4):
            f = terrain.terms(data["geo"], data["broad"], *drive[k], data["winter"][k], names, aloft[k])
            out[k] = drive[k] + (f @ coef).T
    return out


def error_table(data, winds, masks):
    rows = []
    for name, wind in winds.items():
        e = np.array([wind_error(*wind[k], *data["truth"][k]) for k in range(4)])
        d = np.array([direction(*wind[k], *data["truth"][k]) for k in range(4)])
        s = np.array([np.hypot(*wind[k]) - np.hypot(*data["truth"][k]) for k in range(4)])
        for label, mask in masks.items():
            for season, ks in [("all", range(4)), *((str(DAYS[k]), [k]) for k in range(4))]:
                ks = list(ks)
                x = d[ks][:, mask]
                rows.append(dict(rule=name, sample=label, day=season, tiles=int(mask.sum()),
                                 directions=int(np.isfinite(x).sum()), rmse=np.sqrt((e[ks][:, mask]**2).mean()),
                                 direction=np.nanmedian(x) if np.isfinite(x).any() else None,
                                 over45=np.nanmean(np.where(np.isfinite(x), x > 45, np.nan)) if np.isfinite(x).any() else None,
                                 speed_bias=s[ks][:, mask].mean()))
    return rows


def interval(data, base, new, mask, draws=2000):
    """Block-resampled 95% interval for the fractional RMSE reduction."""
    sq = lambda w: sum(wind_error(*w[k], *data["truth"][k])[mask]**2 for k in range(4))
    _, ids = np.unique(data["block"][mask], return_inverse=True)
    a, b = np.bincount(ids, sq(base)), np.bincount(ids, sq(new))
    pick = np.random.default_rng(13).multinomial(len(a), np.full(len(a), 1 / len(a)), draws)
    return [float(v) for v in np.percentile(1 - np.sqrt((pick @ b) / (pick @ a)), (2.5, 97.5))], len(a)


def budget(data):
    """Mean square parts of the O3 error. The broad part uses full-season winds, the local part the sample."""
    rows = []
    for name, mask in data["groups"].items():
        for side in ("fit", "test", "study"):
            m = mask & data[side]
            ms = lambda x: (x[:, :, m]**2).sum(1).mean()
            rows.append(dict(group=name, half=side, tiles=int(m.sum()), wind_ms2=ms(data["season"]),
                             broad_ms2=ms(data["model"] - data["season"]), local_ms2=ms(data["parent"] - data["truth"]),
                             sample_ms2=ms(data["season"] - data["parent"]), total_ms2=ms(data["model"] - data["truth"])))
    return rows


def turning(data):
    """Turn and speed ratio from 850 hPa to the surface, by the model's own drag. Full-season winds."""
    rows = []
    # 850 hPa must clear the ground by 300 m and the site must lie inland outside the deep tropics.
    base = data["study"] & (data["ground"] <= NOMINAL[850] - 300) & (np.abs(data["lat"]) > 20)
    base &= data["broad"](data["geo"]["land"]) > .95
    cuts = np.quantile(data["drag"][base], (0, .25, .5, .75, 1))
    for q in range(4):
        m = base & (data["drag"] >= cuts[q]) & (data["drag"] <= cuts[q + 1])
        pair = []
        for w, top in ((data["season"], data["stack"][1]), (data["model"], data["lower"])):
            u, v, a, b = (np.concatenate([x[k, c][m] for k in range(4)]) for x, c in ((w, 0), (w, 1), (top, 0), (top, 1)))
            pair.append((np.degrees(np.arctan2(a * v - b * u, a * u + b * v)) * np.tile(np.sign(data["lat"][m]), 4),
                         np.hypot(u, v), np.hypot(a, b)))
        ok = np.logical_and.reduce([(s >= 1) & (f >= 2) for _, s, f in pair])
        row = dict(drag_quarter=q + 1, drag_low=cuts[q], drag_high=cuts[q + 1], tiles=int(m.sum()), samples=int(ok.sum()),
                   ground_m=float(np.median(data["ground"][m])))
        for label, (turn, s, f) in zip(("era5", "o3"), pair):
            row[label + "_turn"], row[label + "_speed_ratio"] = np.median(turn[ok]), np.median((s / f)[ok])
        rows.append(row)
    return rows


def trace(data, boxes):
    """Existing model stages against the full-season broad wind on the same moving samples."""
    rows, edge = [], data["groups"]["mountain edge"] & data["study"]
    for name, box in {"all edges": edge, **{k: b & edge for k, b in boxes.items()}}.items():
        if name != "all edges" and box.sum() < 50:
            continue
        for season, ks in [("all", range(4)), *((str(DAYS[k]), [k]) for k in range(4))]:
            ks = list(ks)
            ref = data["season"][ks][:, :, box]
            err = {n: np.array([direction(*w[k][:, box], *data["season"][k][:, box]) for k in ks])
                   for n, w in data["stages"].items()}
            ok = np.logical_and.reduce([np.isfinite(e) for e in err.values()])
            for n, w in data["stages"].items():
                x = w[ks][:, :, box]
                rows.append(dict(sample=name, day=season, stage=n, tiles=int(box.sum()), directions=int(ok.sum()),
                                 direction=np.median(err[n][ok]) if ok.any() else None,
                                 rmse=np.sqrt(((x - ref)**2).sum(1).mean()),
                                 similarity=(x * ref).sum() / np.sqrt((x**2).sum() * (ref**2).sum()),
                                 speed_bias=(np.hypot(x[:, 0], x[:, 1]) - np.hypot(ref[:, 0], ref[:, 1])).mean()))
    return rows


def rockies():
    """Same sites, two heights: the 1T-2 medians on their own and shared samples."""
    with (t.OUT.parent / "1t2/cells.csv").open() as stream:
        cells = [r for r in csv.DictReader(stream) if r["region"] == "Rockies" and r["surface"]]
    med = lambda key, rows: float(np.median([abs(float(r[key])) for r in rows]))
    low = [r for r in cells if r["lower"]]
    return dict(surface=[len(cells), med("surface", cells)], upper=[len(cells), med("upper", cells)],
                lower=[len(low), med("lower", low)], surface_where_lower=[len(low), med("surface", low)],
                upper_where_lower=[len(low), med("upper", low)])


def main():
    if (OUT / "results.json").exists():
        raise FileExistsError(OUT / "results.json")
    data = load()
    g = data["groups"]
    m = data["study"]
    sample = {d: dict(rms_vs_full_season=float(np.sqrt(((data["parent"][k] - data["season"][k])[:, m]**2).sum(0).mean())),
                      rms_wind=float(np.sqrt((data["season"][k][:, m]**2).sum(0).mean()))) for k, d in enumerate(DAYS)}
    print("sample", sample)
    boxes = {k: p.region_mask(data["lat"], data["lon"], b) for k, b in RANGES.items()}
    buried = {k: int((v & data["study"] & data["buried"]).sum()) for k, v in g.items()}
    results = dict(sample=sample, no_valid_aloft=buried, rockies=rockies(), splits={})
    tables = dict(budget=budget(data), turning=turning(data), trace=trace(data, boxes), errors=[], ranges=[], intervals=[])
    for split, (fit, test) in dict(registered=("fit", "test"), reverse=("test", "fit")).items():
        coefs, winds, end = {}, {}, {}
        for rule, names in terrain.LADDER.items():
            coefs[rule] = np.linalg.solve(*normal_equations(data, data["parent"], data[fit], names)) if names else np.zeros(0)
            winds[rule] = apply(data, data["parent"], names, coefs[rule], data["aloft"])
            end[rule] = apply(data, data["model"], names, coefs[rule], data["aloft_model"])
        masks = {k: v & data[test] for k, v in g.items()}
        for drive, w in (("observed broad", winds), ("O3", end)):
            tables["errors"] += [dict(split=split, drive=drive, **r) for r in error_table(data, w, masks)]
            local = {k: b & masks["mountain edge"] for k, b in boxes.items()}
            local = {k: m for k, m in local.items() if m.sum() >= 50}
            tables["ranges"] += [dict(split=split, drive=drive, **r) for r in error_table(data, w, local)]
            for rule in terrain.LADDER:
                for name, m in masks.items():
                    ci, n = interval(data, w["coast"], w[rule], m)
                    tables["intervals"].append(dict(split=split, drive=drive, rule=rule, sample=name, blocks=n, low=ci[0], high=ci[1]))
        E = {(r["drive"], r["rule"], r["sample"]): r for r in tables["errors"] if r["split"] == split and r["day"] == "all"}
        R = {(r["rule"], r["sample"]): r for r in tables["ranges"] if r["split"] == split and r["day"] == "all" and r["drive"] == "observed broad"}
        I = {(r["drive"], r["rule"], r["sample"]): r for r in tables["intervals"] if r["split"] == split}
        verdict = {}
        for rule in list(terrain.LADDER)[2:]:
            a, b = (E["observed broad", x, "mountain edge"] for x in ("coast", rule))
            names = [n for r, n in R if r == rule]
            wins = sum(R[rule, n]["rmse"] < R["coast", n]["rmse"] for n in names)
            opened = E["observed broad", rule, "open"]["rmse"] / E["observed broad", "coast", "open"]["rmse"] - 1
            gain = 1 - b["rmse"] / a["rmse"]
            checks = dict(rmse=gain >= .10 and I["observed broad", rule, "mountain edge"]["low"] > 0,
                          direction=b["direction"] < a["direction"], ranges=wins >= 2 / 3 * len(names), open=opened <= .01)
            verdict[rule] = dict(gain=gain, wins=wins, of=len(names), open_change=opened, checks=checks, passed=all(checks.values()))
        ok = {k: v for k, v in verdict.items() if v["passed"]}
        best = max((v["gain"] for v in ok.values()), default=0)
        choice = next((k for k, v in ok.items() if v["gain"] >= best - .01), None)
        results["splits"][split] = dict(choice=choice, verdict=verdict,
                                        coefficients={k: dict(zip(terrain.LADDER[k], v.tolist())) for k, v in coefs.items()})
        print(split, "choice", choice)
    results["counts"] = {k: {h: int((v & data[h]).sum()) for h in ("fit", "test")} for k, v in g.items()}
    for key, rows in tables.items():
        _write_csv(OUT / f"{key}.csv", rows)
    t.write_json(OUT / "results.json", results)
    here = Path(__file__).parent
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1t3", numpy=np.__version__,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        inputs=data["hashes"], reference=data["reference"]["output_sha256"], parent=p.compute_sha256(t.OUT / "manifest.json"),
        code={n: p.compute_sha256(here / n) for n in ("run_1t3.py", "terrain_1t3.py", "readers/era5_1t3.py")},
        outputs={q.name: p.compute_sha256(q) for q in sorted(OUT.glob("*.csv")) + [OUT / "results.json"]}))


if __name__ == "__main__":
    main()
