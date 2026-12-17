"""Round 2. Run after the two temperature-extremes captures."""
import json
from collections import defaultdict
from concurrent.futures import ProcessPoolExecutor
from math import isfinite
from statistics import median, pstdev

from incident_replay import (DURATIONS, EXPECTED_COVERAGE, EXPECTED_WORLD_SEED, MARGIN,
                             PROFILES, ROOT, YEAR, YEARS, factors, load, reconstruct,
                             replay, windows)
from temperature_variation import adjusted, ordinary


def contrast(site):
    inland, lat = site["Continentality"], abs(site["BeltLatitude"])
    if not (0 <= inland <= 1 and 0 <= lat <= 90):
        raise ValueError("Invalid geography")
    return (.68 + .32 * inland) * (.65 + .75 * min(1, max(0, (lat - 20) / 40)))


def census(tiles, rule=contrast):
    groups = defaultdict(list)
    seen = set()
    for tile in tiles:
        if tile["TileId"] in seen:
            raise ValueError("Duplicate census tile")
        seen.add(tile["TileId"])
        lat = abs(tile["BeltLatitude"])
        belt = "<30" if lat < 30 else "30–<60" if lat < 60 else "60+"
        for key in ("World", belt, tile["Biome"]):
            groups[key].append(rule(tile))
    if not seen:
        raise ValueError("Empty census")
    return {key: dict(n=len(v), low=min(v), median=median(v), high=max(v),
                      calm=sum(x < .75 for x in v), volatile=sum(x > 1.25 for x in v))
            for key, v in sorted(groups.items())}


def inputs(profile):
    data = json.loads((ROOT / f"contrast-{profile}.json").read_text())
    if (data["Profile"], data["WorldSeed"], data["Coverage"]) != (
            profile, EXPECTED_WORLD_SEED, EXPECTED_COVERAGE):
        raise ValueError("Wrong capture")
    pairs = load(profile) + list(zip(data["Rows"], data["Sites"], strict=True))
    if ([s["Code"] for _, s in pairs[9:]] != list("T1 T2 M1 M2 H1 H2".split())
            or len({s["TileId"] for _, s in pairs}) != 15):
        raise ValueError("Missing or duplicate sites")
    result = {}
    for row, site in pairs:
        if (any(row[k] != site[k] for k in ("Code", "TileId", "Continentality"))
                or len(row["seasonal"]) != YEAR or len(row["outdoor"]) != YEAR * YEARS
                or len(row["means"]) != 8
                or not all(map(isfinite, row["seasonal"] + row["outdoor"] + row["means"]))
                or abs(max(row["seasonal"]) - min(row["seasonal"]) -
                       (site["SummerMaxC"] - site["WinterMinC"])) > .001):
            raise ValueError(f"Invalid capture {site['Code']}")
        swing = site["DiurnalSwingFactor"]
        reconstruct(row, swing)
        base = adjusted(row, swing, 0)
        noise = [x-y for x, y in zip(row["outdoor"], base)]
        result[site["Code"]] = (site["TileId"], site["BeltLatitude"], site["Continentality"],
                                factors(site)[-1], contrast(site), row["seasonal"], base, noise)
    return census(data["Census"]), result


def measure(series, season, factor):
    stats = ordinary(series)
    out = {k: stats[k] for k in ("day_change", "low", "high", "hot_days", "freezing", "severe")}
    for hot, label, strength in ((True, "H", 17), (False, "C", 20)):
        for i, hours in enumerate(windows(season, hot), 1):
            for length in DURATIONS:
                event = replay(series, hours, hot, strength * factor, length)
                key = f"{label}{i}-{length}"
                out[key] = 100 * (1 - event["inside"]["below"] / event["inside"]["n"])
                out[key + "-best"] = event["inside"]["best"]
                out[key + "-paired"] = 100 * (1 - event["paired"]["below"] / event["paired"]["n"])
    return out


def summarize(samples):
    return {k: [median(v), min(v), max(v)] for k in samples[0]
            for v in [[s[k] for s in samples]]}


def study(args):
    code, target, sources = args
    tile, lat, inland, f, scale, season, base, _ = target
    report = dict(tile=tile, latitude=lat, inland=inland, arms={})
    for arm, multiplier in (("current", 1), ("distance", .5 + .5*inland), ("contrast", scale)):
        draws = {}
        for source, noise in sources.items():
            series = [x + multiplier*y for x, y in zip(base, noise, strict=True)]
            draws[source] = measure(series, season, f)
            draws[source]["sd"] = multiplier * pstdev(noise)
        report["arms"][arm] = dict(scale=multiplier, draws=draws,
                                   summary=summarize(list(draws.values())))
    return code, report


if __name__ == "__main__":
    profiles = [inputs(p) for p in PROFILES]
    counts, sites = profiles[0]
    if sites != profiles[1][1]:
        raise ValueError("Different site inputs across profiles")
    sources = {code: data[-1] for code, data in sites.items()}
    with ProcessPoolExecutor(max_workers=4) as pool:
        results = dict(pool.map(study, [(code, site, sources) for code, site in sites.items()]))
    report = dict(margin=MARGIN, census=dict(zip(PROFILES, [p[0] for p in profiles])), sites=results)
    (ROOT / "round2.json").write_text(json.dumps(report, allow_nan=False, indent=2) + "\n")
    print("Matched site inputs", len(results), "world counts", [p[0]["World"] for p in profiles])
