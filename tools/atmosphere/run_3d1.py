# SPDX-License-Identifier: GPL-3.0-or-later
"""Stage 3D-1 single-pass runner: actual 20-year tracks, checkpoint verification, and causal forecasts."""
from __future__ import annotations

from concurrent.futures import ProcessPoolExecutor
import json
from pathlib import Path
import pickle
from time import perf_counter
from typing import Any

from . import (
    births_3e as b,
    forecast_3d1 as fc,
    tracks_3a2 as t,
    trial_3c6 as t6,
)

# Worker globals populated once per process.
_W_ENV: Any = None
_W_BAND: Any = None
_W_RULES: Any = None
_W_LOWS: Any = None
_W_WAKES: Any = None


def _init_worker(wakes_path: str) -> None:
    global _W_ENV, _W_BAND, _W_RULES, _W_LOWS, _W_WAKES
    _W_ENV, _, _W_BAND, _W_RULES = fc.load_frozen_inputs()
    _W_LOWS = fc.build_low_index(_W_ENV, 0, 20, 40)
    with open(wakes_path, "rb") as g:
        _W_WAKES = pickle.load(g)


def _forecast_chunk(args: tuple[str, list[tuple[str, int, int, list[dict[str, Any]]]]]) -> dict[tuple[str, int], list[dict[str, Any]]]:
    method, items = args
    out: dict[tuple[str, int], list[dict[str, Any]]] = {}
    for sid, birth_tick, s_idx, issue_states in items:
        for st in issue_states:
            issue_tick = int(st["issue_tick"])
            kw = _W_LOWS.get(int(issue_tick // t.HOUR), [])
            wk = fc.filter_causal_wakes(_W_WAKES, issue_tick, s_idx)
            out[(sid, issue_tick)] = fc.issue_forecast(
                method, st, kw, wk, _W_ENV, _W_BAND, _W_RULES
            )
    return out


def main() -> None:
    t_start = perf_counter()
    fc.OUT.mkdir(parents=True, exist_ok=True)
    env, chances, band, rules = fc.load_frozen_inputs()

    t0 = perf_counter()
    lows = fc.build_low_index(env, 0, 20, 40)
    t_lows = perf_counter() - t0
    print(f"Loaded/built 2A low index ({len(lows)} hours) in {t_lows:.2f}s", flush=True)

    # Verify sample hour matches env._lows_by_h count and positions.
    for h_chk in (0, 1000, 14400):
        e_items = env._lows_by_h.get(h_chk, [])
        l_items = lows.get(h_chk, [])
        assert len(e_items) == len(l_items), (h_chk, len(e_items), len(l_items))

    # 1. Run actual 20-year solver (game years 0..19) with checkpoints at years 3 and 10.
    t0 = perf_counter()
    actual = fc.run_actual(
        env, chances, band, rules, b.TRIES["game"],
        first=0, years=20, warmup=40, checkpoint_years=(3, 10),
    )
    t_actual = perf_counter() - t0
    print(f"Actual 20-year run: {len(actual['paths'])} storms in {t_actual:.2f}s, log={actual['log']}", flush=True)

    # 2. Verify bit-for-bit parity against frozen births_3e.season on years 0..2.
    t0 = perf_counter()
    ref_paths, ref_log = b.season(
        env, chances, band, rules, b.TRIES["game"],
        first=0, years=3, calendar="game", warmup=40, storm_band=t6.Taper,
    )
    y0_2_actual = {k: v for k, v in actual["paths"].items() if actual["meta"][k]["birth_year"] < 3}
    parity_y0_2 = (repr(ref_paths) == repr(y0_2_actual))
    assert parity_y0_2, "ActualSolver years 0..2 did not match births_3e.season bit-for-bit!"
    print(f"Frozen 3C-6 parity check (years 0..2, {len(ref_paths)} storms): EXACT ({perf_counter()-t0:.2f}s)", flush=True)

    # 3. Verify derived checkpoint reload determinism at years 3 and 10 (evict & resume).
    ckpt_checks: dict[str, Any] = {}
    for cy in (3, 10):
        resumed = fc.run_actual(
            env, chances, band, rules, b.TRIES["game"],
            first=0, years=cy + 1, warmup=40, checkpoint_in=actual["checkpoints"][cy],
            record_wake_archive=False,
        )
        cont_y = {k: v for k, v in actual["paths"].items() if actual["meta"][k]["birth_year"] == cy}
        res_y = {k: v for k, v in resumed["paths"].items() if resumed["meta"][k]["birth_year"] == cy}
        exact = (repr(cont_y) == repr(res_y))
        assert exact, f"Checkpoint reload mismatch at year {cy}!"
        ckpt_checks[f"year_{cy}"] = dict(n_storms=len(cont_y), exact=exact)
        print(f"Checkpoint reload parity (year {cy}, {len(cont_y)} storms): EXACT", flush=True)

    # Save actual tracks (without bulky checkpoints) and wake archive for worker processes.
    actual_save = dict(
        paths=actual["paths"],
        meta=actual["meta"],
        log=actual["log"],
        ledger_index=actual["ledger_index"],
    )
    with (fc.OUT / "actual_y0_19.pkl").open("wb") as g:
        pickle.dump(actual_save, g)
    wakes_path = fc.OUT / "wakes_y0_19.pkl"
    with wakes_path.open("wb") as g:
        pickle.dump(actual["all_wake_rows"], g)

    # Prepare strictly causal issue-state packets (NO future track rows, NO future Drift arrays!).
    storm_packets: list[tuple[str, int, int, list[dict[str, Any]]]] = []
    n_issues_total = 0
    for sid in sorted(actual["paths"]):
        p = actual["paths"][sid]
        sts = actual["states"][sid]
        birth_tick = actual["meta"][sid]["birth_tick"]
        s_idx = actual["ledger_index"].get(sid, -1)
        c36, c9 = fc.drift_components(band.seed, sid)
        issue_states = [
            fc.make_issue_state(sid, birth_tick, sts[idx], c36[idx], c9[idx])
            for idx in fc.issue_schedule_indices(p)
        ]
        if issue_states:
            storm_packets.append((sid, birth_tick, s_idx, issue_states))
            n_issues_total += len(issue_states)

    print(f"Prepared {n_issues_total} causal forecast issues across {len(storm_packets)} storms", flush=True)

    # Split packets into chunks for parallel issuing.
    n_workers = 6
    chunk_size = max(1, (len(storm_packets) + n_workers * 4 - 1) // (n_workers * 4))
    chunks = [storm_packets[i:i + chunk_size] for i in range(0, len(storm_packets), chunk_size)]

    timings: dict[str, float] = dict(low_index_s=t_lows, actual_20y_s=t_actual)
    with ProcessPoolExecutor(n_workers, initializer=_init_worker, initargs=(str(wakes_path),)) as pool:
        for method in fc.METHODS:
            t0 = perf_counter()
            merged: dict[tuple[str, int], list[dict[str, Any]]] = {}
            for part in pool.map(_forecast_chunk, [(method, ch) for ch in chunks]):
                merged.update(part)
            dt = perf_counter() - t0
            timings[f"issues_{method}_s"] = dt
            assert len(merged) == n_issues_total
            with (fc.OUT / f"issues_{method}.pkl").open("wb") as g:
                pickle.dump(merged, g)
            print(f"Issued {method:22s}: {len(merged)} forecasts in {dt:.2f}s", flush=True)

    timings["total_s"] = perf_counter() - t_start
    manifest = dict(
        n_storms=len(actual["paths"]),
        n_issues=n_issues_total,
        methods=list(fc.METHODS),
        log=actual["log"],
        ref_y0_2_log=ref_log,
        parity_y0_2_exact=parity_y0_2,
        checkpoints=ckpt_checks,
        timings=timings,
    )
    (fc.OUT / "manifest.json").write_text(json.dumps(manifest, indent=2) + "\n")
    print(f"Done in {timings['total_s']:.2f}s -> {fc.OUT}", flush=True)


if __name__ == "__main__":
    main()
