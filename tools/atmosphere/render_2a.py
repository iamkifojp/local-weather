# SPDX-License-Identifier: GPL-3.0-or-later
"""PIL-only visualization for Stage 2A (NO rain, NO clouds — pressure, wind, fronts only)."""
from __future__ import annotations

import math
from pathlib import Path
from typing import Any

import numpy as np
from PIL import Image, ImageDraw, ImageFont

from .model import PreparedGrid
from .systems_2a import (
    CF_LENGTH_FRAC,
    CF_RAY_ANGLE_DEG,
    CrossingRecord,
    MovingSystem,
    WF_LENGTH_FRAC,
    WF_RAY_ANGLE_DEG,
    _rotate_in_plane,
    _xyz_to_lonlat,
)


def _font(size: int = 12):
    for p in (
        "/System/Library/Fonts/Menlo.ttc",
        "/System/Library/Fonts/Helvetica.ttc",
        "/usr/share/fonts/truetype/dejavu/DejaVuSansMono.ttf",
    ):
        if Path(p).exists():
            try:
                return ImageFont.truetype(p, size)
            except Exception:
                pass
    return ImageFont.load_default()


def _draw_arrow(draw: ImageDraw.ImageDraw, cx: float, cy: float, u: float, v: float, length: float, color: tuple[int, int, int], width: int = 2) -> None:
    sp = math.hypot(u, v)
    if sp < 1e-6:
        return
    dx = (u / sp) * length
    dy = -(v / sp) * length  # screen y points down
    x0, y0 = cx - 0.4 * dx, cy - 0.4 * dy
    x1, y1 = cx + 0.6 * dx, cy + 0.6 * dy
    draw.line((x0, y0, x1, y1), fill=color, width=width)
    ang = math.atan2(y1 - y0, x1 - x0)
    hs = max(3.5, length * 0.35)
    for da in (2.5, -2.5):
        hx = x1 + hs * math.cos(ang + da)
        hy = y1 + hs * math.sin(ang + da)
        draw.line((x1, y1, hx, hy), fill=color, width=width)


