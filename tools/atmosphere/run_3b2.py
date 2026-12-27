# SPDX-License-Identifier: GPL-3.0-or-later
"""Single-run offline runner for Stage 3B-2 (storm trail). See docs/atmosphere/3b-trail.md."""
from __future__ import annotations

from collections import defaultdict
import csv
import json
from math import degrees, exp
from pathlib import Path
from time import perf_counter
from xml.etree import ElementTree

import numpy as np

from . import calendar_3a2 as cal3
from . import run_3a as a
from . import run_3b as r3
from . import structure_3b as s3b
from . import trail_3b2 as tr
from .trades_3a2 import OWN, Trade

OUT = Path(".local/atmosphere/3b2-review")
DOC = Path("docs/atmosphere/3b2-review")


def _gap_stats(kept_births: list[tuple[str, float, float, int]], same_tile: dict[str, str]) -> dict[str, float]:
    by_tile: dict[str, list[int]] = defaultdict(list)
    for sid, _, _, tk in kept_births:
        by_tile[same_tile[sid]].append(tk)
    tile_gaps = []
    for tks in by_tile.values():
        tks.sort()
        tile_gaps.extend((b - a_) / s3b.DAY for a_, b in zip(tks, tks[1:]))

    ordered = sorted(kept_births, key=lambda z: (z[3], z[0]))
    near_gaps = []
    for i, (_, bx, by, btk) in enumerate(ordered):
        best = None
        for j in range(i - 1, -1, -1):
            _, ox, oy, otk = ordered[j]
            if otk < btk and degrees(a.displacement(bx, by, ox, oy)[0]) <= 5.0:
                best = (btk - otk) / s3b.DAY
                break
        if best is not None:
            near_gaps.append(best)

    def pack(vals: list[float], prefix: str) -> dict[str, float]:
        if not vals:
            return {f"{prefix}_n": 0, f"{prefix}_min": float("nan"), f"{prefix}_p10": float("nan"), f"{prefix}_med": float("nan")}
        arr = np.array(vals)
        return {f"{prefix}_n": len(vals), f"{prefix}_min": float(arr.min()), f"{prefix}_p10": float(np.percentile(arr, 10)), f"{prefix}_med": float(np.median(arr))}

    return {**pack(tile_gaps, "tile"), **pack(near_gaps, "near5")}


def _settled_replay(env, births, initial, cfg):
    """Replay until the spacing and meeting decisions used for deposits match the output."""
    band = Trade(env.winds, "UV", OWN)
    ordered = sorted(births.items(), key=lambda kv: (kv[1][2], int(kv[0])))
    blocked, deaths = initial
    for iteration in range(1, 17):
        ledger = tr.WakeLedger()
        live = {}
        for sid, birth in ordered:
            if not -2 * s3b.YEAR <= birth[2] < 4 * s3b.YEAR:
                continue
            ok, rows = tr.integrate_coupled_with_trail(env, sid, birth, OWN, ledger, cfg, band=band)
            if not ok:
                continue
            act = live[sid] = cal3.active(rows)
            if sid in blocked or birth[2] < -s3b.YEAR:
                continue
            # Only actual six-hour samples up to contact can deposit a wake.
            end = deaths[sid][0] if sid in deaths else act[-1]["tick"]
            ledger.add_storm_rows(sid, [r for r in act if r["tick"] <= end])
        new = cal3.settle(live, env.surface)
        if new == (blocked, deaths):
            assert all(seg.storm_id not in blocked and
                       (seg.storm_id not in deaths or seg.tick <= deaths[seg.storm_id][0])
                       for seg in ledger.segments)
            return live, blocked, deaths, iteration
        blocked, deaths = new
    raise RuntimeError(f"{env.world}: wake and settlement decisions did not converge")


