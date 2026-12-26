# SPDX-License-Identifier: GPL-3.0-or-later
"""Synthetic checks for 2C. No world data."""
import unittest

import numpy as np

from tools.atmosphere import sea_2c


class Sea(unittest.TestCase):
    def test_samples_kept_and_year_joins(self):
        seas = np.random.default_rng(3).normal(20, 5, (4, 6, 7))
        c = sea_2c.continuity(seas)
        self.assertLessEqual(c['sample_error'], 1e-12)
        self.assertLessEqual(c['wrap_error'], 1e-12)
        self.assertLessEqual(max(c['first_step'], c['last_step']), c['largest_step'])


if __name__ == "__main__":
    unittest.main()
