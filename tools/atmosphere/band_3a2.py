# SPDX-License-Identifier: GPL-3.0-or-later
"""Typhoon-only synthetic 600 hPa steering band and registered comparison."""
import json
from time import perf_counter

import numpy as np

from . import latitude_3a2 as trial

OUT = trial.a.OUT/"band"


class TyphoonBand:
    """Shared field. Storm identity, strength, drift and inertia are external."""

    def __init__(self, winds):
        self.winds = winds

    @staticmethod
    def weights(lat):
        return dict(w_east=.25, w_north=trial.weight(lat))

    @staticmethod
    def blend(lo, hi, w_east, w_north):
        return (lo[0]+w_east*(hi[0]-lo[0]), lo[1]+w_north*(hi[1]-lo[1]))

    def sample(self, lon, lat, tick):
        flow = self.winds(lon, lat, tick)
        return flow, self.blend(flow[:2], flow[2:], **self.weights(lat))


def predictions(rows):
    fields = trial.bands(rows)
    weights = [TyphoonBand.weights(float(r["lat"])) for r in rows]
    fractions = {k: np.array([w[k] for w in weights]) for k in weights[0]}
    for source in ("model", "era"):
        lo, hi = [np.array([[float(r[source+level+"_"+axis]) for r in rows]
                            for axis in "uv"]) for level in ("850", "250")]
        band = np.array(TyphoonBand.blend(lo, hi, **fractions))
        assert np.max(abs(band[0]-fields[source+"_1/4"][0])) < 1e-12
        assert np.max(abs(band[1]-fields[source+"_latitude"][1])) < 1e-12
        fields[source+"_band"] = band
    return fields


def report():
    read = trial.rev.read
    groups = read(OUT/"groups.csv")
    scores = read(OUT/"scores.csv")
    old = read(trial.a.DOC/"3a2/latitude/scores.csv")
    index = {(r["weight"], r["split"], r["sample"]): float(r["vector"]) for r in scores}
    for r in old:
        assert abs(index[r["weight"], r["split"], r["sample"]]-float(r["vector"])) < 1e-10
    rows = []
    for label in dict.fromkeys(r["weight"] for r in scores):
        for split in ("even", "odd"):
            def mean(w):
                return (index[w, split, "original"]+index[w, split, "bend"])/2
            selected = [r for r in groups if r["weight"] == label and r["split"] == split
                        and r["sample"] == "NW_typhoon" and r["eligible"] == "True"]
            components = {k: np.average([float(r[k]) for r in selected], weights=[int(r["n"]) for r in selected])
                          for k in ("u", "v", "obs_u", "obs_v")}
            nw = index[label, split, "NW_typhoon"]
            rows.append(dict(weight=label, split=split, combined=mean(label), nw=nw, **components,
                             combined_worse_fixed=mean(label) > mean("model_1/4"),
                             combined_worse_latitude=mean(label) > mean("model_latitude"),
                             nw_worse_fixed=nw > index["model_1/4", split, "NW_typhoon"],
                             nw_worse_latitude=nw > index["model_latitude", split, "NW_typhoon"]))
    trial.save("comparison", rows, OUT)


def main():
    start = perf_counter()
    OUT.mkdir(exist_ok=True)
    for y, north in ((0, .5), (10, .5), (15, .375), (20, .25), (90, .25)):
        for lat in (y, -y):
            u, v = TyphoonBand.blend((0., 0.), (1., 1.), **TyphoonBand.weights(lat))
            assert abs(u-.25) < 1e-12 and abs(v-north) < 1e-12
    hashes = trial.rev.inputs()
    trial.observations(OUT, predictions)
    report()
    results = trial.generated(OUT, TyphoonBand)
    print(results)
    results.update(hashes=hashes, seconds=perf_counter()-start)
    (OUT/"manifest.json").write_text(json.dumps(results, indent=2))


if __name__ == "__main__":
    main()
