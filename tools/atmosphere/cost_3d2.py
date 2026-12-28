# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3D-2 part 3: export frozen inputs, match the C# port to Python, then time it. See docs/atmosphere/3d2-impacts.md.

export   fields and random draws for C#
small    parity on one year, for development
match    parity on the saved 20 years and every forecast issue
time     five cold starts and 30 warm repeats, alone on the machine
"""
from __future__ import annotations

import json
from pathlib import Path
import pickle
import subprocess
import sys

import numpy as np

from . import births_3e as b, forecast_3d1 as fc, lifecycle_3c2 as f, regional_3a2 as reg3, run_3a as a, structure_3b as s, tracks_3a2 as t
from .calibrate_3e import EDGE, LIFE, NAMES, NORTH

OUT = Path(".local/atmosphere/3d2/cost")
DOC = Path("docs/atmosphere/3d2")
PROJECT = Path("tools/atmosphere/cost_3d2")
DLL = PROJECT/"bin/Release/net10.0/Cost.dll"
RULES = (*NAMES, *NORTH, *LIFE, *EDGE, "pole")
KNOTS = -10, 250
WARMUP = 40
YEARS = 20


def put(name, x, kind="<f8"):
    np.asarray(x).astype(kind).tofile(OUT/(name+".bin"))


def export():
    OUT.mkdir(parents=True, exist_ok=True)
    env, chances, band, rules = fc.load_frozen_inputs()
    assert rules.sea and rules.vent and rules.land and rules.post and env.world_seed == band.seed
    g = env.grid
    for name, x in dict(flow=env.winds.flow, seas=env.seas, tsl=env.bg._t_sl, psfc=env.bg._p_sfc, vort=env._vort, conv=env._conv,
                        pring=env._pring, land5=env.land_5deg, landf=g.land_frac, oceanf=g.ocean_frac).items():
        put(name, x)
    lows = fc.build_low_index(env, 0, YEARS, WARMUP)
    first, last = -WARMUP*24, YEARS*1440+337
    flat, offsets = [], [0]
    for h in range(first, last+1):
        mine, frozen = lows.get(h, []), env._lows_by_h.get(h, [])
        assert [(q[0], q[1], *q[4:]) for q in mine] == [tuple(q) for q in frozen], h
        flat.extend(mine)
        offsets.append(len(flat))
    put("lows", flat)
    put("lowoff", offsets, "<i8")
    put("phases", [[[[reg3.phase(band.seed, side, axis, wave, k) for k in range(*KNOTS)] for wave in (4, 7)]
                    for axis in ("east", "north")] for side in (False, True)])
    regions = list(chances.regions)
    cells, celloff, reps, memoff, members, z, size, openness, season = [], [0], [], [0], [], [], [], [], []
    for r in regions:
        pool, patch = chances.regions[r], chances.patch[r]
        for i, c in enumerate(pool.subcells):
            reps.append((c.rep.lon, c.rep.lat))
            members.extend((m.lon, m.lat) for m in c.members)
            memoff.append(len(members))
        z.append(patch[0])
        size.append(patch[1])
        openness.append(patch[2])
        season.append(chances.season[r])
        celloff.append(len(reps))
    for name, x in dict(reps=reps, members=members, z=np.concatenate(z), size=np.concatenate(size), openness=np.concatenate(openness),
                        season=np.concatenate(season)).items():
        put(name, x)
    put("celloff", celloff, "<i8")
    put("memoff", memoff, "<i8")
    per = b.TRIES["game"]/chances.total
    seed = env.world_seed
    mass = {(r, d): chances.mass(r, d).sum() for r in regions for d in range(60)}
    draws = sorted((*fc.fb.make_opportunity(seed, r, day)[::-1], r, day) for day in range(-WARMUP, YEARS*60) for r in regions)
    draws.sort(key=lambda q: (q[0], q[2], q[1]))
    place = {r: i for i, r in enumerate(regions)}
    rows, traits = [], []
    for tick, oid, r, day in draws:
        u = fc.fb.draw_unit(seed, tick, r, oid, "opp")
        n = -1
        if u < min(.95, per*mass[r, day % 60]):
            n = len(traits)
            d = f.hashlib.blake2b(f"{int(seed)}|{oid}|spell".encode(), digest_size=12).digest()
            o1, o2 = fc.drift_components(seed, oid)
            traits.append(np.concatenate([[fc.fb.draw_unit(seed, tick, r, oid, "loc"), fc.fb.draw_unit(seed, tick, r, oid, "tile"),
                                           s.storm_vigour(seed, oid), f.lifespan(seed, oid, rules), s._seeded_unit(seed, oid, "r_outer0")],
                                          [int.from_bytes(d[4*i:4*i+4], "big")/2**32 for i in range(3)], o1.ravel(), o2.ravel()]))
        rows.append((tick, place[r], int(oid), n, u))
    put("drawtick", [q[0] for q in rows], "<i8")
    put("drawreg", [q[1] for q in rows], "<i8")
    put("drawid", np.array([q[2] for q in rows], dtype=np.uint64), "<u8")
    put("drawtrait", [q[3] for q in rows], "<i8")
    put("drawu", [q[4] for q in rows])
    put("traits", traits)
    put("scalars", [per, g.config.grid_deg, first, KNOTS[0], KNOTS[1]-KNOTS[0], chances.late, *(getattr(rules, k) for k in RULES)])
    # The full Earth tile list in the 1.1 harness format, so both versions run on the same world.
    world, _, _ = a.p.load_verified_1b_cache()
    winter, summer = b.cl.temperatures(world, a.p.load_reference(), "all")
    n = len(world.lat_deg)
    span = np.sqrt(4*np.pi/n/.866)
    with (OUT/"earth-1.1.tsv").open("w") as out:
        out.write(f"# seed {seed} span {span*100:.6f} tiles {n}\n")
        for side in "NS":
            out.write(side+" "+" ".join(["0"]*360)+"\n")
        out.write("header\n")
        for i in range(n):
            kind = "L" if world.is_land[i] else "O" if world.is_ocean[i] else "W"
            lat = world.lat_deg[i]
            out.write("\t".join(map(str, (i, world.lon_deg[i], lat, lat, kind, winter[i], summer[i], 0, 0, 0, 0, world.elevation_m[i])))+"\n")
    print("exported", len(rows), "draws,", len(traits), "candidates,", len(flat), "low-hours,",
          round(sum(p.stat().st_size for p in OUT.glob("*.bin"))/2**20, 1), "MiB")


def build():
    subprocess.run([a.DOTNET, "build", PROJECT, "-c", "Release", "-v", "q", "--nologo"], check=True)


def compare(years):
    """Python's saved tracks and issues against the port."""
    subprocess.run([a.DOTNET, DLL, "dump", OUT, str(years)], check=True)
    with (fc.OUT/"actual_y0_19.pkl").open("rb") as g:
        saved = pickle.load(g)
    paths = {int(k): v for k, v in saved["paths"].items() if saved["meta"][k]["birth_year"] < years}
    meta = {int(k): v for k, v in saved["meta"].items()}
    ids, lens, deaths = (np.fromfile(OUT/(n+".out"), k) for n, k in (("ids", "<u8"), ("lens", "<i8"), ("deaths", "<i8")))
    rows = np.fromfile(OUT/"rows.out", "<f8").reshape(-1, 7)
    ours, at = {}, 0
    for i, n, d in zip(ids.tolist(), lens.tolist(), deaths.tolist()):
        ours[i], at = (rows[at:at+n], d), at+n
    both = sorted(paths.keys() & ours.keys())
    same_length = [k for k in both if len(ours[k][0]) == len(paths[k])]
    away, wind, size = [], [], []
    for k in both:
        p, q = paths[k], ours[k][0]
        n = min(len(p), len(q))
        x, y, v, r = (np.array([row[c] for row in p[:n]]) for c in ("lon", "lat", "v_max", "r_outer"))
        away.append(np.degrees(a.displacement(x, y, q[:n, 0], q[:n, 1])[0]).max())
        wind.append(abs(v-q[:n, 4]).max())
        size.append(abs(r-q[:n, 5]).max())
    merged = sum((ours[k][1] != -2**63) != meta[k]["merged"] for k in both)
    with (fc.OUT/"issues_extrapolate_systems.pkl").open("rb") as g:
        issues = {(int(k), tk): v for (k, tk), v in pickle.load(g).items() if int(k) in paths}
    heads = np.fromfile(OUT/"issueheads.out", "<u8").reshape(-1, 3)
    body = np.fromfile(OUT/"issuerows.out", "<f8").reshape(-1, 5)
    at, got = 0, {}
    for k, tk, n in heads.tolist():
        got[k, tk], at = body[at:at+n], at+n
    shared = [k for k in issues if k in got and k[0] in set(same_length)]
    f_same, f_away, f_gale = 0, [], []
    for k in shared:
        p, q = issues[k], got[k]
        f_same += len(p) == len(q)
        n = min(len(p), len(q))
        f_away.append(np.degrees(a.displacement(*(np.array([r[c] for r in p[:n]]) for c in ("lon", "lat")), q[:n, 0], q[:n, 1])[0]).max())
        f_gale.append(abs(np.array([r["r_gale"] for r in p[:n]])-q[:n, 4]).max())
    top = lambda x: float(np.max(x)) if len(x) else float("nan")
    out = dict(years=years, python_storms=len(paths), port_storms=len(ours), shared=len(both), same_length=len(same_length), merge_mismatch=merged,
               track_max_deg=top(away), track_p999_deg=float(np.percentile(away, 99.9)), wind_max_ms=top(wind), size_max_deg=top(size),
               python_issues=len(issues), port_issues=len(got), issues_compared=len(shared), issues_same_length=f_same,
               issue_max_deg=top(f_away), issue_p999_deg=float(np.percentile(f_away, 99.9)), issue_gale_max_deg=top(f_gale))
    out["passed"] = bool(len(paths) == len(ours) == len(both) and merged == 0 and len(same_length) >= .995*len(both)
                         and out["track_p999_deg"] <= 1e-6 and out["track_max_deg"] <= .05 and len(issues) == len(got)
                         and f_same >= .995*len(shared) and out["issue_p999_deg"] <= 1e-6 and out["issue_max_deg"] <= .05)
    return out


def match():
    build()
    out = compare(YEARS)
    DOC.mkdir(parents=True, exist_ok=True)
    (DOC/"port-match.json").write_text(json.dumps(out, indent=2)+"\n")
    print(json.dumps(out, indent=2))


def time():
    assert json.loads((DOC/"port-match.json").read_text())["passed"], "match first"
    go = lambda *x: json.loads(subprocess.run([a.DOTNET, DLL, *map(str, x)], check=True, capture_output=True, text=True).stdout)
    cold = [go("cold", OUT) for _ in range(5)]
    old_cold = [go("cold11", OUT/"earth-1.1.tsv") for _ in range(5)]
    out = dict(cold=cold, cold11=old_cold, warm=go("warm", OUT, 30), warm11=go("warm11", OUT/"earth-1.1.tsv", 30))
    (DOC/"cost.json").write_text(json.dumps(out, indent=2)+"\n")
    print(json.dumps(out, indent=2))


if __name__ == "__main__":
    dict(export=export, build=build, small=lambda: (build(), print(json.dumps(compare(1), indent=2))), match=match, time=time)[sys.argv[1]]()
