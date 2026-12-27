# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3C-1: dynamic birthplaces and separated formation frequency.

Pure, world-agnostic offline formation engine (zero Earth coordinates, zero frozen-model edits).
See docs/atmosphere/3c1-formation.md.
"""
from __future__ import annotations

from collections import defaultdict
from dataclasses import dataclass, replace
import hashlib
from itertools import pairwise
from math import cos, degrees, exp, floor, hypot, isfinite, pi, radians
from pathlib import Path
from typing import Any

import numpy as np

from . import calendar_3a2 as cal3
from . import run_3a as a
from . import structure_3b as s3b
from . import tracks_3a2 as t
from . import trail_3b2 as tr
from .trades_3a2 import OWN, rev

HOUR = t.HOUR
DAY = t.DAY
YEAR = t.YEAR
SEA_ROOM_DEG = 2.7
DEEP_SEA_M = 50
WARM_SEA_C = 26.0
BASE_RATE_COEFF = 0.0164
PLANET_TARGET_RAW = 63.0
MIN_WAKE_SURVIVAL = 0.0125
MAX_OPP_PROB = 0.95
APART_DEG = 13.5


def _clip(x: float, lo: float, hi: float) -> float:
    return lo if x < lo else hi if x > hi else x


def _quantize_half(x: float) -> float:
    return floor(x * 2.0 + 0.5) / 2.0


def region_of(lon: float, belt: float) -> int:
    x = (lon + 540.0) % 360.0
    col = int(x / 10.0)
    row = 0 if abs(belt) < 14.0 else 1
    return (72 if belt < 0.0 else 0) + row * 36 + col


def sector_of(region: int) -> str:
    hemi = "N" if region < 72 else "S"
    lon_center = ((region % 36) * 10 - 180 + 5) % 360
    return f"{hemi}{int(lon_center // 60)}"


def is_tile_eligible(
    kind: str,
    lat: float,
    belt: float,
    elev_m: float,
    sea2c_max: float,
    open_sea: bool,
    openness: float,
) -> bool:
    """Check whether a tile qualifies as a warm, deep, open-water tropical birthplace candidate."""
    if kind != "O":
        return False
    ab = abs(belt)
    if not (8.0 <= ab < 20.0 and lat * belt > 0.0):
        return False
    elev_rounded = round(elev_m + 8192.0) - 8192
    if elev_rounded > -DEEP_SEA_M:
        return False
    if not (isfinite(sea2c_max) and sea2c_max >= WARM_SEA_C):
        return False
    if not open_sea or openness <= 0.0:
        return False
    return True


@dataclass(frozen=True)
class CandidateTile:
    tile_id: int
    region: int
    lon: float
    lat: float
    belt: float
    openness: float
    is_ref_center: bool


@dataclass(frozen=True)
class RegionPool:
    region: int
    hemisphere: str
    sector: str
    raw_eligible_count: int
    tiles: tuple[CandidateTile, ...]
    ref_center_tile_id: int | None
    ref_center_2c_warm: bool
    sparse: bool


def openness_at(surf: t.Surface, lon: float, belt: float) -> float:
    """Match TyphoonSurface.Openness using 1° belt-cell land/water counts in the same hemisphere."""
    water = 0
    total = 0
    for dx in range(-4, 5):
        for dy in range(-4, 5):
            if (belt + dy) * belt <= 0.0:
                continue
            key = surf.key(lon + dx, belt + dy)
            if key is None or key not in surf.cells:
                continue
            dry, wet = surf.cells[key][:2]
            water += wet
            total += dry + wet
    if total == 0:
        return 0.0
    return _clip((water / total - 0.4) / 0.4, 0.0, 1.0)


def build_region_pools(tsv_path: Path, env: s3b.WorldEnvironment) -> dict[int, RegionPool]:
    """Build deterministic subcell-stratified candidate pools for all eligible 10°×6° belt regions."""
    g = env.grid
    seas = env.seas
    surf = env.surface
    grid_deg = g.config.grid_deg
    n_lat = len(g.lat_centers)
    n_lon = len(g.lon_centers)

    shores: dict[tuple[bool, int, int], list[tuple[float, float]]] = defaultdict(list)
    ocean_rows: list[tuple[int, int, float, float, float, float, float, float, float]] = []

    with tsv_path.open() as f:
        meta = f.readline().split()
        tile_deg = float(meta[4]) / 100.0 * 180.0 / pi
        f.readline()  # N shift
        f.readline()  # S shift
        f.readline()  # header
        for line in f:
            r = line.split("\t")
            kind = r[4]
            if kind == "W":
                continue
            lon = float(r[1])
            lat = float(r[2])
            belt = float(r[3])
            if kind == "L":
                if abs(lat) < 25.0:
                    shores[(lat < 0.0, int(abs(lat)), int(floor(lon + 540.0)) % 360)].append((lon, lat))
                continue
            if kind != "O":
                raise ValueError(f"Unexpected tile kind: {kind}")
            ab = abs(belt)
            if not (8.0 <= ab < 20.0 and lat * belt > 0.0):
                continue
            elev = round(float(r[11]) + 8192.0) - 8192
            if elev > -DEEP_SEA_M:
                continue
            lo = _quantize_half(float(r[5]))
            hi = _quantize_half(float(r[6]))
            ref_warm = (hi >= WARM_SEA_C and hi < 999.0 and lo > -999.0 and lo <= hi)

            gi = min(max(0, int((lat + 90.0) / grid_deg)), n_lat - 1)
            gj = int((lon + 180.0) % 360.0 / grid_deg) % n_lon
            sea2c_max = float(np.max(seas[:, gi, gj])) if g.ocean_frac[gi, gj] > 0.0 else float("nan")
            warm_2c = isfinite(sea2c_max) and sea2c_max >= WARM_SEA_C
            if not (ref_warm or warm_2c):
                continue

            reg = region_of(lon, belt)
            ocean_rows.append((reg, int(r[0]), lon, lat, belt, lo, hi, sea2c_max, 1.0 if ref_warm else 0.0))

    allowed_land = 0.02 * pi * SEA_ROOM_DEG * SEA_ROOM_DEG / (0.866 * tile_deg * tile_deg)
    open_cache: dict[tuple[int, float, float], bool] = {}

    def open_sea(tid: int, lon: float, lat: float) -> bool:
        key = (tid, lon, lat)
        if key in open_cache:
            return open_cache[key]
        y = abs(lat)
        side = int(SEA_ROOM_DEG / cos(radians(y + SEA_ROOM_DEG))) + 1
        found = 0
        ok = True
        for dy in range(-3, 4):
            y2 = lat + dy
            if abs(y2) >= 25.0:
                continue
            r2 = int(abs(y2))
            s2 = y2 < 0.0
            for dx in range(-side, side + 1):
                pts = shores.get((s2, r2, int(floor(lon + dx + 540.0)) % 360))
                if not pts:
                    continue
                for lx, ly in pts:
                    if degrees(a.displacement(lx, ly, lon, lat)[0]) < SEA_ROOM_DEG:
                        found += 1
                        if found > allowed_land:
                            ok = False
                            break
                if not ok:
                    break
            if not ok:
                break
        open_cache[key] = ok
        return ok

    # First identify each region's 1.1 closest open-sea center tile (if any).
    ref_candidates: dict[int, list[tuple[float, int, float, float, float, float]]] = defaultdict(list)
    warm_2c_by_reg: dict[int, list[tuple[int, float, float, float, float]]] = defaultdict(list)

    for reg, tid, lon, lat, belt, lo, hi, sea2c_max, is_ref_warm in ocean_rows:
        x = (lon + 540.0) % 360.0
        col = int(x / 10.0)
        row = 0 if abs(belt) < 14.0 else 1
        if is_ref_warm > 0.5:
            dx = x - col * 10.0 - 5.0
            dy = abs(belt) - row * 6.0 - 11.0
            ref_candidates[reg].append((dx * dx + dy * dy, tid, lon, lat, belt, sea2c_max))
        if isfinite(sea2c_max) and sea2c_max >= WARM_SEA_C:
            warm_2c_by_reg[reg].append((tid, lon, lat, belt, sea2c_max))

    ref_center: dict[int, tuple[int, float, float, float, float]] = {}
    for reg, items in ref_candidates.items():
        items.sort()
        for _, tid, lon, lat, belt, sea2c_max in items:
            if open_sea(tid, lon, lat):
                ref_center[reg] = (tid, lon, lat, belt, sea2c_max)
                break

    pools: dict[int, RegionPool] = {}
    all_regs = sorted(set(warm_2c_by_reg) | set(ref_center))
    for reg in all_regs:
        rc = ref_center.get(reg)
        rc_tid = rc[0] if rc is not None else None
        rc_warm = bool(rc is not None and isfinite(rc[4]) and rc[4] >= WARM_SEA_C)

        # Compute openness lazily; filter to open_sea & openness > 0.
        elig_raw = warm_2c_by_reg.get(reg, [])
        # To keep TSV scanning fast, only evaluate exact open_sea for all tiles when <= 20
        # or per 5x4 subcell closest-first when > 20.
        chosen_map: dict[int, CandidateTile] = {}
        raw_count = 0
        if len(elig_raw) <= 20:
            for tid, lon, lat, belt, _ in sorted(elig_raw, key=lambda z: z[0]):
                op = openness_at(surf, lon, belt)
                if op > 0.0 and open_sea(tid, lon, lat):
                    raw_count += 1
                    chosen_map[tid] = CandidateTile(tid, reg, lon, lat, belt, op, tid == rc_tid)
        else:
            subcells: dict[tuple[int, int], list[tuple[float, int, float, float, float]]] = defaultdict(list)
            col = reg % 36
            row = 0 if (reg % 72) < 36 else 1
            for tid, lon, lat, belt, _ in elig_raw:
                x = (lon + 540.0) % 360.0
                lx = x - col * 10.0
                ly = abs(belt) - (8.0 + row * 6.0)
                sc = min(4, int(lx / 2.0))
                sr = min(3, int(ly / 1.5))
                dx = lx - (sc * 2.0 + 1.0)
                dy = ly - (sr * 1.5 + 0.75)
                subcells[(sc, sr)].append((dx * dx + dy * dy, tid, lon, lat, belt))
            raw_count = len(elig_raw)
            for (_, _), items in sorted(subcells.items()):
                items.sort()
                for _, tid, lon, lat, belt in items:
                    op = openness_at(surf, lon, belt)
                    if op > 0.0 and open_sea(tid, lon, lat):
                        chosen_map[tid] = CandidateTile(tid, reg, lon, lat, belt, op, tid == rc_tid)
                        break

        # Ensure 1.1 center tile is always included if it is 2C-warm and has positive openness.
        if rc is not None and rc_warm and rc_tid not in chosen_map:
            op = openness_at(surf, rc[1], rc[3])
            if op > 0.0:
                chosen_map[rc_tid] = CandidateTile(rc_tid, reg, rc[1], rc[2], rc[3], op, True)

        if not chosen_map:
            continue

        tiles = tuple(sorted(chosen_map.values(), key=lambda c: c.tile_id))
        pools[reg] = RegionPool(
            region=reg,
            hemisphere="N" if reg < 72 else "S",
            sector=sector_of(reg),
            raw_eligible_count=raw_count,
            tiles=tiles,
            ref_center_tile_id=rc_tid,
            ref_center_2c_warm=rc_warm,
            sparse=(raw_count < 5 or len(tiles) < 5),
        )
    return pools


def f_sst_factor(sst_eff: float) -> float:
    """Continuous, non-forbidding sea-temperature suitability factor (1.0 at 26.0 °C)."""
    if not isfinite(sst_eff):
        return 0.0
    if sst_eff >= WARM_SEA_C:
        return (BASE_RATE_COEFF + 0.0491 * _clip((sst_eff - WARM_SEA_C) / 6.0, 0.0, 1.0)) / BASE_RATE_COEFF
    return max(0.05, exp(-0.55 * (WARM_SEA_C - sst_eff)))


def tile_suitability(e_eff: s3b.EnvSample, openness: float) -> float:
    """Combined environmental tile weight using post-wake environmental state (zero double-counting)."""
    if openness <= 0.0 or not isfinite(e_eff.sst_c):
        return 0.0
    f_sst = f_sst_factor(e_eff.sst_c)
    f_pres = _clip(1.0 - 0.12 * (e_eff.p_env_hpa - s3b.P_STD_HPA), 0.45, 1.80)
    f_moist = _clip((e_eff.q_env - 0.20) / 0.60, 0.15, 1.25)
    f_shear = 1.0 / (1.0 + (max(0.0, e_eff.shear_ms - 8.0) / 14.0) ** 2)
    dyn = _clip((e_eff.vort_env + e_eff.conv_env) / 0.06, -1.5, 2.0)
    f_dyn = _clip(1.0 + 0.30 * dyn, 0.55, 1.60)
    return openness * f_sst * f_pres * f_moist * f_shear * f_dyn


def evaluate_region(
    pool: RegionPool,
    env: s3b.WorldEnvironment,
    abs_tick: int,
    ledger: tr.WakeLedger | None,
    cfg: tr.TrailConfig,
    sample_cache: dict[tuple[int, int], s3b.EnvSample],
    exclude_id: str = "",
    seasonal_only_pressure: bool = False,
) -> tuple[list[CandidateTile], list[float], list[float], list[float], list[float]]:
    """Evaluate active warm candidates in a region with unwaked and post-wake weights."""
    active_tiles: list[CandidateTile] = []
    w_unwaked: list[float] = []
    w_waked: list[float] = []
    dtw_list: list[float] = []
    dqw_list: list[float] = []
    use_trail = ledger is not None and (cfg.sea_trail or cfg.moisture_trail)

    for tile in pool.tiles:
        ck = (tile.tile_id, abs_tick)
        e_raw = sample_cache.get(ck)
        if e_raw is None:
            e_raw = env.sample(tile.lon, tile.lat, abs_tick)
            sample_cache[ck] = e_raw
        if not (isfinite(e_raw.sst_c) and e_raw.sst_c >= WARM_SEA_C):
            continue
        if seasonal_only_pressure:
            e_base = replace(e_raw, p_env_hpa=s3b.P_STD_HPA + e_raw.p_sfc_rel_hpa)
        else:
            e_base = e_raw
        wu = tile_suitability(e_base, tile.openness)
        if use_trail:
            assert ledger is not None
            dtw, dqw = ledger.wake_at(tile.lon, tile.lat, abs_tick, exclude_id, cfg.lookback_h)
            e_eff = tr.apply_trail_env(e_base, dtw, dqw, cfg)
            ww = tile_suitability(e_eff, tile.openness)
        else:
            dtw, dqw = 0.0, 0.0
            ww = wu
        active_tiles.append(tile)
        w_unwaked.append(wu)
        w_waked.append(ww)
        dtw_list.append(dtw)
        dqw_list.append(dqw)
    return active_tiles, w_unwaked, w_waked, dtw_list, dqw_list


def regional_base_rate(weights: list[float], pool_len: int) -> float:
    """Tile-count-invariant regional formation rate."""
    if not weights or pool_len <= 0:
        return 0.0
    return BASE_RATE_COEFF * (sum(weights) / float(pool_len))


def compute_planet_scale(
    env: s3b.WorldEnvironment,
    pools: dict[int, RegionPool],
    sample_cache: dict[tuple[int, int], s3b.EnvSample] | None = None,
) -> tuple[float, float]:
    """Compute annual unwaked background expectation and global cap scale (identical form to 1.1)."""
    cache = sample_cache if sample_cache is not None else {}
    no_trail = tr.ARMS[0]
    expected_raw = 0.0
    for pool in pools.values():
        n_pool = len(pool.tiles)
        for d in range(60):
            tk = d * DAY + 12 * HOUR
            _, w_u, _, _, _ = evaluate_region(
                pool, env, tk, None, no_trail, cache, seasonal_only_pressure=True
            )
            if w_u:
                expected_raw += regional_base_rate(w_u, n_pool)
    scale = 1.0 if expected_raw <= 0.0 else min(1.0, PLANET_TARGET_RAW / expected_raw)
    return expected_raw, scale


def _hash_u64(payload: str) -> int:
    return int.from_bytes(hashlib.blake2b(payload.encode(), digest_size=8).digest(), "big")


def make_opportunity(world_seed: int, region: int, abs_day: int) -> tuple[str, int]:
    """Deterministic event ID and start tick independent of tile pool and trail."""
    opp_id = str(_hash_u64(f"{world_seed}:{region}:{abs_day}:opp_id"))
    offset = _hash_u64(f"{world_seed}:{region}:{abs_day}:opp_tick") % DAY
    return opp_id, abs_day * DAY + offset


def draw_unit(world_seed: int, abs_tick: int, region: int, opp_id: str, tag: str) -> float:
    """Deterministic uniform draw in [0, 1) keyed by world seed, tick, region, opportunity ID, and tag."""
    return _hash_u64(f"{world_seed}:{abs_tick}:{region}:{opp_id}:{tag}") / float(1 << 64)


def weighted_choose(tiles: list[CandidateTile], weights: list[float], u_loc: float) -> CandidateTile:
    """Choose one candidate tile with probability proportional to weight."""
    total = sum(weights)
    if total <= 0.0:
        raise ValueError("Total weight must be positive")
    target = _clip(u_loc, 0.0, 1.0 - 1e-15) * total
    acc = 0.0
    for tile, w in zip(tiles, weights):
        acc += w
        if target < acc:
            return tile
    return tiles[-1]


def matched_wake_survival(w_unwaked: list[float], w_waked: list[float]) -> float:
    """Exact regional rate ratio for wake survival (no double-counting)."""
    su = sum(w_unwaked)
    sw = sum(w_waked)
    if su <= 0.0:
        return 0.0
    return _clip(sw / su, MIN_WAKE_SURVIVAL, 1.0)


def inspect_track_3c1(world: str, seed: int, sid: str, rows: list[dict[str, Any]], fastest: dict[str, Any]) -> dict[str, Any]:
    """Audit one settled track using actual elapsed ticks for day-five eligibility."""
    last = next(i for i, r in enumerate(rows) if r["reason"])
    act = rows[: last + 1]
    start_tk = int(act[0]["tick"])
    start_lat = float(act[0]["lat"])
    elapsed_h = (int(act[-1]["tick"]) - start_tk) / HOUR
    alive120 = elapsed_h >= 120.0 - 1e-9
    day5_row = next((r for r in act if int(r["tick"]) == start_tk + 120 * HOUR), None) if alive120 else None
    crossing = any(r["lat"] * start_lat < 0.0 for r in rows)
    live_cross = any(r["lat"] * start_lat < 0.0 for r in act)
    reversals = [i for i, (p, q) in enumerate(pairwise(act[:-1])) if p["u"] * q["u"] < 0.0]
    osc = any(k - i < 4 for i, k in zip(reversals, reversals[2:]))
    invalid = any(not isfinite(r[k]) for r in act for k in ("lon", "lat", "u", "v", "strength"))
    jump = any(
        t.distance(p, q) > 30.0 * t.PHYSICAL * (q["tick"] - p["tick"]) / HOUR + 1e-8
        for p, q in pairwise(rows)
    )
    land_gain = any(
        p.get("land", 0.0) == 1.0 and q.get("v_max", q["strength"] * 50.0) > p.get("v_max", p["strength"] * 50.0) + 1e-9
        for p, q in pairwise(act)
    )
    peak_speed = max(hypot(r["u"], r["v"]) for r in act)
    turn = next((abs(q["belt"]) for p, q in pairwise(act[:-1]) if p["u"] < 0.0 <= q["u"]), "")
    west48 = (
        ((act[8]["lon"] - act[0]["lon"] + 180.0) % 360.0 - 180.0) < 0.0
        if elapsed_h >= 48.0 - 1e-9 and len(act) > 8 and int(act[8]["tick"]) == start_tk + 48 * HOUR
        else None
    )
    fast = any(
        hypot(r["u"], r["v"]) * t.PHYSICAL > fastest.get(rev.band(r["lat"]), np.inf) + 1e-8
        for r in act[:-1]
    )
    return dict(
        seed=seed,
        world=world,
        id=sid,
        hemi="N" if start_lat > 0.0 else "S",
        hours=elapsed_h,
        end=act[-1]["reason"],
        alive120=alive120,
        day5_lon=float(day5_row["lon"]) if day5_row is not None else None,
        day5_lat=float(day5_row["lat"]) if day5_row is not None else None,
        turn=turn,
        crossing=crossing,
        live_cross=live_cross,
        osc=osc,
        invalid=invalid,
        jump=jump,
        land_gain=land_gain,
        peak_speed=peak_speed,
        west48=west48,
        fast=fast,
        max_vmax=max(r.get("v_max", r["strength"] * 50.0) for r in act),
        max_router=max(r.get("r_outer", 0.0) for r in act),
    )


def find_spacing_violations(
    settled_paths: dict[str, list[dict[str, Any]]],
    surface: t.Surface,
    radius_deg: float = APART_DEG,
) -> list[tuple[str, str, float]]:
    """Verify no settled storm forms within radius_deg (belt-coordinate check) of a living one."""
    ordered = sorted(settled_paths.items(), key=lambda kv: (int(kv[1][0]["tick"]), int(kv[0])))
    living: list[tuple[str, list[dict[str, Any]]]] = []
    violations: list[tuple[str, str, float]] = []
    for sid, rows in ordered:
        start = int(rows[0]["tick"])
        living = [(oid, orows) for oid, orows in living if int(orows[-1]["tick"]) > start]
        for oid, orows in living:
            pt = cal3.point(orows, start, surface)
            if cal3.close(pt, rows[0], radius_deg):
                d = float(degrees(a.displacement(pt["lon"], pt["belt"], rows[0]["lon"], rows[0]["belt"])[0]))
                violations.append((sid, oid, d))
        living.append((sid, rows))
    return violations
