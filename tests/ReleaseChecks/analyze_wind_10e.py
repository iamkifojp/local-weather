"""Verify and summarize Task 10e balance, presets, reliability, controls, DBH and VFE Power evidence.

Usage: python3 tests/ReleaseChecks/analyze_wind_10e.py .local/wind/10e-balance
"""
import csv
import json
import math
import sys
from collections import defaultdict
from pathlib import Path
from statistics import mean, median

SEEDS = [
    "local-weather-10e-balance-01",
    "local-weather-10e-balance-02",
    "local-weather-10e-balance-03",
]
CORE_ARCHETYPES = {
    "doldrums",
    "horse_latitudes",
    "trade_winds",
    "westerlies_stormtrack",
    "sea_facing_coast",
    "leeward_coast",
    "strong_monsoon",
    "inland_plain",
}
PRESET_ARMS = [
    ("off", 0.00),
    ("api_only", 0.00),
    ("gentle", 0.05),
    ("balanced", 0.10),
    ("slider_15", 0.15),
    ("realistic", 0.20),
    ("extreme", 0.30),
]


def low_band(pct: float) -> str:
    if pct < 10.0:
        return "<10%"
    if pct < 25.0:
        return "10-25%"
    return ">=25%"


def load_csv(path: Path) -> list[dict[str, str]]:
    with path.open(newline="") as fh:
        return list(csv.DictReader(fh))


