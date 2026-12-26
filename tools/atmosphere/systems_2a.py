# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 2A: stateless moving highs, lows, and attached warm/cold fronts.

Consumes only neutral PreparedGrid and frozen Phase 1 SC+M2+I + FZ fields.
No provider-specific code, no rain, no clouds, no Phase 1 modifications.
Vector convention: (u, v) points TOWARD (+u east, +v north).
Bearing convention: wind bearings are FROM (deg CW from N); motion bearings are TOWARD.
"""
from __future__ import annotations

from dataclasses import dataclass
import hashlib
import math
from typing import Any

import numpy as np

from .contract import vec_to_bearing_from_scalar
from .model import (
    AtmosphereDateField,
    LayerWindField,
    PreparedGrid,
    _bilinear_periodic,
    solve_damped_wind,
)
from . import run_1e as e
from . import run_1u as r1u

HOURS_PER_DAY = 24.0
DAYS_PER_YEAR = 60.0
HOURS_PER_YEAR = HOURS_PER_DAY * DAYS_PER_YEAR  # 1440.0
SAMPLE_DAYS = (5.0, 20.0, 35.0, 50.0)

# Saved Phase 1 common Earth speed scales (frozen, never refitted here)
S_SFC = float(r1u.SCALES["surface"])
S_LOW = float(r1u.SCALES["lower"])
S_UPP = float(r1u.SCALES["upper"])

# Steering transport constants (registered before scoring)
K_STEER_DEG_PER_HR_PER_MS = 0.11
V_MAX_DEG_PER_HR = 1.60
V_STALL_DEG_PER_HR = 0.12
SCALE_LOW = 1.55   # offsets ~35% NH midlatitude 850 hPa ocean shortfall
SCALE_UPP = 0.36   # (1 / 1.36) * 0.49: removes Planetsmith inflation & scales to steering level

# Stateless birth & lifecycle constants
SLOT_HOURS = 12.0
MIN_LIFETIME_H = 72.0
MAX_LIFETIME_H = 192.0
BIRTH_BAND_EDGES = tuple(-75.0 + 15.0 * i for i in range(11))
BIRTH_LON_COUNTS = (5, 7, 10, 11, 12, 12, 11, 10, 7, 5)  # 90 near-equal-area cells
P_BIRTH_BASE = 0.023
P_BIRTH_CAP = 0.25
RADIUS_MIN_DEG = 10.5
RADIUS_MAX_DEG = 13.5
LOW_PROB = 0.60
LOW_DP_RANGE = (10.0, 16.0)
HIGH_DP_RANGE = (7.0, 12.0)

# Attached front geometry (relative to motion vector T_hat and equatorward vector E_hat).
# Positive E_hat component extends fronts equatorward (south in NH, north in SH).
# Normals are strictly perpendicular (ray - 90 deg) and point ahead (n . T_hat > 0).
WF_RAY_ANGLE_DEG = 30.0
WF_NORMAL_ANGLE_DEG = WF_RAY_ANGLE_DEG - 90.0  # -60.0 deg
WF_LENGTH_FRAC = 0.90
WF_HALF_WIDTH_DEG = 3.2
WF_LIFT_MAX = 0.55
WF_LIFT_SIGMA_DEG = 1.8

CF_RAY_ANGLE_DEG = 125.0
CF_NORMAL_ANGLE_DEG = CF_RAY_ANGLE_DEG - 90.0  # +35.0 deg
CF_LENGTH_FRAC = 1.00
CF_HALF_WIDTH_DEG = 2.0
CF_LIFT_MAX = 0.85
CF_LIFT_SIGMA_DEG = 1.0

MIN_ROT_FACTOR = 0.15
MIN_FRONT_AMP = 0.15
CROSSING_APPROACH_DP_HPA = 1.0
CROSSING_MIN_PEAK_DP_HPA = 2.0

# Gate B front-variety extension (opt-in; off by default so earlier runs reproduce)
FV_WF_LENGTH_FRAC = 1.00
FV_CF_LENGTH_FRAC = 1.35
FV_CF_BACK_FRAC = 0.45
FV_STRENGTH_MIN = 0.15
FV_STRENGTH_SPAN = 1.05
FV_STRENGTH_POWER = 1.5
FV_TROUGH_DP_HPA = -2.2
FV_TROUGH_SIGMA_DEG = 2.5


@dataclass(frozen=True)
class TransportMode:
    name: str
    w_low: float
    w_upp: float
    scale_low: float = SCALE_LOW
    scale_upp: float = SCALE_UPP
    k_steer: float = K_STEER_DEG_PER_HR_PER_MS
    v_max_deg_h: float = V_MAX_DEG_PER_HR


TRANSPORT_MODES: dict[str, TransportMode] = {
    "850_alone": TransportMode("850_alone", w_low=1.0, w_upp=0.0),
    "blend_bounded": TransportMode("blend_bounded", w_low=0.5, w_upp=0.5),
    "250_diag": TransportMode("250_diag", w_low=0.0, w_upp=1.0),
}


@dataclass(frozen=True)
class BirthCell:
    cell_idx: int
    lat_min: float
    lat_max: float
    lon_min: float
    lon_max: float
    lat_c: float
    lon_c: float


def _build_birth_cells() -> tuple[BirthCell, ...]:
    cells: list[BirthCell] = []
    cid = 0
    for b_idx, n_lon in enumerate(BIRTH_LON_COUNTS):
        la0 = BIRTH_BAND_EDGES[b_idx]
        la1 = BIRTH_BAND_EDGES[b_idx + 1]
        lac = 0.5 * (la0 + la1)
        dlon = 360.0 / n_lon
        for j in range(n_lon):
            lo0 = -180.0 + j * dlon
            lo1 = lo0 + dlon
            loc = 0.5 * (lo0 + lo1)
            cells.append(BirthCell(cid, la0, la1, lo0, lo1, lac, loc))
            cid += 1
    return tuple(cells)


BIRTH_CELLS: tuple[BirthCell, ...] = _build_birth_cells()


def local_solar_hour(abs_hour: float, lon_deg: float) -> float:
    return float((abs_hour + lon_deg / 15.0) % HOURS_PER_DAY)


def _cyclic_bracket(day_of_year: float) -> tuple[int, int, float]:
    """Return (idx0, idx1, raised_cosine_weight) bracketing day_of_year in [0, 60)."""
    d = day_of_year % DAYS_PER_YEAR
    # Knots are 5, 20, 35, 50 (each 15 days apart)
    if d < 5.0:
        i0, i1, frac = 3, 0, (d + 10.0) / 15.0
    elif d < 20.0:
        i0, i1, frac = 0, 1, (d - 5.0) / 15.0
    elif d < 35.0:
        i0, i1, frac = 1, 2, (d - 20.0) / 15.0
    elif d < 50.0:
        i0, i1, frac = 2, 3, (d - 35.0) / 15.0
    else:
        i0, i1, frac = 3, 0, (d - 50.0) / 15.0
    w = 0.5 - 0.5 * math.cos(math.pi * frac)
    return i0, i1, float(w)


def _unit_xyz(lon_deg: float, lat_deg: float) -> np.ndarray:
    lr = math.radians(lon_deg)
    la = math.radians(lat_deg)
    cl = math.cos(la)
    return np.array([cl * math.cos(lr), cl * math.sin(lr), math.sin(la)], dtype=np.float64)


def _xyz_to_lonlat(xyz: np.ndarray) -> tuple[float, float]:
    x, y, z = float(xyz[0]), float(xyz[1]), float(xyz[2])
    z = max(-1.0, min(1.0, z))
    lat = math.degrees(math.asin(z))
    lon = math.degrees(math.atan2(y, x))
    return lon, lat


def _tangent_basis(xyz: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Return local (east_hat, north_hat) unit tangent vectors at unit vector xyz."""
    x, y, z = float(xyz[0]), float(xyz[1]), float(xyz[2])
    r_xy = math.hypot(x, y)
    if r_xy < 1e-8:
        # Regular arbitrary orthogonal basis at poles
        return np.array([1.0, 0.0, 0.0]), np.array([0.0, 1.0 if z >= 0 else -1.0, 0.0])
    e_hat = np.array([-y / r_xy, x / r_xy, 0.0], dtype=np.float64)
    n_hat = np.cross(xyz, e_hat)
    n_norm = float(np.linalg.norm(n_hat))
    if n_norm > 0.0:
        n_hat /= n_norm
    return e_hat, n_hat


