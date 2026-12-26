# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 2 of 1T-3. Fit and test the high-ground surface wind. See docs/atmosphere/1t3-mountain-edges.md."""
from dataclasses import asdict
import json
from pathlib import Path
import subprocess

import numpy as np

from . import mountain_1t3 as mountain, run_1t as t, run_1t3 as one, terrain_1t3 as terrain
from .run_1m import _write_csv

p, DAYS = t.p, one.DAYS
OUT = one.OUT / "stage2"
FAMILIES = mountain.FAMILIES


def stats(wind, ref, mask, ok):
    x, y = wind[:, :, mask], ref[:, :, mask]
    d = np.array([one.direction(*wind[k][:, mask], *ref[k][:, mask]) for k in range(4)])
    return dict(tiles=int(mask.sum()), directions=int(ok[:, mask].sum()), rmse=np.sqrt(((x - y)**2).sum(1).mean()),
                similarity=(x * y).sum() / np.sqrt((x**2).sum() * (y**2).sum()),
                direction=np.median(d[ok[:, mask]]) if ok[:, mask].any() else None,
                speed_bias=(np.hypot(x[:, 0], x[:, 1]) - np.hypot(y[:, 0], y[:, 1])).mean())


def interval(data, ref, a, b, mask):
    sq = lambda w: ((w - ref)[:, :, mask]**2).sum((0, 1))
    _, ids = np.unique(data["block"][mask], return_inverse=True)
    x, y = np.bincount(ids, sq(a)), np.bincount(ids, sq(b))
    pick = np.random.default_rng(13).multinomial(len(x), np.full(len(x), 1 / len(x)), 2000)
    return np.percentile(1 - np.sqrt((pick @ y) / (pick @ x)), (2.5, 97.5)).tolist()


def inherited(options):
    """The 14 atmospheric checks of 1T for each option, development worlds included."""
    original = t.fields

    def fields(dates, observed=False):
        p0, p3, u2 = t.o._base_fields(dates)
        off, _, _ = t.o.o1o.evaluate_ocean_coupled(dates, u2, t.O3, p.CFG, observed_ocean=observed)
        return {t.P0: p0, t.P3: p3, "off": off,
                **{n: {d: mountain.apply(dates[d][0], s, o) for d, s in off.items()} for n, o in options.items()}}

    t.fields = fields
    try:
        source = json.loads((t.o.OUT / "manifest.json").read_text())
        scales = json.loads((t.o.OUT / "results.json").read_text())["p3_scales"]
        world, cache, hashes = p.load_verified_1b_cache()
        ref = p.load_reference()
        grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
        f, obs = p.Frame(grid), p.reference_fields(ref, grid)
        for path in (p.Z850, t.o.SST_NPZ):
            hashes[str(path)] = p.compute_sha256(path)
        with np.load(p.Z850) as z:
            phi = p.interpolate(z["phi"], z["lat"], z["lon"], f.lat2, f.lon2)
        dev, jets = t._development(hashes, scales["lower"])
        if hashes != source["inputs"]:
            raise ValueError("Inputs differ from 1O")
        earth = {k: fields(d, k != t.PRIMARY) for k, d in inputs.items()}
        base = earth[t.PRIMARY]
        tables = dict(dev=dev, jets=jets, recovery=[], regressions=[], speeds=[])
        scores = {}
        for name, dates in base.items():
            for day in t.SUMMER_SIGN:
                jets.append(dict(candidate=name, world="Earth", day=day, added_easterly_ms=t.r5b.jet(
                    grid, base[t.P3][day], dates[day], day, scales["lower"])))
            scores[name] = p._score_candidate(name, {k: v[name] for k, v in earth.items()}, f, obs, phi)
        t.verify_control(scores["off"]["regions"])
        return {n: t.evaluate(n, scores, dev, tables, scales) for n in ("off", *options)}, tables
    finally:
        t.fields = original


