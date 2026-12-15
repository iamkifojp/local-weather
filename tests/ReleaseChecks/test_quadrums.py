"""Boundary cases for the unrounded percentage-point and ratio checks."""
import unittest

from compare_quadrums import fails_rain_limits, periods


class RainLimits(unittest.TestCase):
    def test_phase_halves_wrap_and_reverse(self):
        months = [dict(Rain=i / 100, Snow=0, Reliable=i != 0) for i in range(12)]
        year = {"Local": [dict(Rain=.055, Snow=0)] * 4, "LocalTwelfths": months}
        warm, cool = periods(year, "Local", True)[4:]
        self.assertAlmostEqual(warm["TypicalRain"], .035)
        self.assertAlmostEqual(cool["Rain"], .075)
        self.assertIsNone(cool["TypicalRain"])
        self.assertEqual(periods(year, "Local", False)[4:], [cool, warm])

    def test_inclusive_limits(self):
        for predicted, actual in [(2, 3), (3, 2), (12, 10), (10, 12)]:
            self.assertFalse(fails_rain_limits(predicted, actual))

    def test_miss_in_either_direction(self):
        for high, low in [(3.000001, 2), (12.000001, 10), (1.6, 0.49), (1, 0)]:
            self.assertTrue(fails_rain_limits(high, low))
            self.assertTrue(fails_rain_limits(low, high))

    def test_both_strictly_below_one(self):
        self.assertFalse(fails_rain_limits(0, 0.999999))
        self.assertFalse(fails_rain_limits(0.999999, 0))


if __name__ == "__main__":
    unittest.main()
