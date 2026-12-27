# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3B-1: independent intensity, outer circulation size, consistent radial structure,
pure exposure sampler, and coupled steering replay.

See docs/atmosphere/3b-structure.md. Zero Earth coordinates or frozen-model edits.
"""
from __future__ import annotations

from collections import defaultdict
from dataclasses import dataclass
import hashlib
from math import acos, asin, atan2, cos, degrees, exp, floor, hypot, isfinite, pi, radians, sin, sqrt
from typing import Any

import numpy as np

from . import latitude_3a2 as lat_trial
from . import run_3a as a
from . import sea_2c as ocean
from . import systems_2a as s2a
from . import tracks_3a2 as t
from .model import smooth_spherical, spherical_gradient
from .trades_3a2 import OWN, Trade, lower as uv_lower

RHO_AIR = 1.15
OMEGA = 7.2921e-5
M_PER_DEG = 111195.0
DESTRUCTIVE_MS = 25.7   # 50 kt
GALE_MS = 17.5          # 34 kt
EYE_VMAX_MS = 33.0      # 64 kt (typhoon threshold)
P_STD_HPA = 1013.25
STEP_H = 6
HOUR = t.HOUR
DAY = t.DAY
YEAR = t.YEAR

# Fixed 64-point Gauss-Legendre nodes/weights on [-1, 1] for exact gradient-wind integration.
_GL_X, _GL_W = np.polynomial.legendre.leggauss(64)


def _clip(x: float, lo: float, hi: float) -> float:
    return lo if x < lo else hi if x > hi else x


def _seeded_unit(world_seed: int, storm_id: str | int, tag: str) -> float:
    digest = hashlib.blake2b(f"{world_seed}:{storm_id}:{tag}".encode(), digest_size=8).digest()
    return int.from_bytes(digest, "big") / float(1 << 64)


def storm_vigour(world_seed: int, storm_id: str | int) -> float:
    return 0.82 + 0.36 * _seeded_unit(world_seed, storm_id, "vigour")


def initial_r_outer(world_seed: int, storm_id: str | int, disturb_radius_deg: float | None = None) -> float:
    if disturb_radius_deg is not None and isfinite(disturb_radius_deg) and disturb_radius_deg > 0.0:
        return _clip(0.55 * disturb_radius_deg, 2.8, 6.0)
    return 2.8 + 2.8 * _seeded_unit(world_seed, storm_id, "r_outer0")


@dataclass(frozen=True)
class EvolutionConfig:
    name: str = "full"
    intensity_only: bool = False
    use_warmth: bool = True
    use_moisture: bool = True
    use_shear: bool = True
    use_land: bool = True
    use_inflow: bool = True
    use_pressure: bool = True
    use_latitude: bool = True
    use_age: bool = True
    use_frontal: bool = True


@dataclass(frozen=True)
class EnvSample:
    sst_c: float
    t_sl_c: float
    land: float
    land_5deg: float
    q_env: float
    shear_ms: float
    vort_env: float
    conv_env: float
    p_sfc_rel_hpa: float
    p_env_hpa: float
    p_ring_diff_hpa: float
    front_interact: float
    disturb_radius_deg: float | None = None


@dataclass(frozen=True)
class StormState:
    v_max: float
    r_outer: float
    front_phase: float
    age_h: float
    core_active: bool
    rain_active: bool


@dataclass(frozen=True)
class RadialProfile:
    v_max: float
    r_outer: float
    r_max: float
    r_eye: float
    r_destructive: float
    r_gale: float
    r_rain: float
    holland_b: float
    lat_deg: float
    land: float
    q_env: float
    front_phase: float
    p_env_hpa: float
    dp_centre_hpa: float
    p_centre_hpa: float
    u_trans: float = 0.0
    v_trans: float = 0.0
    # Cached monotonic pressure-deficit curve on [0, r_outer] for fast exact radial lookup.
    _r_grid: tuple[float, ...] = ()
    _dp_grid: tuple[float, ...] = ()


@dataclass(frozen=True)
class LocalExposure:
    r_deg: float
    u_ms: float
    v_ms: float
    speed_ms: float
    bearing_deg: float | None
    dp_hpa: float
    p_hpa: float
    rain_mm_h: float
    in_eye: bool


def tangential_wind(r_deg: float, v_max: float, r_max: float, r_outer: float, b: float) -> float:
    """Tapered Holland tangential wind profile (m/s), strictly 0 for r >= r_outer."""
    if v_max <= 0.0 or r_outer <= 0.0 or r_deg <= 0.0 or r_deg >= r_outer:
        return 0.0
    ratio = r_max / r_deg
    # Guard extreme exponent near r -> 0 where Holland profile naturally vanishes.
    rb = min(ratio ** b, 80.0)
    base = (ratio ** (0.5 * b)) * exp(0.5 * (1.0 - rb))
    taper_start = 0.75 * r_outer
    if r_deg <= taper_start:
        taper = 1.0
    else:
        frac = (r_deg - taper_start) / (0.25 * r_outer)
        taper = 0.5 * (1.0 + cos(pi * frac))
    return v_max * base * taper


def _outer_threshold_radius(threshold: float, v_max: float, r_max: float, r_outer: float, b: float) -> float:
    if v_max < threshold or r_outer <= r_max:
        return 0.0
    if v_max == threshold:
        return r_max
    lo, hi = r_max, r_outer
    for _ in range(32):
        mid = 0.5 * (lo + hi)
        if tangential_wind(mid, v_max, r_max, r_outer, b) >= threshold:
            lo = mid
        else:
            hi = mid
    return lo


def _integrate_deficit_curve(
    v_max: float, r_max: float, r_outer: float, b: float, lat_deg: float
) -> tuple[np.ndarray, np.ndarray]:
    if v_max <= 0.0 or r_outer <= 0.0:
        return np.array([0.0, max(r_outer, 1e-6)]), np.array([0.0, 0.0])
    # Map GL nodes [-1, 1] -> [0, r_outer]
    r_nodes = 0.5 * r_outer * (_GL_X + 1.0)
    dr_m = 0.5 * r_outer * _GL_W * M_PER_DEG
    f_abs = 2.0 * OMEGA * abs(sin(radians(lat_deg)))
    integrand = np.empty_like(r_nodes)
    for idx, r_d in enumerate(r_nodes):
        vt = tangential_wind(float(r_d), v_max, r_max, r_outer, b)
        s_m = max(float(r_d) * M_PER_DEG, 1.0)
        integrand[idx] = RHO_AIR * (vt * vt / s_m + f_abs * vt) / 100.0
    contrib = integrand * dr_m
    # Cumulative integral from r_nodes[i] to r_outer.
    dp_nodes = np.cumsum(contrib[::-1])[::-1]
    r_grid = np.concatenate(([0.0], r_nodes, [r_outer]))
    dp_grid = np.concatenate(([float(dp_nodes[0])], dp_nodes, [0.0]))
    return r_grid, dp_grid


def build_profile(
    v_max: float,
    r_outer: float,
    lat_deg: float,
    front_phase: float = 0.0,
    land: float = 0.0,
    q_env: float = 0.8,
    p_env_hpa: float = P_STD_HPA,
    u_trans: float = 0.0,
    v_trans: float = 0.0,
) -> RadialProfile:
    """Construct a physically consistent Holland/gradient-wind radial structure."""
    v_max = max(0.0, float(v_max))
    r_outer = _clip(float(r_outer), 2.0, 11.5)
    fp = _clip(float(front_phase), 0.0, 1.0)
    land = _clip(float(land), 0.0, 1.0)
    q = _clip(float(q_env), 0.0, 1.0)

    r_max = _clip(0.22 + 0.14 * r_outer - 0.005 * max(0.0, v_max - 20.0) + 0.55 * fp, 0.22, 0.45 * r_outer)
    b = _clip(
        1.15 + 0.75 * _clip((v_max - 18.0) / 45.0, 0.0, 1.0)
        - 0.35 * _clip((r_outer - 4.0) / 6.0, 0.0, 1.0)
        - 0.40 * fp,
        0.90,
        2.10,
    )

    r_eye = 0.55 * r_max if (v_max >= EYE_VMAX_MS and fp < 0.55 and land < 0.50) else 0.0
    r_dest = _outer_threshold_radius(DESTRUCTIVE_MS, v_max, r_max, r_outer, b)
    r_gale = _outer_threshold_radius(GALE_MS, v_max, r_max, r_outer, b)

    dry_cutoff = (q < 0.28 and v_max < 15.0 and fp < 0.25)
    if dry_cutoff or v_max < 7.5:
        r_rain = 0.0
    else:
        r_rain = _clip(r_outer * (0.85 + 0.35 * q + 0.30 * fp), 0.60 * r_outer, 1.45 * r_outer)

    r_grid, dp_grid = _integrate_deficit_curve(v_max, r_max, r_outer, b, lat_deg)
    dp_centre = float(dp_grid[0])

    return RadialProfile(
        v_max=v_max,
        r_outer=r_outer,
        r_max=r_max,
        r_eye=r_eye,
        r_destructive=r_dest,
        r_gale=r_gale,
        r_rain=r_rain,
        holland_b=b,
        lat_deg=float(lat_deg),
        land=land,
        q_env=q,
        front_phase=fp,
        p_env_hpa=float(p_env_hpa),
        dp_centre_hpa=dp_centre,
        p_centre_hpa=float(p_env_hpa - dp_centre),
        u_trans=float(u_trans),
        v_trans=float(v_trans),
        _r_grid=tuple(float(x) for x in r_grid),
        _dp_grid=tuple(float(x) for x in dp_grid),
    )


def pressure_deficit_at(profile: RadialProfile, r_deg: float) -> float:
    if r_deg >= profile.r_outer or profile.dp_centre_hpa <= 0.0:
        return 0.0
    if r_deg <= 0.0:
        return profile.dp_centre_hpa
    return float(np.interp(r_deg, profile._r_grid, profile._dp_grid))


def rain_rate_at(profile: RadialProfile, r_deg: float) -> float:
    """Rain-band proxy (mm/h). Strictly 0 for r >= r_rain or r_rain == 0."""
    if profile.r_rain <= 0.0 or r_deg >= profile.r_rain:
        return 0.0
    r_frac = r_deg / profile.r_rain
    # Broad outer/frontal rain skirt that tapers smoothly to 0 at r = r_rain.
    skirt = (1.0 - r_frac) ** 1.4
    core_amp = 4.0 + 0.35 * max(0.0, profile.v_max - 10.0)
    moisture_amp = 0.45 + 0.75 * profile.q_env
    # Eyewall peak near r_max, suppressed inside the clear eye when an eye exists.
    width = max(0.20, 0.45 * profile.r_max)
    ring = exp(-0.5 * ((r_deg - profile.r_max) / width) ** 2) * (1.0 - 0.65 * profile.front_phase)
    if profile.r_eye > 0.0 and r_deg < profile.r_eye:
        eye_mask = (r_deg / profile.r_eye) ** 3
    else:
        eye_mask = 1.0
    broad_amp = 2.0 + 6.0 * profile.q_env + 4.5 * profile.front_phase
    return max(0.0, eye_mask * (core_amp * moisture_amp * ring + broad_amp * skirt))


def _local_radial_unit(centre_lon: float, centre_lat: float, lon: float, lat: float) -> tuple[float, float, float]:
    """Spherical distance (deg) and outward unit radial vector (east, north) at (lon, lat)."""
    dlon = radians((lon - centre_lon + 180.0) % 360.0 - 180.0)
    lat0, lat1 = radians(centre_lat), radians(lat)
    s0, c0 = sin(lat0), cos(lat0)
    s1, c1 = sin(lat1), cos(lat1)
    # Vector from storm centre pointing toward target (lon, lat), projected at (lon, lat).
    east = c0 * sin(dlon)
    north = c0 * s1 * cos(dlon) - s0 * c1
    # Check pole/centre dot product:
    dot = _clip(s0 * s1 + c0 * c1 * cos(dlon), -1.0, 1.0)
    r_rad = acos(dot)
    mag = hypot(east, north)
    if mag < 1e-12:
        return degrees(r_rad), 0.0, 0.0
    return degrees(r_rad), east / mag, north / mag


def sample_exposure(
    profile: RadialProfile,
    centre_lon: float,
    centre_lat: float,
    lon: float,
    lat: float,
) -> LocalExposure:
    """Pure time-and-position exposure sampler. Zero contribution outside each field's reach."""
    r_deg, er_e, er_n = _local_radial_unit(centre_lon, centre_lat, lon, lat)
    in_eye = profile.r_eye > 0.0 and r_deg < profile.r_eye
    rain = rain_rate_at(profile, r_deg)
    if r_deg >= profile.r_outer or profile.r_outer <= 0.0:
        return LocalExposure(r_deg, 0.0, 0.0, 0.0, None, 0.0, profile.p_env_hpa, rain, in_eye)

    dp = pressure_deficit_at(profile, r_deg)
    vt = tangential_wind(r_deg, profile.v_max, profile.r_max, profile.r_outer, profile.holland_b)

    # Counterclockwise in NH (centre_lat >= 0), clockwise in SH (centre_lat < 0).
    # Radial outward = (er_e, er_n). CCW tangent = (-er_n, er_e); CW tangent = (er_n, -er_e).
    sgn = 1.0 if centre_lat >= 0.0 else -1.0
    et_e, et_n = -sgn * er_n, sgn * er_e

    # Inward spiral angle (0 at centre and r_outer, peaks in middle bands, stronger over land).
    frac = _clip(r_deg / profile.r_outer, 0.0, 1.0)
    alpha = radians((18.0 + 10.0 * profile.land) * sin(pi * frac))
    ca, sa = cos(alpha), sin(alpha)
    u_rot = vt * (ca * et_e - sa * er_e)
    v_rot = vt * (ca * et_n - sa * er_n)

    # Apply translation bias once, decaying smoothly to 0 at r_outer.
    taper_tr = 0.55 * (1.0 - frac) ** 2
    u = u_rot + taper_tr * profile.u_trans
    v = v_rot + taper_tr * profile.v_trans
    speed = hypot(u, v)
    bearing = ((degrees(atan2(-u, -v)) % 360.0) if speed >= 0.25 else None)
    return LocalExposure(r_deg, u, v, speed, bearing, dp, profile.p_env_hpa - dp, rain, in_eye)


