# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 1E: confirm the frozen SC+M2+I model on the reserved worlds. No tuning.

See docs/atmosphere/1e-confirmation.md. ``--check`` uses development worlds only and
must reproduce the saved 1T-6d rows. Without it, opens the reserved family once.
"""
from __future__ import annotations

from concurrent.futures import ProcessPoolExecutor
from dataclasses import fields as dc_fields, replace
import csv
import hashlib
import json
from pathlib import Path
import subprocess
import sys

import numpy as np

from . import fix_1t6d as d, run_1t6 as six
from .model import _sample_layer, query_location
from .monsoon import CANDIDATE_MAP, evaluate_monsoon_date
from .render import CMAP_SPEED, _compose_grid, _render_panel
from .run_1m import _write_csv

p, t, eq, c, r5 = six.p, six.t, six.eq, six.c, six.r5
o1o = t.o.o1o
OUT = Path(".local/atmosphere/1e")
SRC = Path(".local/atmosphere/1t6d")
ROOT = Path(".local/11g-typhoon")
RESERVED = tuple(ROOT / f"full-local-weather-parity-beta{s}.tsv" for s in ("", "-earth30", "-earth40", "-earth40-warm4"))
DAYS, SEASON, CFG = six.DAYS, six.SEASON, p.CFG
FROZEN, ORIGINAL = "SC+M2+I", "M0_baseline"
HEIGHTS = ("surface", "lower", "upper")
BELT_LIMIT, JET_LIMIT = 10.0, 5.0
TOL_REORDER, TOL_BEARING, TOL_WRAP = 1e-6, 1e-3, 1e-9
WIND_CODE = {"surface": "10", "lower": "850", "upper": "250"}


def original(grid):
    annual = p.annual_mean(grid)
    return {k: evaluate_monsoon_date(grid, k, CFG, CANDIDATE_MAP[ORIGINAL], annual=annual) for k in DAYS}


def ladder(grid):
    """Every cumulative step from the original to the frozen model on the four sample dates."""
    raw = p.annual_mean(grid)
    dates = {k: (grid, raw) for k in DAYS}
    p0, p3, u2 = t.o._base_fields(dates)
    o3, anomalies, solver = o1o.evaluate_ocean_coupled(dates, u2, t.O3, CFG)
    annual = six.adjusted_annual(grid, anomalies)
    arms = {n: {k: d.apply(grid, o3[k], annual, d.OPTIONS[n]) for k in DAYS} for n in ("Final", FROZEN)}
    states = {ORIGINAL: p0, "P3_belts": p3, "U2_broad": u2, "O3_soft": o3, **arms}
    return states, anomalies, annual, solver


def frozen(grid):
    return ladder(grid)[0][FROZEN]


def any_day(grid, anomalies, annual, day):
    """Frozen model on any date, using the annual ocean anomaly as 1T-6d's monthly table did."""
    ocean = o1o.apply_ocean_grid(grid, anomalies[0], t.O3.alpha_air)
    base = p.p1p.evaluate_1p_date(ocean, day, CFG, o1o.P3, annual=annual)
    return d.apply(grid, o1o.u_reg.apply(ocean, base, annual, o1o.U2), annual, d.OPTIONS[FROZEN])


def steer_layer(state, height, lon, lat):
    """One-height lookup, as a storm track would use. query_location always computes all six layers."""
    return _sample_layer(getattr(state, height), CFG.grid_deg, lon, lat, CFG.calm_threshold)


def arrays(state):
    out = {k: getattr(state, k) for k in ("p_sfc_rel_hpa", "p_low_rel_hpa", "p_upp_rel_hpa")}
    out.update({f"{h}_{k}": getattr(getattr(state, h), k) for h in HEIGHTS for k in ("u", "v")})
    return out


def max_diff(a, b):
    x, y = arrays(a), arrays(b)
    return max(float(np.max(np.abs(x[k] - y[k]))) for k in x)


