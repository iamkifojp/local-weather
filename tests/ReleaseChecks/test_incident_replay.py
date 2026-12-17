import math
import unittest

from incident_replay import YEAR, YEARS, factors, ramp, reconstruct, replay, stats, windows, winter_summary


class IncidentTests(unittest.TestCase):
    def test_boundaries_and_wrap(self):
        self.assertEqual(windows([20, 19, 21], True), [[2, 0]])
        self.assertEqual(windows([0, 1, 15, 14, -1], False), [[1], [3]])
        self.assertEqual(windows([20, 21], True), [[0, 1]])
        self.assertFalse(windows([0, 15], False))

    def test_model(self):
        site = dict(Continentality=1, BeltLatitude=-60, SummerMaxC=30, WinterMinC=-10, ExposureScore=0)
        self.assertAlmostEqual(factors(site)[-1], 1.1)
        site["BeltLatitude"] = 60
        site["ExposureScore"] = 1
        self.assertAlmostEqual(factors(site)[-1], 1)
        site["Continentality"] = math.nan
        with self.assertRaises(ValueError):
            factors(site)

    def test_solar_guard(self):
        row = dict(seasonal=[0]*YEAR, means=[0]*8, outdoor=[0]*YEAR)
        with self.assertRaises(ValueError):
            reconstruct(row, .85)

    def test_margin_inclusive(self):
        self.assertEqual(stats([7.999, 8, 9])["below"], 1)

    def test_ramps(self):
        self.assertEqual(ramp(36, 4.8)[5:32], [1]*27)
        self.assertAlmostEqual(ramp(84, 4.8)[-1], 1/4.8)
        self.assertEqual(ramp(180, 20)[10], .5)

    def test_no_year_stitch_or_tail_credit(self):
        result = replay([10]*(YEAR*YEARS), [YEAR-1], False, 20, 36)
        self.assertEqual(result["omitted"], 1)
        self.assertEqual(result["inside"]["best"], 0)
        self.assertEqual(result["complete"]["median"], 20)
        self.assertEqual(result["tail"], -10)

    def test_stacked_peak_and_seasonal_drift(self):
        data = [5]*(YEAR*YEARS)
        data[6] = -5
        early = replay(data, list(range(84)), False, 20, 84, 0)
        late = replay(data, list(range(84)), False, 20, 84, 48)
        self.assertAlmostEqual(early["peak"], -27.1)
        self.assertEqual(late["peak"], -32)
        self.assertEqual(late["paired"]["best"], 27)

    def test_winter_against_exhaustive(self):
        for low in (0, 10, 100, 199):
            base = [10]*200
            base[low] = -10
            weights = ramp(180, 20)
            truth = min(base[i+j] - 7*w for i in range(21) for j, w in enumerate(weights))
            self.assertEqual(winter_summary(base, 1, 180)["trough"], truth)