def step_state(
    state: StormState,
    env: EnvSample,
    lat_deg: float,
    vigour: float,
    cfg: EvolutionConfig = EvolutionConfig(),
    dt_h: float = STEP_H,
) -> StormState:
    """Advance (v_max, r_outer, front_phase, age_h) by dt_h with separate memory and bounded rates."""
    age_h = state.age_h + dt_h
    land = env.land if cfg.use_land else 0.0
    sst = env.sst_c
    q_env = env.q_env if cfg.use_moisture else 0.85
    shear = env.shear_ms if cfg.use_shear else 0.0
    fi = env.front_interact if cfg.use_frontal else 0.0

    v_max = state.v_max
    if land < 1.0 and isfinite(sst):
        if cfg.use_warmth:
            v_mpi = 0.0 if sst < 26.0 else 20.0 + 52.0 * _clip((sst - 26.0) / 6.0, 0.0, 1.0)
        else:
            v_mpi = 46.0
        f_moist = _clip((q_env - 0.15) / 0.70, 0.0, 1.0) ** 0.7 if cfg.use_moisture else 1.0
        f_shear = 1.0 / (1.0 + (max(0.0, shear - 6.0) / 14.0) ** 2) if cfg.use_shear else 1.0
        v_target = vigour * v_mpi * (0.45 + 0.55 * f_moist) * f_shear

        if (not cfg.use_warmth or sst >= 26.0) and v_target > v_max:
            dv = (v_target - v_max) * (1.0 - exp(-dt_h / 24.0)) * (1.0 - land)
            v_next = v_max + dv
        else:
            cold_term = 0.0045 * max(0.0, 26.0 - sst) if cfg.use_warmth else 0.0
            shear_term = 0.008 * max(0.0, (shear - 14.0) / 10.0) if cfg.use_shear else 0.0
            dry_term = 0.006 * max(0.0, 0.40 - q_env) if cfg.use_moisture else 0.0
            baro_relief = 0.60 if (fi > 0.25 and abs(lat_deg) > 24.0 and sst < 26.0) else 1.0
            v_next = v_max * exp(-dt_h * (cold_term * baro_relief + shear_term + dry_term) * (1.0 - land))
    else:
        v_next = v_max

    if land > 0.0:
        v_next *= exp(-0.075 * land * dt_h)

    dv_bound = _clip(v_next - v_max, -12.0 * dt_h / 6.0, 9.0 * dt_h / 6.0)
    v_new = max(0.0, v_max + dv_bound)

    # Frontal / post-tropical phase
    cold_f = max(0.0, (24.0 - sst) / 6.0) if isfinite(sst) else 0.0
    lat_f = 1.0 if abs(lat_deg) > 22.0 else 0.2
    dfp = (dt_h / 24.0) * (0.8 * fi * lat_f + 0.4 * cold_f - 0.15 * (1.0 - fi))
    fp_new = _clip(state.front_phase + dfp, 0.0, 1.0)

    if cfg.intensity_only:
        r_new = 3.0 + 4.5 * _clip((v_new - 10.0) / 50.0, 0.0, 1.0)
    else:
        d_inflow = (
            1.2 * _clip(env.vort_env / 1.5, -1.0, 1.5) + 0.8 * _clip(env.conv_env / 1.5, -0.8, 1.2)
            if cfg.use_inflow else 0.0
        )
        d_press = 1.0 * _clip(env.p_ring_diff_hpa / 2.5, -1.0, 1.5) if cfg.use_pressure else 0.0
        d_lat = 2.4 * _clip((abs(lat_deg) - 12.0) / 30.0, 0.0, 1.0) if cfg.use_latitude else 0.0
        d_age = 1.4 * _clip(age_h / 240.0, 0.0, 1.0) if cfg.use_age else 0.0
        d_front = 2.8 * fi * _clip((abs(lat_deg) - 15.0) / 20.0, 0.2, 1.0) if cfg.use_frontal else 0.0
        r_target = _clip(4.0 + d_inflow + d_press + d_lat + d_age + d_front, 2.2, 11.2)
        if land > 0.6 and fi < 0.2:
            r_target = 0.6 * r_target + 0.4 * 2.4
        dr = (r_target - state.r_outer) * (1.0 - exp(-dt_h / 60.0))
        dr = _clip(dr, -0.30 * dt_h / 6.0, 0.40 * dt_h / 6.0)
        r_new = _clip(state.r_outer + dr, 2.0, 11.5)

    fade = min(1.0, max(0.0, (336.0 - age_h) / 24.0))
    v_eff = v_new * fade
    dry_cut = (q_env < 0.28 and v_eff < 15.0 and fp_new < 0.25)
    core_active = v_eff >= 10.0 and age_h < 336.0
    rain_active = (not dry_cut) and v_eff >= 7.5 and age_h < 336.0
    return StormState(v_new, r_new, fp_new, age_h, core_active, rain_active)