def _rodrigues_step(xyz: np.ndarray, u_deg: float, v_deg: float) -> np.ndarray:
    """Advance unit vector xyz along tangent displacement (u_deg east, v_deg north)."""
    dist_deg = math.hypot(u_deg, v_deg)
    if dist_deg < 1e-12:
        return xyz.copy()
    e_hat, n_hat = _tangent_basis(xyz)
    d_vec = (u_deg * e_hat + v_deg * n_hat) / dist_deg
    ang = math.radians(dist_deg)
    nxt = math.cos(ang) * xyz + math.sin(ang) * d_vec
    nxt /= float(np.linalg.norm(nxt))
    return nxt


def _lifecycle_amp(u: float | np.ndarray) -> float | np.ndarray:
    u_a = np.asarray(u, dtype=np.float64)
    out = np.zeros_like(u_a)
    m = (u_a > 0.0) & (u_a < 1.0)
    if np.any(m):
        out[m] = np.sin(np.pi * u_a[m]) ** 0.6
    return float(out) if np.isscalar(u) else out


def _compact_profile(r: np.ndarray) -> tuple[np.ndarray, np.ndarray]:
    """Return (phi(r), dphi/dr) for C2 compact radial profile supported on r < 1."""
    inside = r < 1.0
    rc = np.clip(r, 0.0, 1.0)
    om = 1.0 - rc
    phi = np.where(inside, (om**3) * (1.0 + 3.0 * rc), 0.0)
    dphi = np.where(inside, -12.0 * rc * (om**2), 0.0)
    return phi, dphi


def _key_rng(world_seed: int, slot_idx: int, cell_idx: int, sys_idx: int) -> np.random.Generator:
    msg = f"{int(world_seed)}|{int(slot_idx)}|{int(cell_idx)}|{int(sys_idx)}".encode("ascii")
    digest = hashlib.blake2b(msg, digest_size=8).digest()
    seed_int = int.from_bytes(digest, byteorder="little", signed=False)
    return np.random.default_rng(seed_int)