def digest(states):
    h = hashlib.sha256()
    for k in DAYS:
        for v in arrays(states[k]).values():
            h.update(v.tobytes())
    return h.hexdigest()


def belt_rows(label, world, grid, states, scales, annual):
    """Same measures as run_1t._development, without its reserved-world refusal."""
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    target = p.vec_to_bearing_from(*p.planetsmith_prevailing_wind(
        lon, lat, world.storm_track_north, world.storm_track_south), 0.1)
    ocean, full = grid.land_frac < 0.1, np.ones_like(grid.land_frac, bool)
    rows = []
    for day in DAYS:
        coast = t.r5b.monsoon_coast(grid, states["P3_belts"][day], annual, day)
        ref = None
        for name, dmap in states.items():
            row = dict(world=label, candidate=name, day=day, excluded_cells=int(coast.sum()), **p.health(grid, dmap[day]))
            for h in p.BELTS:
                w = getattr(dmap[day], h)
                for key, uv, mask in (("ann", p._annual_wind_layer(dmap, h), full), ("ocn", (w.u, w.v), ocean),
                                      ("away", (w.u, w.v), ocean & ~coast), ("full", (w.u, w.v), full)):
                    row[f"{h}_{key}"] = p._belt_median_masked(*uv, grid, target, mask)
            ref = ref or row
            for h in p.BELTS:
                for key in ("ann", "ocn", "away", "full"):
                    row[f"{h}_{key}_delta"] = row[f"{h}_{key}"] - ref[f"{h}_{key}"]
            row["jet_ms"] = (t.r5b.jet(grid, states["P3_belts"][day], dmap[day], day, scales["p3_lower"])
                             if day in t.SUMMER_SIGN else None)
            rows.append(row)
    return rows


def verdict(rows):
    mine = [r for r in rows if r["candidate"] == FROZEN]
    worst = {f"{h}_{k}": max(r[f"{h}_{k}_delta"] for r in mine) for h in p.BELTS for k in ("ann", "away", "ocn", "full")}
    jet = max(r["jet_ms"] for r in mine if r["jet_ms"] is not None)
    checks = dict(
        finite=not any(r["nonfinite"] for r in mine),
        seams=not any(r["seams"] or r["wrap_wind"] or r["wrap_pressure"] for r in mine),
        annual_belts=max(worst[f"{h}_ann"] for h in p.BELTS) <= BELT_LIMIT,
        ocean_away_from_monsoon=max(worst[f"{h}_away"] for h in p.BELTS) <= BELT_LIMIT,
        false_jet=jet <= JET_LIMIT)
    return dict(checks=checks, passed=all(checks.values()), worst=worst, jet_ms=jet,
                literal_1p_open_ocean=max(worst[f"{h}_ocn"] for h in p.BELTS) <= BELT_LIMIT)