def _cyclic_interp_grid(stack: np.ndarray, tick: int, lat_centers: np.ndarray, lon_centers: np.ndarray,
                        lon: float, lat: float) -> float:
    """Bilinear in space, linear cyclic in season (days 5/20/35/50)."""
    d = (tick % YEAR) / DAY
    lo, hi, frac = ocean.w.fronts._cyclic_bracket(d)
    step = 360.0 / len(lon_centers)
    col = (lon - lon_centers[0]) / step
    row = _clip((lat - lat_centers[0]) / step, 0.0, len(lat_centers) - 1)
    j = floor(col)
    k = min(floor(row), len(lat_centers) - 2)
    fx, fy = col - j, row - k
    l_idx, r_idx = j % len(lon_centers), (j + 1) % len(lon_centers)

    def pick(idx: int) -> float:
        f = stack[idx]
        return float((1.0 - fy) * ((1.0 - fx) * f[k, l_idx] + fx * f[k, r_idx])
                     + fy * ((1.0 - fx) * f[k + 1, l_idx] + fx * f[k + 1, r_idx]))

    return (1.0 - frac) * pick(lo) + frac * pick(hi)


class WorldEnvironment:
    """Precomputed world fields derived from frozen SC+M2+I+FZ, 2C water, and 2A systems."""

    def __init__(self, path: Any, world_seed: int = OWN, *, earth=None, hours=(-337, 3 * 1440 + 337)):
        if earth is None:
            self.world = path.stem.removeprefix("full-local-weather-")
            self.world_seed = int(world_seed)
            data, _ = ocean.r.join(a.p.read_planetsmith_tsv(path)[0])
            self.grid = a.p.prepare_grid(data, ocean.r.e.CFG)
            self.bg, self.seas = ocean.trace.prepare(self.grid, self.world_seed)
            self.surface = t.Surface(path)
            self.winds = t.Winds(self.world)
        else:
            self.world_seed = world_seed
            self.world = "Earth"
            self.grid, self.surface, self.winds = earth
            self.bg, self.seas = ocean.trace.prepare(self.grid, world_seed)
        self.lat_centers = self.grid.lat_centers
        self.lon_centers = self.grid.lon_centers
        cfg = self.grid.config
        self.land_5deg = smooth_spherical(self.grid.land_frac, 5.0, self.lat_centers, cfg.grid_deg)

        # Precompute scaled 850 hPa vorticity, convergence, and pressure-ring trough proxy.
        scale_lo = a.r.SCALES["lower"]
        vort_list, conv_list, pring_list = [], [], []
        rad_10 = radians(10.0)
        sgn_lat = np.sign(self.lat_centers)[:, None]
        for s in self.bg._states:
            u_lo = smooth_spherical(s.lower.u * scale_lo, 6.0, self.lat_centers, cfg.grid_deg)
            v_lo = smooth_spherical(s.lower.v * scale_lo, 6.0, self.lat_centers, cfg.grid_deg)
            du_dx, du_dy = spherical_gradient(u_lo, self.lat_centers, cfg.grid_deg)
            dv_dx, dv_dy = spherical_gradient(v_lo, self.lat_centers, cfg.grid_deg)
            # spherical_gradient returns per-radian derivatives; multiply by rad_10 for m/s per 10 deg.
            vort_list.append(sgn_lat * (dv_dx - du_dy) * rad_10)
            conv_list.append(-(du_dx + dv_dy) * rad_10)
            p_12 = smooth_spherical(s.p_sfc_rel_hpa, 12.0, self.lat_centers, cfg.grid_deg)
            p_4 = smooth_spherical(s.p_sfc_rel_hpa, 4.0, self.lat_centers, cfg.grid_deg)
            pring_list.append(p_12 - p_4)
        self._vort = np.stack(vort_list, axis=0)
        self._conv = np.stack(conv_list, axis=0)
        self._pring = np.stack(pring_list, axis=0)

        # Index 2A lows across the requested calendar, including tails.
        tracks = s2a.generate_systems(
            self.bg, *hours, s2a.TRANSPORT_MODES["blend_bounded"], front_variety=True
        )
        self._lows_by_h: dict[int, list[tuple[float, float, float, float, float, float]]] = defaultdict(list)
        for sys in tracks:
            if sys.kind != "low":
                continue
            for h, lon_h, lat_h, amp in zip(sys.hours, sys.lon_deg, sys.lat_deg, sys.amp):
                self._lows_by_h[int(h)].append((
                    float(lon_h), float(lat_h), float(sys.radius_deg),
                    float(sys.peak_dp_hpa), float(amp), float(sys.front_strength),
                ))

    def sea_2c_at(self, lon: float, lat: float, tick: int) -> float:
        i = min(max(0, int((lat + 90.0) / self.grid.config.grid_deg)), len(self.lat_centers) - 1)
        j = int((lon + 180.0) % 360.0 / self.grid.config.grid_deg) % len(self.lon_centers)
        if self.grid.ocean_frac[i, j] <= 0.0:
            return float("nan")
        lo, hi, frac = ocean.w.fronts._cyclic_bracket((tick % YEAR) / DAY)
        return float((1.0 - frac) * self.seas[lo, i, j] + frac * self.seas[hi, i, j])

    def _low_context(self, lon: float, lat: float, tick: int) -> tuple[float, float, float | None]:
        """Return (dp_2a_hpa, front_interact, nearest_low_radius_deg_within_12)."""
        h = int(round(tick / HOUR))
        items = self._lows_by_h.get(h, ())
        if not items:
            return 0.0, 0.0, None
        dp = 0.0
        best_fi = 0.0
        best_dist = 999.0
        birth_r = None
        for lx, ly, rad, peak_dp, amp, f_str in items:
            dist = degrees(a.displacement(lon, lat, lx, ly)[0])
            if dist < rad:
                r = dist / rad
                dp += peak_dp * amp * (1.0 - 3.0 * r * r + 2.0 * r * r * r)
            if dist < 15.0:
                fi = _clip(amp * max(0.3, f_str) * (1.0 - dist / 15.0), 0.0, 1.0)
                if fi > best_fi:
                    best_fi = fi
            if dist < 12.0 and dist < best_dist:
                best_dist = dist
                birth_r = rad
        return dp, best_fi, birth_r

    def sample(self, lon: float, lat: float, tick: int) -> EnvSample:
        sst = self.sea_2c_at(lon, lat, tick)
        _, land, _ = self.surface.at(lon, lat, 0.0)
        i = min(max(0, int((lat + 90.0) / self.grid.config.grid_deg)), len(self.lat_centers) - 1)
        j = int((lon + 180.0) % 360.0 / self.grid.config.grid_deg) % len(self.lon_centers)
        land_5 = float(self.land_5deg[i, j])
        t_sl = _cyclic_interp_grid(self.bg._t_sl, tick, self.lat_centers, self.lon_centers, lon, lat)
        p_sfc = _cyclic_interp_grid(self.bg._p_sfc, tick, self.lat_centers, self.lon_centers, lon, lat)
        vort = _cyclic_interp_grid(self._vort, tick, self.lat_centers, self.lon_centers, lon, lat)
        conv = _cyclic_interp_grid(self._conv, tick, self.lat_centers, self.lon_centers, lon, lat)
        pring = _cyclic_interp_grid(self._pring, tick, self.lat_centers, self.lon_centers, lon, lat)

        sst_eff = sst if isfinite(sst) else t_sl
        q_env = _clip((1.0 - 0.70 * land_5) * (0.85 - 0.025 * p_sfc) * _clip((sst_eff - 12.0) / 14.0, 0.25, 1.0), 0.05, 1.0)

        flow = self.winds(lon, lat, tick)
        shear = hypot(float(flow[2] - flow[0]), float(flow[3] - flow[1]))
        dp_2a, fi, birth_r = self._low_context(lon, lat, tick)
        return EnvSample(
            sst_c=sst, t_sl_c=t_sl, land=land, land_5deg=land_5, q_env=q_env,
            shear_ms=shear, vort_env=vort, conv_env=conv,
            p_sfc_rel_hpa=p_sfc, p_env_hpa=P_STD_HPA + p_sfc + dp_2a,
            p_ring_diff_hpa=pring, front_interact=fi, disturb_radius_deg=birth_r,
        )


