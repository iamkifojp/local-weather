#!/usr/bin/env python3
"""Analyze Task 11a-3 storm development fixture baselines and verify strict schema and parity."""
import argparse
import json
import math
import pathlib
import statistics
import sys

DEFAULT_FIXTURES_DIR = pathlib.Path(".local/11a/fixtures")
PROFILES = ["all-dlcs", "core"]
ARMS = ["absent", "api_only", "balanced_10g"]
EXPECTED_WORLD_SEED = "local-weather-11-dev"
EXPECTED_COVERAGE = 0.5
EXPECTED_YEAR_COUNT = 100
EXPECTED_STEP_TICKS = 250
EXPECTED_TOTAL_TICKS = EXPECTED_YEAR_COUNT * 3_600_000  # 360,000,000

LOCKED_SITES = [
    ("1", "afternoon_thunder", 177348),
    ("2", "rainy_season", 15617),
    ("3", "grey_windy_rain", 274818),
    ("4a", "snowy_windward_coast", 55673),
    ("4b", "cold_blizzard", 232147),
    ("5", "dry_thunder", 294167),
    ("6", "dust_storm", 13445),
    ("7", "typhoon", 3331),
    ("8", "settled_weather", 164709),
]
LOCKED_BY_CODE = {code: (name, tile_id) for code, name, tile_id in LOCKED_SITES}
LOCKED_CODES = [code for code, _, _ in LOCKED_SITES]

TRACKED = [
    "Clear", "Fog", "Rain", "FoggyRain", "RainyThunderstorm", "DryThunderstorm",
    "SnowGentle", "SnowHard", "Overcast", "Windy", "Sandstorm", "Blizzard",
    "TorrentialRain", "GrayPall",
]

PER_YEAR_ARRAY_FIELDS = [
    "PerYearRainShare",
    "PerYearSnowShare",
    "PerYearClearShare",
    "PerYearLongestNoPrecipHours",
    "PerYearLongestClearHours",
]

QUADRUM_ARRAY_FIELDS = [
    "QuadrumRainShare",
    "QuadrumSnowShare",
    "QuadrumMeanTempC",
]


def is_finite_num(value) -> bool:
    return isinstance(value, (int, float)) and not isinstance(value, bool) and math.isfinite(value)


def load_json(fixtures_dir: pathlib.Path, name: str, errors: list):
    path = fixtures_dir / name
    if not path.is_file():
        errors.append(f"Missing required file: {path}")
        return None
    try:
        with path.open() as f:
            return json.load(f)
    except Exception as exc:
        errors.append(f"Failed to parse {path}: {exc}")
        return None


def stats(values):
    n = len(values)
    mean = statistics.fmean(values)
    sd = statistics.stdev(values) if n > 1 else 0.0
    se = sd / math.sqrt(n) if n > 0 else 0.0
    return mean, sd, se, min(values), max(values)


def validate_site_list(label: str, items, errors: list):
    """Validate that items has exactly the 9 unique locked (Code, Name, TileId) pairs."""
    if not isinstance(items, list):
        errors.append(f"{label}: expected list, got {type(items).__name__}")
        return None
    if len(items) != len(LOCKED_SITES):
        errors.append(f"{label}: expected {len(LOCKED_SITES)} sites, got {len(items)}")

    by_code = {}
    seen_tiles = set()
    for idx, item in enumerate(items):
        if not isinstance(item, dict):
            errors.append(f"{label}[{idx}]: expected object")
            continue
        code = item.get("Code")
        name = item.get("Name")
        tile_id = item.get("TileId")
        if code in by_code:
            errors.append(f"{label}: duplicate Code {code!r}")
            continue
        if code not in LOCKED_BY_CODE:
            errors.append(f"{label}[{idx}]: unexpected Code {code!r}")
            continue
        exp_name, exp_tile = LOCKED_BY_CODE[code]
        if name != exp_name or tile_id != exp_tile:
            errors.append(
                f"{label} {code}: expected ({exp_name}, {exp_tile}), got ({name!r}, {tile_id!r})"
            )
        if tile_id in seen_tiles:
            errors.append(f"{label}: duplicate TileId {tile_id}")
        seen_tiles.add(tile_id)
        by_code[code] = item

    missing = [c for c in LOCKED_CODES if c not in by_code]
    if missing:
        errors.append(f"{label}: missing locked site codes {missing}")
        return None
    return by_code


