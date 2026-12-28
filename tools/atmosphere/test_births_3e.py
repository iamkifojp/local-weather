# SPDX-License-Identifier: GPL-3.0-or-later
"""Birth chance directions and the spacing check."""
import unittest

import numpy as np

from . import births_3e as b, tracks_3a2 as t


class Flat:
    def at(self, x, y, phase):
        return y, 0., float("nan")


def path(lon, lat, tick, hours=48):
    return [dict(tick=tick+h*t.HOUR, lon=lon, lat=lat, belt=lat, u=0., v=0., strength=.5, reason="") for h in range(0, hours+1, 6)]


class Births(unittest.TestCase):
    def test_calendar_boundaries(self):
        for year in (-1, 0, 6, 25, 40, 59):
            self.assertEqual([b.climate_day(year*60+d, 60) for d in range(60)], list(range(60)))
            # Each fifth of a real year is exactly 73 days, or 12 climate days.
            for part in range(6):
                day = year*365+73*part
                self.assertEqual(b.climate_day(day-1, 365), (12*part-1) % 60)
                self.assertEqual(b.climate_day(day, 365), 12*part % 60)
        for calendar in ("game", "real"):
            with self.assertRaisesRegex(ValueError, "coverage"):
                b.season(type("Earth", (), {"weather_years": 31})(), None, None, None,
                         0, 40, 20, calendar)

    def test_favour_directions(self):
        base = b.favour(1., np.array(28.), 8., 0., .7)
        for better in ((29., 8., 0., .7), (28., 4., 0., .7), (28., 8., .06, .7), (28., 8., 0., .8)):
            self.assertGreater(b.favour(1., np.array(better[0]), *better[1:]), base)
        self.assertGreater(b.favour(1., np.array(26.), 8., 0., .7), b.favour(1., np.array(25.), 8., 0., .7))
        self.assertGreater(b.favour(1., np.array(25.), 8., 0., .7), 0)
        self.assertEqual(b.favour(0., np.array(28.), 8., 0., .7), 0)

    def test_spin_and_open_sea(self):
        s = b.planet_spin(np.array([2., 9., 12., 17., 20.]))
        self.assertTrue(np.all(np.diff(s) >= 0) and s[0] > 0 and s[-1] == 1)
        self.assertEqual(b.planet_spin(-12.), b.planet_spin(12.))
        self.assertAlmostEqual(sum(b.full_region(r, 1000) for r in range(144)), 1000*(np.sin(np.radians(20))-np.sin(np.radians(8))))

    def test_season(self):
        h = b.Chances.__new__(b.Chances)
        h.regions = {0: None}
        z = np.tile([28., 8., 0., .7], (2, 60, 1))
        z[0, :, 0] += np.cos(np.arange(60)*np.pi/30)  # One patch with a season, one without.
        h.patch = {0: (z, np.ones(2), np.ones(2))}
        h.tune(0, 0.)
        flat = np.stack([h.mass(0, d) for d in range(60)])
        h.tune(2, 1.)
        sharp = np.stack([h.mass(0, d) for d in range(60)])
        np.testing.assert_allclose(sharp[:, 1], flat[:, 1])
        self.assertEqual(sharp[:, 0].argmax(), 2)
        self.assertLess(sharp[32, 0]/sharp[2, 0], flat[30, 0]/flat[0, 0])

    def test_quiet_months(self):
        got = b.seasons([(.05, 12), (.65, 12), (.55, -12), (.05, -12)])
        self.assertEqual((got["quiet_n"], got["busy_n"], got["quiet_s"], got["busy_s"]), (50, 50, 50, 50))

    def test_crowded_only_near_living(self):
        first = path(178., 12., 0)
        for lon, tick, bad in ((-172., 6*t.HOUR, 1), (-160., 6*t.HOUR, 0), (-172., 60*t.HOUR, 0)):
            self.assertEqual(len(b.crowded({"1": first, "2": path(lon, 12., tick)}, Flat())), bad)


if __name__ == "__main__":
    unittest.main()