def describe(label, grid, states, scales):
    """How the frozen winds differ from the original, and their strength. Descriptive only."""
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat))
    ice = six.ice_1t5.ice_weight(grid)
    sea = grid.land_frac <= .5
    masks = {"world": np.ones_like(sea), "equatorial_sea_8": sea & (np.abs(lat) <= 8), "land": ~sea,
             "tropical_sea_8_25": sea & (np.abs(lat) > 8) & (np.abs(lat) <= 25),
             "midlatitude": (np.abs(lat) >= 35) & (np.abs(lat) <= 60), "polar": np.abs(lat) > 60}
    rows = []
    for h in HEIGHTS:
        for k, season in zip(DAYS, SEASON):
            a, b = getattr(states[ORIGINAL][k], h), getattr(states[FROZEN][k], h)
            both = (a.speed >= CFG.calm_threshold) & (b.speed >= CFG.calm_threshold)
            turn = np.degrees(np.abs(np.angle((b.u + 1j * b.v) * np.conj(a.u + 1j * a.v))))
            for name, m in masks.items():
                q = m & both
                s = b.speed * scales[h]
                rows.append(dict(world=label, height=h, season=season, area=name, cells=int(m.sum()),
                                 median_turn=c.weighted_median(turn[q], area[q]) if q.any() else None,
                                 share_over_90=float(area[q & (turn > 90)].sum() / area[q].sum()) if q.any() else None,
                                 original_ms=float(np.average(a.speed[m] * scales[h], weights=area[m])) if m.any() else None,
                                 frozen_ms=float(np.average(s[m], weights=area[m])) if m.any() else None,
                                 frozen_max_ms=float(s[m].max()) if m.any() else None))
    a, b = states[FROZEN][20].surface, states[FROZEN][50].surface
    rev = p.angular_diff_deg(a.source_bearing_deg, b.source_bearing_deg) > 90
    tropic = np.abs(lat) <= 30
    summit = (ice > .5) & (np.abs(lat) < 60)
    top = max(float((states[FROZEN][k].surface.speed * scales["surface"])[ice > 0].max(initial=0)) for k in DAYS)
    edge = [(int(np.flatnonzero(grid.lat_centers > s * 20)[0])) for s in (-1, 1)]
    jump = max(float(np.hypot(*(np.diff(getattr(states[FROZEN][k].surface, q), axis=0)[e - 1] for q in "uv")).max())
               for k in DAYS for e in edge)
    typical = max(float(np.hypot(*(np.diff(getattr(states[ORIGINAL][k].surface, q), axis=0)[e - 1] for q in "uv")).max())
                  for k in DAYS for e in edge)
    geo = dict(world=label, land_share=float(np.average(grid.land_frac, weights=area)),
               reversal_share_tropics=float(area[rev & tropic].sum() / area[tropic].sum()),
               frozen_summit_cells=int(summit.sum()), ice_max_ms=top,
               step_at_20deg_frozen=jump * scales["surface"], step_at_20deg_original=typical * scales["surface"])
    return rows, geo


def reorder(world, order):
    n = world.tile_count
    changes = {f.name: getattr(world, f.name)[order] for f in dc_fields(world)
               if isinstance(getattr(world, f.name), np.ndarray) and getattr(world, f.name).shape == (n,)}
    return replace(world, **changes)


