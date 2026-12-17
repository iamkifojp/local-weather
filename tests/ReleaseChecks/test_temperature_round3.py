import math
import random
import unittest

from incident_replay import MARGIN, YEAR, YEARS, ramp
from temperature_round3 import needed, same_date, share, sliding_max, strengths
from volatile_sites import choose, option_a


def tile(lat, inland, index=1, biome="Desert", summer=27.):
    return dict(TileId=index, Biome=biome, BeltLatitude=lat, Continentality=inland, SummerMaxC=summer)


class RoundThreeTests(unittest.TestCase):
    def test_option_a(self):
        for lat, inland, expected in ((0, 0, .39), (20, 1, .65), (-50, 1, 1.6), (90, 1, 1.6), (50, 0, .96)):
            self.assertAlmostEqual(option_a(tile(lat, inland)), expected)
        for lat, inland in ((91, 0), (math.nan, 1), (30, 1.1)):
            with self.assertRaises(ValueError):
                option_a(tile(lat, inland))

    def test_sliding_max(self):
        values = [random.Random(1).random() for _ in range(200)]
        self.assertEqual(sliding_max(values, 7), [max(values[i:i+7]) for i in range(194)])

    def test_same_date_matches_brute_force(self):
        rng = random.Random(5)
        noise = [rng.gauss(0, 2.4) for _ in range(YEAR * YEARS)]
        hours = [0, 3, 700, YEAR - 1]
        for hot in (True, False):
            sign = 1 if hot else -1
            for length in (36, 84):
                expected, weights = [], ramp(length, 4.8)
                for year in range(YEARS):
                    for h in hours:
                        start = year * YEAR + h
                        if start + length > len(noise):
                            continue
                        record = max(sign * noise[y * YEAR + (h + k) % YEAR]
                                     for y in range(YEARS) for k in range(-168, length + 168))
                        expected.append(min((1.4 * (record - sign * noise[start + k]) + MARGIN) / w
                                            for k, w in enumerate(weights) if w))
                actual = needed(same_date(noise, hours, hot, length), 1.4)
                for x, y in zip(sorted(expected), actual, strict=True):
                    self.assertAlmostEqual(x, y)

    def test_constant_weather_needs_only_the_margin(self):
        need = needed(same_date([0.] * (YEAR * YEARS), [10, 500], True, 36), 1.)
        self.assertEqual(set(need), {MARGIN})
        self.assertEqual((share(need, 8), share(need, 7.9)), (100, 0))

    def test_tied_strength_never_weakens_climate(self):
        self.assertEqual(strengths(1.1, .5, True)["tied"], 17 * 1.1)
        self.assertEqual(strengths(.5, 1., True), dict(climate=8.5, tied=16.))

    def test_choice(self):
        pool = [tile(40, 1, 3), tile(-42, 1, 2), tile(44, 1, 1), tile(42, 1, 9, summer=20.), tile(5, 1, 8)]
        self.assertEqual(choose(pool, "Desert"), (pool[1], 3))
        with self.assertRaises(ValueError):
            choose(pool, "Tundra")


if __name__ == "__main__":
    unittest.main()
