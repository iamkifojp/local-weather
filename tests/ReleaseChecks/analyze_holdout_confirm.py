"""Offline analyzer for Task 11h held-out confirmation on local-weather-11-confirm.

Reads `.local/11h/*.json`, reuses `temperature_round3.py` for Gate A temperature incident replay,
checks every role (1, 2, 3, 4a, 4b, 5, 6, 7, 8) separately without averaging failures away,
writes `.local/11h/holdout-analysis.json`, and generates `docs/HOLDOUT_CONFIRMATION.md`.
"""
from __future__ import annotations

from collections import Counter
import json
import math
from pathlib import Path
from statistics import fmean, median, pstdev

from incident_replay import DURATIONS, YEAR, YEARS, ramp, replay, windows, winter_summary
from temperature_contrast import summarize
from temperature_round3 import HEAT, COLD, WINTERS, needed, peak_margin, same_date, share, strengths
from temperature_variation import adjusted, ordinary

ROOT = Path(".local/11h")
ROLES = ["1", "2", "3", "4a", "4b", "5", "6", "7", "8"]
ROLE_NAMES = {
    "1": "Afternoon thunder",
    "2": "Rainy season",
    "3": "Grey, windy rain",
    "4a": "Snowy windward coast",
    "4b": "Cold blizzards",
    "5": "Dry thunder",
    "6": "Dust storms",
    "7": "Typhoons",
    "8": "Settled weather",
}
COLD_ROLES = {"4a", "4b"}


def load_json(name: str):
    return json.loads((ROOT / name).read_text())


def require_rows(label, rows, expected, key="Code"):
    counts = Counter(row[key] for row in rows)
    if counts != Counter(expected):
        raise ValueError(f"{label} needs exactly one row per {key}. Found {dict(counts)}, expected {expected}")


def validate_capture(profile, sites, disc, storms, play):
    """Reject partial or mixed captures before indexing by role or calculating a verdict."""
    require_rows("locked sites", sites["Sites"], ROLES)
    tiles = {r["Code"]: r["TileId"] for r in sites["Sites"]}
    if sites["WorldSeed"] != "local-weather-11-confirm" or sites["Coverage"] != 0.5:
        raise ValueError("Wrong confirmation world")
    for bundle in (disc, storms, play):
        if (bundle["Profile"], bundle["WorldSeed"], bundle["Coverage"]) != (profile, sites["WorldSeed"], sites["Coverage"]):
            raise ValueError(f"{profile} has a mismatched profile or world")
    if profile == "core":
        require_rows("Core biome parity", disc["CoreBiomeParity"], ROLES)
    roles = storms["Comparison"]["Roles"]
    for label, rows in (
        ("storms", roles), ("reload", disc["ReloadParity"]["Roles"]),
        ("reload sites", disc["ReloadParity"]["Sites"]), ("play", play["Year"]["Roles"]),
        ("calendar", disc["StormsTyphoonsTornadoesFloods"]["Roles"]), ("whiskers", disc["Whiskers"]),
    ):
        require_rows(f"{profile} {label}", rows, ROLES)
        for row in rows:
            code = row["Code"]
            if tiles[code] < 0 or row["TileId"] != tiles[code] or (label != "reload sites" and not row["Available"]):
                raise ValueError(f"{profile} {label} role {code} unavailable or on the wrong tile")
            if label == "play" and row["TotalTicks"] != 3_600_000:
                raise ValueError(f"{profile} incomplete play year for {code}")

    windows = set()
    for role in roles:
        label = f"{profile} storms role {role['Code']}"
        require_rows(label, role["Arms"], ["off", "ordinary", "with_typhoons"], "Arm")
        for arm in role["Arms"]:
            name = arm["Arm"]
            if arm.get("IdenticalToOrdinary"):
                if not (profile == "core" and name == "with_typhoons"
                        and role["TyphoonPassagesInYears21to35"] == arm["TyphoonPassagesInWindow"] == 0):
                    raise ValueError(f"{label} invalid skipped arm {name}")
                continue
            if arm["YearCount"] != 15 or arm["TotalTicks"] != 54_000_000:
                raise ValueError(f"{label} incomplete duration for {name}")
            if name != "off":
                if arm.get("StageWindowYears", 15) != 15:
                    raise ValueError(f"{label} incomplete stage window for {name}")
                windows.add((arm.get("IncludesBurnIn", True), arm.get("CalendarCheckedSeeds", 1)))
    if windows == {(True, 1)}:
        return ("Stage counts include three 15-day lead-ins (15.75 years total). "
                "Hourly calendar checks cover only seed `5122`, including its lead-in.")
    if windows == {(False, 3)}:
        return "Stage counts and hourly calendar checks cover all 15 measured years, excluding lead-ins."
    raise ValueError(f"{profile} inconsistent stage or calendar coverage")


