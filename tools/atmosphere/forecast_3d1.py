# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3D-1: strictly causal five-day typhoon forecasts on frozen 3C-6 taper.

Keeps three calculations strictly separated:
  1. Actual path (ActualSolver + Checkpoint): reproduces frozen 3C-6 taper bit-for-bit.
  2. Issued forecast (issue_forecast): uses ONLY issue-time state, current wobble,
     causal wake segments (seg_tick <= issue_tick), alive 2A lows at issue_tick,
     and repeating seasonal climate. Zero access to future states/innovations/births.
  3. Landing outlook (compute_landing_outlook): statistical exposure from actual tracks.

See docs/atmosphere/3d1-forecasts.md.
"""
from __future__ import annotations

from collections import Counter, defaultdict
from dataclasses import dataclass, replace
import hashlib
import heapq
from math import atan2, cos, degrees, exp, hypot, isfinite, pi, radians, sin
from pathlib import Path
import pickle
from typing import Any

import numpy as np

from . import (
    births_3e as b,
    calendar_3a2 as cal,
    formation_3c1b as fb,
    lifecycle_3c2 as f,
    regional_3a2 as reg3,
    run_3a as a,
    structure_3b as s,
    systems_2a as s2a,
    tracks_3a2 as t,
    trail_3b2 as tr,
    trial_3c5 as t5,
    trial_3c6 as t6,
)
from .trades_3a2 import OWN, Trade, lower as uv_lower

OUT = Path(".local/atmosphere/3d1")
DOC = Path("docs/atmosphere/3d1")
POOLS_3C6 = Path(".local/atmosphere/3c6/pools.pkl")
LOWS_CACHE = OUT / "lows_20y.pkl"

GAME_DAYS = 60
STEP_H = 6
ISSUE_EVERY_H = 12
MAX_LEAD_H = 120
LEADS_H = (12, 24, 48, 72, 96, 120)
METHODS = ("constant_velocity", "persistence_steering", "extrapolate_systems", "seasonal_climate")

COLONIES: tuple[tuple[str, float, float], ...] = (
    ("Numazu", 138.86, 35.10),
    ("Taiwan", 121.50, 24.00),
    ("Luzon", 121.00, 15.50),
    ("Hainan", 110.30, 20.00),
    ("Mumbai", 72.82, 18.90),
    ("Chennai", 80.27, 13.08),
    ("Miami", -80.19, 25.76),
    ("Cuba", -79.50, 22.00),
    ("Baja", -109.91, 23.50),
    ("Cairns", 145.77, -16.92),
    ("Darwin", 130.89, -12.42),
    ("Madagascar", 49.40, -18.15),
)

# Pre-registered exponential damping timescales (hours) for zero-innovation extrapolation.
TAU_REG_WAVE_H = 72.0
TAU_LOW_AMP_H = 72.0
TAU_SPELL_H = 24.0
TAU_DRIFT_SLOW_H = 36.0
TAU_DRIFT_FAST_H = 9.0

_WAKE_CFG = tr.ARMS[3]
_NO_WAKE_CFG = tr.ARMS[0]


def load_frozen_inputs() -> tuple[s.WorldEnvironment, Any, Trade, f.Rules]:
    """Load the frozen 3C-6 taper inputs on Earth (game calendar, 60-day year)."""
    env = b.environment()
    if POOLS_3C6.exists():
        with POOLS_3C6.open("rb") as g:
            pools = pickle.load(g)
    else:
        raw_pools = b.pools(env, 25)
        tiles = len(a.p.load_verified_1b_cache()[0].lat_deg)
        pools = b.Chances(env, raw_pools, tiles)
    chances = pools.tune(b.LATE, b.SHARP["game"])
    band = Trade(env.winds, "UV", OWN)
    rules = b.c.edge()
    return env, chances, band, rules


def great_circle_deg(lon1: float, lat1: float, lon2: float, lat2: float) -> float:
    return float(degrees(a.displacement(lon1, lat1, lon2, lat2)[0]))


def approach_bearing_deg(from_lon: float, from_lat: float, to_lon: float, to_lat: float) -> float:
    """Initial bearing (deg CW from north) from storm position to colony."""
    dlon = radians((to_lon - from_lon + 180.0) % 360.0 - 180.0)
    lat1, lat2 = radians(from_lat), radians(to_lat)
    y = sin(dlon) * cos(lat2)
    x = cos(lat1) * sin(lat2) - sin(lat1) * cos(lat2) * cos(dlon)
    return (degrees(atan2(y, x)) + 360.0) % 360.0


def r_gale_fast(v_max: float, r_outer: float, front_phase: float = 0.0) -> float:
    """Exact gale-force (17.5 m/s) radius matching structure_3b.build_profile without GL pressure integral."""
    v_max = max(0.0, float(v_max))
    if v_max < s.GALE_MS:
        return 0.0
    r_outer = s._clip(float(r_outer), 2.0, 11.5)
    fp = s._clip(float(front_phase), 0.0, 1.0)
    r_max = s._clip(0.22 + 0.14 * r_outer - 0.005 * max(0.0, v_max - 20.0) + 0.55 * fp, 0.22, 0.45 * r_outer)
    b_val = s._clip(
        1.15 + 0.75 * s._clip((v_max - 18.0) / 45.0, 0.0, 1.0)
        - 0.35 * s._clip((r_outer - 4.0) / 6.0, 0.0, 1.0)
        - 0.40 * fp,
        0.90,
        2.10,
    )
    return float(s._outer_threshold_radius(s.GALE_MS, v_max, r_max, r_outer, b_val))


def build_low_index(
    env: s.WorldEnvironment,
    first_year: int = 0,
    years: int = 20,
    warmup_days: int = 40,
    cache_path: Path | None = LOWS_CACHE,
) -> dict[int, list[tuple[float, float, float, float, float, float, float, float]]]:
    """Index alive 2A lows by hour with strictly causal backward velocities (h-1 -> h).

    Each tuple: (lon, lat, v_lon_deg_h, v_lat_deg_h, radius_deg, peak_dp_hpa, amp, front_strength).
    """
    if cache_path is not None and cache_path.exists():
        with cache_path.open("rb") as g:
            return pickle.load(g)
    start_h = first_year * 60 * 24 - warmup_days * 24
    end_h = (first_year + years) * (t.YEAR // t.HOUR) + 337
    tracks = s2a.generate_systems(
        env.bg, start_h, end_h, s2a.TRANSPORT_MODES["blend_bounded"], front_variety=True
    )
    lows_by_h: dict[int, list[tuple[float, float, float, float, float, float, float, float]]] = defaultdict(list)
    for sys in tracks:
        if sys.kind != "low":
            continue
        prev_lon = prev_lat = None
        for h, lon_h, lat_h, amp in zip(sys.hours, sys.lon_deg, sys.lat_deg, sys.amp):
            lf, la = float(lon_h), float(lat_h)
            if prev_lon is None or prev_lat is None:
                vlon = 0.0
                vlat = 0.0
            else:
                vlon = (lf - prev_lon + 180.0) % 360.0 - 180.0
                vlat = la - prev_lat
            lows_by_h[int(h)].append((
                lf, la, float(vlon), float(vlat),
                float(sys.radius_deg), float(sys.peak_dp_hpa), float(amp), float(sys.front_strength),
            ))
            prev_lon, prev_lat = lf, la
    result = dict(lows_by_h)
    if cache_path is not None:
        cache_path.parent.mkdir(parents=True, exist_ok=True)
        with cache_path.open("wb") as g:
            pickle.dump(result, g)
    return result


def low_context_from_list(
    lon: float,
    lat: float,
    items: list[tuple[float, float, float, float, float, float, float, float]],
    lead_h: float = 0.0,
    extrapolate: bool = False,
) -> tuple[float, float, float | None]:
    """Compute (dp_2a_hpa, front_interact, birth_r) purely from issue-time known lows."""
    if not items:
        return 0.0, 0.0, None
    amp_decay = exp(-lead_h / TAU_LOW_AMP_H) if (extrapolate and lead_h > 0.0) else 1.0
    dp = 0.0
    best_fi = 0.0
    best_dist = 999.0
    birth_r = None
    for lx, ly, vlon, vlat, rad, peak_dp, amp, f_str in items:
        if extrapolate and lead_h > 0.0:
            lx_eff = (lx + vlon * lead_h + 180.0) % 360.0 - 180.0
            ly_eff = max(-89.5, min(89.5, ly + vlat * lead_h))
        else:
            lx_eff, ly_eff = lx, ly
        amp_eff = amp * amp_decay
        dist = great_circle_deg(lon, lat, lx_eff, ly_eff)
        if dist < rad:
            r = dist / rad
            dp += peak_dp * amp_eff * (1.0 - 3.0 * r * r + 2.0 * r * r * r)
        if dist < 15.0:
            fi = s._clip(amp_eff * max(0.3, f_str) * (1.0 - dist / 15.0), 0.0, 1.0)
            if fi > best_fi:
                best_fi = fi
        if dist < 12.0 and dist < best_dist:
            best_dist = dist
            birth_r = rad
    return dp, best_fi, birth_r


def seasonal_env_sample(
    env: s.WorldEnvironment,
    lon: float,
    lat: float,
    season_tick: int,
    dp_2a: float = 0.0,
    fi: float = 0.0,
    birth_r: float | None = None,
) -> s.EnvSample:
    """Evaluate ONLY repeating seasonal climate fields + caller-supplied synoptic low context."""
    sst = env.sea_2c_at(lon, lat, season_tick)
    _, land, _ = env.surface.at(lon, lat, 0.0)
    i = min(max(0, int((lat + 90.0) / env.grid.config.grid_deg)), len(env.lat_centers) - 1)
    j = int((lon + 180.0) % 360.0 / env.grid.config.grid_deg) % len(env.lon_centers)
    land_5 = float(env.land_5deg[i, j])
    t_sl = s._cyclic_interp_grid(env.bg._t_sl, season_tick, env.lat_centers, env.lon_centers, lon, lat)
    p_sfc = s._cyclic_interp_grid(env.bg._p_sfc, season_tick, env.lat_centers, env.lon_centers, lon, lat)
    vort = s._cyclic_interp_grid(env._vort, season_tick, env.lat_centers, env.lon_centers, lon, lat)
    conv = s._cyclic_interp_grid(env._conv, season_tick, env.lat_centers, env.lon_centers, lon, lat)
    pring = s._cyclic_interp_grid(env._pring, season_tick, env.lat_centers, env.lon_centers, lon, lat)

    sst_eff = sst if isfinite(sst) else t_sl
    q_env = s._clip(
        (1.0 - 0.70 * land_5) * (0.85 - 0.025 * p_sfc) * s._clip((sst_eff - 12.0) / 14.0, 0.25, 1.0),
        0.05,
        1.0,
    )
    flow = env.winds(lon, lat, season_tick)
    shear = hypot(float(flow[2] - flow[0]), float(flow[3] - flow[1]))
    return s.EnvSample(
        sst_c=sst, t_sl_c=t_sl, land=land, land_5deg=land_5, q_env=q_env,
        shear_ms=shear, vort_env=vort, conv_env=conv,
        p_sfc_rel_hpa=p_sfc, p_env_hpa=s.P_STD_HPA + p_sfc + dp_2a,
        p_ring_diff_hpa=pring, front_interact=fi, disturb_radius_deg=birth_r,
    )


def drift_components(band_seed: int, oid: str) -> tuple[np.ndarray, np.ndarray]:
    """Reproduce trial_3c5.Drift RNG draw identically, returning (comp_36, comp_9) separately."""
    seed = hashlib.blake2b(f"{band_seed}|{oid}|drift".encode(), digest_size=16).digest()
    rng = np.random.default_rng(int.from_bytes(seed, "big"))
    comps = []
    for tau, sigma in ((TAU_DRIFT_SLOW_H, 1.2), (TAU_DRIFT_FAST_H, 2.4)):
        decay = np.exp(-6.0 / tau)
        samples = rng.normal(size=(57, 2))
        samples[1:] *= np.sqrt(1.0 - decay ** 2)
        for i in range(1, len(samples)):
            samples[i] += decay * samples[i - 1]
        comps.append(sigma * samples)
    return comps[0], comps[1]


def wake_from_rows(
    rows: np.ndarray,
    x: float,
    y: float,
    tick: int,
    exclude_idx: int = -1,
) -> tuple[float, float]:
    """Pure numpy wake query matching lifecycle_3c2.Ledger.wake on caller-filtered rows."""
    if rows is None or len(rows) == 0:
        return 0.0, 0.0
    age = (tick - rows[:, 1]) / t.HOUR
    mask = (
        (age > 0.0)
        & (age <= tr.LOOKBACK_H)
        & (rows[:, 0] != exclude_idx)
        & (np.abs(y - rows[:, 3]) <= 2.5 * rows[:, 7])
    )
    r = rows[mask]
    if len(r) == 0:
        return 0.0, 0.0
    age = age[mask]
    d = np.degrees(a.displacement(x, np.full(len(r), y), r[:, 2], r[:, 3])[0])
    ids, where = np.unique(r[:, 0], return_inverse=True)
    out = []
    for amp, width, life, cap in ((4, 6, tr.TAU_SEA_H, tr.CAP_DT_C), (5, 7, tr.TAU_MOIST_H, tr.CAP_DQ)):
        val = np.where(d <= 2.5 * r[:, width], r[:, amp] * np.exp(-0.5 * (d / r[:, width]) ** 2) * np.exp(-age / life), 0.0)
        best = np.zeros(len(ids))
        np.maximum.at(best, where, val)
        out.append(min(float(best.sum()), cap))
    return out[0], out[1]


# ---------------------------------------------------------------------------
# Calculation 1: Actual Path Solver + Derived Checkpoint
# ---------------------------------------------------------------------------

def integrate_with_state(
    env: s.WorldEnvironment,
    sid: str,
    x: float,
    y: float,
    clock: f.Clock,
    band: Any,
    rules: f.Rules,
    ledger: f.Ledger | None = None,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """Exact replica of lifecycle_3c2.integrate returning (full_rows, internal_states_at_each_fix)."""
    cfg = _WAKE_CFG if ledger is not None else _NO_WAKE_CFG
    vig = s.storm_vigour(env.world_seed, sid)
    old: tuple[float, float] | None = None
    dry_h = 0.0
    rows: list[dict[str, Any]] = []
    states: list[dict[str, Any]] = []
    state: s.StormState | None = None
    late = 0.0
    life = f.lifespan(env.world_seed, sid, rules) if rules.span else 0.0
    for h in range(0, 337, 6):
        season, weather, tick = clock.at(h)
        e = f.environment(env, x, y, season, weather)
        dt, dq = ledger.wake(x, y, tick, sid) if ledger is not None else (0.0, 0.0)
        if state is None:
            state = s.StormState(14.0, s.initial_r_outer(env.world_seed, sid, e.disturb_radius_deg), 0.0, 0.0, True, True)
        e = tr.apply_trail_env(e, dt, dq, cfg)
        if rules.gust:
            e = replace(e, shear_ms=max(0.0, e.shear_ms + rules.gust * f.spell(env.world_seed, sid, h)))
        wind = state.v_max * min(1.0, max(0.0, (336 - h) / 24))
        flow = band.winds(x, y, season)
        we, wn = s.coupled_weights(y, wind)
        east, north = band.blend(uv_lower("UV", y, *flow[:2]), flow[2:], we, wn)
        pu, pv = band.perturb(x, y, weather)
        du, dv = t.drift(y, s.coupled_drift_scale(state.r_outer))
        dv += np.sign(y) * min(3.0, rules.pole * max(0.0, abs(y) - 17))
        u, v = t.relax(old, (east + pu + du, north + pv + dv), 6)
        reason = "limit" if h == 336 else "weak" if wind < 10 and h <= 312 else ""
        states.append(dict(
            age_h=h,
            tick=tick,
            lon=x,
            lat=y,
            u=float(u),
            v=float(v),
            old_uv=None if old is None else (float(old[0]), float(old[1])),
            v_max_raw=float(state.v_max),
            r_outer=float(state.r_outer),
            front_phase=float(state.front_phase),
            dry_h=float(dry_h),
            late=float(late),
            spell=float(f.spell(env.world_seed, sid, h)),
        ))
        nxt, dry_h, loss = f.step(state, dry_h, e, y, vig, rules, late=late, life=life)
        late += 6 * state.front_phase
        rows.append(dict(
            tick=tick, age=h, lon=x, lat=y, belt=env.surface.at(x, y, 0.0)[0], u=u, v=v,
            strength=wind / 50, v_max=wind, r_outer=state.r_outer, front_phase=state.front_phase,
            p_env=e.p_env_hpa, land=e.land, sea=e.sst_c, q_env=e.q_env, shear=e.shear_ms,
            dt_wake=dt, dq_wake=dq, reason=reason, **{"loss_" + k: z for k, z in loss.items()},
        ))
        state = nxt
        x, y, *old = t.move(x, y, u, v, 6 * t.PHYSICAL)
    return rows, states


def reconstruct_storm(
    env: s.WorldEnvironment,
    sid: str,
    birth_lon: float,
    birth_lat: float,
    birth_tick: int,
    band: Trade,
    rules: f.Rules,
    wake_rows: np.ndarray | None = None,
) -> tuple[list[dict[str, Any]], list[dict[str, Any]]]:
    """On-demand single-storm reconstruction from formation using its prior wake rows."""
    ledger = f.Ledger()
    if wake_rows is not None and len(wake_rows):
        ledger.rows = wake_rows.copy()
    clock = f.same(birth_tick)
    steering = t6.Taper(band, sid, clock)
    rows, states = integrate_with_state(env, sid, birth_lon, birth_lat, clock, steering, rules, ledger)
    active = cal.active(rows)
    return active, states[: len(active)]


@dataclass
class Checkpoint:
    """Derived simulation state snapshot enabling reload/eviction parity with zero warm-up leakage."""
    next_day: int
    first_year: int
    years_end_day: int
    paths: dict[str, list[dict[str, Any]]]
    internal_states: dict[str, list[dict[str, Any]]]
    living: list[str]
    contacts: list[tuple[int, str, str]]
    deaths: dict[str, int]
    ledger_rows: np.ndarray
    ledger_index: dict[str, int]
    log: dict[str, int]
    wake_segments_by_sid: dict[str, np.ndarray]


def _make_checkpoint(
    next_day: int,
    first_year: int,
    years_end_day: int,
    paths: dict[str, list[dict[str, Any]]],
    internal_states: dict[str, list[dict[str, Any]]],
    living: list[str],
    contacts: list[tuple[int, str, str]],
    deaths: dict[str, int],
    ledger: f.Ledger,
    log: Counter[str],
    wake_segments_by_sid: dict[str, np.ndarray],
) -> Checkpoint:
    return Checkpoint(
        next_day=next_day,
        first_year=first_year,
        years_end_day=years_end_day,
        paths={k: list(v) for k, v in paths.items()},
        internal_states={k: list(v) for k, v in internal_states.items()},
        living=list(living),
        contacts=list(contacts),
        deaths=dict(deaths),
        ledger_rows=ledger.rows.copy(),
        ledger_index=dict(ledger.index),
        log=dict(log),
        wake_segments_by_sid={k: v.copy() for k, v in wake_segments_by_sid.items()},
    )


def _segments_for_storm(sid_idx: int, sid: str, active_rows: list[dict[str, Any]]) -> np.ndarray:
    out = []
    for r in active_rows:
        seg = tr.make_segment(
            sid, r["tick"], r["lon"], r["lat"], r["v_max"], r["r_outer"], r["land"], r["u"], r["v"]
        )
        if seg:
            out.append((sid_idx, seg.tick, seg.lon, seg.lat, seg.dt0_c, seg.dq0, seg.w_sea_deg, seg.w_moist_deg))
    return np.array(out, dtype=float) if out else np.empty((0, 8), dtype=float)


def run_actual(
    env: s.WorldEnvironment,
    chances: Any,
    band: Trade,
    rules: f.Rules,
    raw: float,
    first: int,
    years: int,
    warmup: int = 40,
    *,
    checkpoint_years: tuple[int, ...] = (),
    checkpoint_in: Checkpoint | None = None,
    record_wake_archive: bool = True,
) -> dict[str, Any]:
    """Run actual frozen 3C-6 taper solver (game calendar), reproducing births_3e.season bit-for-bit."""
    length = GAME_DAYS
    end_day = (first + years) * length
    if first + years > env.weather_years or (first * length - warmup) * 60 < -40 * length:
        raise ValueError("Birth window including warm-up exceeds Earth weather coverage")
    per = raw / chances.total * 60 / length
    surface = env.surface
    ckpt_days = {y * length: y for y in checkpoint_years}
    checkpoints: dict[int, Checkpoint] = {}

    if checkpoint_in is not None:
        start_day = checkpoint_in.next_day
        ledger = f.Ledger()
        ledger.rows = checkpoint_in.ledger_rows.copy()
        ledger.index = dict(checkpoint_in.ledger_index)
        living = list(checkpoint_in.living)
        contacts = list(checkpoint_in.contacts)
        heapq.heapify(contacts)
        deaths = dict(checkpoint_in.deaths)
        paths = {k: list(v) for k, v in checkpoint_in.paths.items()}
        internal_states = {k: list(v) for k, v in checkpoint_in.internal_states.items()}
        log = Counter(checkpoint_in.log)
        wake_archive = {k: v.copy() for k, v in checkpoint_in.wake_segments_by_sid.items()}
    else:
        start_day = first * length - warmup
        ledger = f.Ledger()
        living = []
        contacts = []
        deaths = {}
        paths = {}
        internal_states = {}
        log = Counter()
        wake_archive = {}

    draws = []
    for day in range(start_day, end_day):
        for reg in chances.regions:
            oid, tick = fb.make_opportunity(env.world_seed, reg, day)
            draws.append((tick, reg, oid, day))

    prev_day = None
    for tick, reg, oid, day in sorted(draws):
        if prev_day is not None and day != prev_day and day in ckpt_days:
            checkpoints[ckpt_days[day]] = _make_checkpoint(
                day, first, end_day, paths, internal_states, living, contacts, deaths,
                ledger, log, wake_archive,
            )
        prev_day = day

        index = b.climate_day(day, length)
        mass = chances.mass(reg, index)
        u = fb.draw_unit(env.world_seed, tick, reg, oid, "opp")
        chance = per * mass.sum()
        if u >= min(0.95, chance):
            continue
        counted = day >= first * length
        log["raw"] += counted
        while contacts and contacts[0][0] <= tick:
            when, one, two = heapq.heappop(contacts)
            if one in deaths or two in deaths:
                continue
            r, q = cal.point(paths[one], when, surface), cal.point(paths[two], when, surface)
            loser = one if (r["strength"], -int(one)) < (q["strength"], -int(two)) else two
            deaths[loser] = when
            n = ledger.index[loser] if loser in ledger.index else -1
            ledger.rows = ledger.rows[(ledger.rows[:, 0] != n) | (ledger.rows[:, 1] <= when)]
        living = [k for k in living if k not in deaths and paths[k][-1]["tick"] > tick]
        ledger.prune(tick)
        cells = chances.regions[reg].subcells
        trail = np.array([ledger.wake(c.rep.lon, c.rep.lat, tick, oid) for c in cells])
        cooled = chances.mass(reg, index, trail[:, 0], trail[:, 1])
        if u >= min(0.95, per * cooled.sum()):
            log["trail"] += counted
            continue
        pick = np.searchsorted(
            np.cumsum(cooled), fb.draw_unit(env.world_seed, tick, reg, oid, "loc") * cooled.sum(), side="right"
        )
        cell = cells[min(int(pick), len(cells) - 1)]
        tile = cell.members[int(fb.draw_unit(env.world_seed, tick, reg, oid, "tile") * len(cell.members))]
        here = dict(lon=tile.lon, belt=surface.at(tile.lon, tile.lat, 0.0)[0])
        if any(b.apart(cal.point(paths[k], tick, surface), here) for k in living):
            log["cancelled"] += counted
            continue
        clock = f.same(tick)
        steering = t6.Taper(band, oid, clock)
        full_rows, full_states = integrate_with_state(env, oid, tile.lon, tile.lat, clock, steering, rules, ledger)
        path = cal.active(full_rows)
        ledger.add(oid, path)
        if record_wake_archive and oid in ledger.index:
            wake_archive[oid] = _segments_for_storm(ledger.index[oid], oid, path)
        for k in living:
            stop = min(path[-1]["tick"], paths[k][-1]["tick"])
            for when in range((tick // t.HOUR + 1) * t.HOUR, stop, t.HOUR):
                if cal.close(cal.point(path, when, surface), cal.point(paths[k], when, surface), b.MEET):
                    heapq.heappush(contacts, (when, k, oid))
                    break
        paths[oid] = path
        internal_states[oid] = full_states[: len(path)]
        living.append(oid)
        log["born"] += counted

    out_paths: dict[str, list[dict[str, Any]]] = {}
    out_states: dict[str, list[dict[str, Any]]] = {}
    out_meta: dict[str, dict[str, Any]] = {}
    for k, p in paths.items():
        if p[0]["tick"] >= first * length * t.DAY:
            death_tick = deaths.get(k)
            trimmed = [r for r in p if r["tick"] <= (death_tick if death_tick is not None else p[-1]["tick"])]
            out_paths[k] = trimmed
            out_states[k] = internal_states[k][: len(trimmed)]
            out_meta[k] = dict(
                storm_id=k,
                birth_tick=p[0]["tick"],
                birth_year=int(p[0]["tick"] // (length * t.DAY)),
                merged=(k in deaths),
                death_tick=death_tick if death_tick is not None else p[-1]["tick"],
                end_reason="meeting" if k in deaths else p[-1]["reason"],
            )
    log["merged"] = sum(k in deaths for k in out_paths)

    # Full wake archive truncated at final death_tick (used ONLY with strict seg_tick <= issue_tick filter).
    all_wake_rows = np.empty((0, 8), dtype=float)
    if record_wake_archive and wake_archive:
        chunks = []
        for k, segs in wake_archive.items():
            if len(segs):
                dt = deaths.get(k)
                kept = segs[segs[:, 1] <= dt] if dt is not None else segs
                if len(kept):
                    chunks.append(kept)
        if chunks:
            all_wake_rows = np.vstack(chunks)

    return dict(
        paths=out_paths,
        states=out_states,
        meta=out_meta,
        log=dict(log),
        checkpoints=checkpoints,
        ledger_index=dict(ledger.index),
        all_wake_rows=all_wake_rows,
    )


def filter_causal_wakes(
    all_wake_rows: np.ndarray,
    issue_tick: int,
    exclude_idx: int,
) -> np.ndarray:
    """Strictly causal wake filter: segments from OTHER storms at tick <= issue_tick within 576 h."""
    if all_wake_rows is None or len(all_wake_rows) == 0:
        return np.empty((0, 8), dtype=float)
    lo = issue_tick - tr.LOOKBACK_H * t.HOUR
    mask = (
        (all_wake_rows[:, 1] >= lo)
        & (all_wake_rows[:, 1] <= issue_tick)
        & (all_wake_rows[:, 0] != exclude_idx)
    )
    return all_wake_rows[mask]


# ---------------------------------------------------------------------------
# Calculation 2: Strictly Causal Issued Forecast
# ---------------------------------------------------------------------------

def issue_forecast(
    method: str,
    issue_state: dict[str, Any],
    known_lows: list[tuple[float, float, float, float, float, float, float, float]],
    causal_wake_rows: np.ndarray,
    env: s.WorldEnvironment,
    band: Trade,
    rules: f.Rules,
    max_lead_h: int = MAX_LEAD_H,
) -> list[dict[str, Any]]:
    """Project one storm up to max_lead_h (default 120 h) in 6-hour steps using ONLY issue-time info.

    Never reads actual future tracks, future Drift innovations, future regional waves,
    future 2A lows, future births, future wake rows, or hidden vigour/lifespan.
    """
    if method not in METHODS:
        raise ValueError(f"Unknown forecast method: {method}")

    sid = issue_state["storm_id"]
    issue_tick = int(issue_state["issue_tick"])
    age0 = int(issue_state["age_h"])
    x = float(issue_state["lon"])
    y = float(issue_state["lat"])
    u = float(issue_state["u"])
    v = float(issue_state["v"])
    old_uv = issue_state["old_uv"]
    dry_h = float(issue_state["dry_h"])
    late = float(issue_state["late"])
    o1_0 = np.asarray(issue_state["o1_0"], dtype=float)
    o2_0 = np.asarray(issue_state["o2_0"], dtype=float)
    spell_0 = float(issue_state["spell_0"])

    # Issue-time regional wave evaluated strictly at issue_tick.
    reg0_u, reg0_v = reg3.anomaly(band.seed, x, y, issue_tick)

    # Neutral unknown storm traits (never peek at hidden storm_vigour or lifespan).
    vig_neutral = 1.0
    life_neutral = float(rules.span) if rules.span else 0.0

    state = s.StormState(
        v_max=float(issue_state["v_max_raw"]),
        r_outer=float(issue_state["r_outer"]),
        front_phase=float(issue_state["front_phase"]),
        age_h=float(age0),
        core_active=True,
        rain_active=True,
    )

    out: list[dict[str, Any]] = []
    # Never allow forecast rows to pass 336 h total age.
    n_steps = min(max_lead_h, 336 - age0)
    for lead_h in range(0, n_steps + 1, STEP_H):
        total_age = age0 + lead_h
        valid_tick = issue_tick + lead_h * t.HOUR
        wind = state.v_max * min(1.0, max(0.0, (336 - total_age) / 24))
        reason = "limit" if total_age == 336 else "weak" if wind < 10 and total_age <= 312 else ""

        # Compute environment strictly from repeating seasonal climate + causal lows + causal wakes.
        if method in ("constant_velocity", "seasonal_climate"):
            dp_2a, fi, birth_r = 0.0, 0.0, None
            spell_eff = 0.0
        elif method == "persistence_steering":
            dp_2a, fi, birth_r = low_context_from_list(x, y, known_lows, lead_h=0.0, extrapolate=False)
            spell_eff = spell_0
        else:  # extrapolate_systems
            dp_2a, fi, birth_r = low_context_from_list(x, y, known_lows, lead_h=float(lead_h), extrapolate=True)
            spell_eff = spell_0 * exp(-lead_h / TAU_SPELL_H)

        e = seasonal_env_sample(env, x, y, valid_tick, dp_2a=dp_2a, fi=fi, birth_r=birth_r)
        dt_w, dq_w = wake_from_rows(causal_wake_rows, x, y, valid_tick, exclude_idx=-1)
        e = tr.apply_trail_env(e, dt_w, dq_w, _WAKE_CFG)
        if rules.gust:
            e = replace(e, shear_ms=max(0.0, e.shear_ms + rules.gust * spell_eff))

        # Compute steering velocity for this step.
        if lead_h == 0:
            step_u, step_v = u, v
            next_old = (u, v)
        elif method == "constant_velocity":
            step_u, step_v = u, v
            next_old = (u, v)
        else:
            flow = band.winds(x, y, valid_tick)
            we, wn = s.coupled_weights(y, wind)
            east, north = band.blend(uv_lower("UV", y, *flow[:2]), flow[2:], we, wn)
            if method == "seasonal_climate":
                pu, pv = 0.0, 0.0
            elif method == "persistence_steering":
                g_lat = t6.gain(y)
                pu = float(reg0_u + g_lat * (o1_0[0] + o2_0[0]))
                pv = float(reg0_v + g_lat * (o1_0[1] + o2_0[1]))
            else:  # extrapolate_systems
                g_lat = t6.gain(y)
                ru, rv = reg3.anomaly(band.seed, x, y, issue_tick)
                w_reg = exp(-lead_h / TAU_REG_WAVE_H)
                w1 = exp(-lead_h / TAU_DRIFT_SLOW_H)
                w2 = exp(-lead_h / TAU_DRIFT_FAST_H)
                pu = float(ru * w_reg + g_lat * (o1_0[0] * w1 + o2_0[0] * w2))
                pv = float(rv * w_reg + g_lat * (o1_0[1] * w1 + o2_0[1] * w2))
            du, dv = t.drift(y, s.coupled_drift_scale(state.r_outer))
            dv += np.sign(y) * min(3.0, rules.pole * max(0.0, abs(y) - 17))
            step_u, step_v = t.relax(old_uv, (east + pu + du, north + pv + dv), STEP_H)
            next_old = (float(step_u), float(step_v))

        out.append(dict(
            storm_id=sid,
            issue_tick=issue_tick,
            lead_h=lead_h,
            valid_tick=valid_tick,
            age_h=total_age,
            lon=float(x),
            lat=float(y),
            u=float(step_u),
            v=float(step_v),
            v_max=float(wind),
            r_outer=float(state.r_outer),
            r_gale=r_gale_fast(wind, state.r_outer, state.front_phase),
            front_phase=float(state.front_phase),
            land=float(e.land),
            reason=reason,
        ))
        if reason:
            break
        if lead_h == n_steps:
            break

        # Advance intensity/size/position to next 6-hour fix.
        nxt, dry_h, _ = f.step(state, dry_h, e, y, vig_neutral, rules, dt=STEP_H, late=late, life=life_neutral)
        late += STEP_H * state.front_phase
        state = nxt
        if method == "constant_velocity":
            x, y, u, v = t.move(x, y, u, v, STEP_H * t.PHYSICAL)
            old_uv = (float(u), float(v))
        else:
            x, y, nu, nv = t.move(x, y, step_u, step_v, STEP_H * t.PHYSICAL)
            u, v = float(nu), float(nv)
            old_uv = (float(nu), float(nv))
            if lead_h == 0:
                _ = next_old
    return out


def make_issue_state(
    sid: str,
    birth_tick: int,
    internal_state: dict[str, Any],
    o1_0: np.ndarray,
    o2_0: np.ndarray,
) -> dict[str, Any]:
    """Build a strictly causal issue-time snapshot containing NO future array values."""
    return dict(
        storm_id=sid,
        birth_tick=int(birth_tick),
        issue_tick=int(internal_state["tick"]),
        age_h=int(internal_state["age_h"]),
        lon=float(internal_state["lon"]),
        lat=float(internal_state["lat"]),
        u=float(internal_state["u"]),
        v=float(internal_state["v"]),
        old_uv=internal_state["old_uv"],
        v_max_raw=float(internal_state["v_max_raw"]),
        r_outer=float(internal_state["r_outer"]),
        front_phase=float(internal_state["front_phase"]),
        dry_h=float(internal_state["dry_h"]),
        late=float(internal_state["late"]),
        spell_0=float(internal_state["spell"]),
        o1_0=(float(o1_0[0]), float(o1_0[1])),
        o2_0=(float(o2_0[0]), float(o2_0[1])),
    )


def issue_schedule_indices(active_rows: list[dict[str, Any]]) -> list[int]:
    """Return fix indices where forecasts are issued: age 0, 12, 24, ... while still active."""
    out = []
    for i, r in enumerate(active_rows):
        if r["age"] % ISSUE_EVERY_H == 0 and r["reason"] == "":
            out.append(i)
    return out


# ---------------------------------------------------------------------------
# Calculation 3: Landing Outlook (decoupled from player forecasts)
# ---------------------------------------------------------------------------

def compute_landing_outlook(
    paths: dict[str, list[dict[str, Any]]],
    meta: dict[str, dict[str, Any]],
    year_range: tuple[int, int],
    colonies: tuple[tuple[str, float, float], ...] = COLONIES,
) -> list[dict[str, Any]]:
    """Compute statistical exposure outlook over requested actual years ONLY."""
    y0, y1 = year_range
    n_years = max(1, y1 - y0 + 1)
    selected = {
        sid: p for sid, p in paths.items()
        if y0 <= meta[sid]["birth_year"] <= y1
    }
    rows = []
    for name, clon, clat in colonies:
        outer_hits = 0
        gale_hits = 0
        months: Counter[int] = Counter()
        bearings: list[float] = []
        for sid, p in selected.items():
            hit_outer = False
            hit_gale = False
            best_dist = 999.0
            best_row = None
            for r in p:
                d = great_circle_deg(r["lon"], r["lat"], clon, clat)
                if d <= r["r_outer"]:
                    hit_outer = True
                    if d < best_dist:
                        best_dist = d
                        best_row = r
                rg = r_gale_fast(r["v_max"], r["r_outer"], r["front_phase"])
                if rg > 0.0 and d <= rg:
                    hit_gale = True
            if hit_outer and best_row is not None:
                outer_hits += 1
                day_in_year = (best_row["tick"] / t.DAY) % GAME_DAYS
                months[min(12, int(day_in_year / 5.0) + 1)] += 1
                bearings.append(approach_bearing_deg(best_row["lon"], best_row["lat"], clon, clat))
            if hit_gale:
                gale_hits += 1
        top_months = ",".join(str(m) for m, _ in months.most_common(3))
        if bearings:
            rad = np.radians(bearings)
            med_brg = float((degrees(atan2(float(np.mean(np.sin(rad))), float(np.mean(np.cos(rad))))) + 360.0) % 360.0)
        else:
            med_brg = float("nan")
        rows.append(dict(
            colony=name,
            lon=clon,
            lat=clat,
            years=n_years,
            outer_hits=outer_hits,
            outer_hits_per_yr=outer_hits / n_years,
            gale_hits=gale_hits,
            gale_hits_per_yr=gale_hits / n_years,
            peak_game_months=top_months,
            mean_approach_bearing_deg=med_brg,
        ))
    return rows
