# SPDX-License-Identifier: GPL-3.0-or-later
"""Synthetic checks of the Stage 1C interpolation, wrapping and direction scores."""
import unittest

import numpy as np

from .run_1c import interpolate, region_mask, score


class TestComparison(unittest.TestCase):
    def test_interpolation_wraps_at_greenwich(self):
        lat, lon = np.linspace(-90, 90, 64), np.arange(128) * 360 / 128
        field = np.cos(np.radians(lon))[None, :] + lat[:, None] / 90
        got = interpolate(field, lat, lon, np.array([-90., 0., 45., 90.]), np.array([-1., 180., -90., 359.]))
        np.testing.assert_allclose(got, [0., -1., .5, 2.], atol=2e-3)

    def test_region_crosses_date_line(self):
        lon2, lat2 = np.meshgrid(np.arange(-178.75, 180, 2.5), [45.])
        inside = lon2[region_mask(lat2, lon2, (160, -140, 38, 52))]
        self.assertEqual((inside > 0).sum(), 8)
        self.assertEqual((inside < 0).sum(), 16)

    def test_direction_scores(self):
        one, all_cells = np.ones((1, 4)), np.ones((1, 4), bool)
        def run(mu, mv, ru, rv):
            return score(one * mu, one * mv, one * ru, one * rv, all_cells, one, 1.0, .08)
        same = run(.5, .5, 5, 5)
        self.assertAlmostEqual(same["regional_error"], 0)
        self.assertAlmostEqual(same["ref_from"], 225)  # toward northeast = from southwest
        self.assertEqual(run(1, 0, 0, 5)["regional_error"], 90)
        self.assertEqual(run(-1, 0, 5, 0)["label"], "opposes")
        self.assertEqual(run(1, 0, .5, 0)["label"], "calm")