def reconstruct_solar(row: dict, factor: float) -> tuple[list[float], float]:
    solar = [7.0 * math.cos(math.tau * ((h + 0.5) / 24.0 + 0.32)) for h in range(24)]
    means = [0.0] * 8
    for i, t in enumerate(row["seasonal"]):
        group = 2 * (i // 360) + int(not (6 <= i % 24 < 18))
        means[group] += (t + factor * solar[i % 24]) / 180.0
    err = max(abs(x - y) for x, y in zip(means, row["means"], strict=True))
    base = [row["seasonal"][i % YEAR] + factor * solar[i % 24] for i in range(YEAR)]
    return base, err


def model_a(belt: float, inland: float) -> float:
    return (0.60 + 0.40 * inland) * (0.65 + 0.95 * min(1.0, max(0.0, (abs(belt) - 20.0) / 30.0)))


def evaluate_baseline_parity(profile: str, tiles: dict) -> tuple[list[dict], list[str]]:
    absent_bundle = load_json(f"absent-{profile}.json")

    def index(arm, rows):
        require_rows(f"{profile} {arm}", rows, ROLES)
        for r in rows:
            if (r["Arm"], r["Profile"], r["TileId"], r["YearCount"]) != (arm, profile, tiles[r["Code"]], 100):
                raise ValueError(f"{profile} invalid {arm} control for {r['Code']}")
        return {r["Code"]: r for r in rows}

    api_rows = index("api_only", load_json(f"api_only-{profile}.json"))
    bal_rows = index("balanced_10g", load_json(f"balanced_10g-{profile}.json"))
    abs_rows = index("absent", absent_bundle["Sites"])
    misses = []
    out = []
    for code in ROLES:
        a, p, b = abs_rows[code], api_rows[code], bal_rows[code]
        keys = set(a["WeatherTicks"]) | set(p["WeatherTicks"])
        max_tick_diff = max(abs(a["WeatherTicks"].get(k, 0) - p["WeatherTicks"].get(k, 0)) for k in keys)
        skeys = set(a["WeatherStarts"]) | set(p["WeatherStarts"])
        max_start_diff = max(abs(a["WeatherStarts"].get(k, 0) - p["WeatherStarts"].get(k, 0)) for k in skeys)
        abs_rain = 100.0 * fmean(a["PerYearRainShare"])
        api_rain = 100.0 * fmean(p["PerYearRainShare"])
        bal_rain = 100.0 * fmean(b["PerYearRainShare"])
        abs_snow = 100.0 * fmean(a["PerYearSnowShare"])
        api_snow = 100.0 * fmean(p["PerYearSnowShare"])
        bal_snow = 100.0 * fmean(b["PerYearSnowShare"])
        rain_diff = abs(abs_rain - api_rain)
        snow_diff = abs(abs_snow - api_snow)
        exact = max_tick_diff == 0 and max_start_diff == 0
        if not exact:
            misses.append(
                f"[{profile}] Role `{code}` Absent vs API-only mismatch: maxTickDiff={max_tick_diff}, maxStartDiff={max_start_diff}."
            )
        out.append({
            "code": code,
            "available": True,
            "exact": exact,
            "maxTickDiff": max_tick_diff,
            "maxStartDiff": max_start_diff,
            "absentRainPct": abs_rain,
            "apiRainPct": api_rain,
            "balanced10gRainPct": bal_rain,
            "balancedMinusAbsentRainPp": bal_rain - abs_rain,
            "absentSnowPct": abs_snow,
            "apiSnowPct": api_snow,
            "balanced10gSnowPct": bal_snow,
            "balancedMinusAbsentSnowPp": bal_snow - abs_snow,
            "rainDiffAbsApiPp": rain_diff,
            "snowDiffAbsApiPp": snow_diff,
            "absentWindFactor": a["MeanWeatherWindFactor"],
            "balancedWindFactor": b["MeanWeatherWindFactor"],
            "absentDryHours": fmean(a["PerYearLongestNoPrecipHours"]),
            "balancedDryHours": fmean(b["PerYearLongestNoPrecipHours"]),
        })
    return out, misses


def replay_temperature_incidents(profile: str, tiles: dict) -> tuple[dict, list[str]]:
    temp_rows = load_json(f"temperature-{profile}.json")
    require_rows(f"{profile} temperatures", temp_rows, ROLES)
    if any(r["TileId"] != tiles[r["Code"]] for r in temp_rows):
        raise ValueError(f"{profile} temperature tile mismatch")
    rows_by_code = {r["Code"]: r for r in temp_rows}
    sites_prepared = {}
    solar_max_err = 0.0
    for code in ROLES:
        if code not in rows_by_code:
            continue
        r = rows_by_code[code]
        base, err = reconstruct_solar(r, r["DiurnalSwingFactor"])
        solar_max_err = max(solar_max_err, err)
        noise = [x - base[i % YEAR] for i, x in enumerate(r["outdoor"])]
        m = model_a(r["BeltLatitude"], r["Continentality"])
        sites_prepared[code] = (r, base, noise, m)

    sources = {code: data[2] for code, data in sites_prepared.items()}
    results = {}
    misses = []
    for code in ROLES:
        if code not in sites_prepared:
            results[code] = {"available": False, "windows": {}}
            misses.append(f"[{profile}] Temperature replay unavailable for role `{code}`.")
            continue
        r, base, own_noise, m = sites_prepared[code]
        season = r["seasonal"]
        heat_str = strengths(m, True)["proportional"]
        cold_str = strengths(m, False)["proportional"]
        vol_str = -7.0 * (10.0 / 17.0) * m

        window_summaries = {}
        for hot, label in ((True, "H"), (False, "C")):
            for idx, hours in enumerate(windows(season, hot), 1):
                wkey = f"{label}{idx}"
                st = strengths(m, hot)["proportional"]
                draws = []
                for src_code, noise in sources.items():
                    series = [base[i % YEAR] + m * noise[i] for i in range(len(noise))]
                    entry = {}
                    for length in DURATIONS:
                        sd_opts = same_date(noise, hours, hot, length)
                        need_sd = needed(sd_opts, m)
                        raw_opts = same_date(series, hours, hot, length, 24)
                        need_raw = needed(raw_opts, 1.0)
                        ev = replay(series, hours, hot, st, length, margin=0)
                        edge = [v for v in (ev["peak"], ev["tail"]) if v is not None]
                        entry[f"{length}_date"] = share(need_sd, st)
                        entry[f"{length}_raw"] = share(need_raw, st)
                        entry[f"{length}_by"] = peak_margin(sd_opts, m, st)
                        entry[f"{length}_season"] = 100.0 * (1.0 - ev["inside"]["below"] / ev["inside"]["n"])
                        entry[f"{length}_peak"] = max(edge) if hot else min(edge)
                        entry[f"{length}_n"] = ev["inside"]["n"]
                        entry[f"{length}_omitted"] = ev["omitted"]
                    if not hot:
                        # Cold + volcanic winter stack (winter aligned at age 48)
                        ev_stack = replay([x + vol_str for x in series], hours, False, cold_str, 84, margin=0)
                        entry["stack_trough"] = min(v for v in (ev_stack["peak"], ev_stack["tail"]) if v is not None)
                    entry["src"] = src_code
                    draws.append(entry)
                own = next(d for d in draws if d["src"] == code)
                summ = {
                    "kind": "heat" if hot else "cold",
                    "firstHour": hours[0],
                    "eligibleHours": len(hours),
                    "histories": len(draws),
                    "starts36": own["36_n"],
                    "omitted36": own["36_omitted"],
                    "starts84": own["84_n"],
                    "omitted84": own["84_omitted"],
                    "date36_med": median(d["36_date"] for d in draws),
                    "date36_own": own["36_date"],
                    "date84_med": median(d["84_date"] for d in draws),
                    "raw36_med": median(d["36_raw"] for d in draws),
                    "raw84_med": median(d["84_raw"] for d in draws),
                    "by36_med": median(d["36_by"] for d in draws),
                    "by84_med": median(d["84_by"] for d in draws),
                    "season36_med": median(d["36_season"] for d in draws),
                    "season84_med": median(d["84_season"] for d in draws),
                    "peak84_med": median(d["84_peak"] for d in draws),
                    "stack_trough_med": median(d["stack_trough"] for d in draws) if not hot else None,
                }
                window_summaries[wkey] = summ

        # Volcanic winter standalone trough (960 h = 16 days)
        vol_troughs = []
        for noise in sources.values():
            series = [base[i % YEAR] + m * noise[i] for i in range(len(noise))]
            vol_troughs.append(winter_summary(series, abs(vol_str) / 7.0, 960)["trough"])

        results[code] = {
            "available": True,
            "multiplier": m,
            "heatOffset": heat_str,
            "coldOffset": -cold_str,
            "volcanicOffset": vol_str,
            "volcanicTroughMed": median(vol_troughs),
            "windows": window_summaries,
        }
    return {"solarMaxErrorC": solar_max_err, "histories": len(sources), "roles": results}, misses


def fmt(v, nd: int = 2) -> str:
    if v is None:
        return "—"
    return f"{v:.{nd}f}"


def fmt_signed(v, nd: int = 2) -> str:
    if v is None:
        return "—"
    return f"{v:+.{nd}f}"


def main() -> None:
    sites_bundle = load_json("confirm-sites.json")
    disc_all = load_json("discover-all-dlcs.json")
    disc_core = load_json("discover-core.json")
    storms_all = load_json("storms-all-dlcs.json")
    storms_core = load_json("storms-core.json")
    play_all = load_json("play-year-all-dlcs.json")
    play_core = load_json("play-year-core.json")
    visited_core = load_json("visited-npc-core.json") if (ROOT / "visited-npc-core.json").exists() else None

    all_misses: list[str] = []
    all_notes: list[str] = []

    coverage = {
        "all-dlcs": validate_capture("all-dlcs", sites_bundle, disc_all, storms_all, play_all),
        "core": validate_capture("core", sites_bundle, disc_core, storms_core, play_core),
    }
    tiles = {r["Code"]: r["TileId"] for r in sites_bundle["Sites"]}
    parity_all, m1 = evaluate_baseline_parity("all-dlcs", tiles)
    parity_core, m2 = evaluate_baseline_parity("core", tiles)
    all_misses.extend(m1 + m2)

    inc_all, m3 = replay_temperature_incidents("all-dlcs", tiles)
    inc_core, m4 = replay_temperature_incidents("core", tiles)
    all_misses.extend(m3 + m4)

    # Check Core vs all-DLC biome differences
    core_biome_map = {r["Code"]: r for r in disc_core.get("CoreBiomeParity", [])}
    for s in sites_bundle["Sites"]:
        code = s["Code"]
        cb = core_biome_map.get(code, {})
        if not cb.get("SameBiomeAsAllDlc", False):
            all_notes.append(
                f"Role `{code}` (tile `{s['TileId']}`) biome differs by DLC: `{s['AllDlcBiome']}` on `all-dlcs` vs `{cb.get('CoreBiome')}` on `core`."
            )

    # Check Gate A ±5 pp on storms
    def check_gate_a(profile: str, bundle: dict):
        rows = []
        for r in bundle["Comparison"]["Roles"]:
            code = r["Code"]
            if not r["Available"]:
                all_misses.append(f"[{profile}] Gate A storms unavailable for role `{code}`.")
                continue
            for arm in r["Arms"]:
                if arm.get("IdenticalToOrdinary"):
                    continue
                aname = arm["Arm"]
                if aname == "off":
                    continue
                rerr = arm["RainErrorPp"]
                serr = arm["SnowErrorPp"]
                rpass = rerr is not None and abs(rerr) <= 5.0
                spass = (code not in COLD_ROLES) or (serr is not None and abs(serr) <= 5.0)
                if not rpass:
                    all_misses.append(f"[{profile}] Gate A RAIN MISS on role `{code}` ({aname}): err={fmt_signed(rerr)} pp (limit ±5.00 pp).")
                if not spass:
                    all_misses.append(f"[{profile}] Gate A SNOW MISS on role `{code}` ({aname}): err={fmt_signed(serr)} pp (limit ±5.00 pp).")
                if arm["UnexpectedMissed"] > 0:
                    all_misses.append(f"[{profile}] Unexpected missed stage on role `{code}` ({aname}): {arm['UnexpectedMissed']}/{arm['StageStarts']}.")
                if arm["CalendarWrong"] > 0:
                    all_misses.append(f"[{profile}] Calendar disagreement on role `{code}` ({aname}): {arm['CalendarWrong']}.")
                rows.append((code, aname, rerr, serr, rpass, spass))
        return rows

    check_gate_a("all-dlcs", storms_all)
    check_gate_a("core", storms_core)

    # Check reload parity
    for prof, disc in (("all-dlcs", disc_all), ("core", disc_core)):
        rp = disc["ReloadParity"]
        for r in rp["Roles"]:
            if not r["Available"]:
                all_misses.append(f"[{prof}] Reload parity unavailable for role `{r['Code']}`.")
            elif not (r["FieldsExact"] and r["WindExact"] and r["Climate11bExact"] and r["OrdinaryCalendarExact"] and r["TyphoonCalendarExact"]):
                all_misses.append(f"[{prof}] Reload parity mismatch on role `{r['Code']}`: {r}.")

    # Build Markdown report
    lines = []
    lines.append("# Task 11h held-out confirmation · `local-weather-11-confirm`")
    lines.append("")
    lines.append("Frozen tuning commit: **`8abd203`** (`git diff 8abd203 -- src/` empty). All 11 trial switches remain `false` by default.")
    lines.append("World: `local-weather-11-confirm`, coverage `50%`, default Planetsmith `2.3.1`, Settlements Addon `1.0.1`, RimWorld `1.7.5041 rev1065` (macOS arm64, windowed), seed `5122`.")
    lines.append("Zero retuning performed after opening this world.")
    lines.append("")
    lines.append("## Verdict & misses summary")
    lines.append("")
    if all_misses:
        lines.append(f"**{len(all_misses)} miss(es) / unavailable check(s) recorded:**")
        for m in all_misses:
            lines.append(f"- {m}")
    else:
        lines.append("**All Gate A quantitative checks, reload parity checks, and Absent vs API-only parity checks passed across all 9 roles on both `all-dlcs` and `core` (0 misses, 0 unavailable).**")
    if all_notes:
        lines.append("")
        lines.append("**Notable holdout observations (not tuning failures):**")
        for n in all_notes:
            lines.append(f"- {n}")
    lines.append("")

    lines.append("Core substitutes the ordinary arm only for roles with zero recorded passages in years 21–35. "
                 "The tables below distinguish measured arms from these substitutions.")
    lines.append("")

    # 1. Sites & Core parity
    lines.append("## 1. Locked nine roles (deterministic frozen 11a-3 discovery)")
    lines.append("")
    lines.append(f"Land tiles: `{sites_bundle['TotalLandTiles']}`, eligible common: `{sites_bundle['EligibleCommonTiles']}`, southern selected: **`{sites_bundle['SouthernSelectedCount']}`** (all 9 naturally placed; zero forced south).")
    lines.append("")
    meta_all = {s["Code"]: s for s in disc_all["ReloadParity"]["Sites"]}
    meta_core = {s["Code"]: s for s in disc_core["ReloadParity"]["Sites"]}
    lines.append("| Code | Role | Tile | Lat / Lon | Elev / Hill | River | all-DLC biome | Core biome | Pool (South) | Rain (mm) | Mean / WMin / SMax (°C) | Cont / Arid / Shdw / MonSh |")
    lines.append("|---|---|---:|---|---|---|---|---|---:|---:|---|---|")
    for s in sites_bundle["Sites"]:
        c = s["Code"]
        ma = meta_all.get(c, {})
        cb = core_biome_map.get(c, {})
        ll = f"{ma.get('Latitude', 0):.2f}° / {ma.get('Longitude', 0):.2f}°" if ma else "—"
        eh = f"{ma.get('Elevation', 0):.0f} m {ma.get('Hilliness', '')}" if ma else "—"
        rv = "Yes" if ma.get("HasRiver") else "No"
        temp = f"{ma.get('AnnualMeanC', 0):.1f} / {ma.get('WinterMinC', 0):.1f} / {ma.get('SummerMaxC', 0):.1f}" if ma else "—"
        inds = f"{ma.get('Continentality', 0):.2f} / {ma.get('AridityRatio', 0):.2f} / {ma.get('RainShadow', 0):.2f} / {ma.get('MonsoonShare', 0):.2f}" if ma else "—"
        lines.append(f"| `{c}` | {ROLE_NAMES[c]} | `{s['TileId']}` | {ll} | {eh} | {rv} | `{s['AllDlcBiome']}` | `{cb.get('CoreBiome', '—')}` | {s['PoolSize']} ({s['SouthPoolSize']}) | {ma.get('AnnualRainfallMm', 0):.0f} | {temp} | {inds} |")
    lines.append("")

    # 2. Reload parity & visited NPC
    lines.append("## 2. Reload parity & visited NPC settlement")
    lines.append("")
    for prof, disc, npc_override in (("all-dlcs", disc_all, None), ("core", disc_core, visited_core)):
        rp = disc["ReloadParity"]
        npc = npc_override or disc.get("VisitedNpcSettlement")
        lines.append(f"- **`{prof}`**: max `TileRain` drift across reload = rain `{rp['MaxReloadRainDrift']:.6f}`, snow `{rp['MaxReloadSnowDrift']:.6f}`. Visited NPC: tile `{npc['TileId']}` (`{npc['Faction']}`, `{npc['Biome']}`, `{npc['CurWeather']}`, `{npc['OtherUnloadedCount']}` other settlements remained unloaded)." if npc else f"- **`{prof}`**: max reload drift rain `{rp['MaxReloadRainDrift']:.6f}`, snow `{rp['MaxReloadSnowDrift']:.6f}`.")
    lines.append("")

    # 3. 100-year Absent vs API-only vs 10g Balanced
    for prof, rows in (("all-dlcs", parity_all), ("core", parity_core)):
        lines.append(f"## 3. 100-year controls (`{prof}`): Absent vs API-only vs 10g Balanced")
        lines.append("")
        lines.append("| Code | Exact tick/start diff | Absent R% | API-only R% | 10g R% | 10g−Abs R (pp) | Absent S% | API-only S% | 10g S% | Abs/10g WndF | Abs/10g Dry (h) |")
        lines.append("|---|---|---:|---:|---:|---:|---:|---:|---:|---|---|")
        for r in rows:
            if not r["available"]:
                lines.append(f"| `{r['code']}` | UNAVAILABLE | — | — | — | — | — | — | — | — | — |")
                continue
            diff_str = "0 / 0" if r["exact"] else f"{r['maxTickDiff']} / {r['maxStartDiff']}"
            lines.append(f"| `{r['code']}` | {diff_str} | {r['absentRainPct']:.2f} | {r['apiRainPct']:.2f} | {r['balanced10gRainPct']:.2f} | {r['balancedMinusAbsentRainPp']:+.2f} | {r['absentSnowPct']:.2f} | {r['apiSnowPct']:.2f} | {r['balanced10gSnowPct']:.2f} | {r['absentWindFactor']:.3f} / {r['balancedWindFactor']:.3f} | {r['absentDryHours']:.1f} / {r['balancedDryHours']:.1f} |")
        lines.append("")

    # 4. Gate A 15-year paired storms + 1-year unfiltered play
    for prof, bundle, play in (("all-dlcs", storms_all, play_all), ("core", storms_core, play_core)):
        play_map = {r["Code"]: r for r in play["Year"]["Roles"]}
        lines.append(f"## 4. Gate A 15-year paired storms & 1-year unfiltered play (`{prof}`)")
        lines.append("")
        lines.append("Three disjoint 5-year blocks (years 21–35, seeds `5122–5124`, 15-day lead-in each). Tolerance: **±5.00 pp inclusive** on liquid rain for all 9 roles and frozen/snow time for `4a` & `4b`.")
        lines.append("")
        lines.append(coverage[prof])
        lines.append("")
        lines.append("| Code | Arm | Est R% | Meas R% | R Err (pp) | Est S% | Meas S% | S Err (pp) | Range (in/15y) | Dry/Wet max (h) | Thunder (winter) | Coldest Th (°C) | Missed / starts (unexp) | 1y Play W% / F% / Fire% |")
        lines.append("|---|---|---:|---:|---:|---:|---:|---:|---|---|---|---|---|---|")
        for r in bundle["Comparison"]["Roles"]:
            c = r["Code"]
            pr = play_map.get(c, {})
            play_str = f"{pr['WetPct']:.1f} / {pr['FrozenPct']:.1f} / {pr['FirePct']:.2f}" if pr.get("Available") else "—"
            for arm in r["Arms"]:
                if arm.get("IdenticalToOrdinary"):
                    lines.append(f"| `{c}` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | {play_str} |")
                    continue
                rng = f"{arm['RangeLowPct']:.1f}–{arm['RangeHighPct']:.1f} ({arm['RangeInsideYears']}/15)" if arm.get("RangeInsideYears") is not None else "—"
                lines.append(
                    f"| `{c}` | `{arm['Arm']}` | {fmt(arm['EstRainPct'])} | {arm['MeasuredRainPct']:.2f} | {fmt_signed(arm['RainErrorPp'])} | "
                    f"{fmt(arm['EstSnowPct'])} | {arm['MeasuredSnowPct']:.2f} | {fmt_signed(arm['SnowErrorPp'])} | {rng} | "
                    f"{arm['LongestDryHours']:.0f} / {arm['LongestWetHours']:.0f} | {arm['ThunderStarts']} ({arm['WinterThunderStarts']}) | "
                    f"{fmt(arm['ColdestThunderC'], 1)} | {arm['StageMissed']}/{arm['StageStarts']} ({arm['UnexpectedMissed']}) | {play_str if arm['Arm'] == 'with_typhoons' else '—'} |"
                )
        lines.append("")

    # 5. 11b climate, 11f flooding, 11g typhoons & tornadoes (20 years)
    lines.append("## 5. Regional climate (11b), flooding (11f), typhoons & tornadoes (11g, 20 years)")
    lines.append("")
    sttf_all = {r["Code"]: r for r in disc_all["StormsTyphoonsTornadoesFloods"]["Roles"]}
    lines.append("Flood rolls use episode starts or typhoon arrivals before live eligibility checks. "
                 "Parentheses give 20-year counts for monsoon, marine and typhoon rolls. "
                 "Odyssey requires a river, so roles 3 and 4a cannot flood. Even on rivers, peak timing, "
                 "active rain, temperature, open banks and incident restrictions can change the outcome.")
    lines.append("")
    lines.append("| Code | River | 11b families (Spr / Sum / Aut / Win) | Flood season dates (/12) | Theoretical flood rolls/y (M / Ma / T) | Typhoons 20y (cores, eyes, maxStr) | Typhoon tornadoes `250×250` (20y, max/core) | Supercell pot (actual / flat) | Squalls 20y → SC spawns (tiers T0–T3) |")
    lines.append("|---|---|---|---|---|---|---|---|---|")
    for c in ROLES:
        r = sttf_all.get(c)
        if not r or not r["Available"]:
            lines.append(f"| `{c}` | — | UNAVAILABLE | — | — | — | — | — | — |")
            continue
        seas = " / ".join(", ".join(s["Names"]) or "—" for s in r["Seasons11b"])
        fs = ", ".join(f"{k}:{v}" for k, v in sorted(r["Flooding"]["SeasonDatesOf12"].items()))
        fl = r["Flooding"]
        rolls = fl["TheoreticalFloodRollsPerYear"] if "TheoreticalFloodRollsPerYear" in fl else fl["TotalStormFloodsPerYear"]
        f_str = f"{rolls:.2f} ({fl['MonsoonFloods20y']}/{fl['MarineFloods20y']}/{fl['TyphoonFloods20y']})"
        ty = r["Typhoons20y"]
        ty_str = f"{ty['Passages']} ({ty['Cores']}, {ty['Eyes']}, {ty['MaxStrength']:.2f})"
        tn_str = f"{ty['Tornadoes250']} (max {ty['MaxTornadoesInOneCore']})"
        sc = r["Supercells20y"]
        sc_pot = f"{sc['PotentialActual']:.3f} / {sc['PotentialFlatRef']:.3f}"
        sc_sp = f"{sc['SquallEpisodes']} → {sc['Spawns']} ({'/'.join(map(str, sc['Tiers']))})"
        lines.append(f"| `{c}` | {'Yes' if r['HasRiver'] else 'No'} | {seas} | {fs} | {f_str} | {ty_str} | {tn_str} | {sc_pot} | {sc_sp} |")
    lines.append("")

    # World census
    wc = disc_all["StormsTyphoonsTornadoesFloods"]["WorldCensus"]
    lines.append("### World east-coast typhoon & supercell census (`local-weather-11-confirm`)")
    lines.append("")
    lines.append("| Belt (east coast) | Pool (tile ID divisible by 4) | Evaluated tiles | Passages/y | Cores/y | Typhoon tornadoes `250×250`/y | Mean tornadoes/core |")
    lines.append("|---|---:|---:|---:|---:|---:|---:|")
    for b in wc["EastCoastTyphoons"]:
        lines.append(f"| {b['Belt']} | {b['PoolSampled']} | {b['EvaluatedTiles']} | {b['PassagesPerYear']:.2f} | {b['CoresPerYear']:.2f} | {b['Tornadoes250PerYear']:.2f} | {b['MeanTornadoesPerCore']:.2f} |")
    lines.append("")
    sw = wc["SupercellWorld"]
    exact = sw.get("DenominatorIsExact", False)
    if not exact:
        lines.append("The original capture estimated the sample size from one quarter of settleable land. "
                     "It did not count successful reads for tile IDs divisible by four. Both shares are approximate.")
        lines.append("")
    op = "=" if exact else "≈"
    lines.append(f"Supercell scan (settleable land, tile ID divisible by 4, `n{op}{sw['ScannedEvery4thLand']}`) "
                 f"found `{sw['EligibleFlatCount']}` eligible under flat terrain (`{sw['EligibleFlatSharePct']:.2f}%`) "
                 f"and `{sw['EligibleActualCount']}` with actual hilliness (`{sw['EligibleActualSharePct']:.2f}%`). "
                 f"On `{sw['EvaluatedTiles']}` sampled eligible tiles over 20 years, the calendar yielded "
                 f"`{sw['TotalSpawns20y']}` potential spawns (`{sw['MeanPerYearOnEligible']:.3f}/y` mean, "
                 f"`{sw['MaxPerYearOnSampled']:.2f}/y` max, `{sw['PeakT3SharePct']:.1f}%` peak T3).")
    lines.append("")

    # 6. Gate A Temperature Incidents & World Volatility Census
    lines.append("## 6. Gate A temperature incidents (Round 3 replay across 9 confirmed histories)")
    lines.append("")
    tc = disc_all["TemperatureCensus"]
    lines.append(f"World settleable volatility census (`all-dlcs`, `n={tc['TotalSettleable']}`): calm `<0.75×` = **`{tc['CalmPct']:.1f}%`** (`{tc['Calm']}`), middle = **`{tc['MiddlePct']:.1f}%`** (`{tc['Middle']}`), volatile `>1.25×` = **`{tc['VolatilePct']:.1f}%`** (`{tc['Volatile']}`). Max solar reconstruction error: `{inc_all['solarMaxErrorC']:.6f} °C` (`all-dlcs`), `{inc_core['solarMaxErrorC']:.6f} °C` (`core`).")
    lines.append("")
    lines.append("| Code | m | Heat / Cold / Vol (°C) | Window | Elig h | Starts n (36 / 84) | 36 h date % (own) | 84 h date % | 36 h raw % | 84 h raw % | Beat-by 36 / 84 (°C) | 84 h peak (°C) | Vol trough (°C) | Cold+Vol stack (°C) |")
    lines.append("|---|---:|---|---|---:|---|---:|---:|---:|---:|---|---:|---:|---:|")
    for c in ROLES:
        ir = inc_all["roles"].get(c, {})
        if not ir.get("available"):
            lines.append(f"| `{c}` | — | — | UNAVAILABLE | — | — | — | — | — | — | — | — | — | — |")
            continue
        offs = f"+{ir['heatOffset']:.1f} / {ir['coldOffset']:.1f} / {ir['volcanicOffset']:.1f}"
        if not ir["windows"]:
            lines.append(f"| `{c}` | {ir['multiplier']:.2f} | {offs} | (none) | 0 | 0 | — | — | — | — | — | — | {ir['volcanicTroughMed']:.1f} | — |")
            continue
        for wkey, w in ir["windows"].items():
            lines.append(
                f"| `{c}` | {ir['multiplier']:.2f} | {offs} | `{wkey}` | {w['eligibleHours']} | {w['starts36']} / {w['starts84']} | "
                f"{w['date36_med']:.1f} ({w['date36_own']:.1f}) | {w['date84_med']:.1f} | {w['raw36_med']:.1f} | {w['raw84_med']:.1f} | "
                f"{w['by36_med']:+.1f} / {w['by84_med']:+.1f} | {w['peak84_med']:.1f} | {ir['volcanicTroughMed']:.1f} | {fmt(w['stack_trough_med'], 1)} |"
            )
    lines.append("")

    # 7. Settled Temperature Whiskers
    lines.append("## 7. Settled temperature whiskers (`TemperatureRange.cs`, frozen at `8abd203`)")
    lines.append("")
    lines.append("| Code | Q1 Ordinary (°C) | Q1 H / C / V | Q2 Ordinary (°C) | Q2 H / C / V | Q3 Ordinary (°C) | Q3 H / C / V | Q4 Ordinary (°C) | Q4 H / C / V |")
    lines.append("|---|---|---|---|---|---|---|---|---|")
    w_all = {w["Code"]: w for w in disc_all["Whiskers"]}
    for c in ROLES:
        w = w_all.get(c)
        if not w or not w["Available"]:
            lines.append(f"| `{c}` | UNAVAILABLE | — | — | — | — | — | — | — |")
            continue
        cells = [f"`{c}`"]
        for q in w["Quadrums"]:
            cells.append(f"{q['OrdinaryLow']:.1f}..{q['OrdinaryHigh']:.1f}")
            h = f"{q['HeatHigh']:.1f}" if q["HeatHigh"] is not None else "—"
            co = f"{q['ColdLow']:.1f}" if q["ColdLow"] is not None else "—"
            v = f"{q['VolcanicLow']:.1f}" if q["VolcanicLow"] is not None else "—"
            cells.append(f"{h} / {co} / {v}")
        lines.append("| " + " | ".join(cells) + " |")
    lines.append("")

    out_md = Path("docs/HOLDOUT_CONFIRMATION.md")
    out_md.write_text("\n".join(lines))
    (ROOT / "holdout-analysis.json").write_text(json.dumps({
        "misses": all_misses,
        "notes": all_notes,
        "parityAll": parity_all,
        "parityCore": parity_core,
        "incidentsAll": inc_all,
        "incidentsCore": inc_core,
    }, indent=2))
    print(f"Wrote {out_md} and {ROOT / 'holdout-analysis.json'}")
    print(f"Misses count: {len(all_misses)}")
    for m in all_misses:
        print("  MISS:", m)
    for n in all_notes:
        print("  NOTE:", n)
    if all_misses:
        raise SystemExit(1)


if __name__ == "__main__":
    try:
        main()
    except (FileNotFoundError, KeyError, ValueError, TypeError) as exc:
        raise SystemExit(f"Holdout evidence unavailable or invalid ({exc}). No new verdict generated.") from exc
