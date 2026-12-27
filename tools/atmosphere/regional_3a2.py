# SPDX-License-Identifier: GPL-3.0-or-later
"""One regional wobble trial registered in docs/atmosphere/3a-wobble.md."""
from functools import cache
from hashlib import blake2b
from math import cos, floor, pi, radians, sin, tau
from shutil import copyfile

import numpy as np

from . import variety_3a2 as v, variety_evidence_3a2 as evidence

OUT = v.a.OUT/"regional"
DOC = v.a.DOC/"3a2/regional"
ARMS = ("band", "both", "regional")


@cache
def phase(seed, hemisphere, component, wave, knot):
    key = f"{seed}|{hemisphere}|{component}|{wave}|{knot}".encode("ascii")
    return tau*int.from_bytes(blake2b(key, digest_size=8).digest(), "big")/2**64


def anomaly(seed, x, y, tick):
    """Cosine crossfade between regional waves, continuous at year and longitude seams."""
    taper = max(0., min(1., abs(y)/8, (45-abs(y))/15))
    gain = taper*taper*(3-2*taper)

    def component(axis, amplitude):
        value = 0.
        for wave, days in ((4, 10), (7, 6)):
            time = tick/(days*v.t.DAY)
            i = floor(time)
            fraction = .5-.5*cos(pi*(time-i))
            angle = wave*radians(x)
            def sample(k):
                return sin(angle+phase(seed, y >= 0, axis, wave, k))
            value += (1-fraction)*sample(i)+fraction*sample(i+1)
        return gain*amplitude*value
    return component("east", 1.15), component("north", .80)


class RegionalBand(v.VariableBand):
    def perturb(self, x, y, tick, season=None):
        if self.arm != "regional":
            return super().perturb(x, y, tick, season)
        flow = self.systems.at(x, y, tick)
        u, w = self.blend(flow[:2], flow[2:], **self.weights(y))
        du, dv = anomaly(self.systems.bg.world_seed, x, y, tick)
        return u+du, w+dv


def report():
    evidence.main(ARMS, OUT, DOC, ("Moving systems + original wobble", "Moving systems + regional wobble"))
    for name in ("audit.csv", "summary.csv", "coverage.csv"):
        copyfile(OUT/name, DOC/name)
    pairs = [r for r in v.rev.read(DOC/"pairs.csv") if r["bin"] == "fixed" and all(r[k] for k in ARMS)]
    rows = []
    for world in ["all", *sorted({r["world"] for r in pairs})]:
        for years in ("all", "0-1", "1-2", "0-2"):
            subset = [r for r in pairs if world in ("all", r["world"]) and years in ("all", r["second"])]
            for arm in ARMS:
                values = [float(r[arm]) for r in subset]
                low, median, high = np.percentile(values, [25, 50, 75])
                rows.append(dict(world=world, years=years, arm=arm, n=len(values),
                                 q25=low, median=median, q75=high))
    v.trial.save("years", rows, DOC)
    chart(rows)


def chart(rows):
    """Same birth templates in every row. Distances in degrees."""
    svg = ['<svg xmlns="http://www.w3.org/2000/svg" width="920" height="478" viewBox="0 0 920 478">',
           '<rect width="920" height="478" fill="#faf9f5"/>',
           '<style>text{font-family:Arial,sans-serif;fill:#163645;font-size:16px}</style>',
           '<text x="32" y="40" style="font-size:25px;font-weight:bold">Five days from identical birthplaces and dates</text>',
           '<text x="32" y="72">318 births repeated in three years   ·   Line shows middle 50%   ·   Dot shows median</text>',
           '<rect x="460" y="112" width="120" height="304" fill="#dcebd7"/>',
           '<text x="475" y="102">4–6° target</text>']
    for i in range(11):
        x = 220+60*i
        svg.append(f'<path d="M{x} 112v304" stroke="#ccd5d5"/><text x="{x}" y="442" text-anchor="middle">{i}°</text>')
    for i, (years, label) in enumerate(zip(("all", "0-1", "1-2", "0-2"),
                                           ("All year pairs", "Years 0 and 1", "Years 1 and 2", "Years 0 and 2"))):
        y = 152+i*76
        svg.append(f'<text x="32" y="{y+5}" font-weight="bold">{label}</text>')
        for arm, color, dy in (("both", "#ad542a", -13), ("regional", "#00756f", 13)):
            r = next(r for r in rows if r["world"] == "all" and r["years"] == years and r["arm"] == arm)
            a, b, c = [220+60*r[k] for k in ("q25", "median", "q75")]
            tag = "Old" if arm == "both" else "New"
            svg.extend([f'<path d="M{a} {y+dy}H{c}" stroke="{color}" stroke-width="5" stroke-linecap="round"/>',
                        f'<circle cx="{b}" cy="{y+dy}" r="7" fill="{color}"/>',
                        f'<text x="{c+13}" y="{y+dy+5}" style="fill:{color}">{tag} {r["median"]:.2f}°</text>'])
    (DOC/"separation.svg").write_text("\n".join(svg+["</svg>"]))


if __name__ == "__main__":
    v.main(OUT, ARMS, RegionalBand)
    report()
