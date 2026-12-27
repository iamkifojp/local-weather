# SPDX-License-Identifier: GPL-3.0-or-later
"""Single-run offline runner for Stage 3B-1. See docs/atmosphere/3b-structure.md."""
from __future__ import annotations

from collections import defaultdict
import csv
import hashlib
import json
from itertools import combinations, pairwise
from math import hypot, isfinite
from pathlib import Path
from time import perf_counter
from xml.etree import ElementTree

import numpy as np

from . import calendar_3a2 as cal3
from .review_3a2 import gap
from . import run_3a as a
from . import structure_3b as s3b
from . import tracks_3a2 as t
from .trades_3a2 import OWN, SEEDS, Trade, rev

OUT = Path(".local/atmosphere/3b-review")
DOC = Path("docs/atmosphere/3b-review")

HASHED = (
    ".local/11g-typhoon/full-local-weather-11-dev.tsv",
    ".local/11g-typhoon/full-local-weather-11-dev-earth30.tsv",
    ".local/11g-typhoon/full-local-weather-11-dev-earth40.tsv",
    ".local/atmosphere/3a/tracks/11-dev.npz",
    ".local/atmosphere/3a/tracks/11-dev-earth30.npz",
    ".local/atmosphere/3a/tracks/11-dev-earth40.npz",
    ".local/atmosphere/3a/calendar/rolls.csv",
    ".local/atmosphere/2b/11-dev.tsv",
    ".local/atmosphere/2b/11-dev-earth30.tsv",
    ".local/atmosphere/2b/11-dev-earth40.tsv",
)

ABLATIONS = (
    s3b.EvolutionConfig("full"),
    s3b.EvolutionConfig("intensity_only", intensity_only=True),
    s3b.EvolutionConfig("no_warmth", use_warmth=False),
    s3b.EvolutionConfig("no_moisture", use_moisture=False),
    s3b.EvolutionConfig("no_shear", use_shear=False),
    s3b.EvolutionConfig("no_land", use_land=False),
    s3b.EvolutionConfig("no_inflow", use_inflow=False),
    s3b.EvolutionConfig("no_pressure", use_pressure=False),
    s3b.EvolutionConfig("no_latitude", use_latitude=False),
    s3b.EvolutionConfig("no_age", use_age=False),
    s3b.EvolutionConfig("no_frontal", use_frontal=False),
)


def _save_csv(name: str, rows: list[dict], folder: Path) -> None:
    folder.mkdir(parents=True, exist_ok=True)
    if not rows:
        return
    with (folder / f"{name}.csv").open("w", newline="") as f:
        w = csv.DictWriter(f, fieldnames=list(rows[0].keys()), lineterminator="\n")
        w.writeheader()
        w.writerows(rows)


def _verify_hashes() -> dict[str, str]:
    out = {}
    for p in HASHED:
        out[p] = hashlib.sha256(Path(p).read_bytes()).hexdigest()
    return out


def _load_rolls() -> dict[str, dict[str, tuple[float, float, int]]]:
    rolls: dict[str, dict[str, tuple[float, float, int]]] = defaultdict(dict)
    with Path(".local/atmosphere/3a/calendar/rolls.csv").open() as f:
        for r in csv.DictReader(f):
            if r["start"] == r["tick"]:
                rolls[r["world"]][r["id"]] = (float(r["lon"]), float(r["lat"]), int(r["start"]))
    return rolls


def _warm_births(env: s3b.WorldEnvironment, raw: dict[str, tuple[float, float, int]]) -> dict[str, tuple[float, float, int]]:
    out = {}
    for sid, (x, y, tk) in raw.items():
        if env.sea_2c_at(x, y, tk) >= 26.0:
            out[sid] = (x, y, tk)
    return out