def determinism(world, grid, other_grid):
    """Repeat, reversed and shuffled tiles, world switching, repeated queries and seasonal wrap."""
    states, anomalies, annual, _ = ladder(grid)
    base = states[FROZEN]
    out = dict(repeat=max(max_diff(base[k], v) for k, v in frozen(grid).items()))
    frozen(other_grid)
    back = frozen(grid)
    out["world_switch"] = max(max_diff(base[k], back[k]) for k in DAYS)

    for name, order in (("reversed", np.arange(world.tile_count)[::-1]),
                        ("shuffled", np.random.default_rng(1).permutation(world.tile_count))):
        g2 = p.prepare_grid(reorder(world, order), CFG)
        s2, a2, _, _ = ladder(g2)
        grid_diff = max(float(np.nanmax(np.abs(getattr(grid, f.name) - getattr(g2, f.name)))) for f in dc_fields(grid)
                        if isinstance(getattr(grid, f.name), np.ndarray))
        bearing = 0.0
        for k in DAYS:
            for h in HEIGHTS:
                x, y = getattr(base[k], h), getattr(s2[FROZEN][k], h)
                q = np.minimum(x.speed, y.speed) >= CFG.calm_threshold
                bearing = max(bearing, float(np.max(p.angular_diff_deg(x.source_bearing_deg[q], y.source_bearing_deg[q]))))
        out[name] = dict(grid=grid_diff, ocean_anomaly_c=max(float(np.max(np.abs(anomalies[k] - a2[k]))) for k in anomalies),
                         fields=max(max_diff(base[k], s2[FROZEN][k]) for k in DAYS), bearing_deg=bearing,
                         by_step={n: max(max_diff(states[n][k], s2[n][k]) for k in DAYS) for n in states})

    pick = np.random.default_rng(2).choice(world.tile_count, 500, replace=False)
    ask = lambda i: query_location(base[20], grid, world.lon_deg[i], world.lat_deg[i])
    first = {i: ask(i) for i in pick}
    out["repeated_queries_equal"] = all(first[i] == ask(i) for i in pick[::-1])

    def day(x):
        return any_day(grid, anomalies, annual, x)

    out["wrap"] = max(max_diff(day(x), day(x + 60)) for x in (0.0, 5.0, 20.0, 37.5, 50.0, 59.5))
    wind = lambda x: np.array([getattr(getattr(x, h), q) for h in HEIGHTS for q in "uv"])
    year = [wind(day(float(x))) for x in range(60)]
    steps = [float(np.max(np.abs(year[(x + 1) % 60] - year[x]))) for x in range(60)]
    out["daily_steps"] = dict(year_end=steps[59], largest=max(steps), largest_day=int(np.argmax(steps)), median=float(np.median(steps)))
    out["jump_within_0p002_day"] = {str(k): float(np.max(np.abs(wind(day(k + .001)) - wind(day(k - .001))))) for k in DAYS}
    routes = []
    for k in DAYS:
        alt = day(k)
        for h in HEIGHTS:
            a, b = getattr(base[k], h), getattr(alt, h)
            q = np.minimum(a.speed, b.speed) >= CFG.calm_threshold
            turn = p.angular_diff_deg(a.source_bearing_deg[q], b.source_bearing_deg[q])
            routes.append(dict(day=k, height=h, max_wind=float(np.hypot(a.u - b.u, a.v - b.v).max()),
                               median_turn=float(np.median(turn)), max_turn=float(turn.max())))
    out["annual_vs_seasonal_ocean"] = routes
    out["passed"] = bool(out["repeat"] == 0 and out["world_switch"] == 0 and out["repeated_queries_equal"]
                         and out["wrap"] <= TOL_WRAP and all(out[n]["fields"] <= TOL_REORDER and out[n]["bearing_deg"] <= TOL_BEARING
                                                             for n in ("reversed", "shuffled")))
    return out


def maps(label, grid, sets, scales, folder):
    """Rows are seasons, columns are the supplied sources, at one height per sheet."""
    folder.mkdir(parents=True, exist_ok=True)
    for h, top in zip(HEIGHTS, (12, 20, 50)):
        panels = []
        for k, season in zip(DAYS, SEASON):
            for name, wind in sets.items():
                u, v = wind(k, h)
                panels.append(_render_panel(np.hypot(u, v), grid.land_frac, 0, top, CMAP_SPEED, f"{name} | {season}", "m/s",
                                            u=u, v=v, calm_threshold=CFG.calm_threshold * scales[h],
                                            arrow_ref_speed=top / 2, arrow_color=(250, 250, 252)))
        _compose_grid(panels, len(sets), f"1E | {label} | {h}", "Seasons are northern. Speeds use the common Earth scale.",
                      folder / f"{label}_{h}.png")


def load_world(path):
    world, inventory = p.read_planetsmith_tsv(path)
    return world, p.prepare_grid(world, CFG), inventory


