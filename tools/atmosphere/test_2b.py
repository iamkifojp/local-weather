# SPDX-License-Identifier: GPL-3.0-or-later
"""Synthetic checks for the second 2B correction. No world data."""
import unittest
from types import SimpleNamespace

import numpy as np

from tools.atmosphere.weather_2b import allocate, disturbance, fetch, spell_shift, year_rain_factors


def path(sea, heights, temp):
    """Moisture at a sea-level site with westerly flow. Lists run nearest to farthest."""
    lats, n = np.arange(-88.75, 90, 2.5), 144
    ocean, land, elev = (np.zeros((len(lats), n)) for _ in range(3))
    j0 = 72
    for k, (s, h) in enumerate(zip(sea, heights), 1):
        ocean[:, j0-k], land[:, j0-k], elev[:, j0-k] = s, 1-s, h
    grid = SimpleNamespace(lat_centers=lats, ocean_frac=ocean, land_frac=land, land_elev_m=elev,
                           config=SimpleNamespace(grid_deg=2.5, calm_threshold=.08))
    seas = np.full((4, len(lats), n), float(temp))
    q, _, _, _, loss = fetch(grid, seas, 1.25, 0., 0., np.array([1.]), np.array([0.]), np.array([5.]))
    return q[0], loss[0]


class Correction(unittest.TestCase):
    def test_wave_joins_at_dateline(self):
        day = np.arange(0, 180, 1/24)
        for lat in (-20, 0, 45):
            np.testing.assert_allclose(disturbance(day, -180, lat), disturbance(day, 180, lat), atol=1e-9)
            shift = spell_shift(7)
            np.testing.assert_allclose(disturbance(day, -180, lat, shift), disturbance(day, 180, lat, shift), atol=1e-9)
            np.testing.assert_array_equal(disturbance(day, 0, lat, shift), disturbance(day, 0, lat, spell_shift(7)))
            self.assertGreater(np.abs(disturbance(day, 0, lat, shift)-disturbance(day, 0, lat, spell_shift(8))).max(), .1)

    def test_open_sea_reaches_its_source(self):
        for temp in (-5, 0, 15, 30):
            q, loss = path([1]*6, [0]*6, temp)
            self.assertAlmostEqual(q, .35+.65*(temp+5)/35)
            self.assertEqual(loss, 0)

    def test_ridge_order(self):
        # Sea beyond the ridge is cut in full. Open sea nearer than the ridge restores it.
        _, behind = path([0, 0, 0, 1, 1, 1], [0, 1800, 0, 0, 0, 0], 30)
        _, before = path([1, 1, 0, 0, 1, 1], [0, 0, 0, 1800, 0, 0], 30)
        # A second, equal ridge on the same land is not charged twice.
        _, twice = path([0, 0, 0, 1, 1, 1], [1800, 0, 1800, 0, 0, 0], 30)
        self.assertAlmostEqual(behind, 1)
        self.assertAlmostEqual(before, 0)
        self.assertAlmostEqual(twice, 1)

    def test_fetch_mask_sea(self):
        lats, n = np.arange(-88.75, 90, 2.5), 144
        ocean, land, elev = (np.zeros((len(lats), n)) for _ in range(3))
        j0 = 72
        for k, s in enumerate([1, 0, 1, 0, 0, 0], 1):
            ocean[:, j0-k], land[:, j0-k] = s, 1-s
        grid = SimpleNamespace(lat_centers=lats, ocean_frac=ocean, land_frac=land, land_elev_m=elev,
                               config=SimpleNamespace(grid_deg=2.5, calm_threshold=.08))
        seas = np.full((4, len(lats), n), 25.0)
        seas[:, :, j0-2] = 35.0  # land cell hotter than ocean
        _, _, _, raw, _ = fetch(grid, seas, 1.25, 0., 0., np.array([1.]), np.array([0.]), np.array([5.]))
        _, _, _, masked, _ = fetch(grid, seas, 1.25, 0., 0., np.array([1.]), np.array([0.]), np.array([5.]), mask_sea=True)
        self.assertEqual(raw.max(), 35.0)
        self.assertEqual(masked.max(), 25.0)
        self.assertEqual(masked[1, 0], -999.0)

    def test_year_rain_factors_and_allocate(self):
        f1 = year_rain_factors(42, 116.4, 39.9, n_years=3, amp=0.18)
        f2 = year_rain_factors(42, 116.4, 39.9, n_years=3, amp=0.18)
        np.testing.assert_array_equal(f1, f2)
        self.assertTrue((f1 >= 0.82 - 1e-12).all() and (f1 <= 1.18 + 1e-12).all())
        near = year_rain_factors(42, 117.0, 40.0, n_years=3, amp=0.18)
        self.assertLess(np.abs(f1 - near).max(), 0.02)
        raw = np.ones(3 * 1440)
        budgets = np.array([0.0, 500.0, 750.0])
        mm, _ = allocate(raw, budgets)
        totals = mm.reshape(3, 1440).sum(axis=1)
        np.testing.assert_allclose(totals, budgets, atol=1e-9)


if __name__ == "__main__":
    unittest.main()
