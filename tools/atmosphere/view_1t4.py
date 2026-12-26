# SPDX-License-Identifier: GPL-3.0-or-later
"""Cross-section SVG and exact numeric CSV for Stage 1T-4. No fitting."""
from __future__ import annotations

import json

import numpy as np

from . import mountain_1t4 as m1t4, run_1t3 as one, terrain_1t3 as terrain, view_1t3 as v3
from .run_1m import _write_csv

OUT = one.OUT.parent / "1t4/views"
SECTIONS = v3.SECTIONS


def main():
    r1t4 = json.loads((one.OUT.parent / "1t4/results.json").read_text())
    s1 = json.loads((one.OUT / "results.json").read_text())["splits"]
    data = one.load()
    grid, broad, scale = data["grid"], data["broad"], data["scales"]["surface"]
    edge = data["groups"]["mountain edge"] & data["study"]
    geo, truth = data["geo"], data["truth"]

    opt_d = r1t4["best_diagnostic"]["option"]
    ho = m1t4.HighGroundOption(**{k: (np.inf if v is None else v) for k, v in opt_d.items()})
    bo_d = r1t4["blocking_picks"]["upstream_land"]
    bo = m1t4.BlockingOption(**bo_d)

    def make_w(st_map):
        return np.array([[broad.sample(c) * scale for c in (st_map[d].surface.u, st_map[d].surface.v)] for d in one.DAYS])

    hg_st = {d: m1t4.apply_high_ground(grid, data["o3"][d], ho) for d in one.DAYS}
    blk_st = {d: m1t4.apply_blocking(grid, hg_st[d], bo) for d in one.DAYS}
    hg_w = make_w(hg_st)
    blk_w = make_w(blk_st)

    def add_local(base_w, split):
        coef = np.array(list(s1[split]["coefficients"]["surface"].values()))
        return one.apply(data, base_w, terrain.LADDER["surface"], coef, data["aloft_model"])

    new_w = np.where(data["test"], add_local(blk_w, "registered"), add_local(blk_w, "reverse"))
    pts = terrain.unit(data["lat"], data["lon"])

    OUT.mkdir(parents=True, exist_ok=True)
    csv_rows = []
    parts, y0 = [], 40
    for title, (axis, value, a, b, k) in SECTIONS.items():
        xs = np.linspace(a, b, 33)
        lat_s, lon_s = (np.full(33, value), xs) if axis == "lat" else (xs, np.full(33, value))
        near = np.array([(pts @ v).argmax() for v in terrain.unit(lat_s, lon_s)])
        px = 170 + 24 * np.arange(33)
        z = geo["z"][near]
        ground = " ".join(f"{x},{y0 + 130 - h / 45:.1f}" for x, h in zip(px, z))
        parts.append(
            f'<text x="20" y="{y0}" class="t">{title}</text>'
            f'<polygon class="g" points="{px[0]},{y0+130} {ground} {px[-1]},{y0+130}"/>'
        )
        parts += [
            f'<circle class="{"e" if edge[i] else "m"}" cx="{x}" cy="{y0+130-geo["z"][i]/45:.1f}" r="4"/>'
            for x, i in zip(px, near)
            if edge[i] or data["groups"]["mountainous"][i]
        ]
        series = (
            ("ERA5", truth, "#1f5fa8"),
            ("O3 now", data["model"], "#c4551d"),
            (ho.name, hg_w, "#6a4c93"),
            ("1T-4+loc", new_w, "#1d7a55"),
        )
        for j, (name, w, c) in enumerate(series):
            y = y0 + 158 + 26 * j
            parts.append(f'<text x="20" y="{y+4}" fill="{c}">{name}</text>')
            for x, i in zip(px, near):
                u, v = w[k, :, i]
                s = float(np.hypot(u, v))
                if s < 0.3:
                    parts.append(f'<circle cx="{x}" cy="{y}" r="2" fill="{c}"/>')
                    continue
                n = min(4 + 4 * s, 22) / s / 2
                parts.append(
                    f'<line x1="{x-u*n:.1f}" y1="{y+v*n:.1f}" x2="{x+u*n:.1f}" y2="{y-v*n:.1f}" '
                    f'stroke="{c}" stroke-width="2" marker-end="url(#h{j})"/>'
                )
        for idx, (coord, i) in enumerate(zip(xs, near)):
            grp = "E" if edge[i] else ("M" if data["groups"]["mountainous"][i] else ("L" if data["world"].is_land[i] else "O"))
            row = dict(section=title, idx=idx, coord=float(coord), grp=grp, elev_m=float(geo["z"][i]))
            for lbl, w in (("era5", truth), ("o3", data["model"]), ("hg", hg_w), ("new", new_w)):
                u, v = float(w[k, 0, i]), float(w[k, 1, i])
                s = float(np.hypot(u, v))
                br = float((np.degrees(np.arctan2(-u, -v)) % 360)) if s >= 0.3 else None
                row[f"{lbl}_u"] = u
                row[f"{lbl}_v"] = v
                row[f"{lbl}_spd"] = s
                row[f"{lbl}_from"] = br
            csv_rows.append(row)
        parts.append(
            f'<text x="{px[0]}" y="{y0+262}" class="s">{abs(a)}°</text>'
            f'<text x="{px[-1]}" y="{y0+262}" class="s" text-anchor="end">{abs(b)}°</text>'
        )
        y0 += 305

    heads = "".join(
        f'<marker id="h{j}" viewBox="0 0 6 6" refX="5" refY="3" markerWidth="4" markerHeight="4" orient="auto">'
        f'<path d="M0,0L6,3L0,6z" fill="{c}"/></marker>'
        for j, c in enumerate(("#1f5fa8", "#c4551d", "#6a4c93", "#1d7a55"))
    )
    (OUT / "sections.svg").write_text(
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 980 {y0+20}" font-family="sans-serif" font-size="12">'
        f'<defs>{heads}</defs>'
        f'<style>.t{{font-weight:bold;font-size:15px}}.g{{fill:#cfc8ba}}.e{{fill:#c79a00}}.m{{fill:#6b5b4a}}.s{{fill:#666}}</style>'
        f'<rect width="980" height="{y0+20}" fill="white"/>'
        + "".join(parts)
        + f'<text x="20" y="{y0}" class="s">Arrows point where the wind goes, north up. Longer is stronger, dots are calm. Gold marks playable mountain edges, brown mountainous tiles.</text></svg>'
    )
    _write_csv(OUT / "sections_data.csv", csv_rows)
    print(f"wrote {OUT / 'sections.svg'} and {OUT / 'sections_data.csv'} ({len(csv_rows)} rows)")


if __name__ == "__main__":
    main()