def main() -> None:
    start = perf_counter()
    hashes = r3._verify_hashes()
    OUT.mkdir(parents=True, exist_ok=True)
    DOC.mkdir(parents=True, exist_ok=True)

    # Load source tile IDs from rolls.csv
    source_tile: dict[tuple[str, str], str] = {}
    with Path(".local/atmosphere/3a/calendar/rolls.csv").open() as f:
        for r in csv.DictReader(f):
            if r["start"] == r["tick"]:
                source_tile[r["world"], r["id"]] = r["source"]

    envs = {p.stem.removeprefix("full-local-weather-"): s3b.WorldEnvironment(p, OWN) for p in a.r.DEV}
    raw_rolls = r3._load_rolls()
    warm_all = {w: r3._warm_births(env, raw_rolls[w]) for w, env in envs.items()}
    controls = r3.t.calendar()
    fastest = {w: r3.rev.reference_speed(controls[w]) for w in envs}

    # Build accepted 3B-1 settled paths (years -1..2) once per world.
    initial = {}
    settled_paths: dict[str, list[tuple[str, tuple[float, float, int], list[dict]]]] = {}
    for w, env in envs.items():
        band = Trade(env.winds, "UV", OWN)
        live = {sid: cal3.active(s3b.integrate_coupled(env, sid, b, OWN, band=band, unrestricted=True))
                for sid, b in warm_all[w].items()}
        blocked, deaths = cal3.settle(live, env.surface)
        initial[w] = blocked, deaths
        items = []
        for sid in sorted(set(live) - set(blocked), key=lambda s: (warm_all[w][s][2], int(s))):
            yr = warm_all[w][sid][2] // s3b.YEAR
            if not (-1 <= yr <= 2):
                continue
            rows = cal3.clipped(live[sid], deaths.get(sid), env.surface)
            # Ensure meeting-clipped last row retains v_max/r_outer/land keys cleanly
            clean = []
            for r in rows:
                clean.append(dict(
                    tick=int(r["tick"]), lon=float(r["lon"]), lat=float(r["lat"]),
                    u=float(r["u"]), v=float(r["v"]),
                    v_max=float(r.get("v_max", r["strength"] * 50.0)),
                    r_outer=float(r.get("r_outer", 4.0)),
                    land=float(r.get("land", 0.0)),
                    reason=r.get("reason", ""),
                ))
            items.append((sid, warm_all[w][sid], clean))
        settled_paths[w] = items

    # Test A: matched settled paths across all 4 arms.
    base_peak_v: dict[tuple[str, str], float] = {}
    base_peak_dp: dict[tuple[str, str], float] = {}
    summary_rows, world_rows, gap_rows, cost_rows = [], [], [], []
    wake_dv_by_arm: dict[str, list[float]] = {}
    checks = []
    yb_max_diff = 0.0
    none_max_diff = 0.0

    for cfg in tr.ARMS:
        kept_tot = prev_tot = wake_tot = 0
        all_dv, all_dp, wake_dv, wake_dp = [], [], [], []
        yr0_cont: dict[tuple[str, str], tuple[bool, float, float]] = {}
        yr0_bnd: dict[tuple[str, str], tuple[bool, float, float]] = {}
        t_bounded = 0.0
        t_unbounded = 0.0
        n_queries = 0

        for w, env in envs.items():
            ledger = tr.WakeLedger()
            w_kept = w_prev = w_wake = 0
            w_dv, w_wake_dv = [], []
            kept_births_yr02 = []
            tile_map = {sid: source_tile[w, sid] for sid, _, _ in settled_paths[w]}

            for sid, birth, rows in settled_paths[w]:
                yr = birth[2] // s3b.YEAR
                kept, evo, max_dt, max_dq = tr.evolve_matched_with_trail(env, sid, rows, ledger, cfg)
                if kept:
                    ledger.add_storm_rows(sid, evo)
                if 0 <= yr <= 2:
                    if kept:
                        w_kept += 1
                        kept_births_yr02.append((sid, *birth))
                        pv = max(r["v_max"] for r in evo)
                        pd = max(r["dp_centre"] for r in evo)
                        if cfg.name == "none":
                            ref = s3b.evolve_fixed_path(env, sid, [
                                (r["lon"], r["lat"], r["tick"]) for r in rows])
                            base_peak_v[w, sid] = max(r["v_max"] for r in ref)
                            base_peak_dp[w, sid] = max(r["dp_centre"] for r in ref)
                        dv = pv - base_peak_v[w, sid]
                        dp = pd - base_peak_dp[w, sid]
                        if cfg.name == "none":
                            none_max_diff = max(none_max_diff, abs(dv), abs(dp))
                        all_dv.append(dv)
                        all_dp.append(dp)
                        w_dv.append(dv)
                        if max_dt > 0.05 or max_dq > 0.005:
                            w_wake += 1
                            wake_dv.append(dv)
                            wake_dp.append(dp)
                            w_wake_dv.append(dv)
                        if yr == 0 and cfg.name == "both":
                            yr0_cont[w, sid] = (True, pv, pd)
                    else:
                        w_prev += 1
                        if yr == 0 and cfg.name == "both":
                            yr0_cont[w, sid] = (False, 0.0, 0.0)

            kept_tot += w_kept
            prev_tot += w_prev
            wake_tot += w_wake
            world_rows.append(dict(
                arm=cfg.name, world=w, kept=w_kept, prevented=w_prev,
                wake_crossers=w_wake,
                mean_dv=float(np.mean(w_dv)) if w_dv else 0.0,
                wake_mean_dv=float(np.mean(w_wake_dv)) if w_wake_dv else 0.0,
            ))
            gap_rows.append(dict(arm=cfg.name, world=w, **_gap_stats(kept_births_yr02, tile_map)))

            # Year-boundary equivalence + cost check on `both`
            if cfg.name == "both":
                # Build late year -1 ledger only (strictly end_tick > -576h)
                bnd_ledger = tr.WakeLedger()
                for sid, birth, rows in settled_paths[w]:
                    if birth[2] // s3b.YEAR == -1 and rows[-1]["tick"] > -tr.LOOKBACK_H * tr.HOUR:
                        kept_p, evo_p, _, _ = tr.evolve_matched_with_trail(env, sid, rows, bnd_ledger, cfg)
                        if kept_p:
                            bnd_ledger.add_storm_rows(sid, evo_p)
                for sid, birth, rows in settled_paths[w]:
                    if birth[2] // s3b.YEAR != 0:
                        continue
                    kept_b, evo_b, _, _ = tr.evolve_matched_with_trail(env, sid, rows, bnd_ledger, cfg)
                    if kept_b:
                        bnd_ledger.add_storm_rows(sid, evo_b)
                        yr0_bnd[w, sid] = (True, max(r["v_max"] for r in evo_b), max(r["dp_centre"] for r in evo_b))
                    else:
                        yr0_bnd[w, sid] = (False, 0.0, 0.0)
                assert yr0_cont.keys() == yr0_bnd.keys()
                old = sum(b[2] < 0 and rows[-1]["tick"] <= -tr.LOOKBACK_H * tr.HOUR
                          for _, b, rows in settled_paths[w])
                assert old > 0
                checks.append(dict(world=w, omitted_prior_storms=old,
                                   year0_births=sum(k[0] == w for k in yr0_cont)))
                for key, val in yr0_cont.items():
                    if key[0] != w:
                        continue
                    val_b = yr0_bnd[key]
                    assert val[0] == val_b[0], (key, val, val_b)

                    yb_max_diff = max(yb_max_diff, abs(val[1] - val_b[1]), abs(val[2] - val_b[2]))

                # Timing: bounded vs unbounded wake_at across all yr0-2 storm birth ticks
                pts = [(b[0], b[1], b[2], sid) for sid, b, _ in settled_paths[w] if 0 <= b[2] < 3 * s3b.YEAR]
                t0 = perf_counter()
                for x, y, tk, sid in pts:
                    ledger.wake_at(x, y, tk, sid, tr.LOOKBACK_H)
                t_bounded += perf_counter() - t0
                t1 = perf_counter()
                for x, y, tk, sid in pts:
                    ledger.wake_at(x, y, tk, sid, None)
                t_unbounded += perf_counter() - t1
                n_queries += len(pts)

        wake_dv_by_arm[cfg.name] = wake_dv
        summary_rows.append(dict(
            arm=cfg.name, kept=kept_tot, prevented=prev_tot, wake_crossers=wake_tot,
            mean_dv=float(np.mean(all_dv)) if all_dv else 0.0,
            wake_mean_dv=float(np.mean(wake_dv)) if wake_dv else 0.0,
            max_loss_dv=float(min(all_dv)) if all_dv else 0.0,
            mean_dp=float(np.mean(all_dp)) if all_dp else 0.0,
            wake_mean_dp=float(np.mean(wake_dp)) if wake_dp else 0.0,
        ))
        if cfg.name == "both":
            cost_rows.append(dict(
                queries=n_queries,
                bounded_total_ms=t_bounded * 1000.0,
                bounded_us_per_query=(t_bounded * 1e6) / max(n_queries, 1),
                unbounded_total_ms=t_unbounded * 1000.0,
                unbounded_us_per_query=(t_unbounded * 1e6) / max(n_queries, 1),
            ))

    # Test B: coupled-steering sanity check on `both` (world seed settled calendar).
    cfg_both = tr.ARMS[3]
    coupled_rows = []
    for w, env in envs.items():
        live, blocked, deaths, iterations = _settled_replay(env, warm_all[w], initial[w], cfg_both)
        scored = {sid for sid, b in warm_all[w].items() if 0 <= b[2] < 3 * s3b.YEAR}
        kept_c = len(scored.intersection(live))
        prev_c = len(scored) - kept_c
        audits = []
        for sid in sorted(set(live) - set(blocked)):
            yr = warm_all[w][sid][2] // s3b.YEAR
            if not (-1 <= yr <= 2):
                continue
            rows = cal3.clipped(live[sid], deaths.get(sid), env.surface)
            if yr == -1 and rows[-1]["tick"] <= 0:
                continue
            audits.append(r3._inspect_coupled(w, OWN, sid, rows, fastest[w]))
        turns = r3._turn_summary(audits, OWN)
        pooled = [r for r in turns if r["hemisphere"] == "all"][0]
        coupled_rows.append(dict(
            world=w, kept_before_spacing=kept_c, prevented=prev_c,
            settled_n=len(audits), iterations=iterations,
            blocked=len(scored.intersection(blocked)), meetings=len(scored.intersection(deaths)),
            jumps=sum(r["jump"] for r in audits),
            crossings=sum(r["crossing"] for r in audits),
            bad_safeguard=sum(r["invalid"] or r["jump"] or r["osc"] or r["land_gain"] for r in audits),
            peak_speed=max(r["peak_speed"] for r in audits),
            five_days=pooled["five_days"], fraction=pooled["fraction"],
            spread=pooled["spread"], variety=pooled["variety"],
        ))

    r3._save_csv("summary", summary_rows, DOC)
    r3._save_csv("worlds", world_rows, DOC)
    r3._save_csv("gaps", gap_rows, DOC)
    r3._save_csv("coupled", coupled_rows, DOC)
    r3._save_csv("cost", cost_rows, DOC)
    _draw_trail_svg(summary_rows)

    manifest = dict(
        hashes=hashes,
        none_max_diff=none_max_diff,
        year_boundary_max_diff=yb_max_diff,
        coupled_all_passed=all(
            r["crossings"] == 0 and r["bad_safeguard"] == 0 and r["peak_speed"] < 30.0 and r["variety"]
            for r in coupled_rows
        ),
        seconds=perf_counter() - start,
    )
    r3._save_csv("parity", [dict(**row, global_none_max_diff=none_max_diff,
                                global_year_boundary_max_diff=yb_max_diff) for row in checks], DOC)
    (OUT / "manifest.json").write_text(json.dumps(manifest, indent=2))
    print("3B-2 complete in", f"{manifest['seconds']:.1f}s")
    print("  none_max_diff:", none_max_diff, "year_boundary_max_diff:", yb_max_diff)
    print("  coupled_all_passed:", manifest["coupled_all_passed"])
    assert len(base_peak_v) == sum(r["kept"] for r in world_rows if r["arm"] == "none") > 0
    assert none_max_diff < 1e-12 and yb_max_diff == 0.0 and manifest["coupled_all_passed"]


