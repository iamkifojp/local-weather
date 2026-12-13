#!/usr/bin/env python3
"""Compare paired-world settlement parity snapshots from control and treatment runs."""

import argparse
import json
from pathlib import Path
import sys


def first_world_diff(a: dict, b: dict) -> str | None:
    scalar_keys = (
        "Seed",
        "Coverage",
        "TilesCount",
        "LandTileCount",
        "TemperateForestTileCount",
        "BiomeDigestSha256",
        "RainfallDigestSha256",
        "TemperatureDigestSha256",
        "SampledSeasonalDigestSha256",
    )
    for key in scalar_keys:
        if a.get(key) != b.get(key):
            return f"{key}: {a.get(key)!r} != {b.get(key)!r}"

    sa = a.get("NpcSettlements", [])
    sb = b.get("NpcSettlements", [])
    if len(sa) != len(sb):
        return f"NpcSettlements count: {len(sa)} != {len(sb)}"
    for i, (xa, xb) in enumerate(zip(sa, sb)):
        if xa != xb:
            return (
                f"NpcSettlements[{i}] (id={xa.get('Id')}, faction={xa.get('FactionDef')}, "
                f"tile={xa.get('TileId')}) != ({xb.get('Id')}, {xb.get('FactionDef')}, {xb.get('TileId')})"
            )

    da = a.get("SampledDesirability", [])
    db = b.get("SampledDesirability", [])
    if len(da) != len(db):
        return f"SampledDesirability count: {len(da)} != {len(db)}"
    for i, (xa, xb) in enumerate(zip(da, db)):
        if xa != xb:
            return f"SampledDesirability[{i}] tile {xa.get('TileId')}: {xa!r} != {xb!r}"

    return None


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--control", required=True, type=Path)
    parser.add_argument("--treatment", required=True, type=Path)
    parser.add_argument("--label", default="control vs treatment")
    parser.add_argument("--require-temperature", action="store_true",
                        help="fail unless the treatment worlds had Local Weather's day-night change active")
    args = parser.parse_args()

    control = json.loads(args.control.read_text(encoding="utf-8"))
    treatment = json.loads(args.treatment.read_text(encoding="utf-8"))

    if control.get("GameVersion") != treatment.get("GameVersion"):
        print(
            f"FAIL [{args.label}] GameVersion mismatch: {control.get('GameVersion')} != {treatment.get('GameVersion')}",
            file=sys.stderr,
        )
        return 1

    c_modes = {m["Mode"]: m for m in control.get("Modes", [])}
    t_modes = {m["Mode"]: m for m in treatment.get("Modes", [])}
    if set(c_modes) != set(t_modes):
        print(
            f"FAIL [{args.label}] Mode sets differ: {sorted(c_modes)} != {sorted(t_modes)}",
            file=sys.stderr,
        )
        return 1

    print(
        f"=== Parity comparison: {args.label} "
        f"(control LW={control.get('LocalWeatherLoaded')}, treatment LW={treatment.get('LocalWeatherLoaded')}, "
        f"LM={treatment.get('LocationMattersLoaded')}) ==="
    )

    for mode_name in c_modes:
        cm = c_modes[mode_name]
        tm = t_modes[mode_name]
        if not cm.get("RepeatabilityVerified") or not tm.get("RepeatabilityVerified"):
            print(f"FAIL [{args.label}] RepeatabilityVerified is false in mode {mode_name}", file=sys.stderr)
            return 1

        cw = cm.get("Worlds", [])
        tw = tm.get("Worlds", [])
        if len(cw) != len(tw):
            print(f"FAIL [{args.label}] World count mismatch in mode {mode_name}: {len(cw)} != {len(tw)}", file=sys.stderr)
            return 1

        for wa, wb in zip(cw, tw):
            diff = first_world_diff(wa, wb)
            if diff is not None:
                print(
                    f"FAIL [{args.label}] mode={mode_name} seed={wa.get('Seed')}: {diff}",
                    file=sys.stderr,
                )
                return 1
            change = wb.get("LargestDayNightChange", 0.0)
            if args.require_temperature and change < 0.5:
                print(f"FAIL [{args.label}] mode={mode_name} seed={wa['Seed']}: day-night change was not active ({change})",
                      file=sys.stderr)
                return 1
            print(
                f"  MATCH mode={mode_name} seed={wa['Seed']} tiles={wa['TilesCount']} "
                f"npc={len(wa['NpcSettlements'])} desSamples={len(wa['SampledDesirability'])} "
                f"biome={wa['BiomeDigestSha256'][:12]} rain={wa['RainfallDigestSha256'][:12]} "
                f"temp={wa['TemperatureDigestSha256'][:12]} seasonal={wa['SampledSeasonalDigestSha256'][:12]} "
                f"dayNightChange={change:.3f}"
            )

    print(f"PASS [{args.label}] 100% parity verified across {len(c_modes)} mode(s).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
