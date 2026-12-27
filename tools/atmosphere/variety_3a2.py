# SPDX-License-Identifier: GPL-3.0-or-later
"""One physical-speed round. See docs/atmosphere/3a-variety.md."""
import csv
import gzip
import json
from functools import cache
from time import perf_counter

import numpy as np

from . import band_3a2 as base
from .forcing_3a2 import Highs, Moving

trial = base.trial
a, t, rev = trial.a, trial.t, trial.rev
OUT = a.OUT/"variety"
ARMS = ("band", "moving", "wobble", "both")


class VariableBand(base.TyphoonBand):
    def __init__(self, winds, arm, systems, highs):
        super().__init__(winds)
        self.arm, self.systems, self.highs = arm, systems, highs

    def perturb(self, x, y, tick, season=None):
        east = north = 0.
        if self.arm in ("moving", "both"):
            flow = self.systems.at(x, y, tick)
            east, north = self.blend(flow[:2], flow[2:], **self.weights(y))
        if self.arm in ("wobble", "both"):
            changed = self.highs.at(x, y, tick, True, season)
            static = self.highs.at(x, y, tick, False, season)
            east += changed[0]-static[0]
            north += changed[1]-static[1]
        return east, north

    def sample(self, lon, lat, tick):
        flow, (u, v) = super().sample(lon, lat, tick)
        du, dv = self.perturb(lon, lat, tick)
        return flow, (u+du, v+dv)


def earth(out=OUT, extra=None):
    data, inputs, _ = a.p.load_verified_1b_cache()
    grid = a.p.build_earth_inputs(data, inputs, a.p.load_reference())[0]
    systems, highs = Moving(grid, 0), Highs(grid, 0)
    moving, wobble = [VariableBand(None, arm, systems, highs) for arm in ARMS[1:3]]

    regional = extra(None, "regional", systems, highs) if extra else None

    @cache
    def effects(x, y, date, season):
        args = x, y, rev.weather_tick(date), a.e.SEASON.index(season)
        return moving.perturb(*args), wobble.perturb(*args), regional.perturb(*args) if regional else (0., 0.)

    def predict(rows):
        fields = base.predictions(rows)
        m, w, delta = np.array([effects(float(r["lon"]), float(r["lat"]), r["date"], r["season"])
                         for r in rows]).transpose(1, 2, 0)
        band = fields["model_band"]
        fields.update(model_moving=band+m, model_wobble=band+w, model_both=band+m+w)
        if regional:
            fields["model_regional"] = band+delta
        return fields

    trial.observations(out, predict)


def simulate(path, controls, writer, checks, repeats, arms=ARMS, factory=VariableBand):
    name = path.stem.removeprefix("full-local-weather-")
    world, grid, _ = a.e.load_world(path)
    systems, highs = Moving(grid, world.seed), Highs(grid, world.seed)
    surface, wind = t.Surface(path), t.Winds(name)
    fastest = rev.reference_speed(controls)
    for arm in arms:
        band = factory(wind, arm, systems, highs)
        for y in (-20, -12, 0, 12, 20):
            for tick in (-1, t.YEAR):
                assert np.max(abs(np.subtract(*[band.sample(x, y, tick)[1] for x in (-180, 180)]))) < 1e-8
            if arm == "wobble":
                series = [band.perturb(153, y, i*t.YEAR) for i in range(12)]
                assert np.max(abs(np.sum(series[:-1], axis=0))) < 1e-10
                assert np.max(abs(np.subtract(series[0], series[-1]))) < 1e-10

        def run(birth):
            return t.integrate(birth, band.winds, surface, .25, 2, rev.PACE, 1., 6,
                               unrestricted=True, band=band)

        replay = {}
        for sid, control in controls.items():
            key = dict(world=name, arm=arm, weight="band", speed="physical", id=sid)
            track = replay[sid] = run(control[0])
            check = rev.inspect(key, track, control, 1., fastest)
            checks.append(check)
            if writer.fieldnames is None:
                writer.fieldnames = [*key, "active", *track[0]]
                writer.writeheader()
            for i, row in enumerate(track):
                writer.writerow(dict(**key, active=i*6 <= check["hours"], **row))
            x, y, start = control[0]
            if start < 0:
                continue
            for year in range(3):
                tick = start % t.YEAR + year*t.YEAR
                repeat = track if tick == start else run((x, y, tick))
                point = repeat[20]
                repeats.append(dict(**key, year=year, tick=tick, lon=point["lon"], lat=point["lat"],
                                    alive=not any(r["reason"] for r in repeat[:20])))
        band = factory(t.Winds(name), arm, systems, highs)
        for sid in reversed(replay):
            for r, s in zip(replay[sid], run(controls[sid][0]), strict=True):
                assert all(r[k] == s[k] or (k == "sea" and np.isnan(r[k]) and np.isnan(s[k])) for k in r)
        print(name, arm, "replay matched", flush=True)


def main(out_dir=OUT, arms=ARMS, factory=VariableBand):
    start = perf_counter()
    hashes = rev.inputs()
    out_dir.mkdir(exist_ok=True)
    worlds = t.calendar()
    checks, repeats = [], []
    with gzip.open(out_dir/"tracks.csv.gz", "wt", compresslevel=1) as out:
        writer = csv.DictWriter(out, fieldnames=None)
        for path in a.r.DEV:
            simulate(path, worlds[path.stem.removeprefix("full-local-weather-")], writer, checks, repeats, arms, factory)
    assert len(checks) == 441*len(arms) and len(repeats) == 425*len(arms)*3
    trial.save("audit", checks, out_dir)
    trial.save("summary", rev.summarize(checks), out_dir)
    trial.save("repeats", repeats, out_dir)
    earth(out_dir, factory if "regional" in arms else None)
    (out_dir/"manifest.json").write_text(json.dumps(dict(hashes=hashes, seconds=perf_counter()-start), indent=2))


if __name__ == "__main__":
    main()
