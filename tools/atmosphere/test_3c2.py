# SPDX-License-Identifier: GPL-3.0-or-later
"""Pure 3C-2 lifecycle, clock and ledger checks."""
from datetime import datetime
import random
import unittest

from . import lifecycle_3c2 as f, structure_3b as s, tracks_3a2 as t, trail_3b2 as tr


def env(sst=28., q=.8, shear=8., land=0., fi=0.):
    return s.EnvSample(sst, sst, land, land, q, shear, 0., 0., 0., 1013., 0., fi)


def run(e, rules, v=45., hours=120, lat=20., phase=0.):
    state, dry, out = s.StormState(v, 5., phase, 0., True, True), 0., [v]
    for _ in range(hours//6):
        state, dry, _ = f.step(state, dry, e, lat, 1., rules)
        out.append(state.v_max)
    return out


class Lifecycle(unittest.TestCase):
    def test_control_matches_frozen(self):
        rng = random.Random(3)
        for _ in range(3000):
            st = s.StormState(rng.uniform(5, 65), rng.uniform(2, 9), rng.random(), rng.randrange(0, 330, 6), True, True)
            e = env(rng.choice([float("nan"), rng.uniform(12, 32)]), rng.uniform(.05, 1), rng.uniform(0, 45),
                    rng.choice([0., 1., rng.random()]), rng.random())
            lat = rng.uniform(-45, 45)
            want, got = s.step_state(st, e, lat, 1.05), f.step(st, 0., e, lat, 1.05, f.CONTROL)[0]
            for k in ("v_max", "r_outer", "front_phase"):
                self.assertAlmostEqual(getattr(want, k), getattr(got, k), places=10)
            self.assertEqual((want.core_active, want.rain_active), (got.core_active, got.rain_active))

    def test_land_and_dry_cutoffs(self):
        nan = float("nan")
        for rules in (f.CONTROL, *f.SINGLES, f.FULL):
            for q in (.1, .2, .5, .9):
                for v in (12., 25., 60.):
                    track = run(env(nan, q, 20., 1.), rules, v)
                    self.assertTrue(all(b <= a for a, b in zip(track, track[1:])))
            for v in (12., 30., 45., 60.):
                self.assertLess(run(env(nan, .2, 20., 1.), rules, v)[5], 10)
                self.assertLess(run(env(nan, .9, 20., 1.), rules, v)[12], 10)
            self.assertLess(run(env(18., .2, 30.), rules, 20.)[12], 10)

    def test_gradual_sea_and_bounded_post(self):
        lo, hi = run(env(25.99), f.FULL, 30., 6)[-1], run(env(26.), f.FULL, 30., 6)[-1]
        self.assertLess(abs(lo-hi), .05)
        cold = env(20., .65, 25.)
        self.assertGreater(run(cold, f.FULL, 30., 48, 35., .8)[-1], run(cold, f.CONTROL, 30., 48, 35., .8)[-1])
        track = run(cold, f.FULL, 30., 240, 35., .8)
        self.assertTrue(all(b < a for a, b in zip(track, track[1:])))

    def test_recovers_over_warm_water(self):
        state, dry, _ = f.step(s.StormState(30., 5., 0., 60., True, True), 0., env(float("nan"), .7, 8., 1.), 18., 1., f.FULL)
        low = state.v_max
        for _ in range(4):
            state, dry, _ = f.step(state, dry, env(30.), 18., 1., f.FULL)
        self.assertGreater(state.v_max, low+5)
        self.assertEqual(dry, 0)

    def test_ledger_matches_frozen(self):
        rng = random.Random(5)
        old, new = tr.WakeLedger(), f.Ledger()
        for sid in map(str, range(12)):
            rows = [dict(tick=int(sid)*100000+k*6*t.HOUR, lon=(178+rng.uniform(-6, 6)+180) % 360-180, lat=15+rng.uniform(-5, 5),
                         v_max=rng.uniform(8, 60), r_outer=rng.uniform(3, 8), land=0., u=2., v=1.) for k in range(20)]
            old.add_storm_rows(sid, rows)
            new.add(sid, rows)
        for _ in range(300):
            q = (rng.uniform(172, 180), rng.uniform(5, 25), rng.randrange(0, 3000000), str(rng.randrange(14)))
            for x, y in zip(old.wake_at(*q), new.wake(*q)):
                self.assertAlmostEqual(x, y, places=10)

    def test_earth_clock(self):
        from .run_3c2 import earth_clock
        one, two = earth_clock(datetime(1999, 12, 28)), earth_clock(datetime(2000, 1, 5))
        self.assertEqual(two.wake0-one.wake0, 8*24*t.HOUR)
        self.assertEqual(one.at(24)[2]-one.at(0)[2], 24*t.HOUR)
        self.assertAlmostEqual((one.at(240)[0]-one.at(0)[0])/t.DAY, 10*60/365.25, places=3)
        self.assertLess(abs(two.season0-one.at(192)[0])/t.DAY, .05)
        led = f.Ledger()
        led.add("a", [dict(tick=one.wake0, lon=0., lat=15., v_max=50., r_outer=5., land=0., u=2., v=0.)])
        self.assertGreater(led.wake(0., 15., one.at(576)[2], "b")[0], 0)
        self.assertEqual(led.wake(0., 15., one.at(582)[2], "b"), (0., 0.))


if __name__ == "__main__":
    unittest.main()