def run_worlds(paths, scales, render):
    rows, change, geo, cover, checks, loaded = [], [], [], [], {}, []
    for path in paths:
        label = path.stem.removeprefix("full-local-weather-")
        world, grid, inventory = load_world(path)
        states, _, _, solver = ladder(grid)
        if max(max_diff(a, states[ORIGINAL][k]) for k, a in original(grid).items()) != 0:
            raise ValueError(f"Original baseline differs from M0 on {label}")
        mine = belt_rows(label, world, grid, states, scales, p.annual_mean(grid))
        rows += mine
        checks[label] = verdict(mine)
        extra, g = describe(label, grid, states, scales)
        change += extra
        geo.append(g)
        cover.append(dict(world=label, tiles=world.tile_count, lat_min=float(world.lat_deg.min()), lat_max=float(world.lat_deg.max()),
                          lon_min=float(world.lon_deg.min()), lon_max=float(world.lon_deg.max()),
                          empty_cells=grid.metadata["filled_empty_cells"], sha256=inventory["sha256"],
                          belt_reconstruction_deg=inventory["max_belt_reconstruction_error_deg"],
                          stommel_residual=solver["stommel"]["rel_res"]))
        loaded.append((label, world, grid))
        if render:
            sets = {n: (lambda k, h, n=n: tuple(getattr(getattr(states[n][k], h), q) * scales[h] for q in "uv"))
                    for n in (ORIGINAL, FROZEN)}
            maps(label, grid, sets, scales, OUT / "maps")
        print(label, json.dumps(checks[label]), flush=True)
    return rows, change, geo, cover, checks, loaded


def verify_against_1t6d(rows):
    """The new loop must match the saved 1T-6d development rows before it sees a reserved world."""
    dev = {(r["candidate"], r["world"], int(r["day"])): r for r in csv.DictReader((SRC / "inherited_dev.csv").open())}
    jets = {(r["candidate"], r["world"], int(r["day"])): r for r in csv.DictReader((SRC / "inherited_jets.csv").open())}
    worst = compared = 0
    for r in rows:
        if r["candidate"] not in ("Final", FROZEN):
            continue
        key = r["candidate"], r["world"], r["day"]
        pairs = [(r[f"{h}_{k}_delta"], dev[key][f"{h}_{k}_delta"]) for h in p.BELTS for k in ("ann", "ocn", "away", "full")]
        pairs += [(r["excluded_cells"], dev[key]["excluded_cells"])]
        if r["jet_ms"] is not None:
            pairs.append((r["jet_ms"], jets[key]["added_easterly_ms"]))
        for a, b in pairs:
            worst, compared = max(worst, abs(a - float(b))), compared + 1
    if worst > 1e-9 or not compared:
        raise ValueError(f"Loop does not reproduce 1T-6d: {worst}")
    return dict(values=compared, max_difference=worst)


def earth(scales):
    """Original and frozen errors against ERA5 at three heights. Must reproduce the saved surface rows."""
    world, cache, _ = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    states = ladder(grid)[0]
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat))
    m = lat, lon, grid.land_frac <= .5, grid.land_frac > .5
    regions = {**six._ranking_masks(*m), **six._region_masks(*m)}
    obs = p.reference_fields(ref, grid)
    low = p.Frame(grid).low
    saved = {(r["candidate"], r["region"], r["season"]): r for r in csv.DictReader((SRC / "regions.csv").open())}
    rows, worst = [], 0.0
    for name in states:
        for h in HEIGHTS:
            wind = np.array([[getattr(getattr(states[name][k], h), q) * scales[h] for q in "uv"] for k in DAYS])
            truth = np.array([[obs[k][q + WIND_CODE[h]] for q in "uv"] for k in DAYS])
            for region, mask in regions.items():
                q = mask & low if h == "lower" else mask
                for season, ks in [("all", range(4)), *((s, [i]) for i, s in enumerate(SEASON))]:
                    if not q.any() or not (np.hypot(*np.moveaxis(truth[list(ks)][:, :, q], 1, 0)) >= 1).any():
                        continue
                    stats = r5.score(wind, truth, q, area, ks)
                    rows.append(dict(candidate=name, height=h, region=region, season=season, **stats))
                    if h == "surface" and season != "all" and (name, region, season) in saved:
                        old = saved[name, region, season]
                        worst = max(worst, *(abs(stats[f] - float(old[f])) for f in ("within45", "opposed", "speed")))
    if worst > 1e-9:
        raise ValueError(f"Earth rows differ from 1T-6d: {worst}")
    sets = {"ERA5": lambda k, h: tuple(obs[k][q + WIND_CODE[h]] for q in "uv"),
            **{n: (lambda k, h, n=n: tuple(getattr(getattr(states[n][k], h), q) * scales[h] for q in "uv"))
               for n in (ORIGINAL, FROZEN)}}
    maps("Earth", grid, sets, scales, OUT / "maps")
    return rows, worst


