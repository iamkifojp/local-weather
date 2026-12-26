# SPDX-License-Identifier: GPL-3.0-or-later
"""Unit tests for Stage 2A moving highs, lows, and fronts (offline, fast)."""
from __future__ import annotations

import math
import unittest

import numpy as np

from tools.atmosphere import systems_2a as s2


class TestSystems2A(unittest.TestCase):
    def test_cyclic_bracket_knots_and_wrap(self) -> None:
        for d, expected_idx in ((5.0, 0), (20.0, 1), (35.0, 2), (50.0, 3)):
            i0, i1, w = s2._cyclic_bracket(d)
            val = i0 if w == 0.0 else (i1 if w == 1.0 else -1)
            self.assertEqual(val, expected_idx)
        # Continuity across year end 59.99 -> 0.01
        _, _, w_end = s2._cyclic_bracket(59.99)
        _, _, w_beg = s2._cyclic_bracket(0.01)
        self.assertLess(abs(w_beg - w_end), 0.01)

    def test_rodrigues_antimeridian_and_pole(self) -> None:
        # Cross +180 -> -180 smoothly
        p0 = s2._unit_xyz(179.5, 45.0)
        p1 = s2._rodrigues_step(p0, 2.0, 0.0)
        lon1, lat1 = s2._xyz_to_lonlat(p1)
        self.assertTrue(math.isfinite(lon1) and math.isfinite(lat1))
        self.assertLess(lon1, -170.0)
        self.assertAlmostEqual(float(np.linalg.norm(p1)), 1.0, places=12)

        # Near pole step stays finite and unit-length
        pn = s2._unit_xyz(0.0, 89.2)
        pn2 = s2._rodrigues_step(pn, 0.5, 1.5)
        lon2, lat2 = s2._xyz_to_lonlat(pn2)
        self.assertTrue(math.isfinite(lon2) and math.isfinite(lat2))
        self.assertAlmostEqual(float(np.linalg.norm(pn2)), 1.0, places=12)

    def test_compact_profile_support_and_gradient(self) -> None:
        r = np.array([0.0, 0.5, 0.99, 1.0, 1.5])
        phi, dphi = s2._compact_profile(r)
        self.assertAlmostEqual(float(phi[0]), 1.0, places=12)
        self.assertEqual(float(phi[3]), 0.0)
        self.assertEqual(float(phi[4]), 0.0)
        self.assertEqual(float(dphi[3]), 0.0)
        self.assertEqual(float(dphi[4]), 0.0)
        # Finite-difference check at r = 0.5
        eps = 1e-6
        p_hi, _ = s2._compact_profile(np.array([0.5 + eps]))
        p_lo, _ = s2._compact_profile(np.array([0.5 - eps]))
        self.assertAlmostEqual(float(dphi[1]), float((p_hi[0] - p_lo[0]) / (2 * eps)), places=6)

    def test_lifecycle_amp_endpoints(self) -> None:
        self.assertEqual(s2._lifecycle_amp(-0.1), 0.0)
        self.assertEqual(s2._lifecycle_amp(0.0), 0.0)
        self.assertEqual(s2._lifecycle_amp(1.0), 0.0)
        self.assertEqual(s2._lifecycle_amp(1.2), 0.0)
        self.assertAlmostEqual(s2._lifecycle_amp(0.5), 1.0, places=12)

    def test_key_rng_determinism(self) -> None:
        a = s2._key_rng(-1401110502, 12, 34, 0).random(5)
        b = s2._key_rng(-1401110502, 12, 34, 0).random(5)
        c = s2._key_rng(-1401110502, 12, 35, 0).random(5)
        np.testing.assert_array_equal(a, b)
        self.assertFalse(np.allclose(a, c))

    def test_synthetic_moving_front_crossing_matches_geometry(self) -> None:
        # Synthetic low moving strictly east at 1.0 deg/h along 45N from 0E to 20E
        hours = np.arange(0.0, 21.0, dtype=np.float64)
        lons = hours * 1.0
        lats = np.full_like(hours, 45.0)
        xyz = np.stack([s2._unit_xyz(float(lo), float(la)) for lo, la in zip(lons, lats)], axis=0)
        t_hat = np.empty_like(xyz)
        e_hat = np.empty_like(xyz)
        for i in range(len(hours)):
            eh, nh = s2._tangent_basis(xyz[i])
            t_hat[i] = eh
            e_hat[i] = -nh  # equatorward in NH is south
        sys_obj = s2.MovingSystem(
            system_id="SYNTH-L",
            kind="low",
            slot_idx=0,
            cell_idx=0,
            sys_idx=0,
            birth_hour=0.0,
            lifetime_h=20.0,
            radius_deg=12.0,
            peak_dp_hpa=-12.0,
            hours=hours,
            lon_deg=lons,
            lat_deg=lats,
            xyz=xyz,
            motion_u=np.ones_like(hours),
            motion_v=np.zeros_like(hours),
            motion_speed=np.ones_like(hours),
            motion_toward_deg=np.full_like(hours, 90.0),
            t_hat=t_hat,
            e_hat=e_hat,
            amp=np.full_like(hours, 0.9),
            rot_factor=np.full_like(hours, 1.0),
            air_contrast_scale_c=np.full_like(hours, 6.0),
            stalled=np.zeros(len(hours), dtype=bool),
            capped=np.zeros(len(hours), dtype=bool),
            center_xyz=xyz[10],
            bound_radius_deg=30.0,
        )
        # Site east of start and slightly south (equatorward in NH) so both fronts pass cleanly
        crs, sk = s2.derive_site_crossings([sys_obj], 10.0, 42.0, 0.0, 20.0)
        self.assertEqual(sk, 0)
        self.assertEqual(len(crs), 1)
        cr = crs[0]
        self.assertIsNotNone(cr.warm_front_hour)
        self.assertIsNotNone(cr.cold_front_hour)
        self.assertLess(cr.warm_front_hour, cr.cold_front_hour)
        indep = s2.independent_front_crossing_hour(sys_obj, 10.0, 42.0, cr.front_kind)
        self.assertLess(abs(cr.crossing_hour - indep), 0.05)

    def test_front_angles_equatorward_and_perpendicular(self) -> None:
        for ray_deg, nrm_deg in (
            (s2.WF_RAY_ANGLE_DEG, s2.WF_NORMAL_ANGLE_DEG),
            (s2.CF_RAY_ANGLE_DEG, s2.CF_NORMAL_ANGLE_DEG),
        ):
            rt, re = math.cos(math.radians(ray_deg)), math.sin(math.radians(ray_deg))
            nt, ne = math.cos(math.radians(nrm_deg)), math.sin(math.radians(nrm_deg))
            # Perpendicularity: r . n == 0
            self.assertAlmostEqual(rt * nt + re * ne, 0.0, places=12)
            # Equatorward ray component: r . E > 0
            self.assertGreater(re, 0.0)
            # Forward-pointing normal: n . T > 0
            self.assertGreater(nt, 0.0)

    def test_nh_and_sh_dual_front_and_paired_order(self) -> None:
        hours = np.arange(0.0, 25.0, dtype=np.float64)
        lons = hours * 1.0
        for lat_c, site_lat in ((45.0, 42.0), (-45.0, -42.0)):
            lats = np.full_like(hours, lat_c)
            xyz = np.stack([s2._unit_xyz(float(lo), float(la)) for lo, la in zip(lons, lats)], axis=0)
            t_hat = np.empty_like(xyz)
            e_hat = np.empty_like(xyz)
            pole_sign = 1.0 if lat_c >= 0.0 else -1.0
            for i in range(len(hours)):
                eh, _ = s2._tangent_basis(xyz[i])
                t_hat[i] = eh
                p_vec = np.cross(xyz[i], eh)
                p_vec /= float(np.linalg.norm(p_vec))
                e_hat[i] = -pole_sign * p_vec
            sy = s2.MovingSystem(
                system_id=f"SYNTH-{'NH' if lat_c > 0 else 'SH'}",
                kind="low", slot_idx=0, cell_idx=0, sys_idx=0,
                birth_hour=0.0, lifetime_h=24.0, radius_deg=12.0, peak_dp_hpa=-12.0,
                hours=hours, lon_deg=lons, lat_deg=lats, xyz=xyz,
                motion_u=np.ones_like(hours), motion_v=np.zeros_like(hours),
                motion_speed=np.ones_like(hours), motion_toward_deg=np.full_like(hours, 90.0),
                t_hat=t_hat, e_hat=e_hat, amp=np.full_like(hours, 0.9),
                rot_factor=np.full_like(hours, 1.0), air_contrast_scale_c=np.full_like(hours, 6.0),
                stalled=np.zeros(len(hours), dtype=bool), capped=np.zeros(len(hours), dtype=bool),
                center_xyz=xyz[12], bound_radius_deg=35.0,
            )
            c1 = s2.derive_site_crossings([sy], 8.0, site_lat, 0.0, 24.0)[0][0]
            c2 = s2.derive_site_crossings([sy], 16.0, site_lat, 0.0, 24.0)[0][0]
            for c in (c1, c2):
                self.assertIsNotNone(c.warm_front_hour)
                self.assertIsNotNone(c.cold_front_hour)
                self.assertLess(c.warm_front_hour, c.cold_front_hour)
                indep_wf = s2.independent_front_crossing_hour(sy, 8.0 if c is c1 else 16.0, site_lat, "warm")
                indep_cf = s2.independent_front_crossing_hour(sy, 8.0 if c is c1 else 16.0, site_lat, "cold")
                self.assertLess(abs(c.warm_front_hour - indep_wf), 0.05)
                self.assertLess(abs(c.cold_front_hour - indep_cf), 0.05)
            # Paired downstream order
            self.assertGreater(c2.warm_front_hour, c1.warm_front_hour)
            self.assertGreater(c2.cold_front_hour, c1.cold_front_hour)

    def test_front_variety_births_preserve_existing_draws(self):
        class _DummyGrid:
            belt_lat_grid = np.zeros((72, 144), dtype=np.float64)
        class _DummyBg:
            world_seed = 123
            grid_deg = 2.5
            grid = _DummyGrid()
            @staticmethod
            def dt_sl_dlat(_h, _lo, _la):
                return 0.45
        bg = _DummyBg()
        b0 = s2.generate_births(bg, 0.0, 480.0, front_variety=False)
        b1 = s2.generate_births(bg, 0.0, 480.0, front_variety=True)
        self.assertEqual(len(b0), len(b1))
        self.assertGreater(len(b0), 0)
        for x, y in zip(b0, b1):
            for k in x:
                self.assertEqual(x[k], y[k])
            if y["kind"] == "low":
                self.assertGreaterEqual(y["front_strength"], s2.FV_STRENGTH_MIN)
                self.assertLessEqual(y["front_strength"], s2.FV_STRENGTH_MIN + s2.FV_STRENGTH_SPAN)
            else:
                self.assertEqual(y["front_strength"], 1.0)


if __name__ == "__main__":
    unittest.main()
