#!/usr/bin/env python3
"""Analyze Task 11a-3 storm development fixture baselines and verify Absent == API-only parity."""
import json
import math
import pathlib
import statistics
import sys

FIXTURES_DIR = pathlib.Path(".local/11a/fixtures")
PROFILES = ["all-dlcs", "core"]
ARMS = ["absent", "api_only", "balanced_10g"]
TRACKED = [
    "Clear", "Fog", "Rain", "FoggyRain", "RainyThunderstorm", "DryThunderstorm",
    "SnowGentle", "SnowHard", "Overcast", "Windy", "Sandstorm", "Blizzard",
    "TorrentialRain", "GrayPall",
]


def load_json(name: str):
    path = FIXTURES_DIR / name
    with path.open() as f:
        return json.load(f)


def stats(values):
    n = len(values)
    mean = statistics.fmean(values)
    sd = statistics.stdev(values) if n > 1 else 0.0
    se = sd / math.sqrt(n) if n > 0 else 0.0
    return mean, sd, se, min(values), max(values)


def main() -> int:
    lines = []
    errors = []

    for profile in PROFILES:
        meta = load_json(f"meta-{profile}.json")
        arm_data = {
            arm: {row["Code"]: row for row in load_json(f"{arm}-{profile}.json")}
            for arm in ARMS
        }
        sites_meta = {s["Code"]: s for s in meta["Sites"]}
        codes = [s["Code"] for s in meta["Sites"]]

        lines.append(f"=== PROFILE: {profile} (seed={meta['WorldSeed']}, cov={meta['Coverage']}, "
                     f"reloadRainDrift={meta['MaxReloadRainDrift']:.6f}, reloadSnowDrift={meta['MaxReloadSnowDrift']:.6f}) ===")

        # 1. Parity checks: tile/biome/river match across arms, and Absent vs API-only
        max_mean_rain_diff = 0.0
        max_mean_snow_diff = 0.0
        max_tick_diff = 0
        max_start_diff = 0

        for code in codes:
            ab = arm_data["absent"][code]
            ap = arm_data["api_only"][code]
            b10 = arm_data["balanced_10g"][code]
            m = sites_meta[code]

            for other_arm, row in [("api_only", ap), ("balanced_10g", b10)]:
                if (ab["TileId"], ab["Biome"], ab["HasRiver"]) != (row["TileId"], row["Biome"], row["HasRiver"]):
                    errors.append(f"{profile} {code}: metadata mismatch between absent and {other_arm}")

            if ab["ForcedOrInterruptedTicks"] != 0 or ap["ForcedOrInterruptedTicks"] != 0 or b10["ForcedOrInterruptedTicks"] != 0:
                errors.append(f"{profile} {code}: nonzero ForcedOrInterruptedTicks")

            max_mean_rain_diff = max(max_mean_rain_diff, abs(statistics.fmean(ab["PerYearRainShare"]) - statistics.fmean(ap["PerYearRainShare"])))
            max_mean_snow_diff = max(max_mean_snow_diff, abs(statistics.fmean(ab["PerYearSnowShare"]) - statistics.fmean(ap["PerYearSnowShare"])))
            all_keys = set(ab["WeatherTicks"]) | set(ap["WeatherTicks"])
            for k in all_keys:
                max_tick_diff = max(max_tick_diff, abs(ab["WeatherTicks"].get(k, 0) - ap["WeatherTicks"].get(k, 0)))
                max_start_diff = max(max_start_diff, abs(ab["WeatherStarts"].get(k, 0) - ap["WeatherStarts"].get(k, 0)))

        lines.append(f"Absent vs API-only parity (both post-reload): maxMeanRainDiff={max_mean_rain_diff*100:.4f}pp, "
                     f"maxMeanSnowDiff={max_mean_snow_diff*100:.4f}pp, maxTickDiff={max_tick_diff}, maxStartDiff={max_start_diff}")
        if max_tick_diff != 0 or max_start_diff != 0 or max_mean_rain_diff > 1e-12 or max_mean_snow_diff > 1e-12:
            errors.append(f"{profile}: Absent vs API-only diverged (tickDiff={max_tick_diff}, startDiff={max_start_diff})")

        # 2. Summary table: TileRain vs Absent vs 10g Balanced
        lines.append("")
        lines.append("| Code | Role | Tile | Biome | TileRain(10g) R%/S% | Sim Absent R%/S% | Sim 10g R% (SD) | Rain Err(pp) | Sim 10g S% (SD) | Snow Err(pp) | 10g-Abs R(pp) | Dry(h) | Clr(h) | AftTh% | WndF |")
        lines.append("|---|---|---:|---|---|---|---|---:|---|---:|---:|---:|---:|---:|---:|")

        for code in codes:
            m = sites_meta[code]
            ab = arm_data["absent"][code]
            b10 = arm_data["balanced_10g"][code]
            tr = m["TileRainSummary"]

            ab_r, _, _, _, _ = stats(ab["PerYearRainShare"])
            ab_s, _, _, _, _ = stats(ab["PerYearSnowShare"])
            b_r, b_rsd, _, _, _ = stats(b10["PerYearRainShare"])
            b_s, b_ssd, _, _, _ = stats(b10["PerYearSnowShare"])
            dry_mean, _, _, _, _ = stats(b10["PerYearLongestNoPrecipHours"])
            clr_mean, _, _, _, _ = stats(b10["PerYearLongestClearHours"])

            r_err = (b_r - tr["LocalAnnualRain"]) * 100.0
            s_err = (b_s - tr["LocalAnnualSnow"]) * 100.0
            delta_r = (b_r - ab_r) * 100.0
            aft_pct = (100.0 * b10["AfternoonRainyThunderStarts"] / b10["RainyThunderStarts"]) if b10["RainyThunderStarts"] > 0 else 0.0

            lines.append(
                f"| {code} | {m['Name']} | {m['TileId']} | {m['Biome']} | "
                f"{tr['LocalAnnualRain']*100:.2f}/{tr['LocalAnnualSnow']*100:.2f} | "
                f"{ab_r*100:.2f}/{ab_s*100:.2f} | "
                f"{b_r*100:.2f} ({b_rsd*100:.2f}) | {r_err:+.2f} | "
                f"{b_s*100:.2f} ({b_ssd*100:.2f}) | {s_err:+.2f} | "
                f"{delta_r:+.2f} | {dry_mean:.1f} | {clr_mean:.1f} | {aft_pct:.1f} | {b10['MeanWeatherWindFactor']:.3f} |"
            )

        # 3. Per-weather shares (%) under 10g Balanced
        lines.append("")
        lines.append("10g Balanced weather shares (% of year, total starts/100yr):")
        for code in codes:
            b10 = arm_data["balanced_10g"][code]
            total_ticks = sum(b10["WeatherTicks"].values())
            parts = []
            for w in TRACKED:
                t = b10["WeatherTicks"].get(w, 0)
                st = b10["WeatherStarts"].get(w, 0)
                if t > 0 or st > 0:
                    parts.append(f"{w}={100.0*t/total_ticks:.2f}%({st})")
            lines.append(f"  {code:2s} ({b10['Biome']}): " + ", ".join(parts))

        # 4. Visited NPC settlement
        vis = meta.get("VisitedNpcSettlement")
        if vis:
            lines.append(f"Visited NPC settlement: tile={vis['TileId']}, faction={vis['Faction']}, "
                         f"biome={vis['Biome']}, weather={vis['CurWeather']}, otherUnloaded={vis['OtherUnloadedCount']}")
        lines.append("")

    report = "\n".join(lines)
    out_path = FIXTURES_DIR / "summary.txt"
    out_path.write_text(report + "\n")
    print(report)

    if errors:
        print("ERRORS:", file=sys.stderr)
        for e in errors:
            print("  -", e, file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