def evolve_fixed_path(
    env_world: WorldEnvironment,
    storm_id: str | int,
    positions: list[tuple[float, float, int]],
    cfg: EvolutionConfig = EvolutionConfig(),
) -> list[dict[str, Any]]:
    """Run 3B-1 evolution along fixed 6-hour positions (for matched-path ablations)."""
    e0 = env_world.sample(*positions[0])
    r0 = (
        3.0 + 4.5 * _clip((14.0 - 10.0) / 50.0, 0.0, 1.0)
        if cfg.intensity_only
        else initial_r_outer(env_world.world_seed, storm_id, e0.disturb_radius_deg)
    )
    vig = storm_vigour(env_world.world_seed, storm_id)
    state = StormState(14.0, r0, 0.0, 0.0, True, True)
    rows = []
    for n, (lon, lat, tick) in enumerate(positions):
        e_now = e0 if n == 0 else env_world.sample(lon, lat, tick)
        fade = min(1.0, max(0.0, (336.0 - state.age_h) / 24.0))
        v_eff = state.v_max * fade
        prof = build_profile(v_eff, state.r_outer, lat, state.front_phase, e_now.land, e_now.q_env, e_now.p_env_hpa)
        rows.append(dict(
            age_h=state.age_h, tick=tick, lon=lon, lat=lat,
            v_max=v_eff, r_outer=state.r_outer, r_max=prof.r_max, r_eye=prof.r_eye,
            r_destructive=prof.r_destructive, r_gale=prof.r_gale, r_rain=prof.r_rain,
            holland_b=prof.holland_b, dp_centre=prof.dp_centre_hpa, p_centre=prof.p_centre_hpa,
            sst=e_now.sst_c, q_env=e_now.q_env, shear=e_now.shear_ms, land=e_now.land,
            vort_env=e_now.vort_env, conv_env=e_now.conv_env, p_ring_diff=e_now.p_ring_diff_hpa,
            front_interact=e_now.front_interact, front_phase=state.front_phase,
            core_active=state.core_active, rain_active=state.rain_active,
        ))
        if n == len(positions) - 1 or not (state.core_active or state.rain_active):
            break
        state = step_state(state, e_now, lat, vig, cfg, STEP_H)
    return rows


