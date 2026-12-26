# SPDX-License-Identifier: GPL-3.0-or-later
"""One registered comparison of corrected 1T-6 controls and regional safeguards."""
from dataclasses import asdict, replace
import json
from pathlib import Path
import subprocess
import sys

import numpy as np

from . import run_1t6 as six
from .run_1m import _write_csv

p, t, eq = six.p, six.t, six.eq
OUT = Path(".local/atmosphere/1t6b")
E2, E3 = eq.EQUATOR_OPTIONS[1:]
M2 = eq.MONSOON_OPTIONS[1]
PRESSURE = replace(E3, name="P", shelter_pressure=True)
CARRY = replace(E3, name="C", shelter_momentum=True)
BOTH = replace(PRESSURE, name="PC", shelter_momentum=True)
LOW = replace(M2, name="L", foothill_low=True)
INLAND = replace(LOW, name="LI", inland=True)
OPTIONS = {
    "Final": (None, None),
    "E3+M2": (E3, M2),
    "E2+M2": (E2, M2),
    "P+M2": (PRESSURE, M2),
    "C+M2": (CARRY, M2),
    "PC+M2": (BOTH, M2),
    "PC+L": (BOTH, LOW),
    "PC+LI": (BOTH, INLAND),
}
REGIONS = {"Equatorial Indian": ("JJA", "SON", "DJF"),
           "Maritime Continent": ("SON", "DJF"), "East Asia land": ("SON",)}


def safeguards(score, baseline):
    extra = {}
    for region, seasons in REGIONS.items():
        for season in seasons:
            now = score["regions"][region]["seasons"][season]
            old = baseline["regions"][region]["seasons"][season]
            extra[f"{region} {season}"] = now["within45"] >= old["within45"] - .05
    for sea in six.SEASONS_KEYS:
        now = score["regions"][sea]["seasons"]["DJF"]
        old = baseline["regions"][sea]["seasons"]["DJF"]
        extra[f"{sea} DJF speed"] = abs(now["speed"] - now["ref_speed"]) <= abs(old["speed"] - old["ref_speed"]) + .5
    return extra


def rank(result):
    score = result["regions"]
    return (result["checks"]["inherited_14"],
            sum(result["checks"].values()) + sum(result["extra"].values()),
            sum(result["checks"].values()),
            sum(score["Arabian Sea"]["seasons"][s]["within45"] for s in six.SEASON[:3]),
            score["World"]["all"])


def main(check=False):
    if not check and OUT.exists():
        raise FileExistsError(OUT)
    world, cache, hashes = p.load_verified_1b_cache()
    ref = p.load_reference()
    grid, inputs, _ = p.build_earth_inputs(world, cache, ref)
    dates = inputs[t.PRIMARY]
    pairs = list(OPTIONS.values())
    pairs += [(e, None) for e in dict.fromkeys(e for e, m in pairs if e)]
    pairs += [(None, m) for m in dict.fromkeys(m for e, m in pairs if m)]
    structural = six.run_structural_checks(grid, dates[20][1], pairs)
    print("Structural", structural, flush=True)
    if check:
        return

    OUT.mkdir()
    scales = json.loads((t.OUT / "results.json").read_text())["common_scales"]
    exact, _, caps, tables = six.inherited(OPTIONS, grid)
    o3, anomalies = six._base_o3(dates)
    annual = six.adjusted_annual(grid, anomalies)
    lon, lat = np.meshgrid(grid.lon_centers, grid.lat_centers)
    area = np.cos(np.radians(lat))
    masks = lat, lon, grid.land_frac <= .5, grid.land_frac > .5
    regions = {**six._ranking_masks(*masks), **six._region_masks(*masks)}
    obs = p.reference_fields(ref, grid)
    truth = {h: np.array([[obs[d]["u" + z], obs[d]["v" + z]] for d in six.DAYS])
             for h, z in (("surface", "10"), ("lower", "850"), ("upper", "250"))}
    scores, rows, monthly, dev = {}, [], [], []
    for name, (e, m) in OPTIONS.items():
        states = {d: eq.apply(grid, o3[d], annual, e, m) for d in six.DAYS}
        result = six._score_candidate(name, states, scales, truth, regions, area,
                                      scores.get("Final"), exact[name]["passed"])
        scores[name] = result
        winds = six.r5.vectors(states, scales["surface"])
        for region, mask in regions.items():
            for k, season in enumerate(six.SEASON):
                stats = six.r5.score(winds, truth["surface"], mask, area, [k])
                rows.append(dict(candidate=name, region=region, season=season, **stats))
        if name == "Final":
            continue
        result["extra"] = safeguards(result, scores["Final"])
        result["passed_all_30"] = result["all_passed"] and all(result["extra"].values())
        print(name, rank(result), flush=True)
        months = six._monthly_table(grid, ref, annual, anomalies, scales, e, m, regions, area, lat, lon)
        monthly.extend(dict(candidate_name=name, **r) for r in months)
        dev.extend(dict(candidate_name=name, **r) for r in six._dev_changes(scales, e, m))

    closest = max(list(OPTIONS)[1:], key=lambda name: rank(scores[name]))
    for label, data in (("regions", rows), ("monthly", monthly), ("dev", dev),
                        ("inherited_dev", tables["dev"]), ("inherited_jets", tables["jets"])):
        _write_csv(OUT / f"{label}.csv", data)
    t.write_json(OUT / "results.json", dict(closest=closest, structural=structural, scores=scores,
                                           inherited=exact, caps=caps))
    here = Path(__file__).parent
    hashes.update({str(path): p.compute_sha256(Path(path)) for path in (*p.DEV_WORLDS, p.Z850, t.o.SST_NPZ)})
    t.write_json(OUT / "manifest.json", dict(
        command="python3 -B -m tools.atmosphere.run_1t6b", numpy=np.__version__, python=sys.version,
        commit=subprocess.check_output(["git", "rev-parse", "HEAD"], text=True).strip(),
        options={n: [asdict(x) if x else None for x in pair] for n, pair in OPTIONS.items()},
        inputs=hashes, scales=scales,
        code={q.name: p.compute_sha256(q) for q in sorted(here.glob("*.py"))},
        outputs={q.name: p.compute_sha256(q) for q in sorted(OUT.iterdir())}))
    print("Closest", closest)


if __name__ == "__main__":
    main("--check" in sys.argv)
