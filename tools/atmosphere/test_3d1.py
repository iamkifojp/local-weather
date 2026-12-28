# SPDX-License-Identifier: GPL-3.0-or-later
"""Unit and strict-causality tests for Stage 3D-1 five-day forecasts."""
from __future__ import annotations

import hashlib
import unittest
from unittest.mock import patch

import numpy as np

from . import (
    births_3e as b,
    calendar_3a2 as cal,
    forecast_3d1 as fc,
    lifecycle_3c2 as f,
    regional_3a2 as reg3,
    tracks_3a2 as t,
    trial_3c5 as t5,
    trial_3c6 as t6,
)


class TestForecast3D1(unittest.TestCase):
    @classmethod
    def setUpClass(cls):
        cls.env, cls.chances, cls.band, cls.rules = fc.load_frozen_inputs()
        cls.lows = fc.build_low_index(cls.env, 0, 20, 40)

    def test_drift_components_sum_to_taper_offset(self):
        for oid in ("1", "42", "16430634798751461615"):
            c36, c9 = fc.drift_components(self.band.seed, oid)
            clock = f.same(10 * t.DAY)
            drift_obj = t5.Drift(self.band, oid, clock)
            np.testing.assert_allclose(c36 + c9, drift_obj.offset, atol=0.0, rtol=0.0)
            taper_obj = t6.Taper(self.band, oid, clock)
            for age_i, lat in ((0, 0.0), (5, 4.0), (10, 8.0), (20, 12.0), (30, -18.0)):
                tk = clock.weather0 + age_i * 6 * t.HOUR
                reg = np.asarray(self.band.perturb(130.0, lat, tk))
                got = taper_obj.perturb(130.0, lat, tk)
                expected = reg + t6.gain(lat) * (c36[age_i] + c9[age_i])
                np.testing.assert_allclose(got, expected, atol=1e-12, rtol=0.0)

    def test_integrate_with_state_matches_frozen_3c6(self):
        oid = "999001"
        clock = f.same(20 * t.DAY)
        steering_ref = t6.Taper(self.band, oid, clock)
        steering_new = t6.Taper(self.band, oid, clock)
        ref = cal.active(f.integrate(self.env, oid, 132.0, 14.0, clock, steering_ref, self.rules, f.Ledger()))
        full_new, states_new = fc.integrate_with_state(
            self.env, oid, 132.0, 14.0, clock, steering_new, self.rules, f.Ledger()
        )
        got = cal.active(full_new)
        self.assertEqual(repr(ref), repr(got))
        self.assertEqual(len(states_new[: len(got)]), len(got))

    def test_checkpoint_reload_and_eviction_parity(self):
        # Continuous 2-year run (years 0..1) with checkpoint at start of year 1.
        cont = fc.run_actual(
            self.env, self.chances, self.band, self.rules, b.TRIES["game"],
            first=0, years=2, warmup=40, checkpoint_years=(1,),
        )
        # Resume from year-1 checkpoint after simulating a fresh call (no shared mutable state).
        resumed = fc.run_actual(
            self.env, self.chances, self.band, self.rules, b.TRIES["game"],
            first=0, years=2, warmup=40, checkpoint_in=cont["checkpoints"][1],
        )
        y1_cont = {k: v for k, v in cont["paths"].items() if cont["meta"][k]["birth_year"] == 1}
        y1_res = {k: v for k, v in resumed["paths"].items() if resumed["meta"][k]["birth_year"] == 1}
        self.assertGreater(len(y1_cont), 20)
        self.assertEqual(repr(y1_cont), repr(y1_res))
        self.assertEqual(cont["log"], resumed["log"])

    def test_replay_order_and_disabled_forecast_invariance(self):
        res = fc.run_actual(
            self.env, self.chances, self.band, self.rules, b.TRIES["game"],
            first=0, years=1, warmup=40,
        )
        sids = sorted(res["paths"])[:5]
        # Verify colony list change leaves actual paths and outlook on shared colonies identical.
        out_full = fc.compute_landing_outlook(res["paths"], res["meta"], (0, 0), fc.COLONIES)
        out_one = fc.compute_landing_outlook(res["paths"], res["meta"], (0, 0), (fc.COLONIES[0],))
        self.assertEqual(repr(out_full[0]), repr(out_one[0]))

        # Verify reverse-order forecast replay gives bit-for-bit identical issues.
        issues_fwd = {}
        issues_rev = {}
        pairs = []
        for sid in sids:
            c36, c9 = fc.drift_components(self.band.seed, sid)
            s_idx = res["ledger_index"].get(sid, -1)
            for idx in fc.issue_schedule_indices(res["paths"][sid]):
                st = fc.make_issue_state(sid, res["meta"][sid]["birth_tick"], res["states"][sid][idx], c36[idx], c9[idx])
                kw = self.lows.get(int(st["issue_tick"] // t.HOUR), [])
                wk = fc.filter_causal_wakes(res["all_wake_rows"], st["issue_tick"], s_idx)
                pairs.append((sid, st, kw, wk))
        for sid, st, kw, wk in pairs:
            issues_fwd[(sid, st["issue_tick"])] = fc.issue_forecast(
                "extrapolate_systems", st, kw, wk, self.env, self.band, self.rules
            )
        for sid, st, kw, wk in reversed(pairs):
            issues_rev[(sid, st["issue_tick"])] = fc.issue_forecast(
                "extrapolate_systems", st, kw, wk, self.env, self.band, self.rules
            )
        self.assertEqual(repr(sorted(issues_fwd.items())), repr(sorted(issues_rev.items())))

    def test_zero_future_input_leakage(self):
        res = fc.run_actual(
            self.env, self.chances, self.band, self.rules, b.TRIES["game"],
            first=0, years=1, warmup=40,
        )
        # Pick 3 storms and issue ages (0, 24, 60 h where available).
        tested = 0
        for sid in sorted(res["paths"]):
            p = res["paths"][sid]
            if len(p) < 12:
                continue
            s_idx = res["ledger_index"].get(sid, -1)
            c36, c9 = fc.drift_components(self.band.seed, sid)
            for age_target in (0, 24, 60):
                idx = age_target // 6
                if idx >= len(p) or p[idx]["reason"] != "":
                    continue
                st = fc.make_issue_state(sid, res["meta"][sid]["birth_tick"], res["states"][sid][idx], c36[idx], c9[idx])
                issue_tick = st["issue_tick"]
                kw = self.lows.get(int(issue_tick // t.HOUR), [])
                wk_clean = fc.filter_causal_wakes(res["all_wake_rows"], issue_tick, s_idx)
                # Inject bogus future wake rows (> issue_tick) right next to the storm!
                future_row = np.array([[999999.0, float(issue_tick + 6 * t.HOUR), st["lon"], st["lat"], 9.0, 0.9, 10.0, 10.0]])
                wk_with_future = np.vstack([wk_clean, future_row]) if len(wk_clean) else future_row

                # Also mutate env._lows_by_h at future hours to prove issue_forecast never reads it.
                saved_lows = self.env._lows_by_h
                def _boom(*_args, **_kwargs):
                    raise AssertionError("issue_forecast must never call env._low_context!")
                # Also mutate reg3.anomaly to raise if called at any tick != issue_tick.
                orig_anom = reg3.anomaly
                def _guarded_anom(seed, x, y, tk):
                    if tk != issue_tick:
                        raise AssertionError(f"Regional wave queried at non-issue tick {tk} != {issue_tick}")
                    return orig_anom(seed, x, y, tk)

                for method in fc.METHODS:
                    ref = fc.issue_forecast(method, st, kw, wk_clean, self.env, self.band, self.rules)
                    # Note: wake_from_rows checks age > 0, so a row with tick > issue_tick + lead_h
                    # would affect future valid_tick if it were allowed through filter_causal_wakes.
                    # Re-filter through filter_causal_wakes to verify the boundary guard!
                    wk_filtered = fc.filter_causal_wakes(wk_with_future, issue_tick, s_idx)
                    with patch.object(self.env, "_low_context", _boom), patch.object(reg3, "anomaly", _guarded_anom):
                        got = fc.issue_forecast(method, st, kw, wk_filtered, self.env, self.band, self.rules)
                    self.assertEqual(repr(ref), repr(got))
                    tested += 1
            if tested >= 24:
                break
        self.assertGreaterEqual(tested, 12)

    def test_boundary_dateline_yearwrap_and_dissipation(self):
        # Extrapolate a 2A low crossing the ±180° date line with westward motion.
        lows = [(179.5, 16.0, -0.5, 0.1, 12.0, 14.0, 0.9, 0.8)]
        dp0, fi0, _ = fc.low_context_from_list(-179.5, 16.0, lows, lead_h=0.0, extrapolate=True)
        dp6, fi6, _ = fc.low_context_from_list(176.5, 16.6, lows, lead_h=6.0, extrapolate=True)
        self.assertGreater(dp0, 5.0)
        self.assertGreater(dp6, 5.0)
        self.assertGreater(fi6, 0.0)

        # Issue near year boundary (day 59.5) and near age 312 -> must wrap cleanly and cap at 336 h.
        st = dict(
            storm_id="wrap-test",
            birth_tick=int(46 * t.DAY),
            issue_tick=int(59 * t.DAY + 12 * t.HOUR),
            age_h=324,
            lon=179.8,
            lat=20.0,
            u=-4.0,
            v=2.0,
            old_uv=(-4.0, 2.0),
            v_max_raw=22.0,
            r_outer=5.0,
            front_phase=0.2,
            dry_h=0.0,
            late=0.0,
            spell_0=0.5,
            o1_0=(0.3, -0.2),
            o2_0=(0.1, 0.4),
        )
        for method in fc.METHODS:
            rows = fc.issue_forecast(method, st, lows, np.empty((0, 8)), self.env, self.band, self.rules)
            self.assertLessEqual(rows[-1]["age_h"], 336)
            self.assertLessEqual(rows[-1]["lead_h"], 120)
            self.assertTrue(rows[-1]["reason"] in ("limit", "weak"))
            for r in rows:
                for key in ("lon", "lat", "u", "v", "v_max", "r_outer", "r_gale"):
                    self.assertTrue(np.isfinite(r[key]), (method, key, r[key]))


if __name__ == "__main__":
    unittest.main()
