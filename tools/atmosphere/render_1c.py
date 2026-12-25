# SPDX-License-Identifier: GPL-3.0-or-later
"""Paired model and ERA5 maps for Stage 1C, on shared scales."""
from __future__ import annotations

import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw

from .render import CMAP_DIVERGING_PRES, CMAP_SPEED, _coastline_mask, _compose_grid, _load_font, _render_panel

NAMES = {5: "Mar-May", 20: "Jun-Aug", 35: "Sep-Nov", 50: "Dec-Feb"}
LAYERS = {"surface": ("10", "10 m", 12.0), "lower": ("850", "850 hPa", 18.0), "upper": ("250", "250 hPa", 45.0)}
MODEL, REFERENCE = (214, 72, 24), (20, 70, 160)


def _arrow(draw, x, y, u, v, length, color, width):
    speed = math.hypot(u, v)
    dx, dy = u / speed, -v / speed
    x0, y0, x1, y1 = x - dx * length / 2, y - dy * length / 2, x + dx * length / 2, y + dy * length / 2
    draw.line([(x0, y0), (x1, y1)], fill=color, width=width)
    draw.polygon([(x1 + dx * 3, y1 + dy * 3), (x1 - dx * 5 - dy * 4, y1 - dy * 5 + dx * 4),
                  (x1 - dx * 5 + dy * 4, y1 - dy * 5 - dx * 4)], fill=color)


def _region(grid, model, ref, box, title, vmax, ref_calm, model_calm, scale, mask_high=None):
    """One zoomed panel with both winds drawn from the same points."""
    west, east, south, north = box
    px, top = 11, 30
    w, h = int((east - west) * px), int((north - south) * px)
    canvas = Image.new("RGB", (w + 16, h + top + 8), (248, 248, 250))
    world_w, world_h = 360 * px, 180 * px
    land = (grid.land_frac >= 0.5)[::-1]
    base = np.where(land[..., None], (222, 214, 192), (226, 236, 244)).astype(np.uint8)
    if mask_high is not None:
        base = np.where(mask_high[::-1][..., None], (190, 190, 190), base).astype(np.uint8)
        model = tuple(np.where(mask_high, np.nan, a) for a in model)
        ref = tuple(np.where(mask_high, np.nan, a) for a in ref)
    img = np.asarray(Image.fromarray(base).resize((world_w, world_h), Image.Resampling.NEAREST)).copy()
    img[_coastline_mask(grid.land_frac, world_w, world_h)] = (90, 90, 90)
    x0, y0 = int((west + 180) * px), int((90 - north) * px)
    crop = Image.fromarray(img[y0:y0 + h, x0:x0 + w])
    crop_draw = ImageDraw.Draw(crop)
    for i, lat in enumerate(grid.lat_centers):
        for j, lon in enumerate(grid.lon_centers):
            if not (south < lat < north and west < lon < east) or (i + j) % 2:
                continue
            x, y = (lon - west) * px, (north - lat) * px
            for (u, v), color, calm, width, factor in (
                    (ref, REFERENCE, ref_calm, 3, 1.0), (model, MODEL, model_calm, 2, scale)):
                speed = math.hypot(u[i, j], v[i, j])
                if math.isfinite(speed) and speed >= calm:
                    _arrow(crop_draw, x, y, u[i, j], v[i, j], 14 + 26 * min(1, speed * factor / vmax), color, width)
    canvas.paste(crop, (8, top))
    draw = ImageDraw.Draw(canvas)
    draw.text((8, 8), title, fill=(24, 26, 34), font=_load_font(15))
    return canvas


def render(grid, states, ref, scales, out, cfg):
    out.mkdir(parents=True, exist_ok=True)
    area = np.cos(np.radians(grid.lat_centers))[:, None] * np.ones_like(grid.land_frac)
    high = grid.land_elev_m * grid.land_frac > 1500
    # ERA5 fills 850 hPa below ground there, so it is not drawn or scored.
    ref = {day: {k: np.where(high, np.nan, v) if k.endswith("850") else v for k, v in f.items()}
           for day, f in ref.items()}
    written = []

    def save(panels, name, title, note):
        path = Path(out) / name
        _compose_grid(panels, 2, title, note, path)
        written.append(str(path))

    for n, (height, (code, label, vmax)) in enumerate(LAYERS.items(), 1):
        panels = []
        ref_calm = 2.0 if height == "upper" else 1.0
        for day, season in NAMES.items():
            layer, k = getattr(states[day], height), scales[height]
            mu, mv = layer.u * k, layer.v * k
            if height == "lower":
                mu, mv = np.where(high, np.nan, mu), np.where(high, np.nan, mv)
            for who, u, v, calm in (
                    ("Model", mu, mv, cfg.calm_threshold * k),
                    ("ERA5", ref[day]["u" + code], ref[day]["v" + code], ref_calm)):
                panels.append(_render_panel(
                    np.hypot(u, v), grid.land_frac, 0, vmax, CMAP_SPEED,
                    f"{who} | {height if who == 'Model' else label} | {season}", "m/s", u=u, v=v,
                    calm_threshold=calm, arrow_ref_speed=vmax * .7, arrow_color=(250, 250, 252)))
        note = f"Model speed multiplied by {scales[height]:.2f} m/s per relative unit. Direction is unscaled."
        if height == "lower":
            note += " Gray marks high ground excluded from scoring."
        save(panels, f"0{n}_{height}_model_vs_era5.png", f"Stage 1C | {height} wind | model left, ERA5 {label} right",
             note)
    panels = []
    for day, season in NAMES.items():
        for who, p in (("Model", states[day].p_sfc_rel_hpa), ("ERA5", ref[day]["msl"])):
            anomaly = p - np.average(p[~high], weights=area[~high])
            panels.append(_render_panel(np.where(high, np.nan, anomaly), grid.land_frac, -25, 25,
                                        CMAP_DIVERGING_PRES, f"{who} | sea-level pressure | {season}",
                                        "hPa from global mean (model relative)"))
    save(panels, "04_pressure_model_vs_era5.png", "Stage 1C | pressure pattern | model left, ERA5 right",
         "Gray marks high ground excluded from scoring.")
    for n, name, box in ((5, "east_asia", (100, 165, 10, 58)), (6, "south_asia", (45, 110, -5, 35))):
        panels = []
        for height, (code, label, vmax) in LAYERS.items():
            for day in (20, 50):
                layer = getattr(states[day], height)
                panels.append(_region(grid, (layer.u, layer.v), (ref[day]["u" + code], ref[day]["v" + code]), box,
                                      f"{height} / {label} | {NAMES[day]}", vmax, 2.0 if height == "upper" else 1.0,
                                      cfg.calm_threshold, scales[height],
                                      mask_high=high if height == "lower" else None))
        save(panels, f"0{n}_{name}.png", f"Stage 1C | {name.replace('_', ' ').title()} | summer left, winter right",
             "Orange = model. Blue = ERA5. Arrows point where the wind is going. No arrow means calm, or 850 hPa below high ground.")
    return written
