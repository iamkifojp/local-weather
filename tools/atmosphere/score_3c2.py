# SPDX-License-Identifier: GPL-3.0-or-later
"""Registered 3C-2 measures from saved tracks."""
from collections import Counter, defaultdict
from concurrent.futures import ProcessPoolExecutor
import csv
import gzip
from itertools import pairwise
import json
import pickle

import numpy as np
from PIL import Image, ImageDraw

from . import formation_3c1 as birth, run_3a as a, run_3c as old, structure_3b as s, tracks_3a2 as t
from .maps_3c import INK, basin, panel
from .render_2a import _font
from .run_3b import _turn_summary
from .run_3c2 import ARMS, DOC, OUT, REHEARSE, label

LOSS = ("cold", "shear", "dry", "land")
BOXES = ("NW Pacific", "NE Pacific", "N Atlantic", "N Indian", "SW Indian", "Australia", "SW Pacific")
mean = lambda v: float(np.mean(v)) if len(v) else None
med = lambda v: float(np.median(v)) if len(v) else None
hours = lambda p: (p[-1]["tick"]-p[0]["tick"])/t.HOUR
wind = lambda r: r.get("v_max", r["strength"]*50)


def falls(rows):
    return [i for i, (p, q) in enumerate(pairwise(rows), 1) if p.get("land", 0) < .5 <= q.get("land", 0)]


def storm(sid, rows, detail=True):
    """One storm, active rows only."""
    v = [wind(r) for r in rows]
    n = max(range(len(v)), key=v.__getitem__)
    hit = falls(rows)
    out = dict(id=sid, life=hours(rows), end=rows[-1].get("reason", ""), peak=v[n], peak_h=(rows[n]["tick"]-rows[0]["tick"])/t.HOUR,
               never=v[n] <= 14.001, landfalls=len(hit), temperate=any(abs(rows[i]["lat"]) >= 30 for i in hit),
               reach30=any(abs(r["lat"]) >= 30 for r in rows), end_lat=abs(rows[-1]["lat"]))
    if not detail:
        return out
    after = rows[n:n+5]
    out["fall24"] = v[n]-wind(after[-1]) if len(after) == 5 else None
    total = {k: sum(r.get("loss_"+k, 0) for r in rows[n:-1]) for k in LOSS}
    out["cause"] = ("meeting" if rows[-1]["reason"] == "meeting" else "limit" if rows[-1]["reason"] == "limit" else
                    max(total, key=total.get) if sum(total.values()) else "none")
    gains = []
    for i, (p, q) in enumerate(pairwise(rows), 1):
        if p.get("land", 0) >= .5 > q.get("land", 0):
            gains.append(max(v[i:])-v[i])
    out["reentry"], out["gain"], out["recovered"] = len(gains), max(gains, default=0), any(g >= 2 for g in gains)
    out["radius"] = max(r.get("r_outer", 0) for r in rows)
    r = rows[n]
    out["deficit"] = s.build_profile(v[n], r["r_outer"], r["lat"], r["front_phase"], r["land"], r["q_env"], r["p_env"]).dp_centre_hpa if "p_env" in r else None
    return out


def summary(rows, full=None):
    get = lambda k: [r[k] for r in rows if r.get(k) is not None]
    out = dict(n=len(rows), life_mean=mean(get("life")), life_med=med(get("life")), alive48=mean([r["life"] >= 48-1e-9 for r in rows]),
               alive120=mean([r["life"] >= 120-1e-9 for r in rows]), limit=mean([r["end"] == "limit" for r in rows]),
               never=mean(get("never")), peak_med=med(get("peak")), peak_p90=float(np.percentile(get("peak"), 90)),
               peak_h=med(get("peak_h")), landfall=mean([r["landfalls"] > 0 for r in rows]),
               repeat=mean([r["landfalls"] > 1 for r in rows]), temperate=mean(get("temperate")), reach30=mean(get("reach30")),
               end_lat=med(get("end_lat")))
    if "cause" in rows[0]:
        out.update(fall24=med(get("fall24")), deficit=med(get("deficit")), radius=med(get("radius")),
                   reentry=sum(r["reentry"] > 0 for r in rows), recovered=sum(r["recovered"] for r in rows))
        count = Counter(r["cause"] for r in rows)
        out.update({"by_"+k: count[k] for k in (*LOSS, "meeting", "limit", "none")})
    return out


