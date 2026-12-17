import math
import unittest

from temperature_variation import YEAR, adjusted, multipliers, ordinary, study


def site(inland=0, exposure=0, span=0):
    return dict(Continentality=inland, ExposureScore=exposure, BeltLatitude=0,
                SummerMaxC=span, WinterMinC=0, DiurnalSwingFactor=.85)


class VariationTests(unittest.TestCase):
    def test_interior_and_extreme_coast(self):
        self.assertEqual(set(multipliers(site(1, 1)).values()), {1})
        self.assertEqual(multipliers(site(0, 1))["geography"], .25)

    def test_monotone_and_saturating(self):
        def scale(*args):
            return multipliers(site(*args))["geography"]
        self.assertLess(scale(.1, 1, 10), scale(.1, 0, 10))
        self.assertLess(scale(.1, 1, 10), scale(.2, 1, 10))
        self.assertLess(scale(.1, 1, 10), scale(.1, 1, 20))
        self.assertEqual(scale(.1, 1, 30), scale(.1, 1, 60))

    def test_bad_inputs(self):
        for s in (site(math.nan), site(.5, 2), site(.5, 0, -1)):
            with self.assertRaises(ValueError):
                multipliers(s)
        with self.assertRaises(ValueError):
            study(dict(outdoor=[], seasonal=[]), site())

    def test_only_residual_scaled_across_years(self):
        row = dict(seasonal=[10.] * YEAR, outdoor=[0.] * (2*YEAR))
        expected = adjusted(row, .85, 0)
        self.assertAlmostEqual(sum(expected)/(2*YEAR), 10)
        self.assertEqual(expected[:YEAR], expected[YEAR:])
        row["outdoor"] = [t + (-8 if i < YEAR else 8) for i, t in enumerate(expected)]
        self.assertEqual(adjusted(row, .85, 1), row["outdoor"])
        actual = adjusted(row, .85, .5)
        for i, t in enumerate(actual):
            self.assertAlmostEqual(t - expected[i], -4 if i < YEAR else 4)

    def test_thresholds_and_daily_means(self):
        r = ordinary(([-10, 0, 40, 50] * 6 + [-11] * 24) * 30)
        self.assertEqual(r["hot_days"], 30)
        self.assertEqual(r["severe"], 720)
        self.assertEqual(r["freezing"], 900)
        self.assertEqual(r["day_change"], 31)
