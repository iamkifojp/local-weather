# SPDX-License-Identifier: GPL-3.0-or-later
"""Synthetic checks for 2C. No world data."""
import unittest

import numpy as np

from tools.atmosphere import sea_2c, sky_2c, words_2c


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


if __name__ == "__main__":
    unittest.main()