def ends(full, rule):
    """Life in hours for alternate endpoints on unchanged wind."""
    v = [r["v_max"] for r in full]
    for i in range(53):
        if v[i] < 7.5 if rule == "7.5" else v[i] < 10 and v[i+1] < 10 and v[i+2] < 10:
            return i*6
    return 336


def crossing(world, arm, sid, rows, full):
    sign = np.sign(rows[0]["lat"])
    live = [r for r in rows if r["lat"]*sign < 0]
    if not live and not any(r["lat"]*sign < 0 for r in full):
        return None
    return dict(world=world, arm=arm, id=sid, live=bool(live), start_lat=rows[0]["lat"],
                hours_beyond=(live[-1]["tick"]-live[0]["tick"])/t.HOUR if live else 0,
                furthest=max((abs(r["lat"]) for r in live), default=0), peak_beyond=max((wind(r) for r in live), default=0),
                gain_beyond=max((wind(r) for r in live), default=0)-(wind(live[0]) if live else 0),
                landfall_beyond=bool(live) and len(falls(live)) > 0)


def load(name):
    with gzip.open(OUT/(name+".pkl.gz"), "rb") as g:
        return pickle.load(g)


def generated(world):
    data, tables = load(world), defaultdict(list)
    births = data["births"]
    scored = [k for k in births if births[k][2] >= 0]
    earlier = {}
    for rules, trail in ARMS:
        arm = label(rules, trail)
        paths, full = data["tracks"][arm], data["full"][arm]
        rows = [storm(k, paths[k]) for k in scored]
        tables["storms"].extend(dict(world=world, arm=arm, **r) for r in rows)
        audits = []
        for k in births:
            if births[k][2] < 0 and paths[k][-1]["tick"] <= 0:
                continue
            r = birth.inspect_track_3c1(world, 0, k, paths[k], {})
            sign = np.sign(paths[k][0]["lat"])
            r["crossing"] = any(q["lat"]*sign < 0 for q in full[k])
            audits.append(r)
            c = crossing(world, arm, k, paths[k], full[k])
            if c:
                tables["crossings"].append(c)
        turn = _turn_summary(audits, 0)[0]
        close = birth.find_spacing_violations(paths, data["surface"])
        close = [c for c in close if births[c[0]][2] >= 0]
        tables["conflicts"].extend(dict(world=world, arm=arm, id=x, living=y, degrees=d) for x, y, d in close)
        tables["coupled"].append(dict(world=world, arm=arm, passes=data["passes"][arm], **summary(rows),
            conflicts=len({c[0] for c in close}),
            alive120_clear=mean([r["life"] >= 120-1e-9 for r in rows if r["id"] not in {c[0] for c in close}]), crossings=sum(r["crossing"] for r in audits),
            bad=sum(r["invalid"] or r["jump"] or r["osc"] or r["land_gain"] for r in audits),
            speed=max(r["peak_speed"] for r in audits), five_days=turn["five_days"], turns=turn["fraction"],
            spread=turn["spread"], variety=turn["variety"]))
        for rule in ("7.5", "12h"):
            z = [ends(full[k], rule) for k in scored]
            z0 = [next(r["age"] for r in full[k] if r["reason"]) for k in scored]
            tables["endpoint"].append(dict(world=world, arm=arm, rule=rule, life_10=med(z0), life_alt=med(z), mean_gain=mean(np.subtract(z, z0)),
                                           alive120_10=mean([q >= 120 for q in z0]), alive120_alt=mean([q >= 120 for q in z])))
    for arm, paths in data["matched"].items():
        act = {k: p[:next(i+1 for i, r in enumerate(p) if r["reason"])] for k, p in paths.items()}
        tables["matched"].append(dict(world=world, rule=arm, **summary([storm(k, p, arm != "1.1 rule") for k, p in act.items()])))
    prior = old.load(world)["tracks"]
    for arm in ("1.1", "both"):
        rows = [storm(k, p, False) for k, p in prior[arm].items() if 0 <= p[0]["tick"] < 3*t.YEAR]
        tables["earlier"].append(dict(world=world, arm="1.1" if arm == "1.1" else "3C both", **summary(rows)))
        earlier[arm] = [p for p in prior[arm].values() if 0 <= p[0]["tick"] < 3*t.YEAR]
    curves = []
    if not REHEARSE:
        old_p, new_p = data["tracks"]["control_both"], data["tracks"]["full_both"]
        gain = {k: hours(new_p[k])-hours(old_p[k]) for k in scored}
        coast = {k: max((wind(new_p[k][i]) for i in falls(new_p[k]) if abs(new_p[k][i]["lat"]) >= 30), default=0) for k in scored}
        rise = {k: storm(k, new_p[k])["gain"] for k in scored}
        for kind, score in (("longest gain", gain), ("largest loss", {k: -v for k, v in gain.items()}),
                            ("temperate landfall", coast), ("recovery after land", rise)):
            k = min(scored, key=lambda z: (-score[z], int(z)))
            tables["examples"].append(dict(world=world, kind=kind, id=k, value=score[k], lon=births[k][0], lat=births[k][1],
                **{n+z: storm(k, p[k])[z] for n, p in (("control_", old_p), ("full_", new_p)) for z in ("life", "peak", "cause", "end_lat", "landfalls")}))
            curves.append((world, kind, k, [[(wind(r), r.get("land", 0)) for r in p[k]] for p in (old_p, new_p)]))
    maps = [panel(data["mask"], p, (-180, 180, -60, 60), (520, 220)) for p in
            (earlier["1.1"], *([data["tracks"][x][k] for k in scored] for x in ("control_both", "control_both" if REHEARSE else "full_both")))]
    return world, tables, maps, curves


