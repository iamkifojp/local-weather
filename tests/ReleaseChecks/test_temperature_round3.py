import math
import random
import unittest

from incident_replay import YEAR, YEARS, ramp, replay
from temperature_round3 import WINTERS, needed, peak_margin, same_date, share, sliding_max, strengths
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
        rng = random.Random(1)
        values = [rng.random() for _ in range(200)]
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

    def test_ramp_peak_is_not_spare_strength(self):
        # With 10 degrees available the half-strength hour clears by 4, not 8.
        self.assertEqual(peak_margin([[(9, 1), (1, .5), (0, 0)]], 1, 10), 4)
        self.assertEqual(peak_margin([[(12, 1), (1, 0)]], 1, 10), -1)

    def test_raw_record_and_peak_across_new_year(self):
        data = [12 * math.cos(i / 24) + math.sin(i / 83) for i in range(YEAR * YEARS)]
        for hot in (True, False):
            sign = 1 if hot else -1
            for length in (36, 84):
                h = YEAR - 3
                starts = same_date(data, [h], hot, length, 24)
                self.assertEqual(len(starts), YEARS - 1)
                record = max(sign * data[y * YEAR + (h + k) % YEAR]
                             for y in range(YEARS) for k in range(-24, length + 24))
                for y, options in enumerate(starts):
                    peak = max(sign * data[y * YEAR + h + k] +
                               10 * min(1, k / 4.8, (length - k) / 4.8) for k in range(length))
                    self.assertAlmostEqual(peak_margin([options], 1, 10), peak - record)

    def test_winter_stack_against_direct_offsets(self):
        series = [math.sin(i / 24) * 9 for i in range(YEAR * YEARS)]
        for m in (.39, 1.6):
            for rule, winter in WINTERS.items():
                cold = 20 if rule == "vanilla" else 200 / 17 * m
                cooling = winter(m, 1.12)
                extra = cooling - 7 * cold / 20
                event = replay([x - extra for x in series], [5], False, cold, 84, 48)
                expected = min(series[y * YEAR + 5 + k] - cold * min(1, k / 4.8, (84 - k) / 4.8)
                               - cooling * min(1, (48 + k) / 20, (180 - 48 - k) / 20)
                               for y in range(YEARS) for k in range(84))
                self.assertAlmostEqual(min(event["peak"], event["tail"]), expected)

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