class BackgroundAtmosphere:
    """Cyclic C1 interpolation wrapper over the 4 frozen SC+M2+I + FZ states."""

    def __init__(self, world_seed: int, grid: PreparedGrid, states: dict[float, AtmosphereDateField] | None = None):
        self.world_seed = int(world_seed)
        self.grid = grid
        self.grid_deg = float(grid.config.grid_deg)
        self.calm_threshold = float(grid.config.calm_threshold)
        if states is None:
            base = e.frozen(grid)
            states = {k: r1u.up.apply(grid, base[k], r1u.up.OPTIONS["FZ"]) for k in e.DAYS}
        self._states = [states[d] for d in SAMPLE_DAYS]

        # Pre-stack 4 seasonal arrays for fast interpolation
        self._p_sfc = np.stack([s.p_sfc_rel_hpa for s in self._states], axis=0)
        self._p_low = np.stack([s.p_low_rel_hpa for s in self._states], axis=0)
        self._p_upp = np.stack([s.p_upp_rel_hpa for s in self._states], axis=0)
        self._t_sl = np.stack([s.t_sl_c for s in self._states], axis=0)
        self._u_sfc = np.stack([s.surface.u for s in self._states], axis=0)
        self._v_sfc = np.stack([s.surface.v for s in self._states], axis=0)
        self._u_low = np.stack([s.lower.u for s in self._states], axis=0)
        self._v_low = np.stack([s.lower.v for s in self._states], axis=0)
        self._u_upp = np.stack([s.upper.u for s in self._states], axis=0)
        self._v_upp = np.stack([s.upper.v for s in self._states], axis=0)
        self._r_sfc = np.stack([s.r_sfc_eff for s in self._states], axis=0)
        self._r_low = np.stack([s.r_low_eff for s in self._states], axis=0)
        self._r_upp = np.stack([s.r_upp_eff for s in self._states], axis=0)

    def _interp_scalar(self, stack: np.ndarray, abs_hour: float, lon_deg: float, lat_deg: float) -> float:
        i0, i1, w = _cyclic_bracket(abs_hour / HOURS_PER_DAY)
        a = _bilinear_periodic(stack[i0], self.grid_deg, lon_deg, lat_deg, wind_component=False)
        b = _bilinear_periodic(stack[i1], self.grid_deg, lon_deg, lat_deg, wind_component=False)
        return a * (1.0 - w) + b * w

    def _interp_vec(
        self, u_stack: np.ndarray, v_stack: np.ndarray, abs_hour: float, lon_deg: float, lat_deg: float
    ) -> tuple[float, float]:
        i0, i1, w = _cyclic_bracket(abs_hour / HOURS_PER_DAY)
        u0 = _bilinear_periodic(u_stack[i0], self.grid_deg, lon_deg, lat_deg, wind_component=True)
        u1 = _bilinear_periodic(u_stack[i1], self.grid_deg, lon_deg, lat_deg, wind_component=True)
        v0 = _bilinear_periodic(v_stack[i0], self.grid_deg, lon_deg, lat_deg, wind_component=True)
        v1 = _bilinear_periodic(v_stack[i1], self.grid_deg, lon_deg, lat_deg, wind_component=True)
        return u0 * (1.0 - w) + u1 * w, v0 * (1.0 - w) + v1 * w

    def sample_point(self, abs_hour: float, lon_deg: float, lat_deg: float) -> dict[str, float]:
        """Interpolate background fields at (abs_hour, lon, lat); components first."""
        i0, i1, w = _cyclic_bracket(abs_hour / HOURS_PER_DAY)
        om = 1.0 - w
        g = self.grid_deg
        sc = lambda st: (
            _bilinear_periodic(st[i0], g, lon_deg, lat_deg, wind_component=False) * om
            + _bilinear_periodic(st[i1], g, lon_deg, lat_deg, wind_component=False) * w
        )
        vc = lambda su, sv: (
            _bilinear_periodic(su[i0], g, lon_deg, lat_deg, wind_component=True) * om
            + _bilinear_periodic(su[i1], g, lon_deg, lat_deg, wind_component=True) * w,
            _bilinear_periodic(sv[i0], g, lon_deg, lat_deg, wind_component=True) * om
            + _bilinear_periodic(sv[i1], g, lon_deg, lat_deg, wind_component=True) * w,
        )
        us, vs = vc(self._u_sfc, self._v_sfc)
        ul, vl = vc(self._u_low, self._v_low)
        uu, vu = vc(self._u_upp, self._v_upp)
        return dict(
            p_sfc=sc(self._p_sfc),
            p_low=sc(self._p_low),
            p_upp=sc(self._p_upp),
            t_sl_c=sc(self._t_sl),
            u_sfc=us, v_sfc=vs,
            u_low=ul, v_low=vl,
            u_upp=uu, v_upp=vu,
            r_sfc=sc(self._r_sfc),
            r_low=sc(self._r_low),
            r_upp=sc(self._r_upp),
        )

    def sample_point_series(self, hours: np.ndarray, lon_deg: float, lat_deg: float) -> dict[str, np.ndarray]:
        """Vectorized point series over an array of abs_hours at fixed (lon, lat)."""
        # Precompute the 4 knot values at this site (fast, exact!)
        g = self.grid_deg
        keys = (
            ("p_sfc", self._p_sfc, False),
            ("p_low", self._p_low, False),
            ("p_upp", self._p_upp, False),
            ("t_sl_c", self._t_sl, False),
            ("u_sfc", self._u_sfc, True),
            ("v_sfc", self._v_sfc, True),
            ("u_low", self._u_low, True),
            ("v_low", self._v_low, True),
            ("u_upp", self._u_upp, True),
            ("v_upp", self._v_upp, True),
            ("r_sfc", self._r_sfc, False),
            ("r_low", self._r_low, False),
            ("r_upp", self._r_upp, False),
        )
        knots = {
            name: np.array(
                [_bilinear_periodic(st[k], g, lon_deg, lat_deg, wind_component=is_w) for k in range(4)],
                dtype=np.float64,
            )
            for name, st, is_w in keys
        }
        i0 = np.empty(hours.shape[0], dtype=np.int64)
        i1 = np.empty(hours.shape[0], dtype=np.int64)
        w = np.empty(hours.shape[0], dtype=np.float64)
        for idx, h in enumerate(hours):
            a, b, wt = _cyclic_bracket(float(h) / HOURS_PER_DAY)
            i0[idx], i1[idx], w[idx] = a, b, wt
        om = 1.0 - w
        return {name: knots[name][i0] * om + knots[name][i1] * w for name in knots}

    def dt_sl_dlat(self, abs_hour: float, lon_deg: float, lat_deg: float, delta: float = 2.5) -> float:
        la_p = min(89.0, lat_deg + delta)
        la_m = max(-89.0, lat_deg - delta)
        if la_p <= la_m:
            return 0.0
        tp = self._interp_scalar(self._t_sl, abs_hour, lon_deg, la_p)
        tm = self._interp_scalar(self._t_sl, abs_hour, lon_deg, la_m)
        return (tp - tm) / (la_p - la_m)

    def steering_velocity_deg_h(
        self, abs_hour: float, lon_deg: float, lat_deg: float, mode: TransportMode
    ) -> tuple[float, float, bool]:
        """Return (u_deg_h, v_deg_h, capped_flag) using frozen SC+M2+I + FZ vectors."""
        ul, vl = self._interp_vec(self._u_low, self._v_low, abs_hour, lon_deg, lat_deg)
        uu, vu = self._interp_vec(self._u_upp, self._v_upp, abs_hour, lon_deg, lat_deg)
        u_ms = mode.w_low * mode.scale_low * ul * S_LOW + mode.w_upp * mode.scale_upp * uu * S_UPP
        v_ms = mode.w_low * mode.scale_low * vl * S_LOW + mode.w_upp * mode.scale_upp * vu * S_UPP
        u_dh = u_ms * mode.k_steer
        v_dh = v_ms * mode.k_steer
        sp = math.hypot(u_dh, v_dh)
        capped = False
        if sp > mode.v_max_deg_h:
            scale = mode.v_max_deg_h / sp
            u_dh *= scale
            v_dh *= scale
            capped = True
        return u_dh, v_dh, capped


@dataclass
class MovingSystem:
    system_id: str
    kind: str  # "low" or "high"
    slot_idx: int
    cell_idx: int
    sys_idx: int
    birth_hour: float
    lifetime_h: float
    radius_deg: float
    peak_dp_hpa: float
    # Hourly track arrays (length T)
    hours: np.ndarray        # float64
    lon_deg: np.ndarray      # float64
    lat_deg: np.ndarray      # float64
    xyz: np.ndarray          # (T, 3) float64
    motion_u: np.ndarray     # deg/h east
    motion_v: np.ndarray     # deg/h north
    motion_speed: np.ndarray # deg/h
    motion_toward_deg: np.ndarray  # deg CW from N (NaN if stalled/calm)
    t_hat: np.ndarray        # (T, 3) unit tangent vector along motion
    e_hat: np.ndarray        # (T, 3) unit equatorward vector
    amp: np.ndarray          # (T,) [0, 1]
    rot_factor: np.ndarray   # (T,) [0, 1]
    air_contrast_scale_c: np.ndarray  # (T,) deg C
    stalled: np.ndarray      # (T,) bool
    capped: np.ndarray       # (T,) bool
    # Bounding sphere for fast spatial pre-culling
    center_xyz: np.ndarray
    bound_radius_deg: float
    front_strength: float = 1.0
    wf_length_frac: float = WF_LENGTH_FRAC
    cf_length_frac: float = CF_LENGTH_FRAC
    cf_back_frac: float = 0.0
    front_variety: bool = False


@dataclass(frozen=True)
class CrossingRecord:
    system_id: str
    system_kind: str
    front_id: str | None
    front_kind: str | None  # "warm", "cold", or None (core/high)
    approach_hour: float
    crossing_hour: float
    clearing_hour: float
    duration_h: float
    peak_dp_hpa: float
    max_lift: float
    air_contrast_jump_c: float
    min_dist_deg: float
    skipped_boundary: bool
    warm_front_hour: float | None = None
    cold_front_hour: float | None = None


