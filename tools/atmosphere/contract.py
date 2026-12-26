# SPDX-License-Identifier: GPL-3.0-or-later
"""Provider-agnostic input and output contracts for offline atmospheric experiments.

Stage 1A (Planetsmith) and Stage 1B (Real Earth) readers populate ``WorldInput``
using common units and explicit provenance metadata. ``model.py`` consumes only
this contract and never imports any provider reader.
"""

from __future__ import annotations

from dataclasses import dataclass, field
import math
from typing import Any, Literal

import numpy as np

MODEL_REVISION = "1a-baseline-v1"

FieldStatus = Literal["supplied", "derived", "estimated", "unavailable"]


@dataclass
class WorldInput:
    """Common world input contract independent of any specific climate generator."""

    source_name: str
    world_id: str
    input_path: str
    input_sha256: str
    seed: int | None
    average_tile_span_deg: float | None

    tile_ids: np.ndarray  # int64, unique, length N
    lon_deg: np.ndarray  # float64, [-180, 180]
    lat_deg: np.ndarray  # float64, [-90, 90]
    is_land: np.ndarray  # bool
    is_ocean: np.ndarray  # bool
    is_other_water: np.ndarray  # bool (e.g., Lake, SeaIce)
    elevation_m: np.ndarray  # float64, metres (positive land, <= 0 water)
    winter_temp_c: np.ndarray  # float64, local-hemisphere winter minimum °C at surface
    summer_temp_c: np.ndarray  # float64, local-hemisphere summer maximum °C at surface

    belt_lat_deg: np.ndarray | None = None  # float64, signed bent belt latitude (deg)
    storm_track_north: np.ndarray | None = None  # float64, len 360, deg disp from -180°
    storm_track_south: np.ndarray | None = None  # float64, len 360, deg disp from -180°
    continentality: np.ndarray | None = None  # float64, [0, 1], NaN where missing/water
    aridity_moisture: np.ndarray | None = None  # float64, [0, 3], NaN where missing/water
    monsoon_strength: np.ndarray | None = None  # None when unavailable (e.g., 1A TSV)
    coastal_anomaly: np.ndarray | None = None  # None when unavailable (e.g., 1A TSV)
    biome_names: list[str] | None = None  # metadata only; never used in wind math

    field_provenance: dict[str, dict[str, Any]] = field(default_factory=dict)
    annual_rainfall_mm: np.ndarray | None = None  # liquid equivalent per year
    hilliness: np.ndarray | None = None
    rain_shadow: np.ndarray | None = None

    @property
    def tile_count(self) -> int:
        return int(self.tile_ids.shape[0])

    def validate(self) -> None:
        """Verify structural invariants required by the atmospheric model."""
        n = self.tile_count
        if n == 0:
            raise ValueError("WorldInput contains zero tiles.")
        for name, arr in [
            ("tile_ids", self.tile_ids),
            ("lon_deg", self.lon_deg),
            ("lat_deg", self.lat_deg),
            ("is_land", self.is_land),
            ("is_ocean", self.is_ocean),
            ("is_other_water", self.is_other_water),
            ("elevation_m", self.elevation_m),
            ("winter_temp_c", self.winter_temp_c),
            ("summer_temp_c", self.summer_temp_c),
        ]:
            if arr.shape != (n,):
                raise ValueError(f"Field '{name}' has shape {arr.shape}, expected ({n},).")
        if self.storm_track_north is not None and self.storm_track_north.shape != (360,):
            raise ValueError(
                f"storm_track_north has shape {self.storm_track_north.shape}, expected (360,)."
            )
        if self.storm_track_south is not None and self.storm_track_south.shape != (360,):
            raise ValueError(
                f"storm_track_south has shape {self.storm_track_south.shape}, expected (360,)."
            )
        if np.any(~np.isfinite(self.lon_deg)) or np.any(~np.isfinite(self.lat_deg)):
            raise ValueError("lon_deg / lat_deg contain non-finite values.")


@dataclass(frozen=True)
class WindLayerSample:
    """Horizontal wind sample at one atmospheric height.

    Vector convention: (u, v) points TOWARD destination (+u East, +v North) in
    relative wind units (``rel_wind``).
    Bearing convention: ``source_bearing_deg`` is the direction the wind blows
    FROM, in degrees clockwise from north [0, 360), or None when calm.
    """

    u: float
    v: float
    speed: float
    source_bearing_deg: float | None
    units: str = "rel_wind"
    bearing_units: str = "deg_from_north_cw"


@dataclass(frozen=True)
class LocationAtmosphereSample:
    """Full three-height atmosphere sample plus shared-flow control at one point."""

    day_of_year: float
    lon_deg: float
    lat_deg: float
    pressure_sfc_rel_hpa: float
    pressure_low_rel_hpa: float
    pressure_upp_rel_hpa: float
    surface: WindLayerSample
    lower: WindLayerSample
    upper: WindLayerSample
    shared_control_surface: WindLayerSample
    shared_control_lower: WindLayerSample
    shared_control_upper: WindLayerSample
    pressure_units: str = "rel_hPa"


def angular_diff_deg(a: float | np.ndarray, b: float | np.ndarray) -> float | np.ndarray:
    """Shortest unsigned angular distance in degrees in [0, 180]."""
    diff = np.abs((np.asarray(a) - np.asarray(b) + 180.0) % 360.0 - 180.0)
    if np.isscalar(a) and np.isscalar(b):
        return float(diff)
    return diff


def vec_to_bearing_from(
    u: np.ndarray,
    v: np.ndarray,
    calm_threshold: float,
) -> np.ndarray:
    """Convert destination vector (u east, v north) to source bearing (deg CW from N).

    Returns NaN wherever speed < calm_threshold or inputs are non-finite.
    """
    u_arr = np.asarray(u, dtype=np.float64)
    v_arr = np.asarray(v, dtype=np.float64)
    speed = np.hypot(u_arr, v_arr)
    valid = np.isfinite(speed) & (speed >= calm_threshold)
    bearing = np.full(speed.shape, np.nan, dtype=np.float64)
    if np.any(valid):
        raw = np.degrees(np.arctan2(-u_arr[valid], -v_arr[valid])) % 360.0
        # Avoid exact 360.0 from floating-point wrap
        raw = np.where(raw >= 360.0, 0.0, raw)
        bearing[valid] = raw
    return bearing


def vec_to_bearing_from_scalar(
    u: float,
    v: float,
    calm_threshold: float,
) -> float | None:
    """Scalar version of ``vec_to_bearing_from``. Returns None in calm air."""
    speed = math.hypot(u, v)
    if not math.isfinite(speed) or speed < calm_threshold:
        return None
    raw = math.degrees(math.atan2(-u, -v)) % 360.0
    if raw >= 360.0:
        raw = 0.0
    return float(raw)
