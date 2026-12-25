# SPDX-License-Identifier: GPL-3.0-or-later
"""Pure NumPy + Pillow equirectangular map renderer for offline atmosphere checks.

Orientation check:
- Grid row 0 is -88.75° (South); row 71 is +88.75° (North).
- Images flip vertically so top pixel row is North (+90°), bottom is South (-90°).
- Arrows point TOWARD destination: screen dx = +u * s, screen dy = -v * s.
"""

from __future__ import annotations

import math
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from .contract import angular_diff_deg
from .model import AtmosphereDateField, PreparedGrid


def _load_font(size: int) -> ImageFont.FreeTypeFont | ImageFont.ImageFont:
    candidates = [
        "/System/Library/Fonts/Supplemental/Arial.ttf",
        "/System/Library/Fonts/Helvetica.ttc",
        "/System/Library/Fonts/SFNS.ttf",
        "/usr/share/fonts/truetype/dejavu/DejaVuSans.ttf",
    ]
    for path in candidates:
        if Path(path).exists():
            try:
                return ImageFont.truetype(path, size=size)
            except OSError:
                pass
    return ImageFont.load_default()


def _interp_colormap(values: np.ndarray, stops: list[tuple[float, tuple[int, int, int]]]) -> np.ndarray:
    """Linearly interpolate normalized [0, 1] values across RGB stops."""
    x = np.clip(values, 0.0, 1.0)
    xs = np.array([s[0] for s in stops], dtype=np.float64)
    rs = np.array([s[1][0] for s in stops], dtype=np.float64)
    gs = np.array([s[1][1] for s in stops], dtype=np.float64)
    bs = np.array([s[1][2] for s in stops], dtype=np.float64)
    r = np.interp(x, xs, rs)
    g = np.interp(x, xs, gs)
    b = np.interp(x, xs, bs)
    return np.stack([r, g, b], axis=-1).astype(np.uint8)


CMAP_DIVERGING_TEMP = [
    (0.00, (32, 58, 140)),
    (0.25, (65, 138, 210)),
    (0.48, (232, 240, 248)),
    (0.52, (248, 238, 224)),
    (0.75, (232, 128, 68)),
    (1.00, (158, 22, 34)),
]

CMAP_DIVERGING_PRES = [
    (0.00, (54, 42, 134)),
    (0.25, (68, 125, 200)),
    (0.50, (242, 244, 246)),
    (0.75, (235, 146, 62)),
    (1.00, (166, 32, 42)),
]

CMAP_SPEED = [
    (0.00, (24, 30, 62)),
    (0.22, (42, 98, 152)),
    (0.45, (52, 170, 142)),
    (0.70, (196, 214, 72)),
    (0.88, (246, 136, 42)),
    (1.00, (196, 32, 48)),
]

CMAP_ANGLE = [
    (0.00, (26, 28, 46)),
    (0.25, (72, 62, 142)),
    (0.50, (176, 66, 118)),
    (0.75, (238, 138, 56)),
    (1.00, (250, 234, 148)),
]

CMAP_BELT = [
    (0.00, (68, 92, 178)),
    (0.25, (124, 186, 212)),
    (0.50, (240, 240, 228)),
    (0.75, (226, 166, 112)),
    (1.00, (178, 66, 58)),
]


def _terrain_rgb(elev_m: np.ndarray, land_frac: np.ndarray) -> np.ndarray:
    """Color bathymetry in blues and land elevation in greens/tans/browns/white."""
    is_land = land_frac >= 0.5
    sea_t = np.clip((elev_m + 600.0) / 600.0, 0.0, 1.0)
    sea_rgb = _interp_colormap(
        sea_t,
        [(0.0, (16, 46, 98)), (0.5, (32, 86, 148)), (1.0, (86, 152, 198))],
    )
    land_t = np.clip(elev_m / 4500.0, 0.0, 1.0)
    land_rgb = _interp_colormap(
        land_t,
        [
            (0.00, (78, 142, 74)),
            (0.18, (148, 182, 92)),
            (0.42, (206, 182, 112)),
            (0.68, (158, 112, 74)),
            (0.88, (206, 200, 196)),
            (1.00, (246, 246, 248)),
        ],
    )
    return np.where(is_land[..., None], land_rgb, sea_rgb)


