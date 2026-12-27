# SPDX-License-Identifier: GPL-3.0-or-later
"""Single-run offline runner for Stage 3C-1 (dynamic birthplaces and formation frequency).

See docs/atmosphere/3c1-formation.md.
"""
from __future__ import annotations

from collections import Counter, defaultdict
import csv
import json
from math import degrees, isfinite
from pathlib import Path
from time import perf_counter

import numpy as np
from PIL import Image, ImageDraw

from . import calendar_3a2 as cal3
from . import formation_3c1 as f3
from . import run_3a as a
from . import run_3b as r3
from . import structure_3b as s3b
from . import tracks_3a2 as t
from . import trail_3b2 as tr
from .render_2a import _font
from .trades_3a2 import OWN, Trade, rev

OUT = Path(".local/atmosphere/3c1")
DOC = Path("docs/atmosphere/3c1")
YEARS = 3  # years 0..2 scored; -2..-1 provide prior wakes and spacing
FIRST_YEAR = -2
END_YEAR = 3
SECTORS = [f"{h}{i}" for h in "NS" for i in range(6)]
COHORT_ARMS = (
    "fixed_3c_none",
    "fixed_3c_both",
    "matched_weighted_none",
    "matched_weighted_both",
    "dynamic_rate_none",
    "dynamic_rate_both",
)
INK = "#16344b"


def _prune(ledger: tr.WakeLedger, tick: int) -> None:
    cutoff = tick - tr.LOOKBACK_H * f3.HOUR
    ledger.segments = [seg for seg in ledger.segments if seg.tick >= cutoff]


def _nearest_gaps(births: list[tuple[str, int, int, float, float, int]]) -> dict[str, float | int]:
    """Compute consecutive gaps (days) for same tile, same region, and within 5°."""
    by_tile: dict[int, list[int]] = defaultdict(list)
    by_reg: dict[int, list[int]] = defaultdict(list)
    for _, reg, tid, _, _, tk in births:
        by_tile[tid].append(tk)
        by_reg[reg].append(tk)

    def gap_list(groups: dict[int, list[int]]) -> list[float]:
        out: list[float] = []
        for tks in groups.values():
            tks.sort()
            out.extend((b - a_) / f3.DAY for a_, b in zip(tks, tks[1:]))
        return out

    ordered = sorted(births, key=lambda z: (z[5], z[0]))
    near5: list[float] = []
    for i, (_, _, _, bx, by, btk) in enumerate(ordered):
        for j in range(i - 1, -1, -1):
            _, _, _, ox, oy, otk = ordered[j]
            if otk < btk and degrees(a.displacement(bx, by, ox, oy)[0]) <= 5.0:
                near5.append((btk - otk) / f3.DAY)
                break

    def pack(vals: list[float], prefix: str) -> dict[str, float | int]:
        if not vals:
            return {f"{prefix}_min_d": "", f"{prefix}_p10_d": "", f"{prefix}_med_d": ""}
        arr = np.array(vals)
        return {
            f"{prefix}_min_d": float(arr.min()),
            f"{prefix}_p10_d": float(np.percentile(arr, 10)),
            f"{prefix}_med_d": float(np.median(arr)),
        }

    return {
        **pack(gap_list(by_tile), "same_tile"),
        **pack(gap_list(by_reg), "same_region"),
        **pack(near5, "within_5deg"),
    }


def _concentration(reg_counts: Counter[int]) -> tuple[float, float]:
    total = sum(reg_counts.values())
    if total == 0:
        return 0.0, 0.0
    top5 = sum(v for _, v in reg_counts.most_common(5)) / total
    hhi = sum((v / total) ** 2 for v in reg_counts.values())
    return top5, hhi


def _load_reference_rolls(world: str) -> list[dict[str, Any]]:
    out = []
    with Path(".local/atmosphere/3a/calendar/rolls.csv").open() as f:
        for r in csv.DictReader(f):
            if r["world"] == world and r["start"] == r["tick"]:
                yr = int(r["start"]) // f3.YEAR
                if FIRST_YEAR <= yr < END_YEAR:
                    x, y, belt, tk = float(r["lon"]), float(r["lat"]), float(r["belt"]), int(r["start"])
                    out.append(dict(
                        opp_id=r["id"],
                        source=int(r["source"]),
                        region=f3.region_of(x, belt),
                        lon=x,
                        lat=y,
                        belt=belt,
                        tick=tk,
                        spaced_ref=r["spaced"] == "True",
                    ))
    out.sort(key=lambda z: (z["tick"], int(z["opp_id"])))
    return out


