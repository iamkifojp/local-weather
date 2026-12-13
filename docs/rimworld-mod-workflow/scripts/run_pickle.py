#!/usr/bin/env python3
"""Run a selected Pickle suite in an isolated RimWorld profile."""

import argparse
import json
from pathlib import Path
import subprocess
import sys
import tempfile


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--game", required=True, type=Path, help="RimWorld executable")
    parser.add_argument("--profile", required=True, type=Path, help="isolated save-data folder")
    parser.add_argument("--reports", required=True, type=Path, help="parent for fresh run directories")
    parser.add_argument("--filter", required=True, help="Pickle scenario filter")
    parser.add_argument("--mode", choices=("fast", "watch"), default="fast", help="Pickle runner mode")
    parser.add_argument("--minutes", type=int, default=20, help="Pickle watchdog in minutes")
    parser.add_argument("--scenario-seconds", type=int, help="override Pickle's per-scenario watchdog in seconds")
    parser.add_argument("--seed", type=int)
    parser.add_argument("--expected-skips", type=int, default=0)
    args = parser.parse_args()

    game = args.game.expanduser().resolve()
    profile = args.profile.expanduser().resolve()
    if not game.is_file():
        parser.error(f"RimWorld executable not found at {game}")
    if not (profile / "Config" / "ModsConfig.xml").is_file():
        parser.error(f"prepare the isolated ModsConfig.xml under {profile / 'Config'} first")
    if not args.filter.strip() or args.minutes < 1 or args.expected_skips < 0:
        parser.error("supply a filter, positive watchdog and nonnegative expected skip count")
    if args.scenario_seconds is not None and args.scenario_seconds < 1:
        parser.error("supply a positive per-scenario watchdog")

    reports = args.reports.expanduser().resolve()
    reports.mkdir(parents=True, exist_ok=True)
    run_dir = Path(tempfile.mkdtemp(prefix="pickle-", dir=reports))
    report_dir = run_dir / "pickle-reports"
    command = [
        str(game),
        f"-savedatafolder={profile}",
        f"-pickle-run={args.filter}",
        f"-pickle-report-dir={report_dir}",
        "-pickle-no-browser",
        f"-pickle-mode={args.mode}",
        f"-pickle-run-timeout={args.minutes}",
    ]
    if args.seed is not None:
        command.append(f"-pickle-seed={args.seed}")
    if args.scenario_seconds is not None:
        command.append(f"-pickle-scenario-timeout={args.scenario_seconds}")

    print(f"Profile {profile}\nRun directory {run_dir}", flush=True)
    try:
        with (run_dir / "stdout.log").open("wb") as log:
            result = subprocess.run(
                command,
                stdout=log,
                stderr=subprocess.STDOUT,
                timeout=args.minutes * 60 + 60,
                check=False,
            )
    except subprocess.TimeoutExpired:
        print("RimWorld exceeded the outer timeout.", file=sys.stderr)
        return 2
    except OSError as error:
        print(f"Could not start RimWorld: {error}", file=sys.stderr)
        return 2

    try:
        summary = json.loads((report_dir / "summary.json").read_text(encoding="utf-8"))
        total, passed, failed, skipped, flaky = (
            summary[key] for key in ("total", "passed", "failed", "skipped", "flaky")
        )
        scenarios = summary["scenarios"]
        exit_reason = summary["exitReason"]
        counts = (total, passed, failed, skipped, flaky)
        if any(type(count) is not int or count < 0 for count in counts):
            raise ValueError("invalid scenario counts")
        if (
            not isinstance(scenarios, list)
            or any(not isinstance(scenario, dict) for scenario in scenarios)
            or len(scenarios) != total
            or passed + failed + skipped != total
        ):
            raise ValueError("incomplete scenario results")
    except (OSError, ValueError, KeyError, TypeError) as error:
        print(f"No usable Pickle summary (game exit {result.returncode}): {error}", file=sys.stderr)
        return 2

    print(
        f"{passed}/{total} passed, {failed} failed, {skipped} skipped, {flaky} flaky "
        f"(Pickle {exit_reason}, game exit {result.returncode})"
    )
    for scenario in scenarios:
        if scenario.get("outcome") != "Passed":
            detail = " | ".join(
                str(scenario[key]) for key in ("failingStep", "failureMessage") if scenario.get(key)
            )
            print(f"  {scenario.get('outcome')} {scenario.get('name')} {detail}".rstrip())

    if skipped != args.expected_skips:
        print(f"Expected {args.expected_skips} skipped scenarios.", file=sys.stderr)
    print("Review stdout.log and the profile's game log for startup errors and mod warnings.")
    return 0 if (
        result.returncode == 0
        and exit_reason == "passed"
        and passed > 0
        and failed == flaky == 0
        and skipped == args.expected_skips
    ) else 1


if __name__ == "__main__":
    sys.exit(main())