def _run_ablations(envs: dict[str, s3b.WorldEnvironment], warm_fixed: dict[str, dict[str, tuple[float, float, int]]]) -> tuple[list[dict], list[dict]]:
    # Build one frozen 3A-2 path per warm birth (years 0..2) so every ablation runs on identical positions.
    fixed_paths: dict[tuple[str, str], list[tuple[float, float, int]]] = {}
    for w, env in envs.items():
        band = Trade(env.winds, "UV", OWN)
        for sid, birth in warm_fixed[w].items():
            if 0 <= birth[2] < 3 * s3b.YEAR:
                # 3A-2 strength governs lifetime, not the fixed UV blend or drift.
                raw = t.integrate(birth, env.winds, env.surface, .25, 2, rev.PACE, 1., 6,
                                  unrestricted=True, band=band)
                rows = cal3.active(cal3.replay(raw, env.surface, env.grid, env.seas))
                fixed_paths[w, sid] = [(r["lon"], r["lat"], r["tick"]) for r in rows]

    ab_rows = []
    class_rows = []
    base_metrics = None
    for cfg in ABLATIONS:
        peaks_v, peaks_r, end_r, finals_v, r_v_corr_x, r_v_corr_y, dps = [], [], [], [], [], [], []
        counts = defaultdict(int)
        for (w, sid), pos in fixed_paths.items():
            evo = s3b.evolve_fixed_path(envs[w], sid, pos, cfg)
            pv = max(r["v_max"] for r in evo)
            pr = max(r["r_outer"] for r in evo)
            pd = max(r["dp_centre"] for r in evo)
            peaks_v.append(pv)
            peaks_r.append(pr)
            end_r.append(evo[-1]["r_outer"])
            finals_v.append(evo[-1]["v_max"])
            dps.append(pd)
            r_v_corr_x.append(pv)
            r_v_corr_y.append(pr)
            if cfg.name == "full":
                size_cls = "compact" if pr < 4.8 else "broad"
                int_cls = "moderate" if pv < 38.0 else "intense"
                counts[f"{size_cls}_{int_cls}"] += 1
        corr = float(np.corrcoef(r_v_corr_x, r_v_corr_y)[0, 1]) if np.std(r_v_corr_y) > 1e-9 else 1.0
        row = dict(
            config=cfg.name, n=len(peaks_v),
            mean_peak_vmax=float(np.mean(peaks_v)), mean_peak_router=float(np.mean(peaks_r)),
            mean_end_router=float(np.mean(end_r)), mean_peak_dp=float(np.mean(dps)),
            vmax_router_corr=corr,
        )
        if base_metrics is None:
            base_metrics = row
            row["d_vmax"] = 0.0
            row["d_router"] = 0.0
            row["d_dp"] = 0.0
            for k in ("compact_moderate", "compact_intense", "broad_moderate", "broad_intense"):
                class_rows.append(dict(storm_class=k, count=counts[k]))
        else:
            row["d_vmax"] = row["mean_peak_vmax"] - base_metrics["mean_peak_vmax"]
            row["d_router"] = row["mean_peak_router"] - base_metrics["mean_peak_router"]
            row["d_dp"] = row["mean_peak_dp"] - base_metrics["mean_peak_dp"]
        ab_rows.append(row)
    return ab_rows, class_rows


