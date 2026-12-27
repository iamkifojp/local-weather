# SPDX-License-Identifier: GPL-3.0-or-later
"""Pure unit tests for Stage 3C-1 dynamic birthplace and formation-rate invariants."""
from __future__ import annotations

import math
import unittest

from . import formation_3c1 as f
from . import structure_3b as s3b


def _env(sst=28.0, p_env=1012.0, q=0.80, shear=8.0, vort=0.02, conv=0.02) -> s3b.EnvSample:
    return s3b.EnvSample(
        sst_c=sst, t_sl_c=sst, land=0.0, land_5deg=0.0, q_env=q,
        shear_ms=shear, vort_env=vort, conv_env=conv,
        p_sfc_rel_hpa=p_env - s3b.P_STD_HPA, p_env_hpa=p_env,
        p_ring_diff_hpa=0.0, front_interact=0.0, disturb_radius_deg=None,
    )


class TestFormation3C1(unittest.TestCase):
    def test_tile_eligibility_and_openness(self) -> None:
        self.assertTrue(f.is_tile_eligible("O", 12.0, 12.0, -200.0, 27.5, True, 0.8))
        # Reject shallow, wrong belt, opposite hemisphere sign, cold sea, closed sea, zero openness, non-ocean.
        self.assertFalse(f.is_tile_eligible("O", 12.0, 12.0, -49.0, 27.5, True, 0.8))
        self.assertFalse(f.is_tile_eligible("O", 7.9, 7.9, -200.0, 27.5, True, 0.8))
        self.assertFalse(f.is_tile_eligible("O", 20.0, 20.0, -200.0, 27.5, True, 0.8))
        self.assertFalse(f.is_tile_eligible("O", -1.0, 10.0, -200.0, 27.5, True, 0.8))
        self.assertFalse(f.is_tile_eligible("O", 12.0, 12.0, -200.0, 25.99, True, 0.8))
        self.assertFalse(f.is_tile_eligible("O", 12.0, 12.0, -200.0, 27.5, False, 0.8))
        self.assertFalse(f.is_tile_eligible("O", 12.0, 12.0, -200.0, 27.5, True, 0.0))
        self.assertFalse(f.is_tile_eligible("L", 12.0, 12.0, -200.0, 27.5, True, 0.8))

    def test_tile_count_invariance(self) -> None:
        w1 = [f.tile_suitability(_env(27.0), 0.7), f.tile_suitability(_env(29.5, q=0.85, p_env=1009.0), 1.0)]
        w2 = w1 + w1  # duplicate every tile
        r1 = f.regional_base_rate(w1, len(w1))
        r2 = f.regional_base_rate(w2, len(w2))
        self.assertAlmostEqual(r1, r2, places=12)
        p1 = [w / sum(w1) for w in w1]
        p2 = [2.0 * w / sum(w2) for w in w1]
        for a, b in zip(p1, p2):
            self.assertAlmostEqual(a, b, places=12)

    def test_no_wake_double_counting_and_continuity(self) -> None:
        self.assertAlmostEqual(f.f_sst_factor(26.0), 1.0, places=12)
        self.assertAlmostEqual(f.f_sst_factor(26.0 - 1e-9), 1.0, places=8)
        self.assertGreaterEqual(f.f_sst_factor(15.0), 0.05)

        w_unwaked = [2.0, 3.0, 5.0]
        w_waked = [0.4, 3.0, 4.5]
        p_wake = f.matched_wake_survival(w_unwaked, w_waked)
        su, sw = sum(w_unwaked), sum(w_waked)
        for wu, ww in zip(w_unwaked, w_waked):
            joint = p_wake * (ww / sw)
            self.assertAlmostEqual(joint, ww / su, places=12)

        scale = 0.85
        rate_waked = f.regional_base_rate(w_waked, len(w_waked))
        for ww in w_waked:
            joint_dyn = scale * rate_waked * (ww / sw)
            expected = scale * f.BASE_RATE_COEFF * ww / len(w_waked)
            self.assertAlmostEqual(joint_dyn, expected, places=12)

    def test_determinism_and_event_identity(self) -> None:
        id1, tk1 = f.make_opportunity(f.OWN, 12, 45)
        id2, tk2 = f.make_opportunity(f.OWN, 12, 45)
        self.assertEqual((id1, tk1), (id2, tk2))
        self.assertTrue(id1.isdigit())
        self.assertTrue(45 * f.DAY <= tk1 < 46 * f.DAY)

        tiles = [
            f.CandidateTile(1, 12, 10.0, 12.0, 12.0, 1.0, True),
            f.CandidateTile(2, 12, 14.0, 13.0, 13.0, 1.0, False),
        ]
        # Under heavy wake on tile 1, probability mass shifts strongly to tile 2.
        w_even = [1.0, 1.0]
        w_wake = [0.1, 1.0]
        c_even = sum(f.weighted_choose(tiles, w_even, i / 100.0).tile_id == 2 for i in range(100))
        c_wake = sum(f.weighted_choose(tiles, w_wake, i / 100.0).tile_id == 2 for i in range(100))
        self.assertEqual(c_even, 50)
        self.assertGreater(c_wake, 85)
        # Reproducibility check.
        u = f.draw_unit(f.OWN, tk1, 12, id1, "loc")
        self.assertEqual(f.weighted_choose(tiles, w_wake, u), f.weighted_choose(tiles, w_wake, u))

    def test_actual_tick_day_five_eligibility(self) -> None:
        def make_rows(last_h: float, reason: str) -> list[dict]:
            rows = []
            for i in range(20):
                rows.append(dict(
                    tick=i * 6 * f.HOUR, lon=10.0 + 0.1 * i, lat=12.0, belt=12.0,
                    u=1.0, v=0.0, strength=0.5, v_max=25.0, r_outer=4.0, land=0.0, reason="",
                ))
            rows.append(dict(
                tick=round(last_h * f.HOUR), lon=12.0, lat=12.0, belt=12.0,
                u=1.0, v=0.0, strength=0.5, v_max=25.0, r_outer=4.0, land=0.0, reason=reason,
            ))
            return rows

        short_r = f.inspect_track_3c1("test", f.OWN, "1", make_rows(116.9564, "meeting"), {})
        full_r = f.inspect_track_3c1("test", f.OWN, "2", make_rows(120.0, "weak"), {})
        self.assertFalse(short_r["alive120"])
        self.assertIsNone(short_r["day5_lon"])
        self.assertAlmostEqual(short_r["hours"], 116.9564, places=3)
        self.assertTrue(full_r["alive120"])
        self.assertIsNotNone(full_r["day5_lon"])

    def test_spacing_validator(self) -> None:
        s1 = [
            dict(tick=0, lon=100.0, lat=12.0, belt=12.0, u=0.0, v=0.0, strength=0.4),
            dict(tick=24 * f.HOUR, lon=100.0, lat=12.0, belt=12.0, u=0.0, v=0.0, strength=0.4),
        ]
        s_close = [
            dict(tick=6 * f.HOUR, lon=105.0, lat=12.0, belt=12.0, u=0.0, v=0.0, strength=0.4),
            dict(tick=30 * f.HOUR, lon=105.0, lat=12.0, belt=12.0, u=0.0, v=0.0, strength=0.4),
        ]
        s_far = [
            dict(tick=6 * f.HOUR, lon=120.0, lat=12.0, belt=12.0, u=0.0, v=0.0, strength=0.4),
            dict(tick=30 * f.HOUR, lon=120.0, lat=12.0, belt=12.0, u=0.0, v=0.0, strength=0.4),
        ]
        self.assertEqual(len(f.find_spacing_violations({"1": s1, "2": s_close}, None)), 1)
        self.assertEqual(len(f.find_spacing_violations({"1": s1, "2": s_far}, None)), 0)


if __name__ == "__main__":
    unittest.main()
