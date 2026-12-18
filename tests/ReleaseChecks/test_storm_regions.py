import unittest

from storm_regions import RADII, contrasts


class StormRegionTests(unittest.TestCase):
    def test_flat_and_partial(self):
        center = dict(radius=0, sector=-1, i=0, wet=1)
        samples = [center] + [dict(radius=r, sector=s, i=8*r+s, wet=1)
                              for r in RADII for s in range(8)]
        self.assertEqual(contrasts(samples, "wet"), [0]*5)
        self.assertEqual(contrasts([center], "wet"), [None]*5)
        self.assertIsNone(contrasts([s for s in samples if s["sector"] < 6], "wet")[-1])

    def test_sector_difference_and_order(self):
        rows = [dict(radius=0, sector=-1, i=0, t=1)]
        rows.extend(dict(radius=12, sector=s, i=s+1, t=3 if s < 2 else 1) for s in range(8))
        for samples in (rows, rows[::-1]):
            self.assertEqual(contrasts(samples, "t"), [None, None, None, .5, 2])