def render_site_strip(
    site: dict[str, Any],
    series: list[dict[str, Any]],
    crossings: list[CrossingRecord],
    window_label: str,
    out_path: Path,
    transport_name: str,
) -> None:
    """Render a 10-day (240-h) hourly pressure, wind, lift, and front strip (PIL only)."""
    W, H = 1420, 780
    img = Image.new("RGB", (W, H), (248, 249, 252))
    draw = ImageDraw.Draw(img)
    f_title = _font(17)
    f_sub = _font(12)
    f_sm = _font(11)

    ml, mr = 104, 36
    pw = W - ml - mr
    h0 = series[0]["abs_hour"]
    h1 = series[-1]["abs_hour"]
    span = max(1.0, h1 - h0)
    x_of = lambda h: ml + ((h - h0) / span) * pw

    def _rtext(text: str, y: float, fill: tuple[int, int, int]) -> None:
        tw = draw.textlength(text, font=f_sm)
        draw.text((ml - 6 - tw, y), text, fill=fill, font=f_sm)

    # Header
    title = f"2A | {site['world_id']} | {site['category']} (tile {site['tile_id']}) | {site['lat_deg']:.2f}°, {site['lon_deg']:.2f}° | {window_label}"
    sub = f"Transport: {transport_name} | Biome: {site['biome']} | Elev: {site['elevation_m']:.0f} m | Wind arrows point WITH flow (table bearings are FROM). NO rain/clouds in 2A."
    draw.text((ml, 14), title, fill=(22, 26, 34), font=f_title)
    draw.text((ml, 38), sub, fill=(85, 95, 110), font=f_sm)

    # Panel geometry
    panels = [
        (68, 128),   # active system / crossing bar
        (148, 326),  # surface pressure (total vs bg) + tendency
        (356, 560),  # 3-height wind speeds + sfc/850 arrows
        (590, 728),  # frontal lift & air contrast anomaly
    ]

    # Alternating day background stripes across all panels
    d_start = int(math.floor(h0 / 24.0))
    d_end = int(math.ceil((h1 + 1.0) / 24.0))
    for d in range(d_start, d_end):
        xs0 = max(ml, x_of(d * 24.0))
        xs1 = min(ml + pw, x_of((d + 1) * 24.0))
        if xs1 <= xs0:
            continue
        if d % 2 == 1:
            for y0, y1 in panels:
                draw.rectangle((xs0, y0, xs1, y1), fill=(238, 241, 246))
        for y0, y1 in panels:
            draw.line((xs0, y0, xs0, y1), fill=(215, 220, 228), width=1)
        draw.text((xs0 + 4, 736), f"Day {d % 60}", fill=(70, 78, 92), font=f_sm)

    for y0, y1 in panels:
        draw.rectangle((ml, y0, ml + pw, y1), outline=(120, 130, 145), width=1)

    hours = np.array([r["abs_hour"] for r in series], dtype=np.float64)

    # ---- Band 0: Active systems & crossings ----
    y0, y1 = panels[0]
    draw.text((8, y0 + 20), "Systems\n& Fronts", fill=(35, 42, 54), font=f_sm)
    shown_cr = [cr for cr in crossings if cr.clearing_hour >= h0 and cr.approach_hour <= h1]
    for lane, cr in enumerate(shown_cr[:4]):
        bx0 = max(ml + 1, x_of(cr.approach_hour))
        bx1 = min(ml + pw - 1, x_of(cr.clearing_hour))
        if bx1 <= bx0:
            continue
        by0 = y0 + 6 + (lane % 2) * 24
        by1 = by0 + 18
        col = (52, 118, 200) if cr.system_kind == "low" else (212, 142, 34)
        draw.rectangle((bx0, by0, bx1, by1), fill=col, outline=(25, 45, 75))
        if cr.warm_front_hour is not None and ml <= x_of(cr.warm_front_hour) <= ml + pw:
            cx_w = x_of(cr.warm_front_hour)
            draw.line((cx_w, by0 - 2, cx_w, by1 + 2), fill=(210, 48, 48), width=3)
        if cr.cold_front_hour is not None and ml <= x_of(cr.cold_front_hour) <= ml + pw:
            cx_c = x_of(cr.cold_front_hour)
            draw.line((cx_c, by0 - 2, cx_c, by1 + 2), fill=(18, 175, 205), width=3)
        if cr.warm_front_hour is None and cr.cold_front_hour is None and ml <= x_of(cr.crossing_hour) <= ml + pw:
            cx = x_of(cr.crossing_hour)
            draw.line((cx, by0 - 2, cx, by1 + 2), fill=(255, 255, 255), width=3)
        if cr.warm_front_hour is not None and cr.cold_front_hour is not None:
            ftype = " (WF+CF)"
        elif cr.front_kind:
            ftype = f" ({cr.front_kind[0].upper()}F)"
        else:
            ftype = ""
        tag = f"{cr.system_id}{ftype}"
        tw = draw.textlength(tag, font=f_sm)
        if (bx1 - bx0) >= tw + 8:
            draw.text((bx0 + 4, by0 + 2), tag, fill=(255, 255, 255), font=f_sm)
        elif bx1 + 6 + tw <= ml + pw:
            draw.text((bx1 + 5, by0 + 2), tag, fill=(25, 42, 72), font=f_sm)
        else:
            draw.text((max(ml + 2, bx0 - 5 - tw), by0 + 2), tag, fill=(25, 42, 72), font=f_sm)
    if not shown_cr:
        draw.text((ml + 14, y0 + 22), "No crossings in window (quiet baseline)", fill=(110, 118, 130), font=f_sub)

    # ---- Panel 1: Pressure (rel_hPa) & tendency ----
    y0, y1 = panels[1]
    p_tot = np.array([r["total_p_sfc"] for r in series], dtype=np.float64)
    p_bg = np.array([r["bg_p_sfc"] for r in series], dtype=np.float64)
    tend = np.array([r["pressure_tendency_hpa_h"] for r in series], dtype=np.float64)
    pmin = float(min(p_tot.min(), p_bg.min())) - 1.5
    pmax = float(max(p_tot.max(), p_bg.max())) + 1.5
    if pmax - pmin < 4.0:
        pmid = 0.5 * (pmin + pmax)
        pmin, pmax = pmid - 2.0, pmid + 2.0
    yp = lambda v: y1 - 8 - (v - pmin) / (pmax - pmin) * (y1 - y0 - 20)

    draw.text((8, y0 + 14), "Surface\nPressure\n(rel hPa)", fill=(35, 42, 54), font=f_sm)
    _rtext(f"{pmax:.1f}", y0 + 4, (85, 95, 110))
    _rtext(f"{pmin:.1f}", y1 - 16, (85, 95, 110))

    # Tendency bars near bottom baseline
    tbase = y1 - 24
    tmax = max(0.5, float(np.max(np.abs(tend))))
    for i in range(0, len(series), 2):
        xv = x_of(hours[i])
        tv = tend[i]
        bh = (tv / tmax) * 18.0
        col = (195, 85, 85) if tv < 0 else (72, 145, 105)
        draw.line((xv, tbase, xv, tbase - bh), fill=col, width=2)

    pts_bg = [(x_of(hours[i]), yp(p_bg[i])) for i in range(len(series))]
    pts_tot = [(x_of(hours[i]), yp(p_tot[i])) for i in range(len(series))]
    for i in range(0, len(pts_bg) - 1, 2):
        draw.line((pts_bg[i], pts_bg[i + 1]), fill=(120, 128, 140), width=2)
    draw.line(pts_tot, fill=(28, 78, 178), width=3)
    draw.text((ml + pw - 290, y0 + 6), "— Total P_sfc   -- Bg P_sfc   | dP/dt", fill=(55, 65, 80), font=f_sm)

    # ---- Panel 2: Wind speeds (m/s) + direction arrows ----
    y0, y1 = panels[2]
    ws = np.array([r["total_sfc_ms"] for r in series], dtype=np.float64)
    wl = np.array([r["total_low_ms"] for r in series], dtype=np.float64)
    wu = np.array([r["total_upp_ms"] for r in series], dtype=np.float64)
    wmax = max(12.0, float(np.percentile(np.concatenate([ws, wl]), 99)) * 1.45, float(wu.max()) * 0.45)
    # Keep surface & 850 clearly readable; plot 250 hPa scaled /3 with note
    yw = lambda v: y1 - 44 - (min(wmax, v) / wmax) * (y1 - y0 - 58)
    draw.text((8, y0 + 18), "Wind Speed\n(m/s)\n& Dir", fill=(35, 42, 54), font=f_sm)
    _rtext(f"{wmax:.0f}", y0 + 4, (85, 95, 110))
    _rtext("0", y1 - 54, (85, 95, 110))

    draw.line([(x_of(hours[i]), yw(wu[i] / 3.0)) for i in range(len(series))], fill=(142, 82, 185), width=2)
    draw.line([(x_of(hours[i]), yw(wl[i])) for i in range(len(series))], fill=(30, 145, 130), width=2)
    draw.line([(x_of(hours[i]), yw(ws[i])) for i in range(len(series))], fill=(28, 65, 128), width=3)
    draw.text((ml + pw - 370, y0 + 6), "— Surface   — 850 hPa   — 250 hPa (÷3)", fill=(55, 65, 80), font=f_sm)

    # Arrows every 6 hours at bottom of panel 2
    _rtext("850", y1 - 37, (30, 145, 130))
    _rtext("Sfc", y1 - 19, (28, 65, 128))
    for i in range(0, len(series), 6):
        cx = x_of(hours[i])
        _draw_arrow(draw, cx, y1 - 30, series[i]["total_low_u"], series[i]["total_low_v"], 11.0, (30, 145, 130), width=2)
        _draw_arrow(draw, cx, y1 - 13, series[i]["total_sfc_u"], series[i]["total_sfc_v"], 11.0, (28, 65, 128), width=2)

    # ---- Panel 3: Frontal lift & air contrast ----
    y0, y1 = panels[3]
    lifts = np.array([r["lift"] for r in series], dtype=np.float64)
    contrast = np.array([r["air_contrast_c"] for r in series], dtype=np.float64)
    ym = 0.5 * (y0 + y1)
    yl = lambda v: y1 - 8 - np.clip(v, 0.0, 1.0) * (y1 - y0 - 20)
    yc = lambda v: ym - np.clip(v / 8.0, -1.0, 1.0) * (0.42 * (y1 - y0))
    draw.text((8, y0 + 18), "Front Lift\n(0–1) &\nContrast °C", fill=(35, 42, 54), font=f_sm)
    draw.line((ml, ym, ml + pw, ym), fill=(200, 206, 215), width=1)
    for i in range(len(series)):
        if lifts[i] > 0.02:
            xv = x_of(hours[i])
            col = (210, 68, 68) if series[i]["primary_front_kind"] == "warm" else (30, 155, 195) if series[i]["primary_front_kind"] == "cold" else (110, 135, 175)
            draw.line((xv, y1 - 8, xv, yl(lifts[i])), fill=col, width=3)
    draw.line([(x_of(hours[i]), yc(contrast[i])) for i in range(len(series))], fill=(180, 95, 22), width=2)
    draw.text((ml + pw - 335, y0 + 6), "Bars: Lift (R=warm, C=cold)  — Contrast (±8°C)", fill=(55, 65, 80), font=f_sm)

    # Vertical dashed lines for crossings across panels 1-3 (draw both WF and CF when both cross)
    for cr in shown_cr:
        marks: list[tuple[float, tuple[int, int, int]]] = []
        if cr.warm_front_hour is not None:
            marks.append((cr.warm_front_hour, (210, 48, 48)))
        if cr.cold_front_hour is not None:
            marks.append((cr.cold_front_hour, (18, 175, 205)))
        if not marks:
            marks.append((cr.crossing_hour, (95, 110, 135)))
        for mh, col in marks:
            cx = x_of(mh)
            if ml <= cx <= ml + pw:
                for py0, py1 in panels[1:]:
                    for yy in range(py0, py1, 8):
                        draw.line((cx, yy, cx, min(py1, yy + 4)), fill=col, width=1)

    draw.text((ml, 756), f"Hours [{h0:.0f}, {h1 + 1:.0f}) | Crossings in window: {len(shown_cr)}", fill=(85, 95, 110), font=f_sm)
    out_path.parent.mkdir(parents=True, exist_ok=True)
    img.save(out_path)