def _run_fixed_arm(
    world: str,
    env: s3b.WorldEnvironment,
    rolls: list[dict[str, Any]],
    cfg: tr.TrailConfig,
    initial: tuple[dict[str, str], dict[str, tuple[int, str]]],
) -> tuple[dict[str, list[dict[str, Any]]], dict[str, str], dict[str, tuple[int, str]], list[dict[str, Any]], int]:
    """Reproduce corrected 3B-2 fixed-tile arm on warm 2C >= 26 °C rolls."""
    band = Trade(env.winds, "UV", OWN)
    blocked, deaths = initial
    # Filter cold rolls once (recorded as rejected events).
    warm_rolls: list[dict[str, Any]] = []
    cold_events: list[dict[str, Any]] = []
    for r in rolls:
        sst = env.sea_2c_at(r["lon"], r["lat"], r["tick"])
        if isfinite(sst) and sst >= f3.WARM_SEA_C:
            warm_rolls.append({**r, "sst_base": sst})
        else:
            cold_events.append(dict(
                world=world, arm=f"fixed_3c_{cfg.name}", id=r["opp_id"], opp_id=r["opp_id"],
                region=r["region"], sector=f3.sector_of(r["region"]), tile_id=r["source"],
                lon=r["lon"], lat=r["lat"], belt=r["belt"], start_tick=r["tick"],
                sst_base=sst, dt_wake=0.0, dq_wake=0.0, status="rejected", reason="cold_center_fixed",
            ))

    for iteration in range(1, 17):
        ledger = tr.WakeLedger()
        live: dict[str, list[dict[str, Any]]] = {}
        events: list[dict[str, Any]] = list(cold_events)
        for r in warm_rolls:
            sid = r["opp_id"]
            if cfg.name == "none":
                ok = True
                rows = s3b.integrate_coupled(env, sid, (r["lon"], r["lat"], r["tick"]), OWN, band=band, unrestricted=True)
                dtw, dqw = 0.0, 0.0
            else:
                _prune(ledger, r["tick"])
                dtw, dqw = ledger.wake_at(r["lon"], r["lat"], r["tick"], sid, cfg.lookback_h)
                ok, rows = tr.integrate_coupled_with_trail(env, sid, (r["lon"], r["lat"], r["tick"]), OWN, ledger, cfg, band=band)
            if not ok:
                events.append(dict(
                    world=world, arm=f"fixed_3c_{cfg.name}", id=sid, opp_id=sid,
                    region=r["region"], sector=f3.sector_of(r["region"]), tile_id=r["source"],
                    lon=r["lon"], lat=r["lat"], belt=r["belt"], start_tick=r["tick"],
                    sst_base=r["sst_base"], dt_wake=dtw, dq_wake=dqw, status="rejected", reason="wake_suppressed",
                ))
                continue
            act = live[sid] = cal3.active(rows)
            if cfg.name == "both" and sid not in blocked and r["tick"] >= -f3.YEAR:
                end_tk = deaths[sid][0] if sid in deaths else act[-1]["tick"]
                ledger.add_storm_rows(sid, [z for z in act if z["tick"] <= end_tk])
            events.append(dict(
                world=world, arm=f"fixed_3c_{cfg.name}", id=sid, opp_id=sid,
                region=r["region"], sector=f3.sector_of(r["region"]), tile_id=r["source"],
                lon=r["lon"], lat=r["lat"], belt=r["belt"], start_tick=r["tick"],
                sst_base=r["sst_base"], dt_wake=dtw, dq_wake=dqw,
                status="pending", reason="",
            ))
        new_blocked, new_deaths = cal3.settle(live, env.surface)
        if cfg.name == "none" or (new_blocked, new_deaths) == (blocked, deaths):
            if cfg.name == "both":
                assert all(
                    seg.storm_id not in new_blocked and (seg.storm_id not in new_deaths or seg.tick <= new_deaths[seg.storm_id][0])
                    for seg in ledger.segments
                )
            for ev in events:
                if ev["status"] == "pending":
                    if ev["id"] in new_blocked:
                        ev["status"] = "rejected"
                        ev["reason"] = "spacing_blocked"
                    else:
                        ev["status"] = "accepted"
                        ev["reason"] = "fixed_center"
            return live, new_blocked, new_deaths, events, iteration
        blocked, deaths = new_blocked, new_deaths
    raise RuntimeError(f"{world}/fixed_3c_{cfg.name}: did not converge in 16 passes")