def earth(name):
    data, tables = load(name), defaultdict(list)
    obs = data["obs"]
    truth = {k: dict(land=bool(falls(r)), wind=[(q["tick"]-r[0]["tick"])/t.HOUR for q in r if q["kt"] and float(q["kt"]) >= 20],
                     peak=max((float(q["kt"])*.514444 for q in r if q["kt"]), default=None)) for k, r in obs.items()}
    arms = dict(data["tracks"])
    if name == "Earth-both":
        saved = old.load("Earth")["tracks"]
        arms.update({"1.1": saved["1.1"], "3C both, old clock": saved["both"]})
    for arm, paths in arms.items():
        rows = [storm(k, p, arm in data["tracks"]) for k, p in paths.items()]
        by = {r["id"]: r for r in rows}
        errors = []
        for area in BOXES:
            ids = [k for k in obs if basin(obs[k][0]["lon"], obs[k][0]["lat"]) == area]
            bias = 100*(mean([by[k]["landfalls"] > 0 for k in ids])-mean([truth[k]["land"] for k in ids]))
            errors.append(abs(bias))
            tables["basins"].append(dict(arm=arm, basin=area, n=len(ids), observed=mean([truth[k]["land"] for k in ids]), bias_pp=bias,
                alive120=mean([by[k]["life"] >= 120 for k in ids]), observed120=mean([max(truth[k]["wind"]) >= 120 for k in ids if truth[k]["wind"]]),
                peak=med([by[k]["peak"] for k in ids]), observed_peak=med([truth[k]["peak"] for k in ids if truth[k]["peak"]])))
        ok = [k for k in obs if truth[k]["wind"]]
        row = dict(arm=arm, **summary(rows), landfall_mae=mean(errors), n_obs=len(ok))
        for h in (48, 120):
            row[f"obs{h}"] = mean([max(truth[k]["wind"]) >= h for k in ok])
            row[f"gap{h}"] = 100*(mean([by[k]["life"] >= h for k in ok])-row[f"obs{h}"])
        cross = [c for k in paths if (c := crossing("Earth", arm, k, paths[k], paths[k]))]
        tables["crossings"].extend(cross)
        row["live_crossings"] = len(cross)
        if arm in data["tracks"]:
            tables["storms"].extend(dict(world="Earth", arm=arm, **r) for r in rows)
            row["wake_cooled"] = mean([max(r["dt_wake"] for r in p) > .01 for p in paths.values()])
        tables["earth"].append(row)
    return name, tables, None, None


def save(name, rows, folder):
    keys = list(dict.fromkeys(k for r in rows for k in r))
    with (folder/(name+".csv")).open("w") as g:
        w = csv.DictWriter(g, keys, lineterminator="\n")
        w.writeheader()
        w.writerows(rows)