def _integrate_track(
    bg: BackgroundAtmosphere,
    birth_hour: float,
    lon0: float,
    lat0: float,
    lifetime_h: float,
    radius_deg: float,
    mode: TransportMode,
) -> dict[str, np.ndarray]:
    """Spherical RK2 integration with dt = 1.0 h."""
    t_start = math.floor(birth_hour)
    t_end = math.ceil(birth_hour + lifetime_h)
    hours = np.arange(t_start, t_end + 1, dtype=np.float64)
    n = hours.shape[0]
    xyz_arr = np.empty((n, 3), dtype=np.float64)
    lon_arr = np.empty(n, dtype=np.float64)
    lat_arr = np.empty(n, dtype=np.float64)
    mu = np.empty(n, dtype=np.float64)
    mv = np.empty(n, dtype=np.float64)
    ms = np.empty(n, dtype=np.float64)
    mtow = np.full(n, np.nan, dtype=np.float64)
    t_hat = np.zeros((n, 3), dtype=np.float64)
    e_hat = np.zeros((n, 3), dtype=np.float64)
    capped = np.zeros(n, dtype=bool)
    contrast = np.zeros(n, dtype=np.float64)

    p = _unit_xyz(lon0, lat0)
    # Advance from birth_hour to first integer hour if fractional
    dt0 = float(hours[0] - birth_hour)
    if dt0 > 1e-9:
        u0, v0, _ = bg.steering_velocity_deg_h(birth_hour, lon0, lat0, mode)
        p = _rodrigues_step(p, u0 * dt0, v0 * dt0)

    for i, h in enumerate(hours):
        lo, la = _xyz_to_lonlat(p)
        xyz_arr[i] = p
        lon_arr[i] = lo
        lat_arr[i] = la
        u1, v1, cap1 = bg.steering_velocity_deg_h(float(h), lo, la, mode)
        sp = math.hypot(u1, v1)
        mu[i], mv[i], ms[i], capped[i] = u1, v1, sp, cap1
        east_h, north_h = _tangent_basis(p)
        if sp >= 1e-4:
            mtow[i] = float(math.degrees(math.atan2(u1, v1)) % 360.0)
            th = (u1 * east_h + v1 * north_h) / sp
        else:
            th = east_h
        t_hat[i] = th
        # Poleward vector: in NH (+lat) left of motion (+p x T), in SH (-lat) right of motion (-p x T)
        p_vec = np.cross(p, th)
        p_norm = float(np.linalg.norm(p_vec))
        if p_norm > 1e-8:
            p_vec /= p_norm
        pole_sign = 1.0 if la >= 0.0 else -1.0
        # Equatorward = -poleward
        e_hat[i] = -pole_sign * p_vec

        rot = min(1.0, abs(math.sin(math.radians(la))) / math.sin(math.radians(20.0)))
        dt_dy = abs(bg.dt_sl_dlat(float(h), lo, la))
        contrast[i] = float(np.clip(dt_dy * 2.0 * radius_deg * 0.45, 0.5, 14.0)) * rot

        if i + 1 < n:
            # RK2 midpoint step on S^2
            p_mid = _rodrigues_step(p, 0.5 * u1, 0.5 * v1)
            lo_m, la_m = _xyz_to_lonlat(p_mid)
            u_m, v_m, _ = bg.steering_velocity_deg_h(float(h) + 0.5, lo_m, la_m, mode)
            p = _rodrigues_step(p, u_m, v_m)

    u_life = (hours - birth_hour) / lifetime_h
    amp = np.asarray(_lifecycle_amp(u_life), dtype=np.float64)
    rot_arr = np.minimum(1.0, np.abs(np.sin(np.radians(lat_arr))) / math.sin(math.radians(20.0)))
    stalled = ms < V_STALL_DEG_PER_HR
    return dict(
        hours=hours,
        lon_deg=lon_arr,
        lat_deg=lat_arr,
        xyz=xyz_arr,
        motion_u=mu,
        motion_v=mv,
        motion_speed=ms,
        motion_toward_deg=mtow,
        t_hat=t_hat,
        e_hat=e_hat,
        amp=amp,
        rot_factor=rot_arr,
        air_contrast_scale_c=contrast,
        stalled=stalled,
        capped=capped,
    )


def _rotate_in_plane(t_hat: np.ndarray, e_hat: np.ndarray, angle_deg: float) -> np.ndarray:
    a = math.radians(angle_deg)
    return math.cos(a) * t_hat + math.sin(a) * e_hat


def generate_systems(
    bg: BackgroundAtmosphere,
    t_start: float,
    t_end: float,
    mode: TransportMode,
    *,
    births_cache: list[dict[str, Any]] | None = None,
    front_variety: bool = False,
) -> list[MovingSystem]:
    """Reconstruct all systems alive at any point during [t_start, t_end].

    Pass ``births_cache`` to hold births strictly identical across transport arms.
    """
    if births_cache is None:
        births_cache = generate_births(bg, t_start, t_end, front_variety=front_variety)
    systems: list[MovingSystem] = []
    wf_lf = FV_WF_LENGTH_FRAC if front_variety else WF_LENGTH_FRAC
    cf_lf = FV_CF_LENGTH_FRAC if front_variety else CF_LENGTH_FRAC
    cf_bf = FV_CF_BACK_FRAC if front_variety else 0.0
    for b in births_cache:
        trk = _integrate_track(
            bg, b["birth_hour"], b["lon0"], b["lat0"], b["lifetime_h"], b["radius_deg"], mode
        )
        c_xyz = trk["xyz"].mean(axis=0)
        cn = float(np.linalg.norm(c_xyz))
        if cn > 1e-8:
            c_xyz /= cn
        else:
            c_xyz = trk["xyz"][0]
        dots = np.clip(trk["xyz"] @ c_xyz, -1.0, 1.0)
        max_track_r = float(np.degrees(np.arccos(dots)).max())
        f_str = float(b.get("front_strength", 1.0)) if front_variety else 1.0
        bound_r = (
            max_track_r
            + max(1.0, cf_lf, wf_lf) * b["radius_deg"]
            + (2.0 * CF_HALF_WIDTH_DEG if front_variety else 0.0)
            + 0.5
        )
        systems.append(
            MovingSystem(
                system_id=b["system_id"],
                kind=b["kind"],
                slot_idx=b["slot_idx"],
                cell_idx=b["cell_idx"],
                sys_idx=b["sys_idx"],
                birth_hour=b["birth_hour"],
                lifetime_h=b["lifetime_h"],
                radius_deg=b["radius_deg"],
                peak_dp_hpa=b["peak_dp_hpa"],
                center_xyz=c_xyz,
                bound_radius_deg=bound_r,
                front_strength=f_str,
                wf_length_frac=wf_lf,
                cf_length_frac=cf_lf,
                cf_back_frac=cf_bf,
                front_variety=front_variety,
                **trk,
            )
        )
    # Deterministic overlap order
    systems.sort(key=lambda s: (s.birth_hour, s.system_id))
    return systems