def _run_weighted_arm(
    world: str,
    env: s3b.WorldEnvironment,
    pools: dict[int, f3.RegionPool],
    arm_name: str,
    cfg: tr.TrailConfig,
    sample_cache: dict[tuple[int, int], s3b.EnvSample],
    opportunities: list[tuple[str, int, int, bool]],  # (opp_id, region, tick, ref_center_warm)
    planet_scale: float,
    mode: str,  # "matched" or "dynamic"
    year_range: tuple[int, int] = (FIRST_YEAR, END_YEAR),
    seed_ledger: tr.WakeLedger | None = None,
    initial_decisions: tuple[dict[str, str], dict[str, tuple[int, str]], dict[str, int]] | None = None,
) -> tuple[dict[str, list[dict[str, Any]]], dict[str, str], dict[str, tuple[int, str]], dict[str, int], list[dict[str, Any]], int]:
    """Run matched_weighted or dynamic_rate arm to fixed point of (blocked, deaths, chosen_tiles)."""
    use_trail = cfg.sea_trail or cfg.moisture_trail
    blocked, deaths, chosen_tiles = initial_decisions if initial_decisions is not None else ({}, {}, {})
    y0_tk = year_range[0] * f3.YEAR
    y1_tk = year_range[1] * f3.YEAR
    opps = [o for o in opportunities if y0_tk <= o[2] < y1_tk]

    for iteration in range(1, 17):
        band = Trade(env.winds, "UV", OWN)
        ledger = tr.WakeLedger(seed_ledger.segments if seed_ledger is not None else None)
        live: dict[str, list[dict[str, Any]]] = {}
        events: list[dict[str, Any]] = []
        new_tiles: dict[str, int] = {}

        for opp_id, reg, tk, ref_center_warm in opps:
            pool = pools.get(reg)
            if pool is None:
                events.append(dict(
                    world=world, arm=arm_name, id=opp_id, opp_id=opp_id,
                    region=reg, sector=f3.sector_of(reg), tile_id=-1,
                    lon="", lat="", belt="", start_tick=tk,
                    sst_base="", dt_wake=0.0, dq_wake=0.0,
                    status="rejected", reason="no_eligible_pool",
                ))
                continue

            if use_trail:
                _prune(ledger, tk)
            act_tiles, w_u, w_w, dtw_l, dqw_l = f3.evaluate_region(
                pool, env, tk, ledger if use_trail else None, cfg, sample_cache, exclude_id=opp_id
            )
            if not act_tiles:
                events.append(dict(
                    world=world, arm=arm_name, id=opp_id, opp_id=opp_id,
                    region=reg, sector=pool.sector, tile_id=-1,
                    lon="", lat="", belt="", start_tick=tk,
                    sst_base="", dt_wake=0.0, dq_wake=0.0,
                    status="rejected", reason="no_warm_tile",
                ))
                continue

            if mode == "matched":
                if use_trail:
                    p_wake = f3.matched_wake_survival(w_u, w_w)
                    if f3.draw_unit(OWN, tk, reg, opp_id, "wake") >= p_wake:
                        events.append(dict(
                            world=world, arm=arm_name, id=opp_id, opp_id=opp_id,
                            region=reg, sector=pool.sector, tile_id=-1,
                            lon="", lat="", belt="", start_tick=tk,
                            sst_base="", dt_wake=float(np.mean(dtw_l)), dq_wake=float(np.mean(dqw_l)),
                            status="rejected", reason="wake_suppressed",
                        ))
                        continue
            else:
                rate_w = f3.regional_base_rate(w_w, len(pool.tiles))
                p_opp = min(f3.MAX_OPP_PROB, planet_scale * rate_w)
                if f3.draw_unit(OWN, tk, reg, opp_id, "opp") >= p_opp:
                    # Distinguish wake suppression vs normal no-opportunity draw.
                    rate_u = f3.regional_base_rate(w_u, len(pool.tiles))
                    p_opp_u = min(f3.MAX_OPP_PROB, planet_scale * rate_u)
                    if use_trail and f3.draw_unit(OWN, tk, reg, opp_id, "opp") < p_opp_u:
                        events.append(dict(
                            world=world, arm=arm_name, id=opp_id, opp_id=opp_id,
                            region=reg, sector=pool.sector, tile_id=-1,
                            lon="", lat="", belt="", start_tick=tk,
                            sst_base="", dt_wake=float(np.mean(dtw_l)), dq_wake=float(np.mean(dqw_l)),
                            status="rejected", reason="wake_suppressed",
                        ))
                    continue

            u_loc = f3.draw_unit(OWN, tk, reg, opp_id, "loc")
            tile = f3.weighted_choose(act_tiles, w_w, u_loc)
            idx = act_tiles.index(tile)
            dtw, dqw = dtw_l[idx], dqw_l[idx]
            sst_base = sample_cache[(tile.tile_id, tk)].sst_c

            ok, rows = tr.integrate_coupled_with_trail(
                env, opp_id, (tile.lon, tile.lat, tk), OWN, ledger, cfg, band=band, force_birth=True
            )
            assert ok
            act = live[opp_id] = cal3.active(rows)
            new_tiles[opp_id] = tile.tile_id
            if use_trail and opp_id not in blocked and tk >= -f3.YEAR:
                end_tk = deaths[opp_id][0] if opp_id in deaths else act[-1]["tick"]
                ledger.add_storm_rows(opp_id, [z for z in act if z["tick"] <= end_tk])
            tag = "warm_center" if (mode == "matched" and ref_center_warm) else (
                "recovered_cold_center" if mode == "matched" else "weighted_dynamic"
            )
            events.append(dict(
                world=world, arm=arm_name, id=opp_id, opp_id=opp_id,
                region=reg, sector=pool.sector, tile_id=tile.tile_id,
                lon=tile.lon, lat=tile.lat, belt=tile.belt, start_tick=tk,
                sst_base=sst_base, dt_wake=dtw, dq_wake=dqw,
                status="pending", reason=tag,
            ))

        if seed_ledger is not None:
            # Year-0 standalone bounded check uses fixed settled decisions from full run.
            for ev in events:
                if ev["status"] == "pending":
                    if ev["id"] in blocked:
                        ev["status"] = "rejected"
                        ev["reason"] = "spacing_blocked"
                    else:
                        ev["status"] = "accepted"
            return live, blocked, deaths, new_tiles, events, 1

        new_blocked, new_deaths = cal3.settle(live, env.surface)
        if not use_trail or (new_blocked, new_deaths, new_tiles) == (blocked, deaths, chosen_tiles):
            if use_trail:
                assert all(
                    seg.storm_id not in new_blocked and (seg.storm_id not in new_deaths or seg.tick <= new_deaths[seg.storm_id][0])
                    for seg in ledger.segments
                )
            for ev in events:
                if ev["status"] == "pending":
                    if ev["id"] in new_blocked:
                        ev["status"] = "rejected"
                        ev["reason"] = "spacing_blocked"
                    else:
                        ev["status"] = "accepted"
            return live, new_blocked, new_deaths, new_tiles, events, iteration
        blocked, deaths, chosen_tiles = new_blocked, new_deaths, new_tiles
    raise RuntimeError(f"{world}/{arm_name}: did not converge in 16 passes")


