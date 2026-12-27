# SPDX-License-Identifier: GPL-3.0-or-later
"""Pure unit tests for Stage 3C-1b two-level full open-water pools and softened suitability."""
from __future__ import annotations

import unittest

from . import formation_3c1 as f1
from . import formation_3c1b as fb
from . import structure_3b as s3b


def _env(sst=28.0, p_env=1013.25, q=0.75, shear=10.0, vort=0.01, conv=0.01) -> s3b.EnvSample:
    return s3b.EnvSample(
        sst_c=sst, t_sl_c=sst, land=0.0, land_5deg=0.0, q_env=q,
        shear_ms=shear, vort_env=vort, conv_env=conv,
        p_sfc_rel_hpa=p_env - s3b.P_STD_HPA, p_env_hpa=p_env,
        p_ring_diff_hpa=0.0, front_interact=0.0, disturb_radius_deg=None,
    )


class _StubEnv:
    def __init__(self, sst_map: dict[int, float]):
        self.sst_map = sst_map

    def sea_2c_at(self, lon: float, lat: float, tick: int) -> float:
        return self.sst_map.get(round(lon * 100), float("nan"))


def _tp(tid: int, lon: float) -> fb.TilePoint:
    return fb.TilePoint(tid, lon, 12.0, 12.0, 1.0)


class TestFormation3C1b(unittest.TestCase):
    def test_softened_suitability_contrast_and_bounds(self) -> None:
        # Compare representative 11-dev S1 vs N1 conditions from 3C-1 diagnosis.
        s1_env = _env(sst=31.0, p_env=1013.25 - 5.34, q=0.82, shear=14.1, vort=0.074, conv=0.074)
        n1_env = _env(sst=29.1, p_env=1013.25 + 3.65, q=0.54, shear=10.5, vort=-0.047, conv=-0.047)
        old_ratio = f1.tile_suitability(s1_env, 0.94) / f1.tile_suitability(n1_env, 0.98)
        new_ratio = fb.tile_suitability_3c1b(s1_env, 0.94) / fb.tile_suitability_3c1b(n1_env, 0.98)
        self.assertGreater(old_ratio, 10.0)
        self.assertGreater(new_ratio, 2.0)
        self.assertLess(new_ratio, 5.5)
        self.assertAlmostEqual(fb.f_sst_factor(26.0), 1.0, places=12)
        self.assertAlmostEqual(fb.f_sst_factor(26.0 - 1e-9), 1.0, places=8)
        self.assertGreater(fb.tile_suitability_3c1b(_env(15.0, 1030.0, 0.0, 40.0, -1.0, -1.0), 0.1), 0.0)

    def test_area_weighted_tile_count_invariance(self) -> None:
        # 50-tile open subcell vs 2-tile coastal subcell with identical weights
        w_a, w_b = 2.0, 2.0
        m1 = [50.0 * w_a, 2.0 * w_b]
        r1 = fb.regional_base_rate_3c1b(m1, 52)
        # Double tile density everywhere
        m2 = [100.0 * w_a, 4.0 * w_b]
        r2 = fb.regional_base_rate_3c1b(m2, 104)
        self.assertAlmostEqual(r1, r2, places=12)
        self.assertAlmostEqual(m1[1] / sum(m1), 2.0 / 52.0, places=12)
        self.assertAlmostEqual(m2[1] / sum(m2), 2.0 / 52.0, places=12)

    def test_two_level_joint_probability_and_zero_double_counting(self) -> None:
        n_sc = [40, 10]
        total_tiles = sum(n_sc)
        w_u = [2.0, 3.0]
        w_w = [0.5, 2.5]
        m_u = [n * w for n, w in zip(n_sc, w_u)]
        m_w = [n * w for n, w in zip(n_sc, w_w)]

        # matched_weighted: p_wake * P(sc | waked) * (1 / n_sc) == w_w / sum(m_u)
        p_wake = fb.matched_wake_survival(m_u, m_w)
        for n, ww in zip(n_sc, w_w):
            joint = p_wake * (n * ww / sum(m_w)) * (1.0 / n)
            self.assertAlmostEqual(joint, ww / sum(m_u), places=12)

        # dynamic_rate: scale * base_rate * P(sc | waked) * (1 / n_sc) == scale * BASE_RATE_COEFF * w_w / total_tiles
        scale = 0.65
        rate_w = fb.regional_base_rate_3c1b(m_w, total_tiles)
        for n, ww in zip(n_sc, w_w):
            joint_dyn = scale * rate_w * (n * ww / sum(m_w)) * (1.0 / n)
            expected = scale * fb.BASE_RATE_COEFF * ww / total_tiles
            self.assertAlmostEqual(joint_dyn, expected, places=12)

    def test_two_level_tile_determinism_and_warm_guard(self) -> None:
        # Subcell straddling 26.0 °C isotherm: tiles 101 & 102 warm, tile 103 cold (< 26 °C)
        t1, t2, t3 = _tp(101, 10.0), _tp(102, 10.5), _tp(103, 11.0)
        sc = fb.SubcellPool((0, 0), t1, (t1, t2, t3))
        env = _StubEnv({1000: 27.0, 1050: 26.5, 1100: 25.2})

        picked = set()
        for k in range(20):
            _, tp = fb.choose_subcell_and_tile([sc], [3.0], env, 0, 0.5, k / 20.0)
            self.assertNotEqual(tp.tile_id, 103)
            picked.add(tp.tile_id)
        self.assertEqual(picked, {101, 102})
        # Exact determinism
        self.assertEqual(
            fb.choose_subcell_and_tile([sc], [3.0], env, 0, 0.3, 0.73),
            fb.choose_subcell_and_tile([sc], [3.0], env, 0, 0.3, 0.73),
        )


if __name__ == "__main__":
    unittest.main()
