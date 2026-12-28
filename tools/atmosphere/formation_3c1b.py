# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3C-1b: two-level full open-water birth spots and softened basin contrast.

Leaves formation_3c1.py untouched. Zero Earth coordinates, zero frozen-model edits.
See docs/atmosphere/3c1-formation.md.
"""
from __future__ import annotations

from collections import defaultdict
from dataclasses import dataclass, replace
from math import cos, degrees, floor, isfinite, pi, radians
from pathlib import Path

import numpy as np

from . import formation_3c1 as f1
from . import run_3a as a
from . import structure_3b as s3b
from . import trail_3b2 as tr

# Re-export shared constants & helpers from 3C-1
OWN = f1.OWN
HOUR = f1.HOUR
DAY = f1.DAY
YEAR = f1.YEAR
SEA_ROOM_DEG = f1.SEA_ROOM_DEG
DEEP_SEA_M = f1.DEEP_SEA_M
WARM_SEA_C = f1.WARM_SEA_C
BASE_RATE_COEFF = f1.BASE_RATE_COEFF
PLANET_TARGET_RAW = f1.PLANET_TARGET_RAW
MIN_WAKE_SURVIVAL = f1.MIN_WAKE_SURVIVAL
MAX_OPP_PROB = f1.MAX_OPP_PROB
APART_DEG = f1.APART_DEG
region_of = f1.region_of
sector_of = f1.sector_of
openness_at = f1.openness_at
f_sst_factor = f1.f_sst_factor
make_opportunity = f1.make_opportunity
draw_unit = f1.draw_unit
matched_wake_survival = f1.matched_wake_survival
inspect_track_3c1 = f1.inspect_track_3c1
find_spacing_violations = f1.find_spacing_violations


def _clip(x: float, lo: float, hi: float) -> float:
    return lo if x < lo else hi if x > hi else x


@dataclass(frozen=True)
class TilePoint:
    tile_id: int
    lon: float
    lat: float
    belt: float
    openness: float


@dataclass(frozen=True)
class SubcellPool:
    subcell: tuple[int, int]
    rep: TilePoint
    members: tuple[TilePoint, ...]


@dataclass(frozen=True)
class FullRegionPool:
    region: int
    hemisphere: str
    sector: str
    total_open_tiles: int
    subcells: tuple[SubcellPool, ...]
    ref_center_tile_id: int | None
    ref_center_2c_warm: bool
    sparse: bool


def pool_region(lon, belt):
    # Preserve every original opportunity ID. Add a second pair of six-degree rows.
    if abs(belt) < 20:
        return region_of(lon, belt)
    return 144 + region_of(lon, belt - (12 if belt > 0 else -12))


def build_full_region_pools(tsv_path: Path, env: s3b.WorldEnvironment, *, limit=20) -> dict[int, FullRegionPool]:
    """Build two-level pools retaining ALL eligible warm, deep, open-water tiles per subcell."""
    if limit not in (20, 25, 26, 30):
        raise ValueError(limit)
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
                if abs(lat) < limit+5:
                    shores[(lat < 0.0, int(abs(lat)), int(floor(lon + 540.0)) % 360)].append((lon, lat))
                continue
            if kind != "O":
                raise ValueError(f"Unexpected tile kind: {kind}")
            ab = abs(belt)
            if not (8.0 <= ab < limit and lat * belt > 0.0):
                continue
            elev = round(float(r[11]) + 8192.0) - 8192
            if elev > -DEEP_SEA_M:
                continue
            lo = f1._quantize_half(float(r[5]))
            hi = f1._quantize_half(float(r[6]))
            ref_warm = (hi >= WARM_SEA_C and hi < 999.0 and lo > -999.0 and lo <= hi)

            gi = min(max(0, int((lat + 90.0) / grid_deg)), n_lat - 1)
            gj = int((lon + 180.0) % 360.0 / grid_deg) % n_lon
            sea2c_max = float(np.max(seas[:, gi, gj])) if g.ocean_frac[gi, gj] > 0.0 else float("nan")
            warm_2c = isfinite(sea2c_max) and sea2c_max >= WARM_SEA_C
            if not (ref_warm or warm_2c):
                continue
            reg = pool_region(lon, belt)
            ocean_rows.append((reg, int(r[0]), lon, lat, belt, lo, hi, sea2c_max, 1.0 if ref_warm else 0.0))

    allowed_land = 0.02 * pi * SEA_ROOM_DEG * SEA_ROOM_DEG / (0.866 * tile_deg * tile_deg)
    open_cache: dict[tuple[int, float, float], bool] = {}
    op_cache: dict[tuple[int, int, bool], float] = {}

    def open_sea(tid: int, lon: float, lat: float) -> bool:
        key = (tid, lon, lat)
        cached = open_cache.get(key)
        if cached is not None:
            return cached
        y = abs(lat)
        side = int(SEA_ROOM_DEG / cos(radians(y + SEA_ROOM_DEG))) + 1
        found = 0
        ok = True
        for dy in range(-3, 4):
            y2 = lat + dy
            if abs(y2) >= limit+5:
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

    def cached_openness(lon: float, belt: float) -> float:
        ck = surf.key(lon, belt)
        if ck is None:
            return 0.0
        val = op_cache.get(ck)
        if val is None:
            val = openness_at(surf, lon, belt)
            op_cache[ck] = val
        return val

    ref_candidates: dict[int, list[tuple[float, int, float, float, float, float]]] = defaultdict(list)
    warm_2c_by_reg: dict[int, list[tuple[int, float, float, float]]] = defaultdict(list)

    for reg, tid, lon, lat, belt, lo, hi, sea2c_max, is_ref_warm in ocean_rows:
        x = (lon + 540.0) % 360.0
        col = int(x / 10.0)
        row = int((abs(belt)-8)//6)
        if is_ref_warm > 0.5:
            dx = x - col * 10.0 - 5.0
            dy = abs(belt) - row * 6.0 - 11.0
            ref_candidates[reg].append((dx * dx + dy * dy, tid, lon, lat, belt, sea2c_max))
        if isfinite(sea2c_max) and sea2c_max >= WARM_SEA_C:
            warm_2c_by_reg[reg].append((tid, lon, lat, belt))

    ref_center: dict[int, tuple[int, float, float, float, float]] = {}
    for reg, items in ref_candidates.items():
        items.sort()
        for _, tid, lon, lat, belt, sea2c_max in items:
            if open_sea(tid, lon, lat):
                ref_center[reg] = (tid, lon, lat, belt, sea2c_max)
                break

    pools: dict[int, FullRegionPool] = {}
    for reg in sorted(set(warm_2c_by_reg) | set(ref_center)):
        rc = ref_center.get(reg)
        rc_tid = rc[0] if rc is not None else None
        rc_warm = bool(rc is not None and isfinite(rc[4]) and rc[4] >= WARM_SEA_C)

        col = reg % 36
        row = 2*(reg//144)+(reg%72)//36
        sc_buckets: dict[tuple[int, int], list[tuple[float, TilePoint]]] = defaultdict(list)
        for tid, lon, lat, belt in warm_2c_by_reg.get(reg, []):
            op = cached_openness(lon, belt)
            if op <= 0.0:
                continue
            if not open_sea(tid, lon, lat):
                continue
            x = (lon + 540.0) % 360.0
            lx = x - col * 10.0
            ly = abs(belt) - (8.0 + row * 6.0)
            sc = min(4, int(lx / 2.0))
            sr = min(3, int(ly / 1.5))
            dx = lx - (sc * 2.0 + 1.0)
            dy = ly - (sr * 1.5 + 0.75)
            sc_buckets[(sc, sr)].append((dx * dx + dy * dy, TilePoint(tid, lon, lat, belt, op)))

        subcells: list[SubcellPool] = []
        total_tiles = 0
        for sc_key in sorted(sc_buckets):
            items = sc_buckets[sc_key]
            items.sort(key=lambda z: (z[0], z[1].tile_id))
            rep = items[0][1]
            members = tuple(sorted((tp for _, tp in items), key=lambda tp: tp.tile_id))
            total_tiles += len(members)
            subcells.append(SubcellPool(sc_key, rep, members))

        if not subcells:
            continue

        pools[reg] = FullRegionPool(
            region=reg,
            hemisphere="N" if reg % 144 < 72 else "S",
            sector=sector_of(reg % 144),
            total_open_tiles=total_tiles,
            subcells=tuple(subcells),
            ref_center_tile_id=rc_tid,
            ref_center_2c_warm=rc_warm,
            sparse=(total_tiles < 5),
        )
    return pools


def tile_suitability_3c1b(e_eff: s3b.EnvSample, openness: float) -> float:
    """Softened environmental tile suitability (removes triple-counting of p_sfc)."""
    if openness <= 0.0 or not isfinite(e_eff.sst_c):
        return 0.0
    f_sst = f_sst_factor(e_eff.sst_c)
    f_pres = _clip(1.0 - 0.05 * (e_eff.p_env_hpa - s3b.P_STD_HPA), 0.75, 1.30)
    f_moist = _clip((e_eff.q_env - 0.10) / 0.70, 0.40, 1.15) ** 0.7
    f_shear = 1.0 / (1.0 + (max(0.0, e_eff.shear_ms - 8.0) / 14.0) ** 2)
    dyn = _clip((e_eff.vort_env + e_eff.conv_env) / 0.06, -1.5, 2.0)
    f_dyn = _clip(1.0 + 0.15 * dyn, 0.78, 1.30)
    return openness * f_sst * f_pres * f_moist * f_shear * f_dyn


def evaluate_full_region(
    pool: FullRegionPool,
    env: s3b.WorldEnvironment,
    abs_tick: int,
    ledger: tr.WakeLedger | None,
    cfg: tr.TrailConfig,
    sample_cache: dict[tuple[int, int], s3b.EnvSample],
    exclude_id: str = "",
    seasonal_only_pressure: bool = False,
) -> tuple[list[SubcellPool], list[float], list[float], list[float], list[float]]:
    """Evaluate active warm subcells with area-weighted (len(members) * w) masses."""
    active_sc: list[SubcellPool] = []
    m_unwaked: list[float] = []
    m_waked: list[float] = []
    dtw_list: list[float] = []
    dqw_list: list[float] = []
    use_trail = ledger is not None and (cfg.sea_trail or cfg.moisture_trail)

    for sc in pool.subcells:
        rep = sc.rep
        ck = (rep.tile_id, abs_tick)
        e_raw = sample_cache.get(ck)
        if e_raw is None:
            e_raw = env.sample(rep.lon, rep.lat, abs_tick)
            sample_cache[ck] = e_raw
        if not (isfinite(e_raw.sst_c) and e_raw.sst_c >= WARM_SEA_C):
            continue
        e_base = replace(e_raw, p_env_hpa=s3b.P_STD_HPA + e_raw.p_sfc_rel_hpa) if seasonal_only_pressure else e_raw
        wu = tile_suitability_3c1b(e_base, rep.openness)
        if use_trail:
            assert ledger is not None
            dtw, dqw = ledger.wake_at(rep.lon, rep.lat, abs_tick, exclude_id, cfg.lookback_h)
            e_eff = tr.apply_trail_env(e_base, dtw, dqw, cfg)
            ww = tile_suitability_3c1b(e_eff, rep.openness)
        else:
            dtw, dqw = 0.0, 0.0
            ww = wu
        n_mem = float(len(sc.members))
        active_sc.append(sc)
        m_unwaked.append(n_mem * wu)
        m_waked.append(n_mem * ww)
        dtw_list.append(dtw)
        dqw_list.append(dqw)
    return active_sc, m_unwaked, m_waked, dtw_list, dqw_list


def regional_base_rate_3c1b(masses: list[float], total_open_tiles: int) -> float:
    """Area-weighted, tile-count-invariant regional formation rate."""
    if not masses or total_open_tiles <= 0:
        return 0.0
    return BASE_RATE_COEFF * (sum(masses) / float(total_open_tiles))


def compute_planet_scale_3c1b(
    env: s3b.WorldEnvironment,
    pools: dict[int, FullRegionPool],
    sample_cache: dict[tuple[int, int], s3b.EnvSample] | None = None,
) -> tuple[float, float]:
    """Compute annual unwaked background expectation and global cap scale (target 63 per Option 2)."""
    cache = sample_cache if sample_cache is not None else {}
    no_trail = tr.ARMS[0]
    expected_raw = 0.0
    for pool in pools.values():
        for d in range(60):
            tk = d * DAY + 12 * HOUR
            _, m_u, _, _, _ = evaluate_full_region(
                pool, env, tk, None, no_trail, cache, seasonal_only_pressure=True
            )
            if m_u:
                expected_raw += regional_base_rate_3c1b(m_u, pool.total_open_tiles)
    scale = 1.0 if expected_raw <= 0.0 else min(1.0, PLANET_TARGET_RAW / expected_raw)
    return expected_raw, scale


def choose_subcell_and_tile(
    active_sc: list[SubcellPool],
    masses: list[float],
    env: s3b.WorldEnvironment,
    abs_tick: int,
    u_loc: float,
    u_tile: float,
) -> tuple[SubcellPool, TilePoint]:
    """Two-level deterministic selection: Level 1 subcell by mass, Level 2 warm open tile uniformly."""
    total = sum(masses)
    if total <= 0.0:
        raise ValueError("Total mass must be positive")
    target = _clip(u_loc, 0.0, 1.0 - 1e-15) * total
    acc = 0.0
    chosen_sc = active_sc[-1]
    for sc, m in zip(active_sc, masses):
        acc += m
        if target < acc:
            chosen_sc = sc
            break

    warm_members = [
        tp for tp in chosen_sc.members
        if isfinite(env.sea_2c_at(tp.lon, tp.lat, abs_tick)) and env.sea_2c_at(tp.lon, tp.lat, abs_tick) >= WARM_SEA_C
    ]
    if not warm_members:
        return chosen_sc, chosen_sc.rep
    idx = min(len(warm_members) - 1, int(_clip(u_tile, 0.0, 1.0 - 1e-15) * len(warm_members)))
    return chosen_sc, warm_members[idx]