def fresh_digest(path):
    code = ("from tools.atmosphere import run_1e as e; from pathlib import Path; "
            f"w,g,_=e.load_world(Path({str(path)!r})); print(e.digest(e.frozen(g)))")
    return subprocess.run([sys.executable, "-B", "-c", code], check=True, capture_output=True, text=True).stdout.strip()


def determinism_job(i):
    """One reserved world in its own process, switching to the next world and back."""
    world, grid, _ = load_world(RESERVED[i])
    other = load_world(RESERVED[(i + 1) % len(RESERVED)])[1]
    result = determinism(world, grid, other)
    result["fresh_process_equal"] = fresh_digest(RESERVED[i]) == digest(frozen(grid))
    result["passed"] &= result["fresh_process_equal"]
    return RESERVED[i].stem.removeprefix("full-local-weather-"), result


def main(check=False):
    if not check and (OUT / "results.json").exists():
        raise FileExistsError(OUT / "results.json")
    source = json.loads((SRC / "manifest.json").read_text())
    here = Path(__file__).parent
    bad = [k for k, v in source["code"].items() if p.compute_sha256(here / k) != v]
    bad += [k for k, v in source["outputs"].items() if p.compute_sha256(SRC / k) != v]
    if bad:
        raise ValueError(f"Frozen model or evidence changed: {bad}")
    scales = dict(source["scales"], p3_lower=json.loads((t.o.OUT / "results.json").read_text())["p3_scales"]["lower"])

    dev = run_worlds([Path(x) for x in p.DEV_WORLDS], scales, False)
    parity = verify_against_1t6d(dev[0])
    print("Matches 1T-6d", parity, flush=True)
    if check:
        (la, wa, ga), (_, _, gb) = dev[5][:2]
        result = determinism(wa, ga, gb)
        print("Development determinism", json.dumps(result, indent=1), flush=True)
        if fresh_digest(p.DEV_WORLDS[0]) != digest(frozen(ga)):
            raise ValueError("Fresh process differs")
        return
    OUT.mkdir(parents=True, exist_ok=True)
    earth_rows, earth_diff = earth(scales)
    res = run_worlds(RESERVED, scales, True)
    with ProcessPoolExecutor(len(RESERVED)) as pool:
        det = dict(pool.map(determinism_job, range(len(RESERVED))))
    print("Determinism", {k: v["passed"] for k, v in det.items()}, flush=True)
    for name, rows in (("reserved_belts", res[0]), ("dev_belts", dev[0]), ("reserved_change", res[1]), ("dev_change", dev[1]),
                       ("geography", dev[2] + res[2]), ("coverage", dev[3] + res[3]), ("earth", earth_rows)):
        _write_csv(OUT / f"{name}.csv", rows)
    t.write_json(OUT / "results.json", dict(
        reserved=res[4], development=dev[4], determinism=det, loop_parity=parity, earth_parity=earth_diff,
        limits=dict(belt=BELT_LIMIT, jet=JET_LIMIT, reorder=TOL_REORDER, bearing=TOL_BEARING, wrap=TOL_WRAP), scales=scales))
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1e", python=sys.version, numpy=np.__version__,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        code={q.name: p.compute_sha256(q) for q in sorted(here.glob("*.py"))},
        inputs={str(q): p.compute_sha256(q) for q in RESERVED},
        outputs={str(q.relative_to(OUT)): p.compute_sha256(q) for q in sorted(OUT.rglob("*")) if q.is_file()}))
    print("Confirmed", {k: v["passed"] for k, v in res[4].items()})


if __name__ == "__main__":
    main("--check" in sys.argv)