def validate_meta(profile: str, meta, errors: list):
    if not isinstance(meta, dict):
        errors.append(f"meta-{profile}.json: expected object")
        return None

    exp_dlc = profile == "all-dlcs"
    if meta.get("Profile") != profile:
        errors.append(f"meta-{profile}: Profile={meta.get('Profile')!r}, expected {profile!r}")
    if meta.get("WorldSeed") != EXPECTED_WORLD_SEED:
        errors.append(f"meta-{profile}: WorldSeed={meta.get('WorldSeed')!r}, expected {EXPECTED_WORLD_SEED!r}")
    if meta.get("Coverage") != EXPECTED_COVERAGE:
        errors.append(f"meta-{profile}: Coverage={meta.get('Coverage')!r}, expected {EXPECTED_COVERAGE!r}")
    if meta.get("OdysseyActive") is not exp_dlc:
        errors.append(f"meta-{profile}: OdysseyActive={meta.get('OdysseyActive')!r}, expected {exp_dlc!r}")
    if meta.get("AnomalyActive") is not exp_dlc:
        errors.append(f"meta-{profile}: AnomalyActive={meta.get('AnomalyActive')!r}, expected {exp_dlc!r}")

    vis = meta.get("VisitedNpcSettlement")
    if not isinstance(vis, dict) or not isinstance(vis.get("OtherUnloadedCount"), int) or vis["OtherUnloadedCount"] < 1:
        errors.append(f"meta-{profile}: invalid or missing VisitedNpcSettlement")

    sites = validate_site_list(f"meta-{profile}.Sites", meta.get("Sites"), errors)
    if sites is None:
        return None

    south_count = sum(1 for s in sites.values() if is_finite_num(s.get("Latitude")) and s["Latitude"] < 0)
    if south_count < 3:
        errors.append(f"meta-{profile}: expected >= 3 southern sites, got {south_count}")
    if not (is_finite_num(sites["2"].get("Latitude")) and sites["2"]["Latitude"] < 0):
        errors.append(f"meta-{profile}: site 2 must be in southern hemisphere")
    for req_river in ("2", "7"):
        if sites[req_river].get("HasRiver") is not True:
            errors.append(f"meta-{profile}: site {req_river} must have HasRiver=True")

    for code in LOCKED_CODES:
        s = sites[code]
        tr = s.get("TileRainSummary")
        if not isinstance(tr, dict):
            errors.append(f"meta-{profile} {code}: missing TileRainSummary")
            continue
        for k in ("AbsentAnnualRain", "AbsentAnnualSnow", "LocalAnnualRain", "LocalAnnualSnow"):
            if not is_finite_num(tr.get(k)):
                errors.append(f"meta-{profile} {code}: invalid TileRainSummary.{k}={tr.get(k)!r}")
        for k in ("LocalQuadrumRain", "LocalQuadrumSnow"):
            arr = tr.get(k)
            if not isinstance(arr, list) or len(arr) != 4 or not all(is_finite_num(v) for v in arr):
                errors.append(f"meta-{profile} {code}: invalid TileRainSummary.{k}")
        rel = tr.get("LocalQuadrumReliable")
        if not isinstance(rel, list) or len(rel) != 4 or not all(isinstance(v, bool) for v in rel):
            errors.append(f"meta-{profile} {code}: invalid TileRainSummary.LocalQuadrumReliable")

    return sites


def validate_arm_row(profile: str, arm: str, code: str, row: dict, meta_site: dict, errors: list):
    exp_dlc = profile == "all-dlcs"
    checks = [
        ("Arm", arm),
        ("Profile", profile),
        ("WorldSeed", EXPECTED_WORLD_SEED),
        ("Coverage", EXPECTED_COVERAGE),
        ("OdysseyActive", exp_dlc),
        ("AnomalyActive", exp_dlc),
        ("AnomalyLevel", 0),
        ("AmbientHorror", False),
        ("YearCount", EXPECTED_YEAR_COUNT),
        ("StepTicksValue", EXPECTED_STEP_TICKS),
        ("ForcedOrInterruptedTicks", 0),
    ]
    for key, expected in checks:
        if row.get(key) != expected:
            errors.append(f"{arm}-{profile} {code}: {key}={row.get(key)!r}, expected {expected!r}")

    for key in ("Name", "TileId", "Biome", "HasRiver", "Mutators", "Longitude", "Latitude"):
        if row.get(key) != meta_site.get(key):
            errors.append(
                f"{arm}-{profile} {code}: {key}={row.get(key)!r} != meta {meta_site.get(key)!r}"
            )

    for field in PER_YEAR_ARRAY_FIELDS:
        arr = row.get(field)
        if not isinstance(arr, list) or len(arr) != EXPECTED_YEAR_COUNT or not all(is_finite_num(v) for v in arr):
            errors.append(f"{arm}-{profile} {code}: {field} must be {EXPECTED_YEAR_COUNT} finite numbers")

    for field in QUADRUM_ARRAY_FIELDS:
        arr = row.get(field)
        if not isinstance(arr, list) or len(arr) != 4 or not all(is_finite_num(v) for v in arr):
            errors.append(f"{arm}-{profile} {code}: {field} must be 4 finite numbers")

    wt = row.get("WeatherTicks")
    if not isinstance(wt, dict) or not all(isinstance(v, int) and v >= 0 for v in wt.values()):
        errors.append(f"{arm}-{profile} {code}: invalid WeatherTicks")
    elif sum(wt.values()) != EXPECTED_TOTAL_TICKS:
        errors.append(
            f"{arm}-{profile} {code}: sum(WeatherTicks)={sum(wt.values())}, expected {EXPECTED_TOTAL_TICKS}"
        )

    ws = row.get("WeatherStarts")
    if not isinstance(ws, dict) or not all(isinstance(v, int) and v >= 0 for v in ws.values()):
        errors.append(f"{arm}-{profile} {code}: invalid WeatherStarts")

    if not is_finite_num(row.get("MeanWeatherWindFactor")):
        errors.append(f"{arm}-{profile} {code}: invalid MeanWeatherWindFactor")