def _inspect_coupled(world: str, seed: int, sid: str, rows: list[dict], fastest: dict) -> dict:
    # Stop at first active end reason.
    last = next(i for i, r in enumerate(rows) if r["reason"])
    act = rows[: last + 1]
    start_lat = act[0]["lat"]
    crossing = any(r["lat"] * start_lat < 0 for r in rows)
    live_cross = any(r["lat"] * start_lat < 0 for r in act)
    reversals = [i for i, (p, q) in enumerate(pairwise(act[:-1])) if p["u"] * q["u"] < 0]
    osc = any(k - i < 4 for i, k in zip(reversals, reversals[2:]))
    invalid = any(not isfinite(r[k]) for r in act for k in ("lon", "lat", "u", "v", "strength"))
    jump = any(t.distance(p, q) > 30 * t.PHYSICAL * (q["tick"] - p["tick"]) / t.HOUR + 1e-8
               for p, q in pairwise(rows))
    land_gain = any(
        p.get("land", 0.0) == 1.0 and q.get("v_max", q["strength"] * 50.0) > p.get("v_max", p["strength"] * 50.0) + 1e-9
        for p, q in pairwise(act)
    )
    peak_speed = max(hypot(r["u"], r["v"]) for r in act)
    turn = next((abs(q["belt"]) for p, q in pairwise(act[:-1]) if p["u"] < 0 <= q["u"]), "")
    west48 = ((act[8]["lon"] - act[0]["lon"] + 180.0) % 360.0 - 180.0) < 0 if len(act) > 8 else None
    fast = any(hypot(r["u"], r["v"]) * t.PHYSICAL > fastest.get(rev.band(r["lat"]), np.inf) + 1e-8 for r in act[:-1])
    return dict(
        seed=seed, world=world, id=sid, hemi="N" if start_lat > 0 else "S",
        hours=6 * last, end=act[-1]["reason"], alive120=last >= 20,
        turn=turn, crossing=crossing, live_cross=live_cross, osc=osc, invalid=invalid,
        jump=jump, land_gain=land_gain, peak_speed=peak_speed, west48=west48, fast=fast,
        max_vmax=max(r.get("v_max", r["strength"] * 50.0) for r in act),
        max_router=max(r.get("r_outer", 0.0) for r in act),
    )


def _turn_summary(audits: list[dict], seed: int) -> list[dict]:
    out = []
    for world in sorted({r["world"] for r in audits}):
        for hemi in ("all", "N", "S"):
            grp = [r for r in audits if r["world"] == world and (hemi == "all" or r["hemi"] == hemi) and r["alive120"]]
            turns = [float(r["turn"]) for r in grp if r["turn"] != ""]
            frac = len(turns) / len(grp) if grp else 0.0
            spread = float(np.percentile(turns, 90) - np.percentile(turns, 10)) if len(turns) >= 2 else 0.0
            small = len(grp) < 20
            ok = (not small) and (0.15 <= frac <= 0.85) and (spread >= 6.0)
            out.append(dict(seed=seed, world=world, hemisphere=hemi, five_days=len(grp),
                            turns=len(turns), fraction=frac, spread=spread, too_small=small, variety=ok))
    return out