def coupled_weights(lat_deg: float, v_max: float) -> tuple[float, float]:
    """Intensity-dependent steering weights (protects low-latitude v balance)."""
    w_east = 0.20 + 0.12 * _clip((v_max - 15.0) / 40.0, 0.0, 1.0)
    w_north = max(float(lat_trial.weight(lat_deg)), w_east)
    return w_east, w_north


def coupled_drift_scale(r_outer: float) -> float:
    """Size-dependent beta drift magnitude (m/s)."""
    return 2.0 * _clip(1.0 + 0.08 * (r_outer - 4.5), 0.85, 1.35)


def integrate_coupled(
    env_world: WorldEnvironment,
    storm_id: str | int,
    birth: tuple[float, float, int],
    seed: int,
    *,
    band: Trade | None = None,
    unrestricted: bool = True,
) -> list[dict[str, Any]]:
    """Integrate steering from birth with intensity -> weight and size -> beta drift."""
    x, y, start = birth
    if band is None:
        band = Trade(env_world.winds, "UV", seed)
    e0 = env_world.sample(x, y, start)
    r0 = initial_r_outer(env_world.world_seed, storm_id, e0.disturb_radius_deg)
    vig = storm_vigour(env_world.world_seed, storm_id)
    state = StormState(14.0, r0, 0.0, 0.0, True, True)
    old = None
    rows = []
    for h in range(0, 337, STEP_H):
        tick = start + h * HOUR
        e_now = e0 if h == 0 else env_world.sample(x, y, tick)
        fade = min(1.0, max(0.0, (336.0 - h) / 24.0))
        v_eff = state.v_max * fade

        flow = band.winds(x, y, tick)
        lo = uv_lower("UV", y, *flow[:2])
        w_e, w_n = coupled_weights(y, v_eff)
        east, north = band.blend(lo, flow[2:], w_e, w_n)
        wob_u, wob_v = band.perturb(x, y, tick)
        d_scale = coupled_drift_scale(state.r_outer)
        du, dv = t.drift(y, d_scale)
        target = (east + wob_u + du, north + wob_v + dv)
        u, v = t.relax(old, target, STEP_H)

        belt = env_world.surface.at(x, y, 0.0)[0]
        if h == 336:
            reason = "limit"
        elif v_eff < 10.0 and h <= 312:
            reason = "weak"
        else:
            reason = ""
        prof_r_max = _clip(0.22 + 0.14 * state.r_outer - 0.005 * max(0.0, v_eff - 20.0) + 0.55 * state.front_phase,
                           0.22, 0.45 * state.r_outer)
        rows.append(dict(
            tick=tick, lon=x, lat=y, belt=belt, u=u, v=v,
            low_u=float(flow[0]), low_v=float(flow[1]), high_u=float(flow[2]), high_v=float(flow[3]),
            du=du, dv=dv, w_east=w_e, w_north=w_n, d_scale=d_scale,
            strength=v_eff / 50.0, v_max=v_eff, r_outer=state.r_outer, r_max=prof_r_max,
            front_phase=state.front_phase, land=e_now.land, sea=e_now.sst_c, q_env=e_now.q_env,
            shear=e_now.shear_ms, target_u=target[0], target_v=target[1], reason=reason,
        ))
        if not unrestricted and reason:
            break
        state = step_state(state, e_now, y, vig, EvolutionConfig(), STEP_H)
        x, y, *old = t.move(x, y, u, v, STEP_H * t.PHYSICAL)
    return rows


