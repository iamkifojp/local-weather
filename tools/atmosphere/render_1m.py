# SPDX-License-Identifier: GPL-3.0-or-later
"""Paired comparison and Planetsmith monsoon maps for Stage 1M."""

from __future__ import annotations

from pathlib import Path

import numpy as np

from .contract import angular_diff_deg
from .render import CMAP_DIVERGING_PRES, CMAP_SPEED, _compose_grid, _render_panel
from .render_1c import LAYERS, NAMES, _region

CMAP_TERRAIN = [
    (0.0, (92, 148, 86)),
    (0.25, (194, 190, 128)),
    (0.60, (148, 108, 72)),
    (1.0, (240, 240, 245)),
]


def render_1m_maps(
    earth_grid,
    cand_states: dict,
    cand_name: str,
    ref: dict,
    scales: dict[str, float],
    ps_grid,
    ps_states: dict,
    out_dir: Path,
    cfg,
) -> list[str]:
    """Render South Asia, East Asia, global pressure/surface, and 11-dev monsoon maps."""
    out_dir.mkdir(parents=True, exist_ok=True)
    area = np.cos(np.radians(earth_grid.lat_centers))[:, None] * np.ones_like(earth_grid.land_frac)
    high = earth_grid.land_elev_m * earth_grid.land_frac > 1500.0
    ref_masked = {
        day: {k: np.where(high, np.nan, v) if k.endswith("850") else v for k, v in f.items()}
        for day, f in ref.items()
    }
    written: list[str] = []

    def _save(panels, name, title, note):
        path = out_dir / name
        _compose_grid(panels, 2, title, note, path)
        written.append(str(path))

    # 1 & 2. South Asia and East Asia paired summer/winter across three heights
    for idx, region_name, box in (
        (1, "south_asia", (45, 110, -5, 35)),
        (2, "east_asia", (100, 165, 10, 58)),
    ):
        panels = []
        for height, (code, label, vmax) in LAYERS.items():
            for day in (20, 50):
                layer = getattr(cand_states[day], height)
                panels.append(
                    _region(
                        earth_grid,
                        (layer.u, layer.v),
                        (ref_masked[day]["u" + code], ref_masked[day]["v" + code]),
                        box,
                        f"{height} / {label} | {NAMES[day]}",
                        vmax,
                        2.0 if height == "upper" else 1.0,
                        cfg.calm_threshold,
                        scales[height],
                        mask_high=high if height == "lower" else None,
                    )
                )
        _save(
            panels,
            f"0{idx}_{region_name}_{cand_name}.png",
            f"Stage 1M ({cand_name}) | {region_name.replace('_', ' ').title()} | summer left, winter right",
            "Orange = model. Blue = ERA5. Arrows point where wind goes. Gray = high ground (>1,500 m) excluded at 850 hPa.",
        )

    # 3. Global sea-level pressure and surface wind (Jun-Aug & Dec-Feb)
    panels = []
    k_sfc = scales["surface"]
    for day in (20, 50):
        season = NAMES[day]
        for who, p in (("Model", cand_states[day].p_sfc_rel_hpa), ("ERA5", ref_masked[day]["msl"])):
            anomaly = p - np.average(p[~high], weights=area[~high])
            panels.append(
                _render_panel(
                    np.where(high, np.nan, anomaly),
                    earth_grid.land_frac,
                    -25,
                    25,
                    CMAP_DIVERGING_PRES,
                    f"{who} ({cand_name if who == 'Model' else 'ERA5'}) | SLP | {season}",
                    "hPa from global mean (model relative)",
                )
            )
    for day in (20, 50):
        season = NAMES[day]
        layer = cand_states[day].surface
        for who, u, v, calm in (
            ("Model", layer.u * k_sfc, layer.v * k_sfc, cfg.calm_threshold * k_sfc),
            ("ERA5", ref_masked[day]["u10"], ref_masked[day]["v10"], 1.0),
        ):
            panels.append(
                _render_panel(
                    np.hypot(u, v),
                    earth_grid.land_frac,
                    0,
                    12.0,
                    CMAP_SPEED,
                    f"{who} | surface wind | {season}",
                    "m/s",
                    u=u,
                    v=v,
                    calm_threshold=calm,
                    arrow_ref_speed=8.4,
                    arrow_color=(250, 250, 252),
                )
            )
    _save(
        panels,
        f"03_pressure_and_surface_{cand_name}.png",
        f"Stage 1M ({cand_name}) | global pressure & surface wind | model left, ERA5 right",
        f"Model surface speed scaled by {k_sfc:.2f} m/s per rel_wind. Gray marks high ground (>1,500 m) excluded from SLP scoring.",
    )

    # 4. Planetsmith 11-dev monsoon geography (terrain, Day 20, Day 50, turning)
    s20, s50 = ps_states[20], ps_states[50]
    turn = angular_diff_deg(s20.surface.source_bearing_deg, s50.surface.source_bearing_deg)
    valid_turn = np.isfinite(s20.surface.source_bearing_deg) & np.isfinite(s50.surface.source_bearing_deg)
    turn_masked = np.where(valid_turn, turn, np.nan)
    elev_plot = np.where(ps_grid.land_frac >= 0.5, ps_grid.land_elev_m, np.nan)
    p_panels = [
        _render_panel(
            elev_plot,
            ps_grid.land_frac,
            0.0,
            4000.0,
            CMAP_TERRAIN,
            "11-dev | Land elevation (ocean gray)",
            "m",
        ),
        _render_panel(
            s20.surface.speed,
            ps_grid.land_frac,
            0.0,
            2.5,
            CMAP_SPEED,
            "11-dev | Day 20 (NH Summer) surface wind",
            "rel_wind",
            u=s20.surface.u,
            v=s20.surface.v,
            calm_threshold=cfg.calm_threshold,
            arrow_ref_speed=1.5,
            arrow_color=(250, 250, 252),
        ),
        _render_panel(
            s50.surface.speed,
            ps_grid.land_frac,
            0.0,
            2.5,
            CMAP_SPEED,
            "11-dev | Day 50 (NH Winter) surface wind",
            "rel_wind",
            u=s50.surface.u,
            v=s50.surface.v,
            calm_threshold=cfg.calm_threshold,
            arrow_ref_speed=1.5,
            arrow_color=(250, 250, 252),
        ),
        _render_panel(
            turn_masked,
            ps_grid.land_frac,
            0.0,
            180.0,
            CMAP_SPEED,
            "11-dev | Surface turning Day 20 <-> Day 50 (gray = calm)",
            "degrees (90°+ = monsoon reversal)",
        ),
    ]
    _save(
        p_panels,
        "04_planetsmith_11dev_monsoons.png",
        f"Stage 1M ({cand_name}) | Planetsmith 11-dev geography and seasonal monsoon reversals",
        "Yellow-red zones on bottom-right panel turn >=90° between solstices.",
    )
    return written