def analyze(root: Path) -> int:
    lines: list[str] = []
    errors: list[str] = []

    def out(msg: str = "") -> None:
        lines.append(msg)
        print(msg)

    def fail(msg: str) -> None:
        errors.append(msg)
        out(f"FAIL: {msg}")

    out("=== 10e Balance & Preset Ladder (3 Fresh Worlds) ===")
    all_rows: list[dict[str, str]] = []
    site_count = 0
    southern_sites = 0

    for seed in SEEDS:
        fx_path = root / f"fixtures-{seed}.json"
        bal_path = root / f"balance-{seed}.csv"
        sld_path = root / f"sliders-{seed}.csv"
        if not (fx_path.exists() and bal_path.exists() and sld_path.exists()):
            fail(f"Missing 10e balance artifacts for {seed}")
            continue
        fixtures = json.loads(fx_path.read_text())
        archs = {f["Archetype"] for f in fixtures}
        if not CORE_ARCHETYPES.issubset(archs):
            fail(f"{seed} missing core archetypes: {CORE_ARCHETYPES - archs}")
        site_count += len(fixtures)
        southern_sites += sum(1 for f in fixtures if float(f["Latitude"]) < 0.0)
        rows = load_csv(bal_path)
        all_rows.extend(rows)

        # Verify intermediate slider CSV
        for sr in load_csv(sld_path):
            if sr["ceilingPass"] != "True":
                fail(f"Slider ceiling fail on {seed} k={sr['strength']}: maxAbsRatioErr={sr['maxAbsRatioErr']}")

    out(f"Fresh worlds: {len(SEEDS)}, total frozen sites: {site_count} ({southern_sites} southern), balance rows: {len(all_rows)}")
    if site_count < 24:
        fail(f"Expected >= 24 sites across 3 worlds, got {site_count}")

    # Group by (seed, archetype, weatherMode, noiseVariant, phaseOffset)
    groups: dict[tuple, dict[str, dict[str, str]]] = defaultdict(dict)
    for r in all_rows:
        key = (r["seed"], r["archetype"], r["weatherMode"], r["noiseVariant"], r["phaseOffset"])
        groups[key][r["arm"]] = r

    expected_arms = {a for a, _ in PRESET_ARMS}
    for key, arms in groups.items():
        if set(arms) != expected_arms:
            fail(f"Incomplete arms for {key}: {set(arms)}")
            continue
        off_wh = float(arms["off"]["annualWh"])
        if not (math.isfinite(off_wh) and off_wh > 0):
            fail(f"Invalid off annualWh for {key}: {off_wh}")
            continue
        api_wh = float(arms["api_only"]["annualWh"])
        if abs(api_wh - off_wh) > 1e-6:
            fail(f"API-only != off for {key}: {api_wh} vs {off_wh}")
        for arm_name, k in PRESET_ARMS:
            if k <= 0:
                continue
            wh = float(arms[arm_name]["annualWh"])
            ratio_err = abs(wh / off_wh - 1.0)
            if ratio_err > k + 1e-12:
                fail(f"Ceiling breach {key} {arm_name} k={k}: err={ratio_err:.8f}")

    out(f"Grouped histories checked: {len(groups)} (expected {site_count * 5}). API-only == off and unrounded ceilings checked.")

    # Preset ladder summary (default noise, phase 0)
    for mode in ("fixed_clear", "live_weather"):
        out(f"\n--- Preset Ladder ({mode}, noiseVariant=0, phaseOffset=0, n={site_count} sites) ---")
        out("Arm       |  k   | AnnDelta% (min / med / max)   | WorstRepl% | MonsoonSpread (min/max) | LowOut% med | LullHr med | Cap% med | SF1000Hr med | SF1200Hr med")
        for arm_name, k in [("off", 0.0), ("gentle", 0.05), ("balanced", 0.10), ("realistic", 0.20), ("extreme", 0.30)]:
            sub = [r for r in all_rows if r["weatherMode"] == mode and r["noiseVariant"] == "0" and r["phaseOffset"] == "0" and r["arm"] == arm_name]
            if not sub:
                continue
            deltas = [float(r["annualDeltaPct"]) for r in sub]
            min_d = min(deltas)
            repl = (1.0 / (1.0 + min_d / 100.0) - 1.0) * 100.0 if min_d < 0 else 0.0
            mon = [float(r["quadrumSpreadPts"]) for r in sub if r["archetype"] == "strong_monsoon"]
            lows = [float(r["lowOutPct"]) for r in sub]
            lulls = [float(r["longestLullHrs"]) for r in sub]
            caps = [float(r["capPct"]) for r in sub]
            sf1000 = [float(r["sf1000Hrs"]) for r in sub]
            sf1200 = [float(r["sf1200Hrs"]) for r in sub]
            out(f"{arm_name:9} | {k:4.2f} | {min_d:+6.2f} / {median(deltas):+6.2f} / {max(deltas):+6.2f} | {repl:+9.2f}% | "
                f"{min(mon):5.2f} / {max(mon):5.2f}           | {median(lows):10.2f}% | {median(lulls):10.2f} | {median(caps):7.2f}% | "
                f"{median(sf1000):12.2f} | {median(sf1200):12.2f}")

    # Phase & noise sensitivity check (Balanced live_weather)
    out("\n--- Noise & Phase Sensitivity (live_weather, Balanced 10%) ---")
    for label, nv, po in [("default n0 p0", "0", "0"), ("alt n101 p0", "101", "0"), ("alt n202 p0", "202", "0"), ("phase n0 p125", "0", "125")]:
        sub = [r for r in all_rows if r["weatherMode"] == "live_weather" and r["noiseVariant"] == nv and r["phaseOffset"] == po and r["arm"] == "balanced"]
        deltas = [float(r["annualDeltaPct"]) for r in sub]
        out(f"  {label:14}: annualDelta% min={min(deltas):+.3f}, med={median(deltas):+.3f}, max={max(deltas):+.3f}")

    # Intermediate slider grid summary
    out("\n--- Intermediate Slider Grid (3 fresh worlds, all 5 histories/site) ---")
    sld_agg: dict[str, list[dict[str, str]]] = defaultdict(list)
    for seed in SEEDS:
        for r in load_csv(root / f"sliders-{seed}.csv"):
            sld_agg[r["strength"]].append(r)
    for k_str in sorted(sld_agg, key=float):
        rows = sld_agg[k_str]
        tot_h = sum(int(r["historiesChecked"]) for r in rows)
        min_d = min(float(r["minDeltaPct"]) for r in rows)
        max_d = max(float(r["maxDeltaPct"]) for r in rows)
        max_err = max(float(r["maxAbsRatioErr"]) for r in rows)
        ok = all(r["ceilingPass"] == "True" for r in rows)
        out(f"  k={k_str}: histories={tot_h}, delta=[{min_d:+.3f}%, {max_d:+.3f}%], maxAbsRatioErr={max_err:.6f} <= {float(k_str):.3f} ({'PASS' if ok else 'FAIL'})")

    # Reliability band hold-out check (calibrated on 10d worlds, evaluated on held-out 10e worlds)
    out("\n--- Reliability Band Hold-Out Check (Line 1258: <= 2.0 pp & 100% band match) ---")
    d10_dir = root.parent / "10d"
    if d10_dir.exists():
        # Calibrate simple linear predictor: lowOutPct ~ a + b * meanFactor from 10d live_weather vanilla/full
        train_x, train_y = [], []
        for p in sorted(d10_dir.glob("paired-*.csv")):
            for r in load_csv(p):
                if r["weatherMode"] == "live_weather" and r["arm"] in ("vanilla", "full"):
                    k_val = float(r["strength"])
                    # Approximate mean factor from annualDeltaPct (or 1.0 for vanilla)
                    eff = 1.0 + float(r["annualDeltaPct"]) / 100.0 if r["arm"] == "full" else 1.0
                    train_x.append(eff)
                    train_y.append(float(r["lowOutPct"]))
        mx, my = mean(train_x), mean(train_y)
        slope = sum((x - mx) * (y - my) for x, y in zip(train_x, train_y)) / max(1e-12, sum((x - mx) ** 2 for x in train_x))
        intercept = my - slope * mx

        max_ann_err = 0.0
        max_q_err = 0.0
        ann_band_miss = 0
        q_band_miss = 0
        ann_n = 0
        q_n = 0
        for r in all_rows:
            if r["weatherMode"] == "live_weather" and r["noiseVariant"] == "0" and r["phaseOffset"] == "0" and r["arm"] in ("off", "balanced", "extreme"):
                eff = 1.0 + float(r["annualDeltaPct"]) / 100.0
                pred = intercept + slope * eff
                obs = float(r["lowOutPct"])
                max_ann_err = max(max_ann_err, abs(pred - obs))
                if low_band(pred) != low_band(obs):
                    ann_band_miss += 1
                ann_n += 1
                for qcol in ("q0LowOutPct", "q1LowOutPct", "q2LowOutPct", "q3LowOutPct"):
                    qobs = float(r[qcol])
                    max_q_err = max(max_q_err, abs(pred - qobs))
                    if low_band(pred) != low_band(qobs):
                        q_band_miss += 1
                    q_n += 1
        publish_ok = max_ann_err <= 2.0 and max_q_err <= 2.0 and ann_band_miss == 0 and q_band_miss == 0
        out(f"  Calibrated on 10d (n={len(train_x)}): predLowOutPct = {intercept:.3f} + {slope:.3f} * effFactor")
        out(f"  Held-out 10e annual (n={ann_n}): maxErr={max_ann_err:.2f} pp, bandMiss={ann_band_miss}/{ann_n}")
        out(f"  Held-out 10e quadrums (n={q_n}): maxErr={max_q_err:.2f} pp, bandMiss={q_band_miss}/{q_n}")
        out(f"  10f recommendation: {'PUBLISH reliability bands' if publish_ok else 'OMIT reliability bands (exceeds 2 pp / band agreement bar)'}")
    else:
        out("  10d training folder not found; skipped hold-out calibration.")

    # Separate Absent vs Present controls
    out("\n=== Separate Absent vs Present Controls (ConsumerSmoke, 3 fresh worlds, 9 key sites) ===")
    abs_path = root / "controls-absent.csv"
    pres_path = root / "controls-present.csv"
    if not (abs_path.exists() and pres_path.exists()):
        fail("Missing controls-absent.csv or controls-present.csv")
    else:
        abs_rows = load_csv(abs_path)
        pres_rows = load_csv(pres_path)
        abs_clear_101 = {(r["seed"], r["archetype"]): float(r["annualWh"]) for r in abs_rows if r["weatherMode"] == "fixed_clear" and r["noiseVariant"] == "101"}
        abs_live_101 = {(r["seed"], r["archetype"]): float(r["annualWh"]) for r in abs_rows if r["weatherMode"] == "live_weather" and r["noiseVariant"] == "101"}
        max_api_diff = 0.0
        max_off_diff = 0.0
        for r in pres_rows:
            if r["weatherMode"] == "fixed_clear" and r["noiseVariant"] == "101":
                key = (r["seed"], r["archetype"])
                wh = float(r["annualWh"])
                if r["arm"] == "api_only":
                    d = abs(wh - abs_clear_101[key])
                    max_api_diff = max(max_api_diff, d)
                    if d > 1e-4:
                        fail(f"Absent vs API-only clear mismatch at {key}: {wh} vs {abs_clear_101[key]}")
                elif r["arm"] == "off":
                    d = abs(wh - abs_clear_101[key])
                    max_off_diff = max(max_off_diff, d)
                    if d > 1e-4:
                        fail(f"Absent vs Off clear mismatch at {key}: {wh} vs {abs_clear_101[key]}")
        out(f"  Cross-process fixed_clear (Perlin 101, n={len(abs_clear_101)}): max |API-only - Absent| = {max_api_diff:.6f} Wh, max |Off - Absent| = {max_off_diff:.6f} Wh")
        for arm in ("api_only", "off", "gentle", "balanced", "realistic", "extreme"):
            sub = [r for r in pres_rows if r["weatherMode"] == "live_weather_own_preset" and r["noiseVariant"] == "101" and r["arm"] == arm]
            deltas = [100.0 * (float(r["annualWh"]) / abs_live_101[(r["seed"], r["archetype"])] - 1.0) for r in sub]
            out(f"  live_weather_own_preset (Perlin 101) {arm:9} vs Absent: min={min(deltas):+.3f}%, med={median(deltas):+.3f}%, max={max(deltas):+.3f}%")

    # Live Equipment: Vanilla, DBH, VFE Power
    out("\n=== Live Equipment Checks (Vanilla, DBH, VFE Power) ===")
    for name in ("vanilla-live.json", "dbh-live.json", "vfe-live.json"):
        p = root / name
        if not p.exists():
            fail(f"Missing {name}")
        else:
            data = json.loads(p.read_text())
            out(f"  {name}: loaded OK (checks={len(data.get('checks', []))})")

    dbh_csv = root / "dbh-equipment.csv"
    if dbh_csv.exists():
        rows = load_csv(dbh_csv)
        out("  DBH full-year (live_weather, n0):")
        for arch in ("doldrums", "sea_facing_coast", "strong_monsoon"):
            sub = {r["arm"]: r for r in rows if r["archetype"] == arch and r["weatherMode"] == "live_weather" and r["noiseVariant"] == "0"}
            out(f"    {arch:16}: off={float(sub['off']['meanCapLDay']):.1f} L/d ({float(sub['off']['annualUncappedL']):.0f} L/yr), "
                f"bal={float(sub['balanced']['uncappedDeltaPct']):+.2f}% (wellCap2000 {float(sub['balanced']['wellCapDeltaPct']):+.2f}%), "
                f"ext={float(sub['extreme']['uncappedDeltaPct']):+.2f}% (wellCap2000 {float(sub['extreme']['wellCapDeltaPct']):+.2f}%)")
    else:
        fail("Missing dbh-equipment.csv")

    vfe_csv = root / "vfe-equipment.csv"
    if vfe_csv.exists():
        rows = load_csv(vfe_csv)
        out("  VFE Power side-by-side (live_weather):")
        for arch in ("doldrums", "sea_facing_coast", "strong_monsoon"):
            sub = {r["arm"]: r for r in rows if r["archetype"] == arch}
            ratio = float(sub["balanced"]["vfeToVanillaRatio"])
            expected_ratio = 5200.0 / 2300.0
            if abs(ratio - expected_ratio) > 1e-4:
                fail(f"VFE/Vanilla ratio mismatch on {arch}: {ratio} vs {expected_ratio}")
            out(f"    {arch:16}: ratio={ratio:.4f} (5200/2300={expected_ratio:.4f}), "
                f"bal={float(sub['balanced']['deltaPct']):+.2f}%, ext={float(sub['extreme']['deltaPct']):+.2f}%")
    else:
        fail("Missing vfe-equipment.csv")

    out(f"\n=== Verdict: {'PASS (0 errors)' if not errors else f'FAIL ({len(errors)} errors)'} ===")
    (root / "results.txt").write_text("\n".join(lines) + "\n")
    return 1 if errors else 0


if __name__ == "__main__":
    if len(sys.argv) != 2:
        print("Usage: analyze_wind_10e.py <10e-balance-dir>", file=sys.stderr)
        sys.exit(2)
    sys.exit(analyze(Path(sys.argv[1])))