def generate_births(
    bg: BackgroundAtmosphere,
    t_start: float,
    t_end: float,
    *,
    front_variety: bool = False,
) -> list[dict[str, Any]]:
    """Stateless birth list derived solely from world seed, time slot, cell, and index."""
    slot_min = int(math.floor((t_start - MAX_LIFETIME_H) / SLOT_HOURS))
    slot_max = int(math.floor(t_end / SLOT_HOURS))
    births: list[dict[str, Any]] = []
    for slot_idx in range(slot_min, slot_max + 1):
        slot_hour = slot_idx * SLOT_HOURS
        for cell in BIRTH_CELLS:
            # Belt latitude and meridional T gradient at cell center
            belt_lat = _bilinear_periodic(
                bg.grid.belt_lat_grid, bg.grid_deg, cell.lon_c, cell.lat_c, wind_component=False
            )
            dt_dlat = abs(bg.dt_sl_dlat(slot_hour, cell.lon_c, cell.lat_c))
            lat_w = 0.03 + 0.97 * math.exp(-0.5 * ((abs(belt_lat) - 47.0) / 13.0) ** 2)
            grad_w = float(np.clip(dt_dlat / 0.45, 0.60, 1.40))
            p_birth = min(P_BIRTH_CAP, P_BIRTH_BASE * lat_w * grad_w)

            rng = _key_rng(bg.world_seed, slot_idx, cell.cell_idx, 0)
            if float(rng.random()) >= p_birth:
                continue
            birth_hour = slot_hour + float(rng.random()) * SLOT_HOURS
            lon0 = cell.lon_min + float(rng.random()) * (cell.lon_max - cell.lon_min)
            s0 = math.sin(math.radians(cell.lat_min))
            s1 = math.sin(math.radians(cell.lat_max))
            lat0 = math.degrees(math.asin(s0 + float(rng.random()) * (s1 - s0)))
            is_low = float(rng.random()) < LOW_PROB
            kind = "low" if is_low else "high"
            lifetime_h = MIN_LIFETIME_H + float(rng.random()) * (MAX_LIFETIME_H - MIN_LIFETIME_H)
            radius_deg = RADIUS_MIN_DEG + float(rng.random()) * (RADIUS_MAX_DEG - RADIUS_MIN_DEG)
            if is_low:
                peak_dp = -(LOW_DP_RANGE[0] + float(rng.random()) * (LOW_DP_RANGE[1] - LOW_DP_RANGE[0]))
            else:
                peak_dp = HIGH_DP_RANGE[0] + float(rng.random()) * (HIGH_DP_RANGE[1] - HIGH_DP_RANGE[0])
            entry = dict(
                system_id=f"S{slot_idx:+05d}-C{cell.cell_idx:02d}-0-{'L' if is_low else 'H'}",
                kind=kind,
                slot_idx=slot_idx,
                cell_idx=cell.cell_idx,
                sys_idx=0,
                birth_hour=birth_hour,
                lon0=lon0,
                lat0=lat0,
                lifetime_h=lifetime_h,
                radius_deg=radius_deg,
                peak_dp_hpa=peak_dp,
            )
            if front_variety:
                u_front = float(rng.random())
                entry["front_strength"] = (
                    FV_STRENGTH_MIN + FV_STRENGTH_SPAN * (u_front ** FV_STRENGTH_POWER)
                    if is_low else 1.0
                )
            births.append(entry)
    return births


def _cf_along_taper(cf_s: np.ndarray, radius: float, cf_len: float, cf_back: float) -> np.ndarray:
    """Along-front lift taper: 1.0 on [0, R], 1.0->0.65 on (R, cf_len], 0.55->1.0 on [-cf_back, 0)."""
    out = np.zeros_like(cf_s, dtype=np.float64)
    core = (cf_s >= 0.0) & (cf_s <= radius)
    out = np.where(core, 1.0, out)
    if cf_len > radius:
        ext = (cf_s > radius) & (cf_s <= cf_len)
        out = np.where(ext, 1.0 - 0.35 * (cf_s - radius) / (cf_len - radius), out)
    if cf_back > 0.0:
        back = (cf_s >= -cf_back) & (cf_s < 0.0)
        out = np.where(back, 1.0 - 0.45 * (-cf_s) / cf_back, out)
    return out


def _cf_trough_fields(
    sys: MovingSystem,
    phi: np.ndarray,
    cf_s: np.ndarray,
    cf_d: np.ndarray,
    e_site: np.ndarray | None = None,
    n_site: np.ndarray | None = None,
) -> tuple[np.ndarray, np.ndarray, np.ndarray]:
    """Extended cold-front pressure trough and gradient outside the low's compact core."""
    zeros = np.zeros_like(cf_s, dtype=np.float64)
    if not sys.front_variety or sys.kind != "low":
        return zeros, zeros, zeros
    cf_len = sys.cf_length_frac * sys.radius_deg
    cf_back = sys.cf_back_frac * sys.radius_deg
    edge = 0.20 * sys.radius_deg
    raw_fade = np.clip((cf_s + cf_back) / edge, 0.0, 1.0) * np.clip((cf_len - cf_s) / edge, 0.0, 1.0)
    end_fade = raw_fade * raw_fade * (3.0 - 2.0 * raw_fade)
    g_tr = np.exp(-0.5 * (cf_d / FV_TROUGH_SIGMA_DEG) ** 2)
    dp_trough = FV_TROUGH_DP_HPA * sys.amp * sys.rot_factor * (1.0 - phi) * end_fade * g_tr
    if e_site is None or n_site is None:
        return dp_trough, zeros, zeros
    dtrough_dd = dp_trough * (-cf_d / (FV_TROUGH_SIGMA_DEG ** 2))
    cf_n_vec = (
        math.cos(math.radians(CF_NORMAL_ANGLE_DEG)) * sys.t_hat
        + math.sin(math.radians(CF_NORMAL_ANGLE_DEG)) * sys.e_hat
    )
    grad_e_tr = dtrough_dd * np.sum(cf_n_vec * e_site[None, :], axis=1)
    grad_n_tr = dtrough_dd * np.sum(cf_n_vec * n_site[None, :], axis=1)
    return dp_trough, grad_e_tr, grad_n_tr


def _front_geometry_at(
    sys: MovingSystem, site_xyz: np.ndarray
) -> tuple[np.ndarray, np.ndarray, np.ndarray, np.ndarray, np.ndarray, np.ndarray]:
    """Vectorized front coordinates along sys's hourly track for one site.

    Returns (dist_deg, wf_s, wf_d_signed, cf_s, cf_d_signed, cos_lat_site_unused_xyz).
    """
    dots = np.clip(sys.xyz @ site_xyz, -1.0, 1.0)
    dist_deg = np.degrees(np.arccos(dots))
    # Tangent vector from center toward site scaled in degrees
    sin_d = np.sqrt(np.maximum(1e-24, 1.0 - dots * dots))
    t_to_site = (site_xyz[None, :] - dots[:, None] * sys.xyz) / sin_d[:, None]
    dx_t = np.sum(t_to_site * sys.t_hat, axis=1) * dist_deg
    dx_e = np.sum(t_to_site * sys.e_hat, axis=1) * dist_deg

    # Warm front ray & ahead normal
    wf_r_t, wf_r_e = math.cos(math.radians(WF_RAY_ANGLE_DEG)), math.sin(math.radians(WF_RAY_ANGLE_DEG))
    wf_n_t, wf_n_e = math.cos(math.radians(WF_NORMAL_ANGLE_DEG)), math.sin(math.radians(WF_NORMAL_ANGLE_DEG))
    wf_s = dx_t * wf_r_t + dx_e * wf_r_e
    wf_d = dx_t * wf_n_t + dx_e * wf_n_e

    # Cold front ray & ahead normal
    cf_r_t, cf_r_e = math.cos(math.radians(CF_RAY_ANGLE_DEG)), math.sin(math.radians(CF_RAY_ANGLE_DEG))
    cf_n_t, cf_n_e = math.cos(math.radians(CF_NORMAL_ANGLE_DEG)), math.sin(math.radians(CF_NORMAL_ANGLE_DEG))
    cf_s = dx_t * cf_r_t + dx_e * cf_r_e
    cf_d = dx_t * cf_n_t + dx_e * cf_n_e

    return dist_deg, wf_s, wf_d, cf_s, cf_d, t_to_site


