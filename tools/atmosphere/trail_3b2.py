# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3B-2: storm trail (cold sea wake and atmospheric drying) with bounded look-back.

See docs/atmosphere/3b-trail.md. Leaves structure_3b.py and run_3b.py untouched.
"""
from __future__ import annotations

from dataclasses import dataclass, replace
from math import degrees, exp, hypot, isfinite
from typing import Any

from . import run_3a as a
from . import structure_3b as s3b
from . import tracks_3a2 as t
from .trades_3a2 import Trade

LOOKBACK_H = 576.0      # 24 days = 3 * TAU_SEA_H
TAU_SEA_H = 192.0       # 8.0 days
TAU_MOIST_H = 60.0      # 2.5 days
CAP_DT_C = 6.0
CAP_DQ = 0.40
HOUR = t.HOUR
STEP_H = s3b.STEP_H


def _clip(x: float, lo: float, hi: float) -> float:
    return lo if x < lo else hi if x > hi else x


@dataclass(frozen=True)
class TrailConfig:
    name: str
    sea_trail: bool = False
    moisture_trail: bool = False
    lookback_h: float | None = LOOKBACK_H


ARMS = (
    TrailConfig("none", False, False),
    TrailConfig("sea_only", True, False),
    TrailConfig("moisture_only", False, True),
    TrailConfig("both", True, True),
)


@dataclass(frozen=True)
class WakeSegment:
    storm_id: str
    tick: int
    lon: float
    lat: float
    dt0_c: float
    dq0: float
    w_sea_deg: float
    w_moist_deg: float


def make_segment(
    storm_id: str,
    tick: int,
    lon: float,
    lat: float,
    v_max: float,
    r_outer: float,
    land: float,
    u_ms: float,
    v_ms: float,
) -> WakeSegment | None:
    """Compute cold-wake and drying deposit for one 6-hour storm segment."""
    if land >= 0.8 or v_max <= 10.0:
        return None
    v_trans = hypot(u_ms, v_ms)
    slow_factor = _clip(5.0 / max(v_trans, 2.0), 0.55, 2.2)
    rel = max(0.0, v_max - 10.0) / 35.0
    dt0 = _clip(2.8 * (rel ** 1.8) * slow_factor * (1.0 - land), 0.0, 5.5)
    dq0 = _clip(0.24 * (rel ** 1.2) * (1.0 - 0.5 * land), 0.0, 0.32)
    w_sea = _clip(0.55 * r_outer, 1.5, 4.5)
    w_moist = _clip(0.70 * r_outer, 2.0, 5.5)
    return WakeSegment(storm_id, int(tick), float(lon), float(lat), dt0, dq0, w_sea, w_moist)


class WakeLedger:
    """Stores past storm segments and evaluates inter-storm wake with optional bounded look-back."""

    def __init__(self, segments: list[WakeSegment] | None = None):
        self.segments: list[WakeSegment] = list(segments) if segments else []
        self._by_storm: dict[str, list[WakeSegment]] = {}
        for seg in self.segments:
            self._by_storm.setdefault(seg.storm_id, []).append(seg)

    def add_storm_rows(self, storm_id: str, rows: list[dict[str, Any]]) -> None:
        added = []
        for r in rows:
            seg = make_segment(
                storm_id=storm_id,
                tick=int(r["tick"]),
                lon=float(r["lon"]),
                lat=float(r["lat"]),
                v_max=float(r["v_max"]),
                r_outer=float(r["r_outer"]),
                land=float(r["land"]),
                u_ms=float(r.get("u", 0.0)),
                v_ms=float(r.get("v", 0.0)),
            )
            if seg is not None:
                added.append(seg)
        if added:
            self.segments.extend(added)
            self._by_storm.setdefault(storm_id, []).extend(added)

    def wake_at(
        self,
        lon: float,
        lat: float,
        tick: int,
        exclude_id: str,
        lookback_h: float | None = LOOKBACK_H,
    ) -> tuple[float, float]:
        """Return (dT_wake_c, dq_wake) from distinct prior storms (max per storm, capped sum)."""
        if not self.segments:
            return 0.0, 0.0
        dt_per_storm: dict[str, float] = {}
        dq_per_storm: dict[str, float] = {}
        max_h = float("inf") if lookback_h is None else lookback_h
        for seg in self.segments:
            if seg.storm_id == exclude_id:
                continue
            dt_h = (tick - seg.tick) / HOUR
            if dt_h <= 0.0 or dt_h > max_h:
                continue
            if abs(lat - seg.lat) > 2.5 * seg.w_moist_deg:
                continue
            dist = degrees(a.displacement(lon, lat, seg.lon, seg.lat)[0])
            if seg.dt0_c > 0.0 and dist <= 2.5 * seg.w_sea_deg:
                g_s = exp(-0.5 * (dist / seg.w_sea_deg) ** 2)
                val_t = seg.dt0_c * g_s * exp(-dt_h / TAU_SEA_H)
                prev_t = dt_per_storm.get(seg.storm_id, 0.0)
                if val_t > prev_t:
                    dt_per_storm[seg.storm_id] = val_t
            if seg.dq0 > 0.0 and dist <= 2.5 * seg.w_moist_deg:
                g_m = exp(-0.5 * (dist / seg.w_moist_deg) ** 2)
                val_q = seg.dq0 * g_m * exp(-dt_h / TAU_MOIST_H)
                prev_q = dq_per_storm.get(seg.storm_id, 0.0)
                if val_q > prev_q:
                    dq_per_storm[seg.storm_id] = val_q
        return min(sum(dt_per_storm.values()), CAP_DT_C), min(sum(dq_per_storm.values()), CAP_DQ)


def apply_trail_env(env: s3b.EnvSample, dt_wake: float, dq_wake: float, cfg: TrailConfig) -> s3b.EnvSample:
    """Apply cold-wake SST cooling (with thermodynamic moisture adjustment) and separate air drying."""
    sst_base = env.sst_c
    q_base = env.q_env
    if cfg.sea_trail and dt_wake > 0.0 and isfinite(sst_base):
        sst_eff = sst_base - dt_wake
        denom = _clip((sst_base - 12.0) / 14.0, 0.25, 1.0)
        numer = _clip((sst_eff - 12.0) / 14.0, 0.25, 1.0)
        q_therm = q_base * (numer / denom)
    else:
        sst_eff = sst_base
        q_therm = q_base
    if cfg.moisture_trail and dq_wake > 0.0:
        q_eff = _clip(q_therm * (1.0 - dq_wake), 0.05, 1.0)
    else:
        q_eff = q_therm
    return replace(env, sst_c=sst_eff, q_env=q_eff)


def birth_survival_prob(sst_base: float, dt_wake: float, dq_wake: float, cfg: TrailConfig) -> float:
    """Non-forbidding birth survival factor (always >= 0.0125)."""
    if cfg.sea_trail and dt_wake > 0.0 and isfinite(sst_base):
        sst_eff = sst_base - dt_wake
        base_c = 0.0164 + 0.0491 * _clip((sst_base - 26.0) / 6.0, 0.0, 1.0)
        if sst_eff >= 26.0:
            eff_c = 0.0164 + 0.0491 * _clip((sst_eff - 26.0) / 6.0, 0.0, 1.0)
            f_sea = _clip(eff_c / base_c, 0.15, 1.0)
        else:
            f_sea = max(0.05, 0.15 * exp(-0.45 * (26.0 - sst_eff)))
    else:
        f_sea = 1.0
    if cfg.moisture_trail and dq_wake > 0.0:
        f_moist = _clip(1.0 - 1.5 * dq_wake, 0.25, 1.0)
    else:
        f_moist = 1.0
    return f_sea * f_moist


def evolve_matched_with_trail(
    env_world: s3b.WorldEnvironment,
    storm_id: str,
    base_rows: list[dict[str, Any]],
    ledger: WakeLedger,
    cfg: TrailConfig,
) -> tuple[bool, list[dict[str, Any]], float, float]:
    """Check birth survival and evolve one storm along matched 3B-1 positions with trail wake."""
    x0, y0, tk0 = float(base_rows[0]["lon"]), float(base_rows[0]["lat"]), int(base_rows[0]["tick"])
    e0_raw = env_world.sample(x0, y0, tk0)
    dt0, dq0 = ledger.wake_at(x0, y0, tk0, storm_id, cfg.lookback_h) if (cfg.sea_trail or cfg.moisture_trail) else (0.0, 0.0)
    p_keep = birth_survival_prob(e0_raw.sst_c, dt0, dq0, cfg)
    draw = s3b._seeded_unit(env_world.world_seed, storm_id, "trail_birth")
    if (cfg.sea_trail or cfg.moisture_trail) and draw >= p_keep:
        return False, [], dt0, dq0

    r0 = s3b.initial_r_outer(env_world.world_seed, storm_id, e0_raw.disturb_radius_deg)
    vig = s3b.storm_vigour(env_world.world_seed, storm_id)
    state = s3b.StormState(14.0, r0, 0.0, 0.0, True, True)
    out = []
    max_dt, max_dq = dt0, dq0
    for n, br in enumerate(base_rows):
        lon, lat, tk = float(br["lon"]), float(br["lat"]), int(br["tick"])
        e_raw = e0_raw if n == 0 else env_world.sample(lon, lat, tk)
        if cfg.sea_trail or cfg.moisture_trail:
            dtw, dqw = (dt0, dq0) if n == 0 else ledger.wake_at(lon, lat, tk, storm_id, cfg.lookback_h)
            e_now = apply_trail_env(e_raw, dtw, dqw, cfg)
        else:
            dtw, dqw, e_now = 0.0, 0.0, e_raw
        if dtw > max_dt:
            max_dt = dtw
        if dqw > max_dq:
            max_dq = dqw
        fade = min(1.0, max(0.0, (336.0 - state.age_h) / 24.0))
        v_eff = state.v_max * fade
        prof = s3b.build_profile(v_eff, state.r_outer, lat, state.front_phase, e_now.land, e_now.q_env, e_now.p_env_hpa)
        out.append(dict(
            tick=tk, age_h=state.age_h, lon=lon, lat=lat,
            u=float(br.get("u", 0.0)), v=float(br.get("v", 0.0)),
            v_max=v_eff, r_outer=state.r_outer, dp_centre=prof.dp_centre_hpa,
            land=e_now.land, sst=e_now.sst_c, q_env=e_now.q_env,
            dt_wake=dtw, dq_wake=dqw, reason=br.get("reason", ""),
        ))
        if n == len(base_rows) - 1 or not (state.core_active or state.rain_active):
            break
        state = s3b.step_state(state, e_now, lat, vig, s3b.EvolutionConfig(), STEP_H)
    return True, out, max_dt, max_dq


def integrate_coupled_with_trail(
    env_world: s3b.WorldEnvironment,
    storm_id: str,
    birth: tuple[float, float, int],
    seed: int,
    ledger: WakeLedger,
    cfg: TrailConfig,
    band: Trade | None = None,
    *, force_birth: bool = False,
) -> tuple[bool, list[dict[str, Any]]]:
    """Re-integrate coupled steering from birth with active storm trail wake feedback."""
    from .trades_3a2 import lower as uv_lower
    x, y, start = birth
    if band is None:
        band = Trade(env_world.winds, "UV", seed)
    e0_raw = env_world.sample(x, y, start)
    dt0, dq0 = ledger.wake_at(x, y, start, storm_id, cfg.lookback_h) if (cfg.sea_trail or cfg.moisture_trail) else (0.0, 0.0)
    p_keep = birth_survival_prob(e0_raw.sst_c, dt0, dq0, cfg)
    if not force_birth and (cfg.sea_trail or cfg.moisture_trail) and s3b._seeded_unit(env_world.world_seed, storm_id, "trail_birth") >= p_keep:
        return False, []

    r0 = s3b.initial_r_outer(env_world.world_seed, storm_id, e0_raw.disturb_radius_deg)
    vig = s3b.storm_vigour(env_world.world_seed, storm_id)
    state = s3b.StormState(14.0, r0, 0.0, 0.0, True, True)
    old = None
    rows = []
    for h in range(0, 337, STEP_H):
        tick = start + h * HOUR
        e_raw = e0_raw if h == 0 else env_world.sample(x, y, tick)
        dtw, dqw = (dt0, dq0) if h == 0 else ledger.wake_at(x, y, tick, storm_id, cfg.lookback_h)
        e_now = apply_trail_env(e_raw, dtw, dqw, cfg)
        fade = min(1.0, max(0.0, (336.0 - h) / 24.0))
        v_eff = state.v_max * fade

        flow = band.winds(x, y, tick)
        lo = uv_lower("UV", y, *flow[:2])
        w_e, w_n = s3b.coupled_weights(y, v_eff)
        east, north = band.blend(lo, flow[2:], w_e, w_n)
        wob_u, wob_v = band.perturb(x, y, tick)
        d_scale = s3b.coupled_drift_scale(state.r_outer)
        du, dv = t.drift(y, d_scale)
        u, v = t.relax(old, (east + wob_u + du, north + wob_v + dv), STEP_H)
        belt = env_world.surface.at(x, y, 0.0)[0]
        reason = "limit" if h == 336 else "weak" if (v_eff < 10.0 and h <= 312) else ""
        rows.append(dict(
            tick=tick, lon=x, lat=y, belt=belt, u=u, v=v,
            strength=v_eff / 50.0, v_max=v_eff, r_outer=state.r_outer,
            front_phase=state.front_phase, p_env=e_now.p_env_hpa,
            land=e_now.land, sea=e_now.sst_c, q_env=e_now.q_env,
            dt_wake=dtw, dq_wake=dqw, reason=reason,
        ))
        state = s3b.step_state(state, e_now, y, vig, s3b.EvolutionConfig(), STEP_H)
        x, y, *old = t.move(x, y, u, v, STEP_H * t.PHYSICAL)
    return True, rows