def _summarize_arm(
    world: str,
    arm: str,
    pools: dict[int, f3.RegionPool],
    live: dict[str, list[dict[str, Any]]],
    blocked: dict[str, str],
    deaths: dict[str, tuple[int, str]],
    events: list[dict[str, Any]],
    surface: t.Surface,
    fastest: dict[str, Any],
    env: s3b.WorldEnvironment,
) -> tuple[dict[str, Any], list[dict[str, Any]], list[dict[str, Any]], dict[str, Any]]:
    accepted_yr02 = [e for e in events if e["status"] == "accepted" and 0 <= int(e["start_tick"]) < YEARS * f3.YEAR]
    settled_yr02 = {e["id"]: live[e["id"]] for e in accepted_yr02}
    spacing_viols = f3.find_spacing_violations(
        {sid: cal3.clipped(live[sid], deaths.get(sid), surface) for sid in (set(live) - set(blocked))},
        surface,
    )
    # Invalid birth check
    invalid_births = 0
    for e in accepted_yr02:
        sst = env.sea_2c_at(float(e["lon"]), float(e["lat"]), int(e["start_tick"]))
        if not (isfinite(sst) and sst >= f3.WARM_SEA_C and 8.0 <= abs(float(e["belt"])) < 20.0):
            invalid_births += 1

    # Movement audit using actual elapsed ticks (years -1..2, keeping prior survivors).
    audits = []
    for sid in sorted(set(live) - set(blocked)):
        tk0 = int(live[sid][0]["tick"])
        yr = tk0 // f3.YEAR
        if not (-1 <= yr < YEARS):
            continue
        rows = cal3.clipped(live[sid], deaths.get(sid), surface)
        if yr == -1 and int(rows[-1]["tick"]) <= 0:
            continue
        audits.append(f3.inspect_track_3c1(world, OWN, sid, rows, fastest))

    grp5 = [r for r in audits if r["alive120"]]
    turns = [float(r["turn"]) for r in grp5 if r["turn"] != ""]
    turn_frac = len(turns) / len(grp5) if grp5 else 0.0
    turn_spread = float(np.percentile(turns, 90) - np.percentile(turns, 10)) if len(turns) >= 2 else 0.0
    variety = (len(grp5) >= 20) and (0.15 <= turn_frac <= 0.85) and (turn_spread >= 6.0)

    coords = [(round(float(e["lon"]), 4), round(float(e["lat"]), 4)) for e in accepted_yr02]
    distinct_coords = len(set(coords))
    repeat_share = (len(coords) - distinct_coords) / len(coords) if coords else 0.0
    reg_counts = Counter(int(e["region"]) for e in accepted_yr02)
    top5_share, hhi = _concentration(reg_counts)
    gaps = _nearest_gaps([
        (e["id"], int(e["region"]), int(e["tile_id"]), float(e["lon"]), float(e["lat"]), int(e["start_tick"]))
        for e in accepted_yr02
    ])

    rej_yr02 = Counter(e["reason"] for e in events if e["status"] == "rejected" and 0 <= int(e["start_tick"]) < YEARS * f3.YEAR)
    n_opps = sum(1 for e in events if 0 <= int(e["start_tick"]) < YEARS * f3.YEAR)
    pre_spacing = len(accepted_yr02) + rej_yr02["spacing_blocked"]

    summary = dict(
        world=world,
        arm=arm,
        eligible_regions=len(pools),
        raw_tiles=sum(p.raw_eligible_count for p in pools.values()),
        retained_tiles=sum(len(p.tiles) for p in pools.values()),
        opportunities=n_opps,
        pre_spacing_births=pre_spacing,
        spacing_losses=rej_yr02["spacing_blocked"],
        wake_losses=rej_yr02["wake_suppressed"],
        cold_losses=rej_yr02["cold_center_fixed"] + rej_yr02["no_warm_tile"],
        settled_births=len(accepted_yr02),
        births_per_yr=len(accepted_yr02) / float(YEARS),
        distinct_coords=distinct_coords,
        repeat_share=repeat_share,
        top5_region_share=top5_share,
        region_hhi=hhi,
        **gaps,
        invalid_births=invalid_births,
        spacing_violations=len(spacing_viols),
        crossings=sum(r["crossing"] for r in audits),
        bad_safeguards=sum(r["invalid"] or r["jump"] or r["osc"] or r["land_gain"] for r in audits),
        peak_speed=max((r["peak_speed"] for r in audits), default=0.0),
        five_days=len(grp5),
        turn_fraction=turn_frac,
        turn_spread=turn_spread,
        variety=variety,
    )

    # Sector cohorts (N0..N5, S0..S5)
    by_sec_ev: dict[str, list[dict[str, Any]]] = defaultdict(list)
    for e in accepted_yr02:
        by_sec_ev[e["sector"]].append(e)
    by_sec_au: dict[str, list[dict[str, Any]]] = defaultdict(list)
    for r in audits:
        tk0 = int(live[r["id"]][0]["tick"])
        if 0 <= tk0 < YEARS * f3.YEAR:
            reg = f3.region_of(float(live[r["id"]][0]["lon"]), float(live[r["id"]][0]["belt"]))
            by_sec_au[f3.sector_of(reg)].append(r)

    cohorts = []
    for sec in SECTORS:
        evs = by_sec_ev[sec]
        aus = by_sec_au[sec]
        cs = {(round(float(e["lon"]), 4), round(float(e["lat"]), 4)) for e in evs}
        a5 = [r for r in aus if r["alive120"]]
        ts = [float(r["turn"]) for r in a5 if r["turn"] != ""]
        cohorts.append(dict(
            world=world, arm=arm, sector=sec,
            births=len(evs), distinct_coords=len(cs),
            repeat_share=(len(evs) - len(cs)) / len(evs) if evs else 0.0,
            five_days=len(a5), turns=len(ts),
            turn_fraction=len(ts) / len(a5) if a5 else "",
            turn_spread=float(np.percentile(ts, 90) - np.percentile(ts, 10)) if len(ts) >= 2 else "",
        ))

    # Region rows
    reg_rows = []
    by_reg_acc: dict[int, list[dict[str, Any]]] = defaultdict(list)
    by_reg_opp: dict[int, int] = defaultdict(int)
    for e in events:
        if 0 <= int(e["start_tick"]) < YEARS * f3.YEAR:
            by_reg_opp[int(e["region"])] += 1
            if e["status"] == "accepted":
                by_reg_acc[int(e["region"])].append(e)
    for reg, pool in sorted(pools.items()):
        evs = by_reg_acc[reg]
        cs = {(round(float(e["lon"]), 4), round(float(e["lat"]), 4)) for e in evs}
        reg_rows.append(dict(
            world=world, arm=arm, region=reg, sector=pool.sector,
            raw_tiles=pool.raw_eligible_count, retained_tiles=len(pool.tiles),
            ref_center_2c_warm=pool.ref_center_2c_warm, sparse=pool.sparse,
            opportunities=by_reg_opp[reg], births=len(evs), distinct_coords=len(cs),
            repeat_share=(len(evs) - len(cs)) / len(evs) if evs else 0.0,
        ))

    rej_detail = dict(
        world=world, arm=arm,
        cold_center_fixed=rej_yr02["cold_center_fixed"],
        no_warm_tile=rej_yr02["no_warm_tile"],
        wake_suppressed=rej_yr02["wake_suppressed"],
        spacing_blocked=rej_yr02["spacing_blocked"],
        recovered_cold_births=sum(1 for e in accepted_yr02 if e["reason"] == "recovered_cold_center"),
        sample_wake_id=next((e["id"] for e in events if e["status"] == "rejected" and e["reason"] == "wake_suppressed" and 0 <= int(e["start_tick"]) < YEARS * f3.YEAR), ""),
        sample_spacing_id=next((e["id"] for e in events if e["status"] == "rejected" and e["reason"] == "spacing_blocked" and 0 <= int(e["start_tick"]) < YEARS * f3.YEAR), ""),
    )
    return summary, cohorts, reg_rows, rej_detail


