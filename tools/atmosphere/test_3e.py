# SPDX-License-Identifier: GPL-3.0-or-later
"""The fitted array rules must equal the storm rules the simulation runs."""
import random
import unittest

import numpy as np

from . import calibrate_3e as c, lifecycle_3c2 as f, structure_3b as s


class Fit(unittest.TestCase):
    def test_array_step_equals_rules(self):
        rng = random.Random(2)
        for n in range(3000):
            r = np.r_[c.LOW+(c.HIGH-c.LOW)*np.array([rng.random() for _ in c.LOW]), rng.uniform(0, 2), rng.uniform(5, 35), rng.uniform(12, 200), 0, rng.uniform(80, 300), .3, rng.uniform(0, .05), rng.uniform(4, 12), rng.uniform(.5, 2), rng.uniform(80, 110), rng.uniform(.1, 1.5)] if n % 2 else c.vector(f.FULL)
            sst, q, shear = rng.choice([float("nan"), rng.uniform(12, 32)]), rng.uniform(.05, 1), rng.uniform(0, 45)
            land, lat, vig = rng.choice([0., 1., rng.random()]), rng.uniform(0, 45), rng.uniform(.82, 1.18)
            v, phase, dry = rng.uniform(5, 65), rng.random(), rng.uniform(0, 60)
            late, age, born = rng.uniform(0, 200), rng.uniform(0, 330), rng.uniform(-2, 2)
            life = r[13]*np.exp(.3*born) if n % 2 else 0.
            e = s.EnvSample(sst, sst, land, land, q, shear, 0., 0., 0., 1013., 0., 0.)
            want, hours, _ = f.step(s.StormState(v, 5., phase, age, True, True), dry, e, lat, vig, c.rules(r), late=late, life=life)
            got = c.step(*map(np.array, (v, phase, dry, lat, land, sst, q, shear)), vig, r, late=late, age=age, born=born)
            for x, y in zip((want.v_max, want.front_phase, hours), got):
                self.assertAlmostEqual(x, float(y), places=9)

    def test_chosen_rules_die_over_land(self):
        for rules, q, limit in [(r, *x) for r in (c.full(), c.edge()) for x in ((.2, 5), (.9, 12))]:
            for v in (12., 30., 45., 60., 75.):
                steps = limit+(v > 60)  # The registered limits cover storms up to 60 m/s.
                st, dry, e = s.StormState(v, 5., 0., 0., True, True), 0., s.EnvSample(float("nan"), 25., 1., 1., q, 20., 0., 0., 0., 1013., 0., 0.)
                for _ in range(steps):
                    before = st.v_max
                    st, dry, _ = f.step(st, dry, e, 20., 1.18, rules)
                    self.assertLessEqual(st.v_max, before)
                self.assertLess(st.v_max, 10)


if __name__ == "__main__":
    unittest.main()