def main():
    if OUT.exists():
        raise FileExistsError(OUT)
    data = one.load()
    broad, scale, ref = data["broad"], data["scales"]["surface"], data["season"]
    grid = data["grid"]
    edge, high = data["groups"]["mountain edge"], data["groups"]["mountainous"]

    def wind(option):
        s = {d: mountain.apply(grid, data["o3"][d], option).surface for d in DAYS}
        return np.array([[broad.sample(c) * scale for c in (s[d].u, s[d].v)] for d in DAYS])

    winds = {o: wind(o) for family in FAMILIES.values() for o in family}
    o3 = data["model"]
    if not np.allclose(winds[mountain.Mountain()], o3, atol=1e-12):
        raise ValueError("O3 not reproduced")
    boxes = {k: p.region_mask(data["lat"], data["lon"], b) for k, b in one.RANGES.items()}
    rmse = lambda w, m: np.sqrt(((w - ref)[:, :, m]**2).sum(1).mean())
    rows, splits = [], {}
    for split, (fit, test) in dict(registered=("fit", "test"), reverse=("test", "fit"), pooled=("study", "study")).items():
        m = (edge | high) & data[fit]
        pick = {f: min(options, key=lambda o: rmse(winds[o], m)) for f, options in FAMILIES.items()}
        chosen = {"O3": o3, **{f: winds[o] for f, o in pick.items()}}
        ok = np.logical_and.reduce([[np.isfinite(one.direction(*w[k], *ref[k])) for k in range(4)] for w in chosen.values()])
        samples = {k: v & data[test] for k, v in data["groups"].items()}
        local = {k: b & samples["mountain edge"] for k, b in boxes.items()}
        samples.update({k: v for k, v in local.items() if v.sum() >= 50})
        table = {(f, n): stats(w, ref, x, ok) for f, w in chosen.items() for n, x in samples.items()}
        rows += [dict(split=split, family=f, sample=n, **v) for (f, n), v in table.items()]
        verdict = {}
        for f in list(FAMILIES)[1:]:
            a, s, b = (table[k, "mountain edge"] for k in ("O3", "slow only", f))
            names = list(samples)[4:]
            wins = sum(table[f, n]["rmse"] < table["O3", n]["rmse"] and table[f, n]["similarity"] > table["O3", n]["similarity"] for n in names)
            ci = interval(data, ref, o3, chosen[f], samples["mountain edge"])
            gain = 1 - b["rmse"] / a["rmse"]
            checks = dict(rmse=gain >= .10 and ci[0] > 0, similarity=b["similarity"] > max(a["similarity"], s["similarity"]),
                          direction=b["direction"] < a["direction"], ranges=wins >= 2 / 3 * len(names))
            verdict[f] = dict(gain=gain, interval=ci, wins=wins, of=len(names), checks=checks, passed=all(checks.values()))
        splits[split] = dict(options={f: asdict(o) for f, o in pick.items()}, verdict=verdict)
        if split == "pooled":
            final = pick
    atmosphere, tables = inherited({f: o for f, o in final.items()})
    passed = {f: all(splits[s]["verdict"][f]["passed"] for s in ("registered", "reverse")) and atmosphere[f]["passed"]
              for f in list(FAMILIES)[1:]}
    best = max((splits["pooled"]["verdict"][f]["gain"] for f, k in passed.items() if k), default=0)
    choice = next((f for f, k in passed.items() if k and splits["pooled"]["verdict"][f]["gain"] >= best - .01), None)

    # End to end against the tile-scale sample, with each half's local rule fitted on the other half.
    stage1 = json.loads((one.OUT / "results.json").read_text())["splits"]
    ends = []
    for split, (fit, test) in dict(registered=("fit", "test"), reverse=("test", "fit")).items():
        coef = stage1[split]["coefficients"]
        options = {"O3": mountain.Mountain(), **{f: mountain.Mountain(**splits[split]["options"][f]) for f in FAMILIES}}
        for f, o in options.items():
            for rule in ("none", "surface", "aloft"):
                w = one.apply(data, winds[o], terrain.LADDER[rule], np.array(list(coef[rule].values())), data["aloft_model"])
                masks = {k: v & data[test] for k, v in data["groups"].items()}
                ends += [dict(split=split, family=f, local=rule, **{k: v for k, v in r.items() if k != "rule"})
                         for r in one.error_table(data, {"x": w}, masks)]
    OUT.mkdir()
    for key, table in dict(broad=rows, end_to_end=ends, **tables).items():
        if table:
            _write_csv(OUT / f"{key}.csv", table)
    t.write_json(OUT / "results.json", json.loads(json.dumps(dict(choice=choice, passed=passed, splits=splits, atmosphere=atmosphere),
                                                               default=lambda v: v.item()).replace("Infinity", "null")))
    here = Path(__file__).parent
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1t3b", numpy=np.__version__,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        stage1=p.compute_sha256(one.OUT / "manifest.json"),
        code={n: p.compute_sha256(here / n) for n in ("run_1t3b.py", "mountain_1t3.py", "run_1t3.py", "terrain_1t3.py")},
        outputs={q.name: p.compute_sha256(q) for q in sorted(OUT.iterdir())}))
    print("choice", choice, passed)


if __name__ == "__main__":
    main()