def _run_coupled(envs: dict[str, s3b.WorldEnvironment], warm_all: dict[str, dict[str, tuple[float, float, int]]]):
    controls = t.calendar()
    fastest = {w: rev.reference_speed(controls[w]) for w in envs}
    seed_rows, turn_rows, west_rows = [], [], []
    settled_audits = []

    # 1. Seam & cold reverse replay on world seed for each world.
    for w, env in envs.items():
        b_seam = Trade(env.winds, "UV", OWN)
        for y in (-20, -12, 0, 12, 20):
            for tk in (-1, s3b.YEAR):
                assert np.max(abs(np.subtract(*[b_seam.sample(x, y, tk)[1] for x in (-180, 180)]))) < 1e-8
        sample_ids = [sid for sid, b in warm_all[w].items() if 0 <= b[2] < s3b.YEAR][:10]
        replay = {sid: s3b.integrate_coupled(env, sid, warm_all[w][sid], OWN, band=b_seam) for sid in sample_ids}
        b_cold = Trade(env.winds, "UV", OWN)
        for sid in reversed(sample_ids):
            cold = s3b.integrate_coupled(env, sid, warm_all[w][sid], OWN, band=b_cold)
            for p, q in zip(replay[sid], cold, strict=True):
                assert all(p[k] == q[k] or (k == "sea" and np.isnan(p[k]) and np.isnan(q[k])) for k in p)

    # 2. Settled calendar on world seed (OWN), years -1..2 using calendar_3a2.settle.
    for w, env in envs.items():
        band = Trade(env.winds, "UV", OWN)
        live = {}
        for sid, birth in warm_all[w].items():
            full = s3b.integrate_coupled(env, sid, birth, OWN, band=band, unrestricted=True)
            live[sid] = cal3.active(full)
        blocked, deaths = cal3.settle(live, env.surface)
        for sid in sorted(set(live) - set(blocked)):
            yr = warm_all[w][sid][2] // s3b.YEAR
            if not (-1 <= yr <= 2):
                continue
            rows = cal3.clipped(live[sid], deaths.get(sid), env.surface)
            if yr == -1 and rows[-1]["tick"] <= 0:
                continue
            settled_audits.append(_inspect_coupled(w, OWN, sid, rows, fastest[w]))

    # 3. 21 seeds on warm fixed births (years 0..2), repeated in years 0..2 for day-5 separation.
    for seed in SEEDS:
        audits = []
        sep_vals = []
        for w, env in envs.items():
            band = Trade(env.winds, "UV", seed)
            for sid, birth in warm_all[w].items():
                yr = birth[2] // s3b.YEAR
                if not (0 <= yr <= 2):
                    continue
                ends = {}
                for rep_yr in range(3):
                    tk = birth[2] % s3b.YEAR + rep_yr * s3b.YEAR
                    rows = s3b.integrate_coupled(env, sid, (birth[0], birth[1], tk), seed, band=band, unrestricted=True)
                    last = next(i for i, r in enumerate(rows) if r["reason"])
                    if rep_yr == yr:
                        audits.append(_inspect_coupled(w, seed, sid, rows, fastest[w]))
                    if last >= 20:
                        ends[rep_yr] = (rows[20]["lon"], rows[20]["lat"])
                if len(ends) == 3:
                    for i, j in combinations(range(3), 2):
                        sep_vals.append(gap(ends[i], ends[j]))
        turns = _turn_summary(audits, seed)
        turn_rows.extend(turns)
        pooled = [r for r in turns if r["hemisphere"] == "all"]
        cross_all = sum(r["crossing"] for r in audits)
        live_all = sum(r["live_cross"] for r in audits)
        peak = max(r["peak_speed"] for r in audits)
        med_sep = float(np.median(sep_vals)) if sep_vals else 0.0
        bad_inv = sum(r["invalid"] or r["jump"] or r["osc"] or r["land_gain"] for r in audits)
        var_ok = all(r["variety"] for r in pooled)
        passed = (cross_all == 0) and (peak < 30.0 - 1e-9) and (med_sep >= 4.0) and (bad_inv == 0) and var_ok
        seed_rows.append(dict(
            seed=seed, n=len(audits), crossings=cross_all, live_cross=live_all,
            median_sep=med_sep, pairs=len(sep_vals), peak_speed=peak,
            jumps=sum(r["jump"] for r in audits), bad_safeguard=bad_inv, variety_ok=var_ok, passed=passed,
        ))
        if seed == OWN:
            for w in sorted(envs):
                grp = [r for r in audits if r["world"] == w and r["west48"] is not None]
                west_rows.append(dict(
                    world=w, alive48=len(grp),
                    west48=float(np.mean([r["west48"] for r in grp])) if grp else 0.0,
                ))

    settled_turns = _turn_summary(settled_audits, OWN)
    marks = [
        dict(check="settled_jumps_zero", value=sum(r["jump"] for r in settled_audits),
             passed=all(not r["jump"] for r in settled_audits)),
        dict(check="settled_crossings_zero", value=sum(r["crossing"] for r in settled_audits),
             passed=all(not r["crossing"] for r in settled_audits)),
        dict(check="settled_safeguards_zero", value=sum(r["invalid"] or r["jump"] or r["osc"] or r["land_gain"] for r in settled_audits),
             passed=all(not (r["invalid"] or r["jump"] or r["osc"] or r["land_gain"]) for r in settled_audits)),
        dict(check="settled_peak_below_30", value=max(r["peak_speed"] for r in settled_audits),
             passed=max(r["peak_speed"] for r in settled_audits) < 30.0),
        dict(check="settled_pooled_variety", value=sum(r["variety"] for r in settled_turns if r["hemisphere"] == "all"),
             passed=all(r["variety"] for r in settled_turns if r["hemisphere"] == "all")),
        dict(check="fixed_21seeds_all_passed", value=sum(r["passed"] for r in seed_rows),
             passed=all(r["passed"] for r in seed_rows)),
        dict(check="fixed_min_sep_ge_4", value=min(r["median_sep"] for r in seed_rows),
             passed=min(r["median_sep"] for r in seed_rows) >= 4.0),
    ]
    return marks, seed_rows, turn_rows, west_rows, settled_turns