def _render_maps(
    world_masks: dict[str, np.ndarray],
    map_points: dict[tuple[str, str], list[tuple[float, float, int]]],
    pool_points: dict[str, dict[int, list[tuple[float, float]]]],
    busiest_region: dict[str, int],
) -> None:
    DOC.mkdir(parents=True, exist_ok=True)
    worlds = list(world_masks.keys())
    cols = ["1.1", "fixed_3c_both", "matched_weighted_both", "dynamic_rate_both"]
    w_px, h_px = 432, 190
    pad = 12
    img = Image.new("RGB", (len(cols) * (w_px + pad) + pad, 64 + len(worlds) * (h_px + 34)), "white")
    d = ImageDraw.Draw(img)
    d.text((pad, 10), "3C-1 Birth Locations (years 0-2)   /   dark year 0, teal years 1-2", font=_font(18), fill=INK)
    for j, world in enumerate(worlds):
        mask = world_masks[world]
        top = 50 + j * (h_px + 34)
        for i, col in enumerate(cols):
            x0 = pad + i * (w_px + pad)
            pts = map_points[world, col]
            n_dist = len({(round(x, 4), round(y, 4)) for x, y, _ in pts})
            d.text((x0, top), f"{world}  {col}  (n={len(pts)}, {n_dist} pts)", font=_font(11), fill=INK)
            xi = (((-180.0 + np.arange(w_px) * 360.0 / w_px + 180.0) % 360.0) / 360.0 * mask.shape[1]).astype(int)
            yi = ((60.0 - np.arange(h_px) * 120.0 / h_px + 90.0) / 180.0 * mask.shape[0]).astype(int)
            land = mask[yi[:, None], xi[None, :]] >= 0.5
            pan = Image.fromarray(np.where(land[:, :, None], [210, 220, 210], [238, 246, 250]).astype("uint8"))
            pd = ImageDraw.Draw(pan, "RGBA")
            pd.line((0, h_px // 2, w_px, h_px // 2), fill=(117, 143, 160, 140))
            for lon, lat, yr in pts:
                px = round(((lon + 180.0) % 360.0) / 360.0 * w_px)
                py = round((60.0 - lat) / 120.0 * h_px)
                color = (18, 52, 75, 220) if yr == 0 else (8, 125, 130, 165)
                r = 3 if yr == 0 else 2
                pd.ellipse((px - r, py - r, px + r, py + r), fill=color)
            img.paste(pan, (x0, top + 20))
    img.save(DOC / "births_map.png")

    # Zoom into each world's busiest 10°x6° region
    zcols = ["fixed_3c_both", "matched_weighted_both", "dynamic_rate_both"]
    zw, zh = 380, 220
    zimg = Image.new("RGB", (len(zcols) * (zw + pad) + pad, 64 + len(worlds) * (zh + 36)), "white")
    zd = ImageDraw.Draw(zimg)
    zd.text((pad, 10), "3C-1 Busiest Region Zoom (years 0-2)   /   faint dots: candidate pool", font=_font(18), fill=INK)
    for j, world in enumerate(worlds):
        reg = busiest_region[world]
        cands = pool_points[world][reg]
        lons = [p[0] for p in cands]
        lats = [p[1] for p in cands]
        lon_c = float(np.median([((x + 180) % 360) - 180 for x in lons]))
        lat_c = float(np.median(lats))
        left, right = lon_c - 6.5, lon_c + 6.5
        lo, hi = lat_c - 4.5, lat_c + 4.5
        mask = world_masks[world]
        top = 50 + j * (zh + 36)
        for i, col in enumerate(zcols):
            x0 = pad + i * (zw + pad)
            pts = [p for p in map_points[world, col] if f3.region_of(p[0], p[1]) == reg or (
                abs(((p[0] - lon_c + 180) % 360) - 180) < 6.0 and lo < p[1] < hi
            )]
            zd.text((x0, top), f"{world} reg={reg} {col} (n={len(pts)})", font=_font(12), fill=INK)
            xi = (((left + np.arange(zw) * (right - left) / zw + 180.0) % 360.0) / 360.0 * mask.shape[1]).astype(int)
            yi = ((hi - np.arange(zh) * (hi - lo) / zh + 90.0) / 180.0 * mask.shape[0]).astype(int)
            land = mask[yi[:, None], xi[None, :]] >= 0.5
            pan = Image.fromarray(np.where(land[:, :, None], [210, 220, 210], [238, 246, 250]).astype("uint8"))
            pd = ImageDraw.Draw(pan, "RGBA")
            for cx, cy in cands:
                dx = ((cx - lon_c + 180.0) % 360.0) - 180.0
                px = round(zw * (0.5 + dx / (right - left)))
                py = round(zh * (hi - cy) / (hi - lo))
                pd.ellipse((px - 3, py - 3, px + 3, py + 3), fill=(110, 140, 160, 90), outline=(80, 110, 130, 130))
            yr_colors = [(196, 47, 64, 220), (14, 116, 144, 220), (217, 119, 6, 220)]
            for lon, lat, yr in pts:
                dx = ((lon - lon_c + 180.0) % 360.0) - 180.0
                px = round(zw * (0.5 + dx / (right - left)))
                py = round(zh * (hi - lat) / (hi - lo))
                pd.ellipse((px - 5, py - 5, px + 5, py + 5), fill=yr_colors[yr % 3], outline=(20, 35, 50, 255))
            zimg.paste(pan, (x0, top + 20))
    zimg.save(DOC / "region_zoom.png")


def main() -> None:
    t_start = perf_counter()
    hashes = r3._verify_hashes()
    OUT.mkdir(parents=True, exist_ok=True)
    DOC.mkdir(parents=True, exist_ok=True)

    # Load corrected 3B-2 baseline for exact parity check.
    with Path("docs/atmosphere/3b2-review/coupled.csv").open() as f:
        ref_3b2 = {r["world"]: r for r in csv.DictReader(f)}

    controls = t.calendar()
    summary_rows, cohort_rows, region_rows, sparse_rows, rej_rows, check_rows = [], [], [], [], [], []
    all_events, handoff_rows = [], []
    world_masks: dict[str, np.ndarray] = {}
    map_points: dict[tuple[str, str], list[tuple[float, float, int]]] = {}
    pool_points: dict[str, dict[int, list[tuple[float, float]]]] = {}
    busiest_region: dict[str, int] = {}
    manifest_worlds: dict[str, Any] = {}

    for path in a.r.DEV:
        tw0 = perf_counter()
        world = path.stem.removeprefix("full-local-weather-")
        env = s3b.WorldEnvironment(path, OWN, hours=(FIRST_YEAR * 1440 - 337, END_YEAR * 1440 + 337))
        pools = f3.build_region_pools(path, env)
        sample_cache: dict[tuple[int, int], s3b.EnvSample] = {}
        expected_raw, planet_scale = f3.compute_planet_scale(env, pools, sample_cache)
        fastest = rev.reference_speed(controls[world])
        world_masks[world] = env.grid.land_frac
        pool_points[world] = {reg: [(c.lon, c.lat) for c in p.tiles] for reg, p in pools.items()}

        rolls = _load_reference_rolls(world)
        # Build 1.1 intact reference summary for comparison map & table.
        ref_pts = [(r["lon"], r["lat"], r["tick"] // f3.YEAR) for r in rolls if r["spaced_ref"] and 0 <= r["tick"] < YEARS * f3.YEAR]
        map_points[world, "1.1"] = ref_pts
        ref_reg_cnt = Counter(r["region"] for r in rolls if r["spaced_ref"] and 0 <= r["tick"] < YEARS * f3.YEAR)
        busiest_region[world] = ref_reg_cnt.most_common(1)[0][0]
        ref_dist = len({(round(x, 4), round(y, 4)) for x, y, _ in ref_pts})
        ref_top5, ref_hhi = _concentration(ref_reg_cnt)
        ref_gaps = _nearest_gaps([
            (r["opp_id"], r["region"], r["source"], r["lon"], r["lat"], r["tick"])
            for r in rolls if r["spaced_ref"] and 0 <= r["tick"] < YEARS * f3.YEAR
        ])
        summary_rows.append(dict(
            world=world, arm="1.1", eligible_regions=len(ref_reg_cnt),
            raw_tiles="", retained_tiles="", opportunities=sum(1 for r in rolls if 0 <= r["tick"] < YEARS * f3.YEAR),
            pre_spacing_births=sum(1 for r in rolls if 0 <= r["tick"] < YEARS * f3.YEAR),
            spacing_losses=sum(1 for r in rolls if not r["spaced_ref"] and 0 <= r["tick"] < YEARS * f3.YEAR),
            wake_losses=0, cold_losses=0, settled_births=len(ref_pts),
            births_per_yr=len(ref_pts) / float(YEARS), distinct_coords=ref_dist,
            repeat_share=(len(ref_pts) - ref_dist) / len(ref_pts) if ref_pts else 0.0,
            top5_region_share=ref_top5, region_hhi=ref_hhi, **ref_gaps,
            invalid_births=0, spacing_violations=0, crossings=0, bad_safeguards=0,
            peak_speed="", five_days="", turn_fraction="", turn_spread="", variety="",
            iterations="",
        ))

        # 1. Fixed 3C baseline (none & both)
        live_fn, blk_fn, dth_fn, ev_fn, it_fn = _run_fixed_arm(world, env, rolls, tr.ARMS[0], ({}, {}))
        live_fb, blk_fb, dth_fb, ev_fb, it_fb = _run_fixed_arm(world, env, rolls, tr.ARMS[3], (blk_fn, dth_fn))

        # Exact parity check vs corrected 3B-2 coupled.csv
        old_3b2 = ref_3b2[world]
        fb_settled_ids = {sid for sid in (set(live_fb) - set(blk_fb)) if -1 <= int(live_fb[sid][0]["tick"]) // f3.YEAR < YEARS and not (int(live_fb[sid][0]["tick"]) < 0 and int(cal3.clipped(live_fb[sid], dth_fb.get(sid), env.surface)[-1]["tick"]) <= 0)}
        fb_yr02_kept = sum(1 for e in ev_fb if e["status"] in ("accepted", "rejected") and e["reason"] != "wake_suppressed" and e["reason"] != "cold_center_fixed" and 0 <= int(e["start_tick"]) < YEARS * f3.YEAR)
        fb_diff = abs(len(fb_settled_ids) - int(old_3b2["settled_n"])) + abs(fb_yr02_kept - int(old_3b2["kept_before_spacing"]))
        assert fb_diff == 0, f"{world}: fixed_3c_both diverged from 3B-2 ({len(fb_settled_ids)} vs {old_3b2['settled_n']}, kept {fb_yr02_kept} vs {old_3b2['kept_before_spacing']})"

        # 2. Matched-opportunity weighted arms (none & both)
        matched_opps = [
            (r["opp_id"], r["region"], r["tick"], (r["region"] in pools and pools[r["region"]].ref_center_2c_warm))
            for r in rolls
        ]
        live_mn, blk_mn, dth_mn, til_mn, ev_mn, it_mn = _run_weighted_arm(
            world, env, pools, "matched_weighted_none", tr.ARMS[0], sample_cache, matched_opps, planet_scale, "matched"
        )
        live_mb, blk_mb, dth_mb, til_mb, ev_mb, it_mb = _run_weighted_arm(
            world, env, pools, "matched_weighted_both", tr.ARMS[3], sample_cache, matched_opps, planet_scale, "matched",
            initial_decisions=(blk_mn, dth_mn, til_mn),
        )

        # 3. Dynamic separated-rate arms (none & both)
        dyn_opps = []
        for yr in range(FIRST_YEAR, END_YEAR):
            for d in range(60):
                abs_day = yr * 60 + d
                for reg in sorted(pools):
                    oid, tk = f3.make_opportunity(OWN, reg, abs_day)
                    dyn_opps.append((oid, reg, tk, False))
        dyn_opps.sort(key=lambda z: (z[2], int(z[0])))

        live_dn, blk_dn, dth_dn, til_dn, ev_dn, it_dn = _run_weighted_arm(
            world, env, pools, "dynamic_rate_none", tr.ARMS[0], sample_cache, dyn_opps, planet_scale, "dynamic"
        )
        live_db, blk_db, dth_db, til_db, ev_db, it_db = _run_weighted_arm(
            world, env, pools, "dynamic_rate_both", tr.ARMS[3], sample_cache, dyn_opps, planet_scale, "dynamic",
            initial_decisions=(blk_dn, dth_dn, til_dn),
        )

        # Summarize all 6 candidate arms
        arm_bundles = [
            ("fixed_3c_none", live_fn, blk_fn, dth_fn, ev_fn, it_fn),
            ("fixed_3c_both", live_fb, blk_fb, dth_fb, ev_fb, it_fb),
            ("matched_weighted_none", live_mn, blk_mn, dth_mn, ev_mn, it_mn),
            ("matched_weighted_both", live_mb, blk_mb, dth_mb, ev_mb, it_mb),
            ("dynamic_rate_none", live_dn, blk_dn, dth_dn, ev_dn, it_dn),
            ("dynamic_rate_both", live_db, blk_db, dth_db, ev_db, it_db),
        ]
        for aname, lv, blk, dth, evs, iters in arm_bundles:
            summ, coh, regs, rejd = _summarize_arm(world, aname, pools, lv, blk, dth, evs, env.surface, fastest, env)
            summ["iterations"] = iters
            summary_rows.append(summ)
            cohort_rows.extend(coh)
            region_rows.extend(regs)
            sparse_rows.extend([rr for rr in regs if rr["sparse"]])
            rej_rows.append(rejd)
            all_events.extend(evs)
            handoff_rows.extend([e for e in evs if e["status"] == "accepted" and 0 <= int(e["start_tick"]) < YEARS * f3.YEAR])
            map_points[world, aname] = [
                (float(e["lon"]), float(e["lat"]), int(e["start_tick"]) // f3.YEAR)
                for e in evs if e["status"] == "accepted" and 0 <= int(e["start_tick"]) < YEARS * f3.YEAR
            ]

        # Cold settled-wake rebuild & year-0 bounded look-back verification on matched_weighted_both and dynamic_rate_both
        for aname, lv_full, blk_full, dth_full, til_full, opps, mode in [
            ("matched_weighted_both", live_mb, blk_mb, dth_mb, til_mb, matched_opps, "matched"),
            ("dynamic_rate_both", live_db, blk_db, dth_db, til_db, dyn_opps, "dynamic"),
        ]:
            # Cold rebuild from scratch with fresh ledger & Trade band
            lv_c, blk_c, dth_c, til_c, _, _ = _run_weighted_arm(
                world, env, pools, aname, tr.ARMS[3], sample_cache, opps, planet_scale, mode,
                initial_decisions=(blk_full, dth_full, til_full),
            )
            cold_diff = 0.0 if (blk_c == blk_full and dth_c == dth_full and til_c == til_full and lv_c.keys() == lv_full.keys()) else 1.0
            for sid in lv_full:
                if abs(lv_full[sid][-1]["v_max"] - lv_c[sid][-1]["v_max"]) > 1e-12:
                    cold_diff = max(cold_diff, abs(lv_full[sid][-1]["v_max"] - lv_c[sid][-1]["v_max"]))

            # Year-0 standalone bounded look-back check (only settled year -1 ending > -576 h)
            bnd_ledger = tr.WakeLedger()
            omitted = 0
            for sid in sorted(set(lv_full) - set(blk_full), key=lambda k: (int(lv_full[k][0]["tick"]), int(k))):
                if int(lv_full[sid][0]["tick"]) // f3.YEAR != -1:
                    continue
                act = lv_full[sid]
                end_tk = dth_full[sid][0] if sid in dth_full else int(act[-1]["tick"])
                if end_tk > -tr.LOOKBACK_H * f3.HOUR:
                    bnd_ledger.add_storm_rows(sid, [z for z in act if int(z["tick"]) <= end_tk])
                else:
                    omitted += 1
            lv_y0, _, _, til_y0, _, _ = _run_weighted_arm(
                world, env, pools, aname, tr.ARMS[3], sample_cache, opps, planet_scale, mode,
                year_range=(0, 1), seed_ledger=bnd_ledger,
                initial_decisions=(blk_full, dth_full, til_full),
            )
            yr0_full_ids = {sid for sid in lv_full if int(lv_full[sid][0]["tick"]) // f3.YEAR == 0}
            yb_diff = 0.0 if (yr0_full_ids == set(lv_y0.keys()) and all(til_y0[k] == til_full[k] for k in yr0_full_ids)) else 1.0
            for sid in yr0_full_ids:
                pv_f = max(z["v_max"] for z in lv_full[sid])
                pv_y = max(z["v_max"] for z in lv_y0[sid])
                yb_diff = max(yb_diff, abs(pv_f - pv_y))

            check_rows.append(dict(
                world=world, arm=aname,
                fixed_3b2_diff=fb_diff if aname == "dynamic_rate_both" else "",
                cold_rebuild_diff=cold_diff,
                year0_bounded_diff=yb_diff,
                omitted_yr_minus1=omitted,
                yr0_births=len(yr0_full_ids),
            ))

        manifest_worlds[world] = dict(
            seconds=perf_counter() - tw0,
            eligible_regions=len(pools),
            expected_raw=expected_raw,
            planet_scale=planet_scale,
            iterations=dict(
                fixed_none=it_fn, fixed_both=it_fb,
                matched_none=it_mn, matched_both=it_mb,
                dynamic_none=it_dn, dynamic_both=it_db,
            ),
        )
        print(f"{world} complete in {perf_counter() - tw0:.1f}s (scale={planet_scale:.4f}, regions={len(pools)})", flush=True)

    _render_maps(world_masks, map_points, pool_points, busiest_region)

    r3._save_csv("summary", summary_rows, DOC)
    r3._save_csv("cohorts", cohort_rows, DOC)
    r3._save_csv("regions", region_rows, DOC)
    r3._save_csv("sparse", sparse_rows, DOC)
    r3._save_csv("rejections", rej_rows, DOC)
    r3._save_csv("replay_checks", check_rows, DOC)
    r3._save_csv("events", all_events, OUT)
    r3._save_csv("handoff_births", handoff_rows, OUT)

    (OUT / "manifest.json").write_text(json.dumps(dict(
        seed=OWN,
        total_seconds=perf_counter() - t_start,
        hashes=hashes,
        worlds=manifest_worlds,
    ), indent=2) + "\n")
    print(f"3C-1 complete in {perf_counter() - t_start:.1f}s", flush=True)


if __name__ == "__main__":
    main()