def derive_system_site_crossing(
    sys: MovingSystem,
    site_xyz: np.ndarray,
    t_start: float,
    t_end: float,
) -> tuple[list[CrossingRecord], int]:
    """Single shared crossing derivation for one (system, site).

    Returns (crossings_whose_crossing_hour_in_window, skipped_boundary_count).
    """
    cos_bound = math.cos(math.radians(min(179.9, sys.bound_radius_deg)))
    if float(sys.center_xyz @ site_xyz) < cos_bound:
        return [], 0

    dist_deg, wf_s, wf_d, cf_s, cf_d, _ = _front_geometry_at(sys, site_xyz)
    phi, _ = _compact_profile(dist_deg / sys.radius_deg)
    dp = sys.peak_dp_hpa * sys.amp * phi
    if sys.front_variety and sys.kind == "low":
        dp = dp + _cf_trough_fields(sys, phi, cf_s, cf_d)[0]
    abs_dp = np.abs(dp)

    active = abs_dp >= CROSSING_APPROACH_DP_HPA
    wf_len = sys.wf_length_frac * sys.radius_deg
    cf_len = sys.cf_length_frac * sys.radius_deg
    cf_back = sys.cf_back_frac * sys.radius_deg
    has_fronts = sys.kind == "low"

    wf_in_ray = has_fronts & (wf_s >= 0.0) & (wf_s <= wf_len) & (sys.amp >= MIN_FRONT_AMP) & (sys.rot_factor >= MIN_ROT_FACTOR)
    cf_in_ray = has_fronts & (cf_s >= -cf_back) & (cf_s <= cf_len) & (sys.amp >= MIN_FRONT_AMP) & (sys.rot_factor >= MIN_ROT_FACTOR)

    wf_band = wf_in_ray & (np.abs(wf_d) <= WF_HALF_WIDTH_DEG)
    cf_band = cf_in_ray & (np.abs(cf_d) <= CF_HALF_WIDTH_DEG)
    if float(abs_dp.max()) < CROSSING_APPROACH_DP_HPA and not (sys.front_variety and has_fronts and np.any(wf_band | cf_band)):
        return [], 0
    in_event = active | wf_band | cf_band
    if not np.any(in_event):
        return [], 0

    skipped = 0
    wf_cross_idx = None
    wf_cross_h = None
    cf_cross_idx = None
    cf_cross_h = None

    if has_fronts:
        for d_arr, in_ray, hw, label in (
            (wf_d, wf_in_ray, WF_HALF_WIDTH_DEG, "wf"),
            (cf_d, cf_in_ray, CF_HALF_WIDTH_DEG, "cf"),
        ):
            # Zero-crossing from >0 (ahead) to <=0 (behind)
            zc = np.flatnonzero((d_arr[:-1] > 0.0) & (d_arr[1:] <= 0.0) & (in_ray[:-1] | in_ray[1:]))
            if zc.size > 0:
                idx = int(zc[0])
                denom = float(d_arr[idx] - d_arr[idx + 1])
                frac = float(d_arr[idx]) / denom if abs(denom) > 1e-12 else 0.5
                ch = float(sys.hours[idx]) + frac
                if d_arr[idx] > hw and d_arr[idx + 1] < -hw:
                    skipped += 1
                if label == "wf":
                    wf_cross_idx, wf_cross_h = idx, ch
                else:
                    cf_cross_idx, cf_cross_h = idx, ch

    peak_idx = int(np.argmax(abs_dp))
    peak_abs_dp = float(abs_dp[peak_idx])
    if peak_abs_dp < CROSSING_MIN_PEAK_DP_HPA and wf_cross_h is None and cf_cross_h is None:
        return [], skipped

    # Contiguous active window containing the crossing/peak
    ev_idxs = np.flatnonzero(in_event)
    approach_h = float(sys.hours[ev_idxs[0]])
    clearing_h = float(sys.hours[ev_idxs[-1]]) + 1.0
    duration_h = clearing_h - approach_h
    min_dist = float(dist_deg.min())

    # Determine crossing hour, front identity, lift, and air contrast jump
    c_scale = (0.55 + 0.45 * sys.front_strength) if sys.front_variety else 1.0
    if cf_cross_h is not None:
        front_id = f"{sys.system_id}-CF"
        front_kind = "cold"
        cross_h = cf_cross_h
        taper = float(_cf_along_taper(np.array([cf_s[cf_cross_idx]]), sys.radius_deg, cf_len, cf_back)[0]) if sys.front_variety else 1.0
        max_lift = float(CF_LIFT_MAX * sys.front_strength * taper * sys.amp[cf_cross_idx] * sys.rot_factor[cf_cross_idx])
        contrast_jump = -float(sys.air_contrast_scale_c[cf_cross_idx]) * c_scale
    elif wf_cross_h is not None:
        front_id = f"{sys.system_id}-WF"
        front_kind = "warm"
        cross_h = wf_cross_h
        max_lift = float(WF_LIFT_MAX * sys.front_strength * sys.amp[wf_cross_idx] * sys.rot_factor[wf_cross_idx])
        contrast_jump = float(sys.air_contrast_scale_c[wf_cross_idx]) * c_scale
    else:
        front_id = None
        front_kind = None
        # Quadratic refinement around peak |dp|
        cross_h = float(sys.hours[peak_idx])
        if 0 < peak_idx < abs_dp.shape[0] - 1:
            y0, y1, y2 = float(abs_dp[peak_idx - 1]), float(abs_dp[peak_idx]), float(abs_dp[peak_idx + 1])
            denom = y0 - 2.0 * y1 + y2
            if abs(denom) > 1e-12:
                cross_h += float(np.clip(0.5 * (y0 - y2) / denom, -0.5, 0.5))
        max_lift = float(0.25 * sys.amp[peak_idx] * sys.rot_factor[peak_idx]) if has_fronts else 0.0
        contrast_jump = 0.0

    # If a warm front crossed earlier AND a cold front crossed later, report the primary crossing
    # with the system's single contiguous duration (avoiding double-counting one low as two intervals)
    if not (t_start <= cross_h < t_end):
        return [], skipped

    return [
        CrossingRecord(
            system_id=sys.system_id,
            system_kind=sys.kind,
            front_id=front_id,
            front_kind=front_kind,
            approach_hour=approach_h,
            crossing_hour=cross_h,
            clearing_hour=clearing_h,
            duration_h=duration_h,
            peak_dp_hpa=float(dp[peak_idx]),
            max_lift=max_lift,
            air_contrast_jump_c=contrast_jump,
            min_dist_deg=min_dist,
            skipped_boundary=skipped > 0,
            warm_front_hour=wf_cross_h,
            cold_front_hour=cf_cross_h,
        )
    ], skipped