def _coastline_mask(land_frac: np.ndarray, width: int, height: int) -> np.ndarray:
    """Upsample land mask and return a 1-px crisp coastline edge mask (North-up)."""
    mask_south_up = (land_frac >= 0.5).astype(np.uint8) * 255
    mask_north_up = mask_south_up[::-1, :]
    img = Image.fromarray(mask_north_up, mode="L").resize((width, height), resample=Image.Resampling.NEAREST)
    m = np.asarray(img) > 127
    # Edge where horizontal (periodic) or vertical neighbor differs
    diff_x = m != np.roll(m, -1, axis=1)
    diff_y = np.zeros_like(m)
    diff_y[:-1, :] = m[:-1, :] != m[1:, :]
    return diff_x | diff_y


def _render_panel(
    data_south_up: np.ndarray,
    land_frac: np.ndarray,
    vmin: float,
    vmax: float,
    cmap: list[tuple[float, tuple[int, int, int]]] | None,
    title: str,
    units: str,
    panel_w: int = 560,
    panel_h: int = 280,
    rgb_override: np.ndarray | None = None,
    u: np.ndarray | None = None,
    v: np.ndarray | None = None,
    calm_threshold: float = 0.08,
    arrow_step_lon: int = 4,
    arrow_step_lat: int = 3,
    arrow_ref_speed: float = 1.5,
    arrow_color: tuple[int, int, int] = (18, 22, 28),
    coast_color: tuple[int, int, int] = (24, 24, 28),
    normalize_arrows: bool = False,
    arrow_max_len: float = 16.0,
) -> Image.Image:
    """Render a single labelled equirectangular panel with coastline, grid and optional arrows."""
    pad_top = 26
    pad_left = 34
    pad_right = 14
    pad_bottom = 36
    total_w = pad_left + panel_w + pad_right
    total_h = pad_top + panel_h + pad_bottom

    canvas = Image.new("RGB", (total_w, total_h), (248, 248, 250))
    draw = ImageDraw.Draw(canvas)
    font_title = _load_font(13)
    font_small = _load_font(10)

    # Flip vertically so North is UP (top row = +88.75°)
    if rgb_override is not None:
        rgb_north_up = rgb_override[::-1, :, :]
    else:
        norm = (data_south_up - vmin) / max(vmax - vmin, 1e-9)
        rgb = _interp_colormap(np.nan_to_num(norm), cmap or CMAP_SPEED)
        rgb[~np.isfinite(data_south_up)] = (180, 180, 180)
        rgb_north_up = rgb[::-1, :, :]

    # Keep the calm mask categorical at its edges.
    resample = Image.Resampling.NEAREST if np.isnan(data_south_up).any() else Image.Resampling.BILINEAR
    map_img = Image.fromarray(rgb_north_up, mode="RGB").resize((panel_w, panel_h), resample=resample)
    map_arr = np.asarray(map_img).copy()

    # Coastlines
    coast = _coastline_mask(land_frac, panel_w, panel_h)
    map_arr[coast] = coast_color
    canvas.paste(Image.fromarray(map_arr, mode="RGB"), (pad_left, pad_top))

    # Graticule lines
    for lat in (-60, -30, 0, 30, 60):
        y = pad_top + int(round((90.0 - lat) / 180.0 * (panel_h - 1)))
        col = (60, 60, 70) if lat == 0 else (150, 155, 165)
        draw.line([(pad_left, y), (pad_left + panel_w - 1, y)], fill=col, width=1)
        draw.text((4, y - 6), f"{lat:+d}°" if lat != 0 else "0°", fill=(55, 58, 66), font=font_small)

    for lon in (-120, -60, 0, 60, 120):
        x = pad_left + int(round((lon + 180.0) / 360.0 * (panel_w - 1)))
        col = (150, 155, 165)
        draw.line([(x, pad_top), (x, pad_top + panel_h - 1)], fill=col, width=1)

    draw.rectangle([pad_left, pad_top, pad_left + panel_w - 1, pad_top + panel_h - 1], outline=(55, 58, 66), width=1)

    # Wind arrows (pointing TOWARD destination: +u east/right, +v north/up -> screen -y)
    if u is not None and v is not None:
        n_lat, n_lon = u.shape
        for i in range(arrow_step_lat // 2, n_lat, arrow_step_lat):
            lat_deg = -90.0 + (i + 0.5) * (180.0 / n_lat)
            y0 = pad_top + (90.0 - lat_deg) / 180.0 * panel_h
            for j in range(arrow_step_lon // 2, n_lon, arrow_step_lon):
                uu = float(u[i, j])
                vv = float(v[i, j])
                spd = math.hypot(uu, vv)
                if not math.isfinite(data_south_up[i, j]) or not math.isfinite(spd) or spd < calm_threshold:
                    continue
                lon_deg = -180.0 + (j + 0.5) * (360.0 / n_lon)
                x0 = pad_left + (lon_deg + 180.0) / 360.0 * panel_w
                if normalize_arrows:
                    length = arrow_max_len * 0.72
                else:
                    length = max(5.0, min(arrow_max_len, arrow_max_len * (spd / max(arrow_ref_speed, 1e-6))))
                ux, uy = uu / spd, -vv / spd  # screen +x east, -y north
                x1 = x0 + ux * length
                y1 = y0 + uy * length
                draw.line([(x0, y0), (x1, y1)], fill=arrow_color, width=1)
                # Arrowhead
                ah = 3.2
                px, py = -uy, ux
                draw.polygon(
                    [
                        (x1 + ux * 1.4, y1 + uy * 1.4),
                        (x1 - ux * ah + px * (ah * 0.62), y1 - uy * ah + py * (ah * 0.62)),
                        (x1 - ux * ah - px * (ah * 0.62), y1 - uy * ah - py * (ah * 0.62)),
                    ],
                    fill=arrow_color,
                )

    # Title
    draw.text((pad_left, 6), title, fill=(24, 26, 34), font=font_title)

    # Colorbar
    cb_w = 220
    cb_h = 8
    cb_x = pad_left
    cb_y = pad_top + panel_h + 8
    if cmap is not None:
        grad = np.linspace(0.0, 1.0, cb_w)[None, :]
        cb_rgb = _interp_colormap(grad, cmap)
        cb_img = Image.fromarray(np.repeat(cb_rgb, cb_h, axis=0), mode="RGB")
        canvas.paste(cb_img, (cb_x, cb_y))
        draw.rectangle([cb_x, cb_y, cb_x + cb_w - 1, cb_y + cb_h - 1], outline=(70, 74, 82), width=1)
        mid = 0.5 * (vmin + vmax)
        draw.text((cb_x, cb_y + 10), f"{vmin:.1f}", fill=(45, 48, 56), font=font_small)
        draw.text((cb_x + cb_w // 2 - 14, cb_y + 10), f"{mid:.1f}", fill=(45, 48, 56), font=font_small)
        draw.text((cb_x + cb_w - 28, cb_y + 10), f"{vmax:.1f}", fill=(45, 48, 56), font=font_small)
        draw.text((cb_x + cb_w + 8, cb_y - 1), units, fill=(45, 48, 56), font=font_small)
    else:
        draw.text((cb_x, cb_y + 2), units, fill=(45, 48, 56), font=font_small)

    # Longitude edge labels on the right half
    for lon in (-180, -90, 0, 90, 180):
        lx = pad_left + int(round((lon + 180.0) / 360.0 * (panel_w - 1)))
        if lx > cb_x + cb_w + 75:
            draw.text((lx - 12, cb_y + 10), f"{lon:+d}°" if lon != 0 else "0°", fill=(65, 68, 76), font=font_small)

    return canvas


def _compose_grid(
    panels: list[Image.Image],
    cols: int,
    header_title: str,
    header_subtitle: str,
    out_path: Path,
) -> None:
    pw, ph = panels[0].size
    rows = math.ceil(len(panels) / cols)
    hdr_h = 54
    w = cols * pw
    h = hdr_h + rows * ph
    sheet = Image.new("RGB", (w, h), (242, 243, 246))
    draw = ImageDraw.Draw(sheet)
    draw.text((18, 10), header_title, fill=(18, 22, 30), font=_load_font(18))
    draw.text((18, 33), header_subtitle, fill=(76, 82, 92), font=_load_font(12))
    for idx, img in enumerate(panels):
        r, c = divmod(idx, cols)
        sheet.paste(img, (c * pw, hdr_h + r * ph))
    out_path.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out_path, format="PNG")


def render_all_1a_maps(
    grid: PreparedGrid,
    states: list[AtmosphereDateField],
    prev_u: np.ndarray,
    prev_v: np.ndarray,
    out_dir: Path,
) -> list[str]:
    """Render all 8 matched Stage 1A verification maps and return output paths."""
    out_dir.mkdir(parents=True, exist_ok=True)
    world_id = grid.metadata["world_id"]
    rev = grid.config.revision
    written: list[str] = []

    # 1. Terrain mask & elevation
    terr_rgb = _terrain_rgb(grid.elev_mean_m, grid.land_frac)
    p1a = _render_panel(
        grid.elev_mean_m,
        grid.land_frac,
        -600.0,
        4500.0,
        None,
        "Mean elevation (m) & coastline mask",
        "Blue water · Green to white land (0–4500+ m)",
        panel_w=640,
        panel_h=320,
        rgb_override=terr_rgb,
    )
    p1b = _render_panel(
        grid.elev_std_m,
        grid.land_frac,
        0.0,
        900.0,
        CMAP_ANGLE,
        "Within-cell elevation std dev (m) · sub-grid roughness",
        "m (used in surface drag)",
        panel_w=640,
        panel_h=320,
    )
    f1 = out_dir / "01_terrain_mask_elevation.png"
    _compose_grid(
        [p1a, p1b],
        cols=2,
        header_title=f"Stage 1A · {world_id} · Terrain & Roughness ({rev})",
        header_subtitle=f"Grid {grid.config.grid_deg:.1f}° ({grid.metadata['n_lat']}×{grid.metadata['n_lon']}) · North up · ±180° seam wraps periodically",
        out_path=f1,
    )
    written.append(str(f1))

    # 2. Prevailing belts (Planetsmith WindModel reference)
    p2a = _render_panel(
        grid.belt_lat_grid,
        grid.land_frac,
        -90.0,
        90.0,
        CMAP_BELT,
        "Planetsmith bent belt latitude (deg)",
        "deg (+N / -S)",
        panel_w=640,
        panel_h=320,
    )
    spd_prev = np.hypot(prev_u, prev_v)
    p2b = _render_panel(
        spd_prev,
        grid.land_frac,
        0.0,
        1.2,
        CMAP_SPEED,
        "Planetsmith WindModel.PrevailingWind (arrows = toward)",
        "unit vector (no speed magnitude in WindModel)",
        panel_w=640,
        panel_h=320,
        u=prev_u,
        v=prev_v,
        calm_threshold=0.1,
        normalize_arrows=True,
        arrow_color=(255, 255, 255),
    )
    f2 = out_dir / "02_prevailing_belts.png"
    _compose_grid(
        [p2a, p2b],
        cols=2,
        header_title=f"Stage 1A · {world_id} · Planetsmith Prevailing Belts ({rev})",
        header_subtitle="Exact StormTrack (#N/#S) belt latitude and WindModel.PrevailingWind reference (arrows point TOWARD destination)",
        out_path=f2,
    )
    written.append(str(f2))

    # 3. Seasonal sea-level temperature (4 dates, T_sl and zonal anomaly)
    t_panels = []
    for st in states:
        t_panels.append(
            _render_panel(
                st.t_sl_c,
                grid.land_frac,
                -55.0,
                40.0,
                CMAP_DIVERGING_TEMP,
                f"T_sl · {st.season_label}",
                "°C (sea-level)",
            )
        )
    f3 = out_dir / "03_temperature_seasonal_4dates.png"
    _compose_grid(
        t_panels,
        cols=2,
        header_title=f"Stage 1A · {world_id} · Seasonal Sea-Level Temperature ({rev})",
        header_subtitle="Lapse-adjusted T_sl with tanh(lat/10°) equatorial blend · Land lag 1.5 d, Ocean lag 7.0 d",
        out_path=f3,
    )
    written.append(str(f3))

    # 4. Surface pressure (4 dates)
    p_abs_max = float(max(14.0, np.max([np.max(np.abs(st.p_sfc_rel_hpa)) for st in states])))
    p_lim = round(p_abs_max, 0)
    p_panels = [
        _render_panel(
            st.p_sfc_rel_hpa,
            grid.land_frac,
            -p_lim,
            p_lim,
            CMAP_DIVERGING_PRES,
            f"P_sfc · {st.season_label} (shift {st.belt_shift_deg:+.1f}°)",
            "rel_hPa (anomaly)",
        )
        for st in states
    ]
    f4 = out_dir / "04_pressure_seasonal_4dates.png"
    _compose_grid(
        p_panels,
        cols=2,
        header_title=f"Stage 1A · {world_id} · Surface Relative Pressure ({rev})",
        header_subtitle="Single-source planetary belt pressure + land/sea thermal anomaly (warm = low, cold = high)",
        out_path=f4,
    )
    written.append(str(f4))

    # 5–7. Surface, Lower, Upper winds (4 dates each)
    layer_specs = [
        ("surface", "05_wind_surface_4dates.png", "Surface Wind", 2.0),
        ("lower", "06_wind_lower_4dates.png", "Lower-Atmosphere Wind", 2.6),
        ("upper", "07_wind_upper_4dates.png", "Upper-Atmosphere Wind", 4.5),
    ]
    for attr, fname, label, ref_spd in layer_specs:
        max_sp = float(max(ref_spd * 0.8, np.percentile([getattr(st, attr).speed for st in states], 99.5)))
        vmax = math.ceil(max_sp * 2.0) / 2.0
        panels = []
        for st in states:
            lyr = getattr(st, attr)
            panels.append(
                _render_panel(
                    lyr.speed,
                    grid.land_frac,
                    0.0,
                    vmax,
                    CMAP_SPEED,
                    f"{label} · {st.season_label}",
                    "rel_wind (arrows = toward)",
                    u=lyr.u,
                    v=lyr.v,
                    calm_threshold=grid.config.calm_threshold,
                    arrow_ref_speed=vmax * 0.72,
                    arrow_color=(250, 250, 252),
                )
            )
        fp = out_dir / fname
        _compose_grid(
            panels,
            cols=2,
            header_title=f"Stage 1A · {world_id} · {label} ({rev})",
            header_subtitle="Speed shading + destination arrows (calm < 0.08 rel_wind omitted) · Tables report FROM-bearing clockwise from N",
            out_path=fp,
        )
        written.append(str(fp))

    # 8. Heights vs shared-flow control (Day 20 & Day 50)
    by_day = {int(round(st.day_of_year)): st for st in states}
    comp_panels = []
    for day in (20, 50):
        st = by_day[day]
        turn_sl = angular_diff_deg(st.surface.source_bearing_deg, st.lower.source_bearing_deg)
        turn_lu = angular_diff_deg(st.lower.source_bearing_deg, st.upper.source_bearing_deg)
        comp_panels.append(
            _render_panel(
                turn_sl,
                grid.land_frac,
                0.0,
                45.0,
                CMAP_ANGLE,
                f"Day {day} · |dir(Surface) - dir(Lower)| (Ekman + terrain drag)",
                "deg (0° on shared-flow control)",
                u=st.surface.u,
                v=st.surface.v,
                calm_threshold=grid.config.calm_threshold,
                arrow_ref_speed=1.4,
                arrow_color=(250, 250, 252),
            )
        )
        comp_panels.append(
            _render_panel(
                turn_lu,
                grid.land_frac,
                0.0,
                120.0,
                CMAP_ANGLE,
                f"Day {day} · |dir(Lower) - dir(Upper)| (thermal wind shear)",
                "deg (0° on shared-flow control)",
                u=st.upper.u,
                v=st.upper.v,
                calm_threshold=grid.config.calm_threshold,
                arrow_ref_speed=3.0,
                arrow_color=(250, 250, 252),
            )
        )
    f8 = out_dir / "08_heights_vs_control_day20_day50.png"
    _compose_grid(
        comp_panels,
        cols=2,
        header_title=f"Stage 1A · {world_id} · Three Heights vs Shared-Flow Control ({rev})",
        header_subtitle="Gray marks calm air in either layer. Shared flow turns 0° wherever both directions are defined.",
        out_path=f8,
    )
    written.append(str(f8))
    return written