def compare_absent_api_only(profile: str, code: str, ab: dict, ap: dict, errors: list):
    all_keys = sorted((set(ab.keys()) | set(ap.keys())) - {"Arm"})
    for key in all_keys:
        v1 = ab.get(key)
        v2 = ap.get(key)
        if v1 == v2:
            continue
        if isinstance(v1, list) and isinstance(v2, list) and len(v1) == len(v2):
            first_idx = next((i for i, (a, b) in enumerate(zip(v1, v2)) if a != b), -1)
            errors.append(
                f"{profile} {code}: absent vs api_only mismatch in {key}[{first_idx}] "
                f"({v1[first_idx]!r} != {v2[first_idx]!r})"
            )
        else:
            errors.append(f"{profile} {code}: absent vs api_only mismatch in {key} ({v1!r} != {v2!r})")


def analyze(fixtures_dir: pathlib.Path, write_summary: bool = True):
    lines = []
    errors = []

    for profile in PROFILES:
        meta = load_json(fixtures_dir, f"meta-{profile}.json", errors)
        sites_meta = validate_meta(profile, meta, errors) if meta is not None else None

        arm_data = {}
        for arm in ARMS:
            raw = load_json(fixtures_dir, f"{arm}-{profile}.json", errors)
            if raw is not None:
                parsed = validate_site_list(f"{arm}-{profile}.json", raw, errors)
                if parsed is not None:
                    arm_data[arm] = parsed

        if sites_meta is None or len(arm_data) != len(ARMS):
            continue

        for arm in ARMS:
            for code in LOCKED_CODES:
                validate_arm_row(profile, arm, code, arm_data[arm][code], sites_meta[code], errors)

        lines.append(
            f"=== PROFILE: {profile} (seed={meta['WorldSeed']}, cov={meta['Coverage']}, "
            f"reloadRainDrift={meta.get('MaxReloadRainDrift', 0.0):.6f}, "
            f"reloadSnowDrift={meta.get('MaxReloadSnowDrift', 0.0):.6f}) ==="
        )

        max_mean_rain_diff = 0.0
        max_mean_snow_diff = 0.0
        max_tick_diff = 0
        max_start_diff = 0

        for code in LOCKED_CODES:
            ab = arm_data["absent"][code]
            ap = arm_data["api_only"][code]
            b10 = arm_data["balanced_10g"][code]

            if b10.get("StartAbsTick") != ab.get("StartAbsTick"):
                errors.append(
                    f"{profile} {code}: balanced_10g StartAbsTick={b10.get('StartAbsTick')} != absent {ab.get('StartAbsTick')}"
                )

            compare_absent_api_only(profile, code, ab, ap, errors)

            if (isinstance(ab.get("PerYearRainShare"), list) and len(ab["PerYearRainShare"]) > 0 and
                    isinstance(ap.get("PerYearRainShare"), list) and len(ap["PerYearRainShare"]) > 0):
                max_mean_rain_diff = max(
                    max_mean_rain_diff,
                    abs(statistics.fmean(ab["PerYearRainShare"]) - statistics.fmean(ap["PerYearRainShare"])),
                )
            if (isinstance(ab.get("PerYearSnowShare"), list) and len(ab["PerYearSnowShare"]) > 0 and
                    isinstance(ap.get("PerYearSnowShare"), list) and len(ap["PerYearSnowShare"]) > 0):
                max_mean_snow_diff = max(
                    max_mean_snow_diff,
                    abs(statistics.fmean(ab["PerYearSnowShare"]) - statistics.fmean(ap["PerYearSnowShare"])),
                )
            if isinstance(ab.get("WeatherTicks"), dict) and isinstance(ap.get("WeatherTicks"), dict):
                for k in set(ab["WeatherTicks"]) | set(ap["WeatherTicks"]):
                    max_tick_diff = max(max_tick_diff, abs(ab["WeatherTicks"].get(k, 0) - ap["WeatherTicks"].get(k, 0)))
            if isinstance(ab.get("WeatherStarts"), dict) and isinstance(ap.get("WeatherStarts"), dict):
                for k in set(ab["WeatherStarts"]) | set(ap["WeatherStarts"]):
                    max_start_diff = max(max_start_diff, abs(ab["WeatherStarts"].get(k, 0) - ap["WeatherStarts"].get(k, 0)))

        lines.append(
            f"Absent vs API-only parity (both post-reload): maxMeanRainDiff={max_mean_rain_diff*100:.4f}pp, "
            f"maxMeanSnowDiff={max_mean_snow_diff*100:.4f}pp, maxTickDiff={max_tick_diff}, maxStartDiff={max_start_diff}"
        )

        if errors:
            continue

        lines.append("")
        lines.append(
            "| Code | Role | Tile | Biome | TileRain(10g) R%/S% | Sim Absent R%/S% | Sim 10g R% (SD) | "
            "Rain Err(pp) | Sim 10g S% (SD) | Snow Err(pp) | 10g-Abs R(pp) | Dry(h) | Clr(h) | AftTh% | WndF |"
        )
        lines.append("|---|---|---:|---|---|---|---|---:|---|---:|---:|---:|---:|---:|---:|")

        for code in LOCKED_CODES:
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
            aft_pct = (
                100.0 * b10["AfternoonRainyThunderStarts"] / b10["RainyThunderStarts"]
                if b10["RainyThunderStarts"] > 0 else 0.0
            )

            lines.append(
                f"| {code} | {m['Name']} | {m['TileId']} | {m['Biome']} | "
                f"{tr['LocalAnnualRain']*100:.2f}/{tr['LocalAnnualSnow']*100:.2f} | "
                f"{ab_r*100:.2f}/{ab_s*100:.2f} | "
                f"{b_r*100:.2f} ({b_rsd*100:.2f}) | {r_err:+.2f} | "
                f"{b_s*100:.2f} ({b_ssd*100:.2f}) | {s_err:+.2f} | "
                f"{delta_r:+.2f} | {dry_mean:.1f} | {clr_mean:.1f} | {aft_pct:.1f} | {b10['MeanWeatherWindFactor']:.3f} |"
            )

        lines.append("")
        lines.append("10g Balanced weather shares (% of year, total starts/100yr):")
        for code in LOCKED_CODES:
            b10 = arm_data["balanced_10g"][code]
            total_ticks = sum(b10["WeatherTicks"].values())
            parts = []
            for w in TRACKED:
                t = b10["WeatherTicks"].get(w, 0)
                st = b10["WeatherStarts"].get(w, 0)
                if t > 0 or st > 0:
                    parts.append(f"{w}={100.0*t/total_ticks:.2f}%({st})")
            lines.append(f"  {code:2s} ({b10['Biome']}): " + ", ".join(parts))

        vis = meta.get("VisitedNpcSettlement")
        if vis:
            lines.append(
                f"Visited NPC settlement: tile={vis['TileId']}, faction={vis['Faction']}, "
                f"biome={vis['Biome']}, weather={vis['CurWeather']}, otherUnloaded={vis['OtherUnloadedCount']}"
            )
        lines.append("")

    report = "\n".join(lines)
    if write_summary and fixtures_dir.is_dir():
        (fixtures_dir / "summary.txt").write_text(report + "\n")

    return (1 if errors else 0), report, errors


def main(argv=None) -> int:
    parser = argparse.ArgumentParser(description="Validate and summarize Task 11a-3 storm fixture baselines.")
    parser.add_argument("--fixtures-dir", type=pathlib.Path, default=DEFAULT_FIXTURES_DIR)
    parser.add_argument("--no-write", action="store_true", help="Do not write summary.txt")
    args = parser.parse_args(argv)

    code, report, errors = analyze(args.fixtures_dir, write_summary=not args.no_write)
    if report:
        print(report)
    if errors:
        print("ERRORS:", file=sys.stderr)
        for e in errors:
            print("  -", e, file=sys.stderr)
    return code


if __name__ == "__main__":
    sys.exit(main())