def _draw_trail_svg(summary_rows: list[dict]) -> None:
    svg = [
        '<svg xmlns="http://www.w3.org/2000/svg" width="1260" height="420" viewBox="0 0 1260 420">',
        '<rect width="100%" height="100%" fill="#faf9f4"/>',
        '<style>text{font:13px Helvetica,Arial,sans-serif;fill:#173e4c}</style>',
        '<text x="28" y="32" style="font-size:21px;font-weight:bold">3B-2 Storm Trail: Recovery Curves &amp; Wake Strength Loss</text>',
    ]
    # Left panel: recovery curves over 24 days
    x0, y0, w, h = 65, 80, 520, 260
    svg.append(f'<text x="{x0}" y="{y0-10}" style="font-weight:bold">Normalized recovery over 24-day look-back</text>')
    svg.append(f'<rect x="{x0}" y="{y0}" width="{w}" height="{h}" fill="#ffffff" stroke="#ccd"/>')
    for f in (0.0, 0.25, 0.5, 0.75, 1.0):
        yy = y0 + h * (1 - f)
        svg.append(f'<line x1="{x0}" y1="{yy:.1f}" x2="{x0+w}" y2="{yy:.1f}" stroke="#eef"/>')
        svg.append(f'<text x="{x0-8}" y="{yy+5:.1f}" text-anchor="end">{f*100:.0f}%</text>')
    for d in (0, 6, 12, 18, 24):
        xx = x0 + w * d / 24.0
        svg.append(f'<text x="{xx:.1f}" y="{y0+h+18}" text-anchor="middle">{d}d</text>')
    for label, tau, col in (("Sea cooling (τ=8.0 d)", tr.TAU_SEA_H, "#0b7285"), ("Air drying (τ=2.5 d)", tr.TAU_MOIST_H, "#d9480f")):
        pts = " ".join(f"{x0 + w * k / 48.0:.1f},{y0 + h * (1 - exp(-(k * 12.0) / tau)):.1f}" for k in range(49))
        svg.append(f'<polyline points="{pts}" fill="none" stroke="{col}" stroke-width="2.4"/>')
        ly = y0 + h + 42 if "Sea" in label else y0 + h + 60
        svg.append(f'<line x1="{x0}" y1="{ly-4}" x2="{x0+20}" y2="{ly-4}" stroke="{col}" stroke-width="3"/>')
        svg.append(f'<text x="{x0+26}" y="{ly}">{label}</text>')

    # Right panel: wake-crossing mean ΔV_max (m/s) & prevented births by arm
    rx0, ry0, rw, rh = 680, 80, 520, 260
    svg.append(f'<text x="{rx0}" y="{ry0-10}" style="font-weight:bold">Wake-crossing mean ΔV_max (m/s) &amp; prevented births</text>')
    svg.append(f'<rect x="{rx0}" y="{ry0}" width="{rw}" height="{rh}" fill="#ffffff" stroke="#ccd"/>')
    max_loss = max([abs(r["wake_mean_dv"]) for r in summary_rows] + [1.0]) * 1.25
    colors = ["#868e96", "#0b7285", "#d9480f", "#5f3dc4"]
    for i, r in enumerate(summary_rows):
        bx = rx0 + 45 + i * 115
        bh = rh * abs(r["wake_mean_dv"]) / max_loss
        by = ry0 + rh - bh
        svg.append(f'<rect x="{bx}" y="{by:.1f}" width="72" height="{bh:.1f}" fill="{colors[i]}"/>')
        svg.append(f'<text x="{bx+36}" y="{by-6:.1f}" text-anchor="middle">{r["wake_mean_dv"]:.2f}</text>')
        svg.append(f'<text x="{bx+36}" y="{ry0+rh+18}" text-anchor="middle">{r["arm"]}</text>')
        svg.append(f'<text x="{bx+36}" y="{ry0+rh+36}" text-anchor="middle">prev={r["prevented"]}</text>')
    svg.append('</svg>')
    content = "\n".join(svg)
    ElementTree.fromstring(content)
    (DOC / "trail.svg").write_text(content)


if __name__ == "__main__":
    main()
