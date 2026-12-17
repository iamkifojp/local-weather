import math
import unittest

from temperature_contrast import YEAR, YEARS, census, contrast, measure, summarize


def tile(lat, inland, index=1):
    return dict(TileId=index, BeltLatitude=lat, Continentality=inland, Biome="Forest")


class ContrastTests(unittest.TestCase):
    def test_targets_and_symmetry(self):
        for lat, inland, expected in ((0, 0, .442), (20, 1, .65), (45, 0, .76075),
                                      (60, 1, 1.4), (90, 1, 1.4)):
            self.assertAlmostEqual(contrast(tile(lat, inland)), expected)
            self.assertEqual(contrast(tile(lat, inland)), contrast(tile(-lat, inland)))

    def test_both_gradients(self):
        for lat in (0, 35, 60):
            values = [contrast(tile(lat, c)) for c in (0, .2, .5, .8, 1)]
            self.assertEqual(values, sorted(set(values)))
        for inland in (0, 1):
            values = [contrast(tile(lat, inland)) for lat in (20, 30, 45, 60)]
            self.assertEqual(values, sorted(set(values)))

    def test_invalid_fields(self):
        for lat, inland in ((91, 0), (math.nan, 1), (0, math.inf), (30, -.01)):
            with self.assertRaises(ValueError):
                contrast(tile(lat, inland))

    def test_census(self):
        rows = [tile(10, 1), tile(-30, .8, 2), tile(60, 1, 3)]
        result = census(rows)
        self.assertEqual(result["World"], result["Forest"])
        self.assertEqual([result[k]["n"] for k in ("<30", "30–<60", "60+")], [1, 1, 1])
        self.assertEqual((result["World"]["calm"], result["World"]["volatile"]), (1, 1))
        for bad in ([], rows + rows):
            with self.assertRaises(ValueError):
                census(bad)

    def test_whole_year_constant_heat(self):
        result = measure([25.] * (YEAR * YEARS), [25.] * YEAR, .5)
        self.assertEqual(result["H1-36"], 100)
        self.assertEqual(result["H1-84-paired"], 100)
        self.assertEqual(result["H1-84-best"], 8.5)
        self.assertNotIn("C1-36", result)

    def test_range_order(self):
        self.assertEqual(summarize([dict(a=x) for x in (7, 1, 3)]), dict(a=[3, 1, 7]))
