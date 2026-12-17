import math
import random
import unittest

from incident_replay import YEAR, YEARS, ramp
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
                        expected.append(min(1.4 * (record - sign * noise[start + k]) / w
                                            for k, w in enumerate(weights) if w))
                actual = needed(same_date(noise, hours, hot, length), 1.4)
                for x, y in zip(sorted(expected), actual, strict=True):
                    self.assertAlmostEqual(x, y)

    def test_share_counts_records_reached(self):
        self.assertEqual(needed([[(2., 1), (1., .25)], [(4., 1)]], .5), [1., 2.])
        self.assertEqual((share([1., 2.], 1.), share([1., 2.], 2.), share([1., 2.], .9)), (50, 100, 0))

    def test_strength_is_proportional_and_below_vanilla(self):
        self.assertAlmostEqual(strengths(.4, True)["proportional"], 4)
        self.assertAlmostEqual(strengths(.85, False)["proportional"], 10)
        for lat, inland in ((0, 0), (45, 1), (90, 1)):
            for hot in (True, False):
                sizes = strengths(option_a(tile(lat, inland)), hot)
                self.assertLess(sizes["proportional"], sizes["vanilla"])

    def test_choice(self):
        pool = [tile(40, 1, 3), tile(-42, 1, 2), tile(44, 1, 1), tile(42, 1, 9, summer=20.), tile(5, 1, 8)]
        self.assertEqual(choose(pool, "Desert"), (pool[1], 3))
        with self.assertRaises(ValueError):
            choose(pool, "Tundra")


if __name__ == "__main__":
    unittest.main()