def render_paired_track(
    world_label: str,
    grid: PreparedGrid,
    coast: dict[str, Any],
    interior: dict[str, Any],
    sys: MovingSystem,
    cr_coast: CrossingRecord,
    cr_int: CrossingRecord,
    indep_coast_h: float,
    indep_int_h: float,
    out_path: Path,
    transport_name: str,
) -> None:
    """Render regional land/ocean map with shared system track, front lines, and site arrivals."""
    W, H = 1080, 650
    img = Image.new("RGB", (W, H), (244, 246, 250))
    draw = ImageDraw.Draw(img)
    f_title = _font(16)
    f_sm = _font(11)

    ml, mt, mr, mb = 58, 66, 28, 112
    pw, ph = W - ml - mr, H - mt - mb

    # Regional bounds around pair & track
    lats = [coast["lat_deg"], interior["lat_deg"]]
    lons = [coast["lon_deg"], interior["lon_deg"]]
    mid_lon = 0.5 * (lons[0] + lons[1])
    if abs(lons[0] - lons[1]) > 180.0:
        mid_lon = ((lons[0] % 360.0) + (lons[1] % 360.0)) * 0.5
        if mid_lon > 180.0:
            mid_lon -= 360.0
    lat_c = 0.5 * (lats[0] + lats[1])
    half_lat = 22.0
    half_lon = 36.0
    lat0, lat1 = max(-85.0, lat_c - half_lat), min(85.0, lat_c + half_lat)

    def _dx_lon(lo: float) -> float:
        return ((lo - mid_lon + 180.0) % 360.0) - 180.0

    def px(lo: float, la: float) -> tuple[float, float]:
        x = ml + ((_dx_lon(lo) + half_lon) / (2.0 * half_lon)) * pw
        y = mt + ((lat1 - la) / (lat1 - lat0)) * ph
        return x, y

    # Paint land/ocean background cells
    gdeg = grid.config.grid_deg
    for i, glat in enumerate(grid.lat_centers):
        if glat < lat0 - gdeg or glat > lat1 + gdeg:
            continue
        for j, glon in enumerate(grid.lon_centers):
            dx = _dx_lon(float(glon))
            if abs(dx) > half_lon + gdeg:
                continue
            lf = float(grid.land_frac[i, j])
            col = (
                int(196 * (1 - lf) + 195 * lf),
                int(218 * (1 - lf) + 210 * lf),
                int(238 * (1 - lf) + 168 * lf),
            )
            x0, y0 = px(float(glon) - 0.5 * gdeg, float(glat) + 0.5 * gdeg)
            x1, y1 = px(float(glon) + 0.5 * gdeg, float(glat) - 0.5 * gdeg)
            rx0, ry0 = max(ml, x0), max(mt, y0)
            rx1, ry1 = min(ml + pw, x1), min(mt + ph, y1)
            if rx1 > rx0 and ry1 > ry0:
                draw.rectangle((rx0, ry0, rx1, ry1), fill=col)

    draw.rectangle((ml, mt, ml + pw, mt + ph), outline=(85, 95, 110), width=2)

    # Track line (split on wrap)
    pts = [px(float(sys.lon_deg[k]), float(sys.lat_deg[k])) for k in range(sys.hours.shape[0])]
    for k in range(len(pts) - 1):
        if abs(pts[k + 1][0] - pts[k][0]) < 0.5 * pw:
            x0, y0 = pts[k]
            x1, y1 = pts[k + 1]
            if ml <= x0 <= ml + pw and ml <= x1 <= ml + pw and mt <= y0 <= mt + ph and mt <= y1 <= mt + ph:
                draw.line((x0, y0, x1, y1), fill=(35, 78, 165), width=3)

    # Draw front rays at both crossing hours
    def _draw_fronts_at(hour_f: float, fcolor_w, fcolor_c, tag: str) -> None:
        k = int(np.argmin(np.abs(sys.hours - hour_f)))
        cx, cy = px(float(sys.lon_deg[k]), float(sys.lat_deg[k]))
        if ml <= cx <= ml + pw and mt <= cy <= mt + ph:
            draw.ellipse((cx - 5, cy - 5, cx + 5, cy + 5), fill=(35, 78, 165), outline=(255, 255, 255))
            draw.text((cx + 7, cy - 12), f"{tag} h={hour_f:.1f}", fill=(20, 42, 95), font=f_sm)
        if sys.kind == "low":
            for ang, frac, col in (
                (WF_RAY_ANGLE_DEG, WF_LENGTH_FRAC, fcolor_w),
                (CF_RAY_ANGLE_DEG, CF_LENGTH_FRAC, fcolor_c),
            ):
                vec = _rotate_in_plane(sys.t_hat[k], sys.e_hat[k], ang)
                rad = math.radians(frac * sys.radius_deg)
                tip = math.cos(rad) * sys.xyz[k] + math.sin(rad) * vec
                t_lon, t_lat = _xyz_to_lonlat(tip)
                tx, ty = px(t_lon, t_lat)
                if abs(tx - cx) < 0.5 * pw:
                    draw.line((cx, cy, tx, ty), fill=col, width=3)

    _draw_fronts_at(cr_coast.crossing_hour, (215, 75, 75), (25, 165, 200), "C")
    _draw_fronts_at(cr_int.crossing_hour, (170, 35, 35), (10, 115, 150), "I")

    # Site markers
    for site, col, lbl in (
        (coast, (20, 130, 80), f"Coast ({coast['tile_id']})\nh={cr_coast.crossing_hour:.2f}"),
        (interior, (185, 90, 20), f"Interior ({interior['tile_id']})\nh={cr_int.crossing_hour:.2f}"),
    ):
        sx, sy = px(site["lon_deg"], site["lat_deg"])
        draw.ellipse((sx - 7, sy - 7, sx + 7, sy + 7), fill=col, outline=(255, 255, 255), width=2)
        draw.text((sx + 10, sy - 8), lbl, fill=(20, 25, 32), font=f_sm)

    # Titles & verification box
    draw.text((ml, 14), f"2A Paired Arrival | {world_label} | System {sys.system_id} ({sys.kind})", fill=(22, 26, 34), font=f_title)
    draw.text((ml, 38), f"Transport: {transport_name} | Coast→Interior sep={coast['pair_sep_deg']:.2f}°, align={coast['pair_align_deg']:.1f}° | Track moves along blue line", fill=(75, 85, 100), font=f_sm)

    def _fc_text(cr: CrossingRecord) -> str:
        parts = []
        if cr.warm_front_hour is not None:
            parts.append(f"WF={cr.warm_front_hour:.2f}h")
        if cr.cold_front_hour is not None:
            parts.append(f"CF={cr.cold_front_hour:.2f}h")
        return (" [" + ", ".join(parts) + "]") if parts else ""

    lag = cr_int.crossing_hour - cr_coast.crossing_hour
    ec = abs(cr_coast.crossing_hour - indep_coast_h)
    ei = abs(cr_int.crossing_hour - indep_int_h)
    line1 = f"Upstream coast ({coast['tile_id']}): crossing={cr_coast.crossing_hour:.2f} h (geom interp: {indep_coast_h:.2f} h, diff={ec:.3f} h){_fc_text(cr_coast)}"
    line2 = f"Downstream interior ({interior['tile_id']}): crossing={cr_int.crossing_hour:.2f} h (geom interp: {indep_int_h:.2f} h, diff={ei:.3f} h){_fc_text(cr_int)}"
    line3 = f"Arrival lag (interior − coast): {lag:+.2f} h (expected > 0) | Front rays (equatorward): red = warm front, cyan = cold front"
    draw.text((ml, H - mb + 12), line1, fill=(35, 42, 54), font=f_sm)
    draw.text((ml, H - mb + 32), line2, fill=(35, 42, 54), font=f_sm)
    draw.text((ml, H - mb + 52), line3, fill=(35, 42, 54), font=f_sm)
    draw.text((ml, H - mb + 76), f"View: lat [{lat0:.1f}°, {lat1:.1f}°], center lon {mid_lon:.1f}° ± {half_lon:.0f}°", fill=(95, 102, 118), font=f_sm)

    out_path.parent.mkdir(parents=True, exist_ok=True)
    img.save(out_path)