def canonical_fixtures() -> dict[str, RadialProfile]:
    """Six canonical storm profiles covering compact/broad × moderate/intense + two broad diff-ΔP."""
    return {
        "compact_moderate": build_profile(28.0, 3.2, 18.0, q_env=0.80, p_env_hpa=1012.0),
        "compact_intense": build_profile(60.0, 3.2, 18.0, q_env=0.90, p_env_hpa=1012.0),
        "broad_moderate": build_profile(28.0, 8.2, 24.0, q_env=0.85, p_env_hpa=1008.0),
        "broad_intense": build_profile(60.0, 8.2, 24.0, q_env=0.90, p_env_hpa=1008.0),
        "broad_shallow_dp": build_profile(26.0, 8.5, 16.0, front_phase=0.35, q_env=0.85, p_env_hpa=1009.0),
        "broad_deep_dp": build_profile(54.0, 8.5, 28.0, front_phase=0.0, q_env=0.90, p_env_hpa=1009.0),
    }


def lifecycle_fixtures() -> dict[str, list[dict[str, Any]]]:
    """Deterministic lifecycle, weakening-core/broad-rain, and dry-cutoff sequences."""
    out: dict[str, list[dict[str, Any]]] = {}

    # 1. Full lifecycle: intensification -> landfall -> re-entry -> post-tropical broadening
    seq = []
    state = StormState(16.0, 3.6, 0.0, 0.0, True, True)
    for step in range(44):
        h = step * 6
        if h < 96:
            env = EnvSample(30.5, 29.0, 0.0, 0.05, 0.90, 5.0, 1.2, 0.8, -3.0, 1010.0, 1.5, 0.0)
            lat = 12.0 + 0.05 * h
        elif h < 126:
            env = EnvSample(float("nan"), 27.0, 1.0, 0.85, 0.55, 9.0, 0.2, 0.2, -1.0, 1012.0, 0.5, 0.0)
            lat = 16.8 + 0.08 * (h - 96)
        elif h < 180:
            env = EnvSample(29.0, 27.5, 0.0, 0.10, 0.85, 7.0, 1.0, 0.6, -2.0, 1011.0, 1.2, 0.15)
            lat = 19.2 + 0.09 * (h - 126)
        else:
            env = EnvSample(21.0, 18.0, 0.0, 0.15, 0.72, 18.0, 1.6, 0.9, -4.0, 1004.0, 2.5, 0.85)
            lat = 24.0 + 0.18 * (h - 180)
        fade = min(1.0, max(0.0, (336.0 - state.age_h) / 24.0))
        v_eff = state.v_max * fade
        prof = build_profile(v_eff, state.r_outer, lat, state.front_phase, env.land, env.q_env, env.p_env_hpa)
        seq.append(dict(age_h=h, lat=lat, v_max=v_eff, r_outer=state.r_outer, r_max=prof.r_max,
                        r_eye=prof.r_eye, r_destructive=prof.r_destructive, r_gale=prof.r_gale,
                        r_rain=prof.r_rain, dp_centre=prof.dp_centre_hpa, p_centre=prof.p_centre_hpa,
                        rain_peak=rain_rate_at(prof, prof.r_max), front_phase=state.front_phase, land=env.land))
        state = step_state(state, env, lat, 1.05, EvolutionConfig(), STEP_H)
    out["lifecycle"] = seq

    # 2. Weakening core with persistent broad rain (moist post-tropical)
    seq2 = []
    state = StormState(32.0, 7.8, 0.45, 168.0, True, True)
    env_moist = EnvSample(22.0, 19.0, 0.0, 0.1, 0.92, 16.0, 1.4, 0.9, -4.0, 1004.0, 2.0, 0.75)
    for step in range(20):
        h = step * 6
        fade = min(1.0, max(0.0, (336.0 - state.age_h) / 24.0))
        v_eff = state.v_max * fade
        prof = build_profile(v_eff, state.r_outer, 34.0, state.front_phase, 0.0, env_moist.q_env, env_moist.p_env_hpa)
        seq2.append(dict(age_h=h, v_max=v_eff, r_outer=state.r_outer, r_rain=prof.r_rain,
                         dp_centre=prof.dp_centre_hpa, rain_outer=rain_rate_at(prof, min(prof.r_outer, prof.r_rain * 0.7)),
                         core_active=state.core_active, rain_active=state.rain_active))
        state = step_state(state, env_moist, 34.0, 1.0, EvolutionConfig(), STEP_H)
    out["broad_rain"] = seq2

    # 3. Dry interior cutoff (no precipitation tail)
    seq3 = []
    state = StormState(22.0, 3.8, 0.0, 120.0, True, True)
    env_dry = EnvSample(float("nan"), 30.0, 1.0, 0.95, 0.16, 12.0, -0.5, -0.4, 4.0, 1017.0, -1.5, 0.0)
    for step in range(14):
        h = step * 6
        fade = min(1.0, max(0.0, (336.0 - state.age_h) / 24.0))
        v_eff = state.v_max * fade
        prof = build_profile(v_eff, state.r_outer, 24.0, state.front_phase, 1.0, env_dry.q_env, env_dry.p_env_hpa)
        seq3.append(dict(age_h=h, v_max=v_eff, r_outer=state.r_outer, r_rain=prof.r_rain,
                         dp_centre=prof.dp_centre_hpa, rain_max=rain_rate_at(prof, prof.r_max),
                         core_active=state.core_active, rain_active=state.rain_active))
        state = step_state(state, env_dry, 24.0, 1.0, EvolutionConfig(), STEP_H)
    out["dry_cutoff"] = seq3
    return out
