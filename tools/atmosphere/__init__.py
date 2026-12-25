# SPDX-License-Identifier: GPL-3.0-or-later
"""Offline atmospheric circulation research package (Phase 1, Stage 1A+)."""

from .contract import (
    MODEL_REVISION,
    FieldStatus,
    LocationAtmosphereSample,
    WindLayerSample,
    WorldInput,
    angular_diff_deg,
    vec_to_bearing_from,
    vec_to_bearing_from_scalar,
)

__all__ = [
    "MODEL_REVISION",
    "FieldStatus",
    "LocationAtmosphereSample",
    "WindLayerSample",
    "WorldInput",
    "angular_diff_deg",
    "vec_to_bearing_from",
    "vec_to_bearing_from_scalar",
]