def derive_site_crossings(
    systems: list[MovingSystem],
    lon_deg: float,
    lat_deg: float,
    t_start: float,
    t_end: float,
) -> tuple[list[CrossingRecord], int]:
    """Return sorted crossings at (lon, lat) whose crossing_hour lies in [t_start, t_end)."""
    s_xyz = _unit_xyz(lon_deg, lat_deg)
    out: list[CrossingRecord] = []
    skipped = 0
    for sys in systems:
        recs, sk = derive_system_site_crossing(sys, s_xyz, t_start, t_end)
        out.extend(recs)
        skipped += sk
    out.sort(key=lambda r: (r.crossing_hour, r.system_id))
    return out, skipped


def evaluate_site_series(
    bg: BackgroundAtmosphere,
    systems: list[MovingSystem],
    lon_deg: float,
    lat_deg: float,
    hours: np.ndarray,
) -> list[dict[str, Any]]:
    """Evaluate full hourly series (background + passing + total) at one site."""
    hours = np.asarray(hours, dtype=np.float64)
    n = hours.shape[0]
    t0, t1 = float(hours[0]), float(hours[-1]) + 1.0
    bg_s = bg.sample_point_series(hours, lon_deg, lat_deg)
    s_xyz = _unit_xyz(lon_deg, lat_deg)
    e_site, n_site = _tangent_basis(s_xyz)
    lat_arr = np.full(n, float(lat_deg), dtype=np.float64)

    pass_p_sfc = np.zeros(n, dtype=np.float64)
    pass_p_low = np.zeros(n, dtype=np.float64)
    pass_p_upp = np.zeros(n, dtype=np.float64)
    pass_u_sfc = np.zeros(n, dtype=np.float64)
    pass_v_sfc = np.zeros(n, dtype=np.float64)
    pass_u_low = np.zeros(n, dtype=np.float64)
    pass_v_low = np.zeros(n, dtype=np.float64)
    pass_u_upp = np.zeros(n, dtype=np.float64)
    pass_v_upp = np.zeros(n, dtype=np.float64)

    best_score = np.zeros(n, dtype=np.float64)
    prim_sys_id = [""] * n
    prim_front_id = [""] * n
    prim_front_kind = [""] * n
    prim_dist = np.full(n, np.nan, dtype=np.float64)
    prim_lift = np.zeros(n, dtype=np.float64)
    prim_contrast = np.zeros(n, dtype=np.float64)

    hour_to_idx = {int(round(h)): i for i, h in enumerate(hours)}
    cfg = bg.grid.config

    for sys in systems:
        cos_bound = math.cos(math.radians(min(179.9, sys.bound_radius_deg)))
        if float(sys.center_xyz @ s_xyz) < cos_bound:
            continue
        if sys.hours[-1] < t0 or sys.hours[0] > t1:
            continue

        dist_deg, wf_s, wf_d, cf_s, cf_d, t_to_site = _front_geometry_at(sys, s_xyz)
        phi, dphi_dr = _compact_profile(dist_deg / sys.radius_deg)
        dp_s = sys.peak_dp_hpa * sys.amp * phi
        dp_trough, grad_e_tr, grad_n_tr = _cf_trough_fields(sys, phi, cf_s, cf_d, e_site, n_site)
        dp_total = dp_s + dp_trough

        wf_len = sys.wf_length_frac * sys.radius_deg
        cf_len = sys.cf_length_frac * sys.radius_deg
        cf_back = sys.cf_back_frac * sys.radius_deg
        has_fronts = sys.kind == "low"
        if not np.any(np.abs(dp_total) > 1e-6) and not (
            sys.front_variety and has_fronts and np.any(
                ((cf_s >= -cf_back) & (cf_s <= cf_len) & (np.abs(cf_d) <= 2.0 * CF_HALF_WIDTH_DEG))
                | ((wf_s >= 0.0) & (wf_s <= wf_len) & (np.abs(wf_d) <= 2.0 * WF_HALF_WIDTH_DEG))
            )
        ):
            continue

        # Analytical gradient of dp_sfc projected onto site east/north basis
        dp_dd = sys.peak_dp_hpa * sys.amp * (dphi_dr / sys.radius_deg)
        grad_e = dp_dd * np.sum(t_to_site * e_site[None, :], axis=1) + grad_e_tr
        grad_n = dp_dd * np.sum(t_to_site * n_site[None, :], axis=1) + grad_n_tr
        c_scale = (0.55 + 0.45 * sys.front_strength) if sys.front_variety else 1.0

        for k, h in enumerate(sys.hours):
            ih = hour_to_idx.get(int(round(h)))
            if ih is None:
                continue
            d_s = float(dp_total[k])
            if abs(d_s) < 1e-8 and not has_fronts:
                continue
            pass_p_sfc[ih] += d_s
            pass_p_low[ih] += 0.75 * d_s
            pass_p_upp[ih] += 0.35 * d_s

            gx = np.array([[grad_e[k]]])
            gy = np.array([[grad_n[k]]])
            ws = solve_damped_wind(gx, gy, np.array([lat_deg]), np.array([[bg_s["r_sfc"][ih]]]), cfg)
            wl = solve_damped_wind(0.75 * gx, 0.75 * gy, np.array([lat_deg]), np.array([[bg_s["r_low"][ih]]]), cfg)
            wu = solve_damped_wind(0.35 * gx, 0.35 * gy, np.array([lat_deg]), np.array([[bg_s["r_upp"][ih]]]), cfg)
            pass_u_sfc[ih] += float(ws.u[0, 0])
            pass_v_sfc[ih] += float(ws.v[0, 0])
            pass_u_low[ih] += float(wl.u[0, 0])
            pass_v_low[ih] += float(wl.v[0, 0])
            pass_u_upp[ih] += float(wu.u[0, 0])
            pass_v_upp[ih] += float(wu.v[0, 0])

            lift_here = 0.0
            f_id = ""
            f_kind = ""
            d_signed = float("nan")
            contrast_here = 0.0

            if has_fronts and sys.amp[k] >= MIN_FRONT_AMP and sys.rot_factor[k] >= MIN_ROT_FACTOR:
                in_wf = (0.0 <= wf_s[k] <= wf_len) and (abs(wf_d[k]) <= 2.0 * WF_HALF_WIDTH_DEG)
                in_cf = (-cf_back <= cf_s[k] <= cf_len) and (abs(cf_d[k]) <= 2.0 * CF_HALF_WIDTH_DEG)
                if in_cf or in_wf:
                    wf_l = (
                        WF_LIFT_MAX * sys.front_strength * float(sys.amp[k] * sys.rot_factor[k]) * math.exp(-0.5 * (float(wf_d[k]) / WF_LIFT_SIGMA_DEG) ** 2)
                        if in_wf else 0.0
                    )
                    cf_taper = (
                        float(_cf_along_taper(np.array([cf_s[k]]), sys.radius_deg, cf_len, cf_back)[0])
                        if (in_cf and sys.front_variety) else 1.0
                    )
                    cf_l = (
                        CF_LIFT_MAX * sys.front_strength * cf_taper * float(sys.amp[k] * sys.rot_factor[k]) * math.exp(-0.5 * (float(cf_d[k]) / CF_LIFT_SIGMA_DEG) ** 2)
                        if in_cf else 0.0
                    )
                    if cf_l >= wf_l and in_cf:
                        lift_here = cf_l
                        f_id = f"{sys.system_id}-CF"
                        f_kind = "cold"
                        d_signed = float(cf_d[k])
                        contrast_here = 0.5 * float(sys.air_contrast_scale_c[k]) * c_scale * math.tanh(d_signed / 1.4)
                    elif in_wf:
                        lift_here = wf_l
                        f_id = f"{sys.system_id}-WF"
                        f_kind = "warm"
                        d_signed = float(wf_d[k])
                        contrast_here = -0.5 * float(sys.air_contrast_scale_c[k]) * c_scale * math.tanh(d_signed / 2.2)

            if lift_here == 0.0 and has_fronts and abs(d_s) >= CROSSING_APPROACH_DP_HPA:
                lift_here = 0.20 * float(sys.amp[k] * sys.rot_factor[k]) * float(phi[k])

            sc_here = abs(d_s) + 4.0 * lift_here
            if sc_here > best_score[ih] and (abs(d_s) >= 0.5 or lift_here >= 0.05):
                best_score[ih] = sc_here
                prim_sys_id[ih] = sys.system_id
                prim_front_id[ih] = f_id
                prim_front_kind[ih] = f_kind
                prim_dist[ih] = d_signed
                prim_lift[ih] = lift_here
                prim_contrast[ih] = contrast_here

    total_p_sfc = bg_s["p_sfc"] + pass_p_sfc
    tendency = np.zeros(n, dtype=np.float64)
    if n > 1:
        tendency[1:] = total_p_sfc[1:] - total_p_sfc[:-1]
        tendency[0] = tendency[1]

    # Map crossings onto phases
    crossings, _ = derive_site_crossings(systems, lon_deg, lat_deg, t0 - MAX_LIFETIME_H, t1 + MAX_LIFETIME_H)
    phases = ["quiet"] * n
    for cr in crossings:
        for i, h in enumerate(hours):
            if cr.approach_hour <= h < cr.clearing_hour:
                if abs(h - cr.crossing_hour) <= 1.0:
                    phases[i] = "crossing"
                elif h < cr.crossing_hour and phases[i] != "crossing":
                    phases[i] = "approach"
                elif h > cr.crossing_hour and phases[i] not in ("crossing", "approach"):
                    phases[i] = "clearing"

    rows: list[dict[str, Any]] = []
    for i in range(n):
        h = float(hours[i])
        bus, bvs = float(bg_s["u_sfc"][i]), float(bg_s["v_sfc"][i])
        bul, bvl = float(bg_s["u_low"][i]), float(bg_s["v_low"][i])
        buu, bvu = float(bg_s["u_upp"][i]), float(bg_s["v_upp"][i])
        tus, tvs = bus + float(pass_u_sfc[i]), bvs + float(pass_v_sfc[i])
        tul, tvl = bul + float(pass_u_low[i]), bvl + float(pass_v_low[i])
        tuu, tvu = buu + float(pass_u_upp[i]), bvu + float(pass_v_upp[i])
        rows.append(
            dict(
                abs_hour=h,
                day_of_year=h / HOURS_PER_DAY % DAYS_PER_YEAR,
                local_solar_hour=local_solar_hour(h, lon_deg),
                bg_p_sfc=float(bg_s["p_sfc"][i]),
                pass_p_sfc=float(pass_p_sfc[i]),
                total_p_sfc=float(total_p_sfc[i]),
                pressure_tendency_hpa_h=float(tendency[i]),
                bg_sfc_u=bus, bg_sfc_v=bvs,
                bg_sfc_ms=math.hypot(bus, bvs) * S_SFC,
                bg_low_ms=math.hypot(bul, bvl) * S_LOW,
                bg_upp_ms=math.hypot(buu, bvu) * S_UPP,
                pass_sfc_u=float(pass_u_sfc[i]), pass_sfc_v=float(pass_v_sfc[i]),
                pass_low_u=float(pass_u_low[i]), pass_low_v=float(pass_v_low[i]),
                pass_upp_u=float(pass_u_upp[i]), pass_upp_v=float(pass_v_upp[i]),
                total_sfc_u=tus, total_sfc_v=tvs,
                total_sfc_ms=math.hypot(tus, tvs) * S_SFC,
                total_sfc_from_deg=vec_to_bearing_from_scalar(tus, tvs, bg.calm_threshold),
                total_low_u=tul, total_low_v=tvl,
                total_low_ms=math.hypot(tul, tvl) * S_LOW,
                total_low_from_deg=vec_to_bearing_from_scalar(tul, tvl, bg.calm_threshold),
                total_upp_u=tuu, total_upp_v=tvu,
                total_upp_ms=math.hypot(tuu, tvu) * S_UPP,
                total_upp_from_deg=vec_to_bearing_from_scalar(tuu, tvu, bg.calm_threshold),
                primary_system_id=prim_sys_id[i],
                primary_front_id=prim_front_id[i],
                primary_front_kind=prim_front_kind[i],
                signed_distance_deg=None if math.isnan(prim_dist[i]) else float(prim_dist[i]),
                lift=float(prim_lift[i]),
                air_contrast_c=float(prim_contrast[i]),
                crossing_phase=phases[i],
            )
        )
    return rows


