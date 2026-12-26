# SPDX-License-Identifier: GPL-3.0-or-later
"""Exposure and wind-speed breakdowns plus terrain cross-sections for 1T-3. No fitting."""
import json

import numpy as np

from . import mountain_1t3 as mountain, run_1t3 as one, terrain_1t3 as terrain
from .run_1m import _write_csv

OUT = one.OUT / "views"
SECTIONS = {  # fixed axis, fixed value, start, stop, season index
    "Rockies 41N, winter": ("lat", 41, -122, -98, 3), "Rockies 41N, summer": ("lat", 41, -122, -98, 1),
    "Andes 33S, winter": ("lat", -33, -76, -60, 1), "Himalaya 86E, winter": ("lon", 86, 22, 38, 3),
    "New Zealand 43.5S, winter": ("lat", -43.5, 166, 175, 1),
}


def main():
    OUT.mkdir()
    data = one.load()
    s2 = json.loads((one.OUT / "stage2/results.json").read_text())["splits"]
    s1 = json.loads((one.OUT / "results.json").read_text())["splits"]
    grid, broad, scale = data["grid"], data["broad"], data["scales"]["surface"]

    def candidate(split):
        o = s2[split]["options"]["height only"]
        o = mountain.Mountain(o["drag_removed"], o["follow_m"] or np.inf, o["slowing"])
        s = {d: mountain.apply(grid, data["o3"][d], o).surface for d in one.DAYS}
        w = np.array([[broad.sample(c) * scale for c in (s[d].u, s[d].v)] for d in one.DAYS])
        return one.apply(data, w, terrain.LADDER["surface"], np.array(list(s1[split]["coefficients"]["surface"].values())), data["aloft_model"])

    # Every tile is scored by the rule fitted on the other half.
    new = np.where(data["test"], candidate("registered"), candidate("reverse"))
    edge = data["groups"]["mountain edge"] & data["study"]
    truth, geo = data["truth"], data["geo"]
    # Side follows the observed broad wind, so it does not depend on the model.
    q = data["parent"][:, 0] * geo["nx"] + data["parent"][:, 1] * geo["ny"]
    speed, ref = np.hypot(truth[:, 0], truth[:, 1]), np.hypot(data["parent"][:, 0], data["parent"][:, 1])
    cuts = {"windward": q > .5 * ref, "lee": q < -.5 * ref, "along the slope": np.abs(q) <= .5 * ref,
            "exposed (x>0.2)": np.tile(geo["x"] > .2, (4, 1)), "sheltered (x<-0.2)": np.tile(geo["x"] < -.2, (4, 1)),
            "calm <1 m/s": speed < 1, "1-2 m/s": (speed >= 1) & (speed < 2), "2-3 m/s": (speed >= 2) & (speed < 3), "3+ m/s": speed >= 3}
    rows = []
    for label, m in cuts.items():
        m = m & edge
        row = dict(sample=label, tile_dates=int(m.sum()), blocks=len(np.unique(np.tile(data["block"], (4, 1))[m])),
                   era5_ms=speed[m].mean())
        d = {n: np.array([one.direction(*w[k], *truth[k]) for k in range(4)]) for n, w in (("o3", data["model"]), ("new", new))}
        ok = m & np.isfinite(d["o3"]) & np.isfinite(d["new"])
        row["directions"] = int(ok.sum())
        for n, w in (("o3", data["model"]), ("new", new)):
            row[n + "_direction"] = np.median(d[n][ok]) if ok.any() else None
            row[n + "_rmse"] = np.sqrt(((w - truth)**2).sum(1)[m].mean())
            row[n + "_speed_bias"] = (np.hypot(w[:, 0], w[:, 1]) - speed)[m].mean()
        rows.append(row)
    _write_csv(OUT / "exposure.csv", rows)
    for r in rows:
        print(*[f"{v:.2f}" if isinstance(v, float) else v for v in r.values()])

    parts, y0 = [], 40
    for title, (axis, value, a, b, k) in SECTIONS.items():
        xs = np.linspace(a, b, 33)
        lat, lon = (np.full(33, value), xs) if axis == "lat" else (xs, np.full(33, value))
        near = np.array([(terrain.unit(data["lat"], data["lon"]) @ v).argmax() for v in terrain.unit(lat, lon)])
        px = 170 + 24 * np.arange(33)
        z = geo["z"][near]
        ground = " ".join(f"{x},{y0 + 130 - h / 45:.1f}" for x, h in zip(px, z))
        parts.append(f'<text x="20" y="{y0}" class="t">{title}</text><polygon class="g" points="{px[0]},{y0+130} {ground} {px[-1]},{y0+130}"/>')
        parts += [f'<circle class="{"e" if edge[i] else "m"}" cx="{x}" cy="{y0+130-geo["z"][i]/45:.1f}" r="4"/>'
                  for x, i in zip(px, near) if edge[i] or data["groups"]["mountainous"][i]]
        for j, (name, w, c) in enumerate((("ERA5", truth, "#1f5fa8"), ("O3 now", data["model"], "#c4551d"), ("Tested rule", new, "#1d7a55"))):
            y = y0 + 158 + 30 * j
            parts.append(f'<text x="20" y="{y+4}" fill="{c}">{name}</text>')
            for x, i in zip(px, near):
                u, v = w[k, :, i]; s = np.hypot(u, v)
                if s < .3: parts.append(f'<circle cx="{x}" cy="{y}" r="2" fill="{c}"/>'); continue
                n = min(4 + 4 * s, 22) / s / 2
                parts.append(f'<line x1="{x-u*n:.1f}" y1="{y+v*n:.1f}" x2="{x+u*n:.1f}" y2="{y-v*n:.1f}" stroke="{c}" stroke-width="2" marker-end="url(#h{j})"/>')
        labels = f"{abs(a)}", f"{abs(b)}"
        parts.append(f'<text x="{px[0]}" y="{y0+246}" class="s">{labels[0]}°</text><text x="{px[-1]}" y="{y0+246}" class="s" text-anchor="end">{labels[1]}°</text>')
        y0 += 285
    heads = "".join(f'<marker id="h{j}" viewBox="0 0 6 6" refX="5" refY="3" markerWidth="4" markerHeight="4" orient="auto"><path d="M0,0L6,3L0,6z" fill="{c}"/></marker>'
                    for j, c in enumerate(("#1f5fa8", "#c4551d", "#1d7a55")))
    (OUT / "sections.svg").write_text(
        f'<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 980 {y0+20}" font-family="sans-serif" font-size="13"><defs>{heads}</defs>'
        f'<style>.t{{font-weight:bold;font-size:15px}}.g{{fill:#cfc8ba}}.e{{fill:#c79a00}}.m{{fill:#6b5b4a}}.s{{fill:#666}}</style><rect width="980" height="{y0+20}" fill="white"/>'
        + "".join(parts) + f'<text x="20" y="{y0}" class="s">Arrows point where the wind goes, north up. Longer is stronger, dots are calm. Gold marks playable mountain edges, brown mountainous tiles.</text></svg>')


if __name__ == "__main__":
    main()