def _draw_canonical_svg() -> None:
    fx = s3b.canonical_fixtures()
    names = list(fx.keys())
    colors = ["#0b7285", "#c92a2a", "#2b8a3e", "#d9480f", "#5c940d", "#5f3dc4"]
    svg = [
        '<svg xmlns="http://www.w3.org/2000/svg" width="1260" height="520" viewBox="0 0 1260 520">',
        '<rect width="100%" height="100%" fill="#faf9f4"/>',
        '<style>text{font:14px Helvetica,Arial,sans-serif;fill:#173e4c}.ax{stroke:#9ab;stroke-width:1}</style>',
        '<text x="30" y="34" style="font-size:22px;font-weight:bold">3B-1 Canonical Storm Profiles (Tapered Holland + Gradient-Wind ΔP)</text>',
        '<text x="30" y="56">Left: tangential wind V_t(r) m/s. Right: pressure deficit ΔP(r) hPa. Strictly zero beyond r_outer.</text>',
    ]
    # Left plot: wind; Right plot: pressure deficit.
    for p_idx, (title, x0, ymax, fn) in enumerate((
        ("Tangential wind (m/s)", 70, 65.0, lambda p, r: s3b.tangential_wind(r, p.v_max, p.r_max, p.r_outer, p.holland_b)),
        ("Pressure deficit ΔP (hPa)", 680, 120.0, lambda p, r: s3b.pressure_deficit_at(p, r)),
    )):
        w, h, y0 = 510, 320, 100
        svg.append(f'<text x="{x0}" y="{y0 - 12}" style="font-weight:bold">{title}</text>')
        svg.append(f'<rect x="{x0}" y="{y0}" width="{w}" height="{h}" fill="#ffffff" stroke="#ccd"/>')
        for frac in (0.0, 0.25, 0.5, 0.75, 1.0):
            yy = y0 + h * (1 - frac)
            svg.append(f'<line x1="{x0}" y1="{yy:.1f}" x2="{x0+w}" y2="{yy:.1f}" stroke="#eef"/>')
            svg.append(f'<text x="{x0-8}" y="{yy+5:.1f}" text-anchor="end">{ymax*frac:.0f}</text>')
        for rdeg in range(0, 11, 2):
            xx = x0 + w * rdeg / 10.0
            svg.append(f'<text x="{xx:.1f}" y="{y0+h+20}" text-anchor="middle">{rdeg}°</text>')
        for idx, name in enumerate(names):
            prof = fx[name]
            pts = []
            for k in range(101):
                rdeg = 10.0 * k / 100.0
                val = min(ymax, fn(prof, rdeg))
                pts.append(f"{x0 + w * rdeg / 10.0:.1f},{y0 + h * (1 - val / ymax):.1f}")
            svg.append(f'<polyline points="{" ".join(pts)}" fill="none" stroke="{colors[idx]}" stroke-width="2.2"/>')
    # Legend
    for idx, name in enumerate(names):
        p = fx[name]
        lx = 70 + (idx % 3) * 390
        ly = 468 + (idx // 3) * 24
        svg.append(f'<line x1="{lx}" y1="{ly-5}" x2="{lx+24}" y2="{ly-5}" stroke="{colors[idx]}" stroke-width="3"/>')
        svg.append(f'<text x="{lx+30}" y="{ly}">{name}: V={p.v_max:.0f} m/s, R={p.r_outer:.1f}°, ΔP={p.dp_centre_hpa:.1f} hPa</text>')
    svg.append('</svg>')
    content = "\n".join(svg)
    ElementTree.fromstring(content)
    (DOC / "canonical.svg").write_text(content)


def _draw_lifecycle_svg() -> None:
    fx = s3b.lifecycle_fixtures()
    lc, br, dc = fx["lifecycle"], fx["broad_rain"], fx["dry_cutoff"]
    svg = [
        '<svg xmlns="http://www.w3.org/2000/svg" width="1260" height="440" viewBox="0 0 1260 440">',
        '<rect width="100%" height="100%" fill="#faf9f4"/>',
        '<style>text{font:13px Helvetica,Arial,sans-serif;fill:#173e4c}</style>',
        '<text x="28" y="32" style="font-size:21px;font-weight:bold">3B-1 Lifecycle, Broad Post-Tropical Rain, and Dry Cutoff</text>',
    ]
    panels = (
        ("Full lifecycle (intensify → land → re-enter → ET)", lc, "age_h", 260.0, [
            ("v_max (m/s)", "#c92a2a", 65.0),
            ("r_outer (° ×5)", "#0b7285", 65.0),
            ("dp_centre (hPa ×0.5)", "#5f3dc4", 65.0),
        ]),
        ("Weakening core + persistent broad rain", br, "age_h", 120.0, [
            ("v_max (m/s)", "#c92a2a", 40.0),
            ("r_rain (° ×3)", "#1c7ed6", 40.0),
            ("rain_outer (mm/h ×3)", "#2b8a3e", 40.0),
        ]),
        ("Dry interior cutoff (no tail)", dc, "age_h", 80.0, [
            ("v_max (m/s)", "#c92a2a", 26.0),
            ("r_rain (° ×3)", "#1c7ed6", 26.0),
            ("rain_max (mm/h)", "#2b8a3e", 26.0),
        ]),
    )
    for i, (title, rows, xkey, xmax, series) in enumerate(panels):
        x0, y0, w, h = 45 + i * 410, 82, 360, 270
        svg.append(f'<text x="{x0}" y="{y0-10}" style="font-weight:bold">{title}</text>')
        svg.append(f'<rect x="{x0}" y="{y0}" width="{w}" height="{h}" fill="#ffffff" stroke="#ccd"/>')
        for j, (label, col, ymax) in enumerate(series):
            key = label.split()[0]
            mult = 5.0 if "×5" in label else 3.0 if "×3" in label else 0.5 if "×0.5" in label else 1.0
            pts = " ".join(
                f"{x0 + w * min(r[xkey], xmax) / xmax:.1f},{y0 + h * (1 - min(r[key] * mult, ymax) / ymax):.1f}"
                for r in rows
            )
            svg.append(f'<polyline points="{pts}" fill="none" stroke="{col}" stroke-width="2.1"/>')
            ly = y0 + h + 28 + j * 18
            svg.append(f'<line x1="{x0}" y1="{ly-4}" x2="{x0+18}" y2="{ly-4}" stroke="{col}" stroke-width="2.5"/>')
            svg.append(f'<text x="{x0+24}" y="{ly}">{label}</text>')
    svg.append('</svg>')
    content = "\n".join(svg)
    ElementTree.fromstring(content)
    (DOC / "lifecycle.svg").write_text(content)


def _draw_crossings_svg() -> None:
    svg = [
        '<svg xmlns="http://www.w3.org/2000/svg" width="1260" height="420" viewBox="0 0 1260 420">',
        '<rect width="100%" height="100%" fill="#faf9f4"/>',
        '<style>text{font:13px Helvetica,Arial,sans-serif;fill:#173e4c}</style>',
        '<text x="28" y="32" style="font-size:21px;font-weight:bold">3B-1 Symmetric Moving Crossings (NH vs SH, u=0, v=+6 m/s)</text>',
        '<text x="28" y="54">Direct (dx=0), right flank (+1.5°), left flank (−1.5°), and distant grazing (+6.0°). NH right flank stronger; SH left flank stronger.</text>',
    ]
    for p_idx, (title, clat) in enumerate((("Northern Hemisphere (20°N)", 20.0), ("Southern Hemisphere (20°S)", -20.0))):
        prof = s3b.build_profile(48.0, 5.2, clat, q_env=0.88, u_trans=0.0, v_trans=6.0)
        x0, y0, w, h = 65 + p_idx * 610, 95, 530, 260
        svg.append(f'<text x="{x0}" y="{y0-10}" style="font-weight:bold">{title}</text>')
        svg.append(f'<rect x="{x0}" y="{y0}" width="{w}" height="{h}" fill="#ffffff" stroke="#ccd"/>')
        ymax = 56.0
        for frac in (0.0, 0.25, 0.5, 0.75, 1.0):
            yy = y0 + h * (1 - frac)
            svg.append(f'<line x1="{x0}" y1="{yy:.1f}" x2="{x0+w}" y2="{yy:.1f}" stroke="#eef"/>')
            svg.append(f'<text x="{x0-8}" y="{yy+5:.1f}" text-anchor="end">{ymax*frac:.0f}</text>')
        for idx, (label, dx, col) in enumerate((
            ("direct (0°)", 0.0, "#111"),
            ("east/right (+1.5°)", 1.5, "#c92a2a"),
            ("west/left (−1.5°)", -1.5, "#0b7285"),
            ("grazing (+6.0°)", 6.0, "#868e96"),
        )):
            pts = []
            for k in range(81):
                hr = -18.0 + 36.0 * k / 80.0
                cy = clat + hr * 6.0 * t.PHYSICAL
                ex = s3b.sample_exposure(prof, 140.0, cy, 140.0 + dx, clat)
                pts.append(f"{x0 + w * k / 80.0:.1f},{y0 + h * (1 - min(ex.speed_ms, ymax) / ymax):.1f}")
            svg.append(f'<polyline points="{" ".join(pts)}" fill="none" stroke="{col}" stroke-width="2.1"/>')
            lx = x0 + (idx % 2) * 230
            ly = y0 + h + 26 + (idx // 2) * 18
            svg.append(f'<line x1="{lx}" y1="{ly-4}" x2="{lx+18}" y2="{ly-4}" stroke="{col}" stroke-width="2.5"/>')
            svg.append(f'<text x="{lx+24}" y="{ly}">{label}</text>')
    svg.append('</svg>')
    content = "\n".join(svg)
    ElementTree.fromstring(content)
    (DOC / "crossings.svg").write_text(content)


def main() -> None:
    start = perf_counter()
    hashes = _verify_hashes()
    OUT.mkdir(parents=True, exist_ok=True)
    DOC.mkdir(parents=True, exist_ok=True)

    envs = {p.stem.removeprefix("full-local-weather-"): s3b.WorldEnvironment(p, OWN) for p in a.r.DEV}
    raw_rolls = _load_rolls()
    warm_all = {w: _warm_births(env, raw_rolls[w]) for w, env in envs.items()}
    print("Warm 2C>=26 rolls:", {w: len(v) for w, v in warm_all.items()}, flush=True)

    ab_rows, class_rows = _run_ablations(envs, warm_all)
    _save_csv("ablations", ab_rows, DOC)
    _save_csv("classes", class_rows, DOC)

    marks, seed_rows, turn_rows, west_rows, settled_turns = _run_coupled(envs, warm_all)
    _save_csv("coupled_marks", marks, DOC)
    _save_csv("coupled_seeds", seed_rows, DOC)
    _save_csv("coupled_turns", turn_rows + settled_turns, DOC)
    _save_csv("west48", west_rows, DOC)

    _draw_canonical_svg()
    _draw_lifecycle_svg()
    _draw_crossings_svg()

    manifest = dict(
        hashes=hashes,
        warm_rolls={w: len(v) for w, v in warm_all.items()},
        marks=marks,
        seconds=perf_counter() - start,
    )
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2))
    print("3B-1 complete in", f"{manifest['seconds']:.1f}s")
    for m in marks:
        print(" ", m)


if __name__ == "__main__":
    main()
