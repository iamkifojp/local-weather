import pathlib
import sys
import unittest

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parent))
from temperature_preview import forecast_band, label
from temperature_extremes import YEAR, caps, exposure, guarded_offset, summarize


class TemperatureExtremes(unittest.TestCase):
    def test_forecast_bands(self):
        self.assertEqual(label(38.2), "35 to 40°")
        self.assertEqual(label(-1.2), "−5 to 0°")
        for t in (-35, -0.01, 0, 5, 39.99):
            low, high = forecast_band(t)
            self.assertTrue(low <= t < high)
            self.assertEqual(high - low, 5)

    def test_opening_thresholds(self):
        for temp, hot, cold in [(0, False, False), (0.1, False, True), (14.9, False, True),
                                (15, False, False), (19.9, False, False), (20, True, False)]:
            self.assertEqual(any(exposure([temp]*YEAR, True)), hot)
            self.assertEqual(any(exposure([temp]*YEAR, False)), cold)

    def test_carry_over(self):
        season = [16]*YEAR
        season[-1] = 20
        w = exposure(season, True)
        self.assertAlmostEqual(w[0], 1/4.8)
        self.assertEqual(w[4], 1)
        self.assertAlmostEqual(w[82], 1/4.8)
        self.assertEqual(w[83], 0)

    def test_only_incident_offset_is_moderated(self):
        for request in (0, 0.1, 7, 17, 20):
            for x in range(-60, 61):
                mild = guarded_offset(x, request, 0)
                self.assertTrue(0 <= mild <= min(request, max(-x, 0)))
                self.assertAlmostEqual(guarded_offset(x, request, 1), request)
                self.assertTrue(mild <= guarded_offset(x, request, 0.5) <= request)

    def test_equal_geography_and_missing_season(self):
        row = dict(seasonal=[18]*YEAR, outdoor=[18]*YEAR, Continentality=1, AridityRatio=1)
        self.assertEqual(caps(row)[-1], 0.25)
        self.assertIsNone(summarize(row, True))
        self.assertIsNone(summarize(row, False))

    def test_cold_winter_does_not_amplify_summer(self):
        row = dict(seasonal=[-30, 25]*(YEAR//2), outdoor=[-35, 34]*(YEAR//2),
                   Continentality=1, AridityRatio=1)
        heat = summarize(row, True)
        self.assertEqual(heat["new_unsafe_hours"], 0)
        self.assertGreater(heat["guarded"], 34)
        self.assertLessEqual(heat["guarded"], 36)
