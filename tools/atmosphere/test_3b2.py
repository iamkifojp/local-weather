# SPDX-License-Identifier: GPL-3.0-or-later
"""Pure unit tests for Stage 3B-2 storm trail invariants."""
import unittest

from . import structure_3b as s3b
from . import trail_3b2 as tr


class TestTrail3B2(unittest.TestCase):
    def test_strong_slow_cools_more_than_weak_fast_and_newborn_small(self):
        newborn = tr.make_segment("s0", 0, 140.0, 15.0, 14.0, 3.5, 0.0, -5.0, 0.0)
        weak_fast = tr.make_segment("s1", 0, 140.0, 15.0, 25.0, 4.0, 0.0, -9.0, 0.0)
        strong_slow = tr.make_segment("s2", 0, 140.0, 15.0, 50.0, 5.5, 0.0, -2.5, 0.0)
        self.assertLess(newborn.dt0_c, 0.10)
        self.assertGreater(strong_slow.dt0_c, weak_fast.dt0_c * 5.0)
        self.assertLessEqual(strong_slow.dt0_c, 5.5)

    def test_moisture_recovers_faster_than_sea_and_cutoffs_are_exact(self):
        seg = tr.make_segment("s1", 0, 140.0, 15.0, 45.0, 5.0, 0.0, -5.0, 0.0)
        ledger = tr.WakeLedger([seg])
        dt_1, dq_1 = ledger.wake_at(140.0, 15.0, 1 * tr.HOUR, "other")
        dt_10d, dq_10d = ledger.wake_at(140.0, 15.0, 240 * tr.HOUR, "other")
        self.assertLess(dq_10d / dq_1, dt_10d / dt_1)
        # Strictly zero beyond 576 h look-back.
        self.assertEqual(ledger.wake_at(140.0, 15.0, 577 * tr.HOUR, "other"), (0.0, 0.0))
        # Strictly zero beyond 2.5 * width (great-circle distance).
        from math import cos, radians
        dlon_far = (2.5 * seg.w_moist_deg + 0.1) / cos(radians(15.0))
        self.assertEqual(ledger.wake_at(140.0 + dlon_far, 15.0, 6 * tr.HOUR, "other"), (0.0, 0.0))

    def test_self_exclusion_and_per_storm_max(self):
        segs = [
            tr.make_segment("s1", 0, 140.0, 15.0, 45.0, 5.0, 0.0, -5.0, 0.0),
            tr.make_segment("s1", 6 * tr.HOUR, 140.0, 15.0, 45.0, 5.0, 0.0, -5.0, 0.0),
        ]
        ledger = tr.WakeLedger(segs)
        # Self-exclusion.
        self.assertEqual(ledger.wake_at(140.0, 15.0, 12 * tr.HOUR, "s1"), (0.0, 0.0))
        # Max per storm, not doubled sum.
        dt_other, _ = ledger.wake_at(140.0, 15.0, 12 * tr.HOUR, "s2")
        self.assertLessEqual(dt_other, segs[0].dt0_c)

    def test_no_double_counting_and_birth_never_forbidden(self):
        env = s3b.EnvSample(30.0, 28.0, 0.0, 0.0, 0.85, 6.0, 0.0, 0.0, 0.0, 1012.0, 0.0, 0.0)
        cfg_sea = tr.TrailConfig("sea_only", True, False)
        cfg_both = tr.TrailConfig("both", True, True)
        # With sea_only, sst drops cleanly and q_therm adjusts via existing SST factor (never inflated).
        e_sea = tr.apply_trail_env(env, 4.0, 0.25, cfg_sea)
        e_both = tr.apply_trail_env(env, 4.0, 0.25, cfg_both)
        self.assertAlmostEqual(e_sea.sst_c, 26.0, places=6)
        self.assertEqual(e_sea.sst_c, e_both.sst_c)
        self.assertLess(e_both.q_env, e_sea.q_env)
        # Birth survival probability is strictly > 0 even under extreme wake.
        self.assertGreater(tr.birth_survival_prob(26.0, 6.0, 0.40, cfg_both), 0.01)

    def test_year_boundary_bounded_lookback_matches_continuous(self):
        old_seg = tr.make_segment("yr_m1_old", -800 * tr.HOUR, 140.0, 15.0, 50.0, 5.0, 0.0, -4.0, 0.0)
        recent_seg = tr.make_segment("yr_m1_recent", -200 * tr.HOUR, 140.0, 15.0, 50.0, 5.0, 0.0, -4.0, 0.0)
        full = tr.WakeLedger([old_seg, recent_seg])
        bounded = tr.WakeLedger([recent_seg])
        self.assertEqual(
            full.wake_at(140.0, 15.0, 10 * tr.HOUR, "yr0", tr.LOOKBACK_H),
            bounded.wake_at(140.0, 15.0, 10 * tr.HOUR, "yr0", tr.LOOKBACK_H),
        )


if __name__ == "__main__":
    unittest.main()