def gates(tables):
    c = {(r["world"], r["arm"]): r for r in tables["coupled"]}
    e = {r["arm"]: r for r in tables["earth"]}
    ref = {r["world"]: r for r in tables["earlier"] if r["arm"] == "1.1"}
    out = []
    add = lambda n, w, v, ok: out.append(dict(gate=n, world=w, value=v, passed=bool(ok)))
    for w in old.WORLDS:
        f, k = c[w, "full_both"], c[w, "control_both"]
        add("1 crossings", w, f["crossings"], f["crossings"] == 0)
        add("1 bad steps", w, f["bad"], f["bad"] == 0)
        add("1 speed", w, f["speed"], f["speed"] < 30)
        add("1 variety", w, f"{f['turns']:.3f} / {f['spread']:.2f}", f["variety"])
        add("2 alive120 gain pp", w, 100*(f["alive120"]-k["alive120"]), f["alive120"]-k["alive120"] >= .10)
        add("3 temperate landfall", w, f["temperate"], f["temperate"] >= .05)
        add("4 peak ratio", w, f["peak_med"]/k["peak_med"], .75 <= f["peak_med"]/k["peak_med"] <= 1.25)
        add("4 alive120 over 1.1 pp", w, 100*(f["alive120"]-ref[w]["alive120"]), f["alive120"]-ref[w]["alive120"] <= .20)
        add("4 at limit", w, f["limit"], f["limit"] <= .15)
    f, k = e["full_both"], e["control_both"]
    add("6 abs alive120 error change pp", "Earth", abs(f["gap120"])-abs(k["gap120"]), abs(f["gap120"]) <= abs(k["gap120"]))
    add("6 landfall MAE change pp", "Earth", f["landfall_mae"]-k["landfall_mae"], f["landfall_mae"]-k["landfall_mae"] <= 2)
    return out


def parity(tables):
    """The current rules must reproduce the accepted 3C-1b cohort before candidates are read."""
    with open("docs/atmosphere/3c1b/summary.csv") as g:
        want = {r["world"]: r for r in csv.DictReader(g) if r["arm"] == "dynamic_rate_both"}
    for r in tables["coupled"]:
        if r["arm"] == "control_both":
            w = want[r["world"]]
            assert (r["n"], r["five_days"], r["conflicts"]) == (int(w["settled_births"]), int(w["five_days"]), 0), r
            assert max(abs(r[k]-float(w[z])) for k, z in (("turns", "turn_fraction"), ("spread", "turn_spread"), ("speed", "peak_speed"))) < 1e-9, r
            print("parity", r["world"], "crossings", r["crossings"], "bad", r["bad"])


def main():
    DOC.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(5) as pool:
        jobs = [pool.submit(generated, w) for w in old.WORLDS]+[pool.submit(earth, n) for n in ("Earth-none", "Earth-both")]
        results = [j.result() for j in jobs]
    tables, img = defaultdict(list), Image.new("RGB", (3*532+12, 3*250+50), "white")
    d = ImageDraw.Draw(img)
    for i, k in enumerate(("1.1 (own births)", "current rules, trails", "new rules, trails")):
        d.text((12+532*i, 10), k, font=_font(18), fill=INK)
    for j, (name, part, maps, _) in enumerate(results):
        for k, rows in part.items():
            tables[k].extend(rows)
        for i, m in enumerate(maps or ()):
            d.text((12+532*i, 38+250*j), name, font=_font(13), fill=INK)
            img.paste(m, (12+532*i, 58+250*j))
    img.save(DOC/"tracks.png")
    parity(tables)
    cases = [c for r in results for c in r[3] or ()]
    if cases:
        pic = Image.new("RGB", (4*330+20, 3*230+50), "white")
        d = ImageDraw.Draw(pic)
        d.text((12, 8), "Wind, m/s, over 14 days   /   grey current rules, red new rules, dots over land", font=_font(17), fill=INK)
        for n, (world, kind, k, lines) in enumerate(cases):
            x, y = 20+330*(n % 4), 60+230*(n//4)
            d.text((x, y-18), f"{world}  {kind}", font=_font(12), fill=INK)
            d.rectangle((x, y, x+310, y+180), outline="#b9c6ce")
            d.line((x, y+180*(1-10/75), x+310, y+180*(1-10/75)), fill="#d9e1e6")
            for line, color in zip(lines, ("#8a979f", "#c0392b")):
                pts = [(x+i*310/56, y+180*(1-v/75)) for i, (v, _) in enumerate(line)]
                d.line(pts, fill=color, width=2)
                for (px, py), (_, land) in zip(pts, line):
                    if land >= .5:
                        d.ellipse((px-3, py-3, px+3, py+3), fill=color)
        pic.save(DOC/"examples.png")
    tables["gates"] = [] if REHEARSE else gates(tables)
    for k, rows in tables.items():
        if rows:
            save(k, rows, OUT if k == "storms" else DOC)
    for r in tables["gates"]:
        print(r)


if __name__ == "__main__":
    main()
