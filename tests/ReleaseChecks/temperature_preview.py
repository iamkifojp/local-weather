"""Render the evaluated hourly ranges as a self-contained review sheet."""
import json
import math

from analyze_storm_fixtures import DEFAULT_FIXTURES_DIR, LOCKED_SITES

REPORT = DEFAULT_FIXTURES_DIR / "temperature-core.summary.json"
QUADRUMS = ["Aprimay", "Jugust", "Septober", "Decembary"]


def forecast_band(value):
    low = 5 * math.floor(value / 5)
    return low, low + 5


def label(value):
    low, high = forecast_band(value)
    return f"{low} to {high}°".replace("-", "−")


def plot(data):
    def y(t):
        return 24 + (60 - t) * 3

    parts = ['<svg viewBox="0 0 760 416" role="img" aria-label="Quadrum temperatures in Celsius">']
    for t in range(-50, 61, 10):
        parts.append(f'<path d="M50 {y(t)}h650" stroke="#364552"/><text x="14" y="{y(t)+5}">{t}</text>')
    for i, (lo, p5, p95, hi) in enumerate(data["quadrums"]):
        x = 130 + i*160
        parts.append(f'<path d="M{x} {y(lo)}V{y(hi)}" stroke="#98aab6" stroke-width="2"/>')
        parts.append(f'<rect x="{x-22}" y="{y(p95)}" width="44" height="{y(p5)-y(p95)}" rx="5" fill="#537585"/>')
        for k, symbol, color in (("heat", "▲", "#ff9875"), ("cold", "▼", "#90caff")):
            t = data[k] and data[k]["quadrums"][i]
            if t is not None:
                low, high = forecast_band(t)
                parts.append(f'<rect x="{x+25}" y="{y(high)}" width="6" height="{y(low)-y(high)}" fill="{color}"/>')
                parts.append(f'<text x="{x+34}" y="{y((low+high)/2)+4}" style="fill:{color};font-size:12px">{symbol} {label(t)}</text>')
        parts.append(f'<text x="{x}" y="400" text-anchor="middle">{QUADRUMS[i]}</text>')
    for j, color in enumerate(("#ffcd73", "#8ae1dd")):
        points = " ".join(f"{130+i*160},{y(t)}" for i, t in enumerate(data["means"][j::2]))
        parts.append(f'<polyline points="{points}" fill="none" stroke="{color}" stroke-width="3"/>')
        for i, t in enumerate(data["means"][j::2]):
            parts.append(f'<circle cx="{130+i*160}" cy="{y(t)}" r="4" fill="{color}"/>')
    return "".join(parts) + "</svg>"


def render():
    reports = json.loads(REPORT.read_text())
    out = ['''<!doctype html><html lang="en"><meta charset="utf-8"><title>Local Weather · Temperature trial</title>
<style>body{margin:36px auto;padding:0 20px;background:#111c25;color:#e1ebef;font:16px/1.5 system-ui;max-width:800px}
a{color:#86d5ed}nav{display:flex;gap:18px;flex-wrap:wrap}summary{cursor:pointer;font-size:19px;font-weight:600}
details{border-top:1px solid #496071;padding:18px 0}svg{width:100%}text{fill:#c9d9e2;font:14px system-ui}
small{color:#b1c5d0}h1{margin:0}p{max-width:75ch}</style>
<h1>Local Weather · Temperature trial</h1><small>BALANCED · CORE · 20 SAMPLED YEARS · °C</small>
<p>Lines show the current <b style="color:#ffcd73">day</b> and <b style="color:#8ae1dd">night</b> averages.
Wide bars contain the middle 90% of ordinary hours. Thin lines reach the coldest and warmest sampled hours.</p>
<p><span style="color:#ff9875">▲ Heat wave</span> and <span style="color:#90caff">▼ Cold snap</span> show roughly how hot or cold it could get if an event occurs. The 5°C bands are rounded estimates. Actual temperatures may fall outside them. A missing marker means no qualifying window.</p>''']
    for code, name, tile in sorted(LOCKED_SITES, key=lambda item: item[0] != "8"):
        d = reports[code]
        out.append(f'<details{" open" if code=="8" else ""}><summary>{code} · {name.replace("_"," ").title()} · Tile {tile}</summary>')
        out.append(plot(d))
        for kind in ("heat", "cold"):
            s = d[kind]
            if s:
                event = "Heat wave" if kind == "heat" else "Cold snap"
                out.append(f'<div>{event} · Possible extremes with vanilla offsets {label(s["vanilla"])}C · Regional trial {label(s["guarded"])}C</div>')
        out.append('</details>')
    return "".join(out) + "</html>"


if __name__ == "__main__":
    REPORT.with_name("temperature-preview.html").write_text(render())