def independent_front_crossing_hour(
    sys: MovingSystem, lon_deg: float, lat_deg: float, front_kind: str | None
) -> float:
    """Independent pure-geometry interpolation of crossing hour from saved track knots."""
    s_xyz = _unit_xyz(lon_deg, lat_deg)
    dist_deg, _, wf_d, _, cf_d, _ = _front_geometry_at(sys, s_xyz)
    if front_kind == "cold":
        zc = np.flatnonzero((cf_d[:-1] > 0.0) & (cf_d[1:] <= 0.0))
        i = int(zc[0])
        return float(sys.hours[i] + cf_d[i] / (cf_d[i] - cf_d[i + 1]))
    if front_kind == "warm":
        zc = np.flatnonzero((wf_d[:-1] > 0.0) & (wf_d[1:] <= 0.0))
        i = int(zc[0])
        return float(sys.hours[i] + wf_d[i] / (wf_d[i] - wf_d[i + 1]))
    # Closest approach along great-circle track (linear tangent interpolation)
    i = int(np.argmin(dist_deg))
    if 0 < i < dist_deg.shape[0] - 1:
        y0, y1, y2 = float(dist_deg[i - 1]), float(dist_deg[i]), float(dist_deg[i + 1])
        denom = y0 - 2.0 * y1 + y2
        if abs(denom) > 1e-12:
            return float(sys.hours[i] + np.clip(0.5 * (y0 - y2) / denom, -0.5, 0.5))
    return float(sys.hours[i])
