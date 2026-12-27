# SPDX-License-Identifier: GPL-3.0-or-later
"""Pure unit tests for Stage 3B-1 physical and geometric invariants."""
import unittest
from math import hypot, isclose

from . import structure_3b as s3b


class TestStructure3B(unittest.TestCase):
    def test_radial_ordering_and_thresholds(self):
        for name, prof in s3b.canonical_fixtures().items():
            with self.subTest(name=name):
                self.assertGreater(prof.r_max, 0.0)
                self.assertLess(prof.r_max, prof.r_outer)
                self.assertLessEqual(prof.r_gale, prof.r_outer)
                self.assertLessEqual(prof.r_destructive, prof.r_gale if prof.r_gale > 0 else prof.r_outer)
                if prof.r_eye > 0:
                    self.assertLess(prof.r_eye, prof.r_max)
                # Peak tangential wind matches v_max exactly.
                vt_peak = s3b.tangential_wind(prof.r_max, prof.v_max, prof.r_max, prof.r_outer, prof.holland_b)
                self.assertAlmostEqual(vt_peak, prof.v_max, places=6)
                # Strictly zero at and beyond r_outer.
                self.assertEqual(s3b.tangential_wind(prof.r_outer, prof.v_max, prof.r_max, prof.r_outer, prof.holland_b), 0.0)
                self.assertEqual(s3b.tangential_wind(prof.r_outer + 0.5, prof.v_max, prof.r_max, prof.r_outer, prof.holland_b), 0.0)

        # Weak storm has zero destructive zone and zero eye.
        weak = s3b.build_profile(20.0, 4.5, 18.0)
        self.assertEqual(weak.r_destructive, 0.0)
        self.assertEqual(weak.r_eye, 0.0)

        # Post-tropical and land-collapsed storms never get a false eye.
        post = s3b.build_profile(42.0, 8.0, 35.0, front_phase=0.70, land=0.0)
        land = s3b.build_profile(42.0, 5.0, 18.0, front_phase=0.0, land=0.65)
        self.assertEqual(post.r_eye, 0.0)
        self.assertEqual(land.r_eye, 0.0)

    def test_zero_contribution_beyond_reach(self):
        prof = s3b.build_profile(52.0, 5.5, 20.0, q_env=0.85, p_env_hpa=1010.0, u_trans=-4.0, v_trans=2.0)
        far_r = max(prof.r_outer, prof.r_rain) + 0.5
        exp = s3b.sample_exposure(prof, 130.0, 20.0, 130.0 + far_r, 20.0)
        self.assertEqual(exp.u_ms, 0.0)
        self.assertEqual(exp.v_ms, 0.0)
        self.assertEqual(exp.speed_ms, 0.0)
        self.assertEqual(exp.dp_hpa, 0.0)
        self.assertEqual(exp.p_hpa, prof.p_env_hpa)
        self.assertEqual(exp.rain_mm_h, 0.0)
        self.assertFalse(exp.in_eye)

    def test_two_broad_storms_distinct_pressure_deficit(self):
        fx = s3b.canonical_fixtures()
        shallow, deep = fx["broad_shallow_dp"], fx["broad_deep_dp"]
        self.assertAlmostEqual(shallow.r_outer, deep.r_outer, places=6)
        self.assertGreater(deep.dp_centre_hpa, shallow.dp_centre_hpa * 2.0)
        self.assertLess(deep.p_centre_hpa, shallow.p_centre_hpa)

    def test_rotation_inflow_flanks_and_rest_symmetry(self):
        # Stationary symmetry: identical speed at equal great-circle distance N, S, E, W.
        from math import cos, radians
        rest_nh = s3b.build_profile(45.0, 5.0, 20.0, u_trans=0.0, v_trans=0.0)
        r = 1.5
        r_lon = r / cos(radians(20.0))
        speeds = [
            s3b.sample_exposure(rest_nh, 140.0, 20.0, 140.0, 20.0 + r).speed_ms,
            s3b.sample_exposure(rest_nh, 140.0, 20.0, 140.0, 20.0 - r).speed_ms,
            s3b.sample_exposure(rest_nh, 140.0, 20.0, 140.0 + r_lon, 20.0).speed_ms,
            s3b.sample_exposure(rest_nh, 140.0, 20.0, 140.0 - r_lon, 20.0).speed_ms,
        ]
        for s in speeds[1:]:
            self.assertAlmostEqual(s, speeds[0], delta=0.05)

        # Inward CCW rotation in NH: east of centre -> northward + slight westward inflow.
        e_nh = s3b.sample_exposure(rest_nh, 140.0, 20.0, 140.0 + r, 20.0)
        self.assertGreater(e_nh.v_ms, 0.0)
        self.assertLess(e_nh.u_ms, 0.0)

        # Inward CW rotation in SH: east of centre -> southward + slight westward inflow.
        rest_sh = s3b.build_profile(45.0, 5.0, -20.0, u_trans=0.0, v_trans=0.0)
        e_sh = s3b.sample_exposure(rest_sh, 140.0, -20.0, 140.0 + r, -20.0)
        self.assertLess(e_sh.v_ms, 0.0)
        self.assertLess(e_sh.u_ms, 0.0)

        # Moving due north (u_trans=0, v_trans=6): NH right flank (east) stronger; SH left flank (west) stronger.
        mov_nh = s3b.build_profile(45.0, 5.0, 20.0, u_trans=0.0, v_trans=6.0)
        nh_right = s3b.sample_exposure(mov_nh, 140.0, 20.0, 140.0 + r, 20.0)
        nh_left = s3b.sample_exposure(mov_nh, 140.0, 20.0, 140.0 - r, 20.0)
        self.assertGreater(nh_right.speed_ms, nh_left.speed_ms)

        mov_sh = s3b.build_profile(45.0, 5.0, -20.0, u_trans=0.0, v_trans=6.0)
        sh_right = s3b.sample_exposure(mov_sh, 140.0, -20.0, 140.0 + r, -20.0)
        sh_left = s3b.sample_exposure(mov_sh, 140.0, -20.0, 140.0 - r, -20.0)
        self.assertGreater(sh_left.speed_ms, sh_right.speed_ms)
        # Exact hemisphere mirror: NH moving poleward (+6) right flank == SH moving poleward (-6) left flank (+r).
        mov_sh_pole = s3b.build_profile(45.0, 5.0, -20.0, u_trans=0.0, v_trans=-6.0)
        sh_pole_left = s3b.sample_exposure(mov_sh_pole, 140.0, -20.0, 140.0 + r, -20.0)
        self.assertTrue(isclose(nh_right.speed_ms, sh_pole_left.speed_ms, abs_tol=1e-6))

        # No false eye on grazing pass.
        grazing = s3b.sample_exposure(mov_nh, 140.0, 20.0, 140.0 + mov_nh.r_eye + 0.15, 20.0)
        self.assertFalse(grazing.in_eye)

    def test_single_tile_change_and_all_land_decay(self):
        state = s3b.StormState(42.0, 5.5, 0.0, 60.0, True, True)
        spike_land = s3b.EnvSample(float("nan"), 28.0, 1.0, 0.2, 0.6, 8.0, 0.0, 0.0, 0.0, 1013.0, 0.0, 0.0)
        after = s3b.step_state(state, spike_land, 20.0, 1.0, s3b.EvolutionConfig(), 6)
        # Single-tile change cannot reset outer radius (bounded <= 0.30 deg per 6h).
        self.assertLessEqual(abs(after.r_outer - state.r_outer), 0.3001)
        # All-land step strictly decays intensity.
        self.assertLess(after.v_max, state.v_max)

        # Stationary cold-water step decays intensity.
        cold = s3b.EnvSample(20.0, 19.0, 0.0, 0.0, 0.7, 5.0, 0.0, 0.0, 0.0, 1013.0, 0.0, 0.0)
        after_cold = s3b.step_state(state, cold, 25.0, 1.0, s3b.EvolutionConfig(), 6)
        self.assertLess(after_cold.v_max, state.v_max)

    def test_broad_rain_and_dry_cutoff_fixtures(self):
        fx = s3b.lifecycle_fixtures()
        br = fx["broad_rain"]
        self.assertLess(br[-1]["v_max"], br[0]["v_max"])
        self.assertGreater(br[-1]["r_rain"], 6.0)
        self.assertGreater(br[-1]["rain_outer"], 0.0)

        dc = fx["dry_cutoff"]
        self.assertEqual(dc[-1]["r_rain"], 0.0)
        self.assertEqual(dc[-1]["rain_max"], 0.0)
        self.assertFalse(dc[-1]["rain_active"])


if __name__ == "__main__":
    unittest.main()
