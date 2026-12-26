# SPDX-License-Identifier: GPL-3.0-or-later
"""Synthetic checks for 2C. No world data."""
import unittest
from types import SimpleNamespace

import numpy as np

from tools.atmosphere import sea_2c, sky_2c, systems_2a as f, words_2c


class Sea(unittest.TestCase):
    def test_samples_kept_and_year_joins(self):
        seas = np.random.default_rng(3).normal(20, 5, (4, 6, 7))
        c = sea_2c.continuity(seas)
        self.assertLessEqual(c['sample_error'], 1e-12)
        self.assertLessEqual(c['wrap_error'], 1e-12)
        self.assertLessEqual(max(c['first_step'], c['last_step']), c['largest_step'])


class Sky(unittest.TestCase):
    def fields(self, n=48, **changes):
        base = dict(sun=1., low=0., mid=0., high=0., high_withheld=False, heaped=0., depth=0., dark=0., mist=0.)
        s = {k: np.full(n, changes.get(k, v)) for k, v in base.items()}
        return s, np.zeros(n), np.full(n, 'none'), [270.]*n, np.full(n, 3.)

    def test_signs_use_no_later_hour(self):
        rng = np.random.default_rng(5)
        s, mm, phase, came, speed = self.fields(200)
        for k in ('low', 'mid', 'high', 'heaped', 'depth', 'dark', 'mist'):
            s[k] = rng.random(200)
        s['sun'] = np.sin(np.arange(200)*np.pi/12)
        mm = np.where(rng.random(200) > .8, 1., 0.)
        came = list(rng.uniform(0, 360, 200))
        whole = sky_2c.seen(s, mm, phase, came, speed)['sign']
        for cut in (30, 77, 150):
            part = sky_2c.seen({k: v[:cut] for k, v in s.items()}, mm[:cut], phase[:cut], came[:cut], speed[:cut])['sign']
            np.testing.assert_array_equal(part, whole[:cut])

    def test_withheld_high_cloud_is_never_seen(self):
        s, *rest = self.fields(high=.9, high_withheld=True)
        out = sky_2c.seen(s, *rest)
        self.assertFalse(out['seen_high'].any())
        self.assertEqual(set(out['sign']), {'clear'})
        s, *rest = self.fields(high=.9)
        self.assertEqual(set(sky_2c.seen(s, *rest)['sign']), {'veil'})

    def test_player_text_has_no_numbers(self):
        for parts in [*words_2c.GUIDE.values(), words_2c.HELD]:
            for text in parts:
                self.assertFalse(any(ch.isdigit() or ch == '%' for ch in text))
        self.assertEqual(words_2c.wind(3, 270), 'Steady wind from the west')

    def test_sun_still_shining_requires_broken_low_cloud(self):
        base = dict(sign='rain', sun=.5, light=.45, low=.80, dark=.4, phase='rain', mm=2.,
                    seen_high=0., high_toward=0., total_sfc_ms=2., total_sfc_from_deg=270.)
        self.assertNotIn('sun still shining', words_2c.describe(base)['title'])
        broken = dict(base, low=.60)
        self.assertIn('sun still shining', words_2c.describe(broken)['title'])

    def test_lift_at_core_requires_active_system(self):
        xyz = f._unit_xyz(0., 45.)
        sys_obj = SimpleNamespace(kind='low', xyz=np.array([xyz]), t_hat=np.array([[1., 0., 0.]]),
                                  e_hat=np.array([[0., 1., 0.]]), amp=np.array([0.5]),
                                  rot_factor=np.array([0.05]), radius_deg=15., peak_dp_hpa=-10.)
        self.assertEqual(sky_2c.lift_at(sys_obj, np.array([0]), np.array([xyz]))[0], 0.)
        sys_obj.amp = np.array([0.10])
        sys_obj.rot_factor = np.array([1.0])
        self.assertEqual(sky_2c.lift_at(sys_obj, np.array([0]), np.array([xyz]))[0], 0.)

    def test_lift_at_front_variety_strength_and_tail(self):
        c = f._unit_xyz(0., 45.)
        e_h, n_h = f._tangent_basis(c)
        # Point on poleward occluded cold-front tail: s = -0.25 * R along CF ray (125 deg from t_hat toward e_hat)
        t_hat = e_h
        eq_hat = -n_h
        r_ang = np.radians(f.CF_RAY_ANGLE_DEG)
        ray = np.cos(r_ang) * t_hat + np.sin(r_ang) * eq_hat
        radius = 12.0
        # Build tangent displacement directly on sphere
        ang = np.radians(0.25 * radius)
        site = np.cos(ang) * c - np.sin(ang) * ray
        site /= np.linalg.norm(site)
        base = SimpleNamespace(kind='low', xyz=np.array([c]), t_hat=np.array([t_hat]),
                               e_hat=np.array([eq_hat]), amp=np.array([1.0]),
                               rot_factor=np.array([1.0]), radius_deg=radius, peak_dp_hpa=-12.,
                               front_strength=1.0, wf_length_frac=1.0, cf_length_frac=1.35,
                               cf_back_frac=0.45, front_variety=True)
        weak = SimpleNamespace(**{**base.__dict__, 'front_strength': 0.3})
        v_full = sky_2c.lift_at(base, np.array([0]), np.array([site]))[0]
        v_weak = sky_2c.lift_at(weak, np.array([0]), np.array([site]))[0]
        self.assertGreater(v_full, 0.2)
        self.assertAlmostEqual(v_weak, 0.3 * v_full, places=6)
        self.assertAlmostEqual(sky_2c.lift_at(weak, np.array([0]), np.array([site]), use_strength=False)[0], v_full, places=6)


if __name__ == "__main__":
    unittest.main()
