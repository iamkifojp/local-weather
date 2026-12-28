# SPDX-License-Identifier: GPL-3.0-or-later
"""4B-1 revision. Scores one rule once. See docs/atmosphere/4b-local-winds.md for the registered marks."""
import json
from pathlib import Path
import subprocess

import numpy as np

from . import places_4b as places, run_4b as r
from .local_4b import REVISED, Option

OLD = Option("s0.62_t0.6_b2.5", .62, .6, 2.5)
OUT = r.OUT / "revision.json"


def sides(d, o):
    """Average wind as a share of the region's where a steady wind meets a mountain, as in review_4b_direction."""
    g, w = d["ground"], d["region"]
    size = np.maximum(np.hypot(w["u"], w["v"]), 1e-9)
    e, n = w["u"] / size, w["v"] / size
    behind, ahead = (np.array([g.barrier(s * e[k], s * n[k]) for k in range(4)]) for s in (-1, 1))
    mine = np.array([np.hypot(*g.terrain(e[k], n[k], o)) for k in range(4)])
    real = d["truth"]["speed"].mean(1) / np.maximum(w["speed"], .1)
    ok = d["groups"]["edge"] & d["inland"] & (d["height"] < 1200) & (size > .5) & (size / np.maximum(w["speed"], .1) >= .7)
    parts = dict(behind=ok & (behind > .3) & (ahead < .15), ahead=ok & (ahead > .3) & (behind < .15), neither=ok & (ahead < .15) & (behind < .15))
    return {k: dict(real=real[m].mean(), rule=mine[m].mean(), n=int(m.sum())) for k, m in parts.items()}


def main():
    if OUT.exists():
        raise FileExistsError(OUT)
    d = r.load()
    scores = {h: r.score(d, REVISED, m) for h, m in dict(west=d["west"], east=~d["west"]).items()}
    values, good = r.contrast(d, REVISED)
    good["mean"] = .75 <= values["mean"] <= 1.05
    foot, foot_ok = places.checks(REVISED)
    old, new = sides(d, OLD), sides(d, REVISED)
    miss = lambda x: abs(x["ahead"]["rule"] - x["ahead"]["real"])
    marks = dict({h: r.marks(s) for h, s in scores.items()}, contrast=good, places=foot_ok, into_mountain=dict(closer=miss(new) < miss(old)))
    result = dict(rule=REVISED.name, passed=all(all(m.values()) for m in marks.values()), marks=marks, scores=scores,
                  contrast=values, places=foot, sides=dict(old=old, new=new),
                  commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
                  code={n: r.p.compute_sha256(Path(__file__).parent / n) for n in ("local_4b.py", "places_4b.py", "run_4b.py", "run_4b2.py")})
    plain = lambda x: bool(x) if isinstance(x, np.bool_) else float(x)
    OUT.write_text(json.dumps(result, indent=2, default=plain) + "\n")
    print("passed", result["passed"], "| missed", [f"{k}.{n}" for k, m in marks.items() for n, v in m.items() if not v])


if __name__ == "__main__":
    main()
