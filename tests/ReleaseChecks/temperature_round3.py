"""Round 3: distribution A with incident strength tied to ordinary variation. Run from repository root
after the two temperature-extremes captures. Two measures are reported side by side.

Season window: peak within the eligible window against its 20-year ordinary extreme (the owner's measure).
Same date (proposed): departure from the normal for that hour and date, over the complete event, against the
20-year extreme departure from 168 h before the start to 168 h after the end, wrapping the year.
"""
import json
import sys
from collections import deque
from concurrent.futures import ProcessPoolExecutor
from statistics import median

from incident_replay import (DURATIONS, EXPECTED_COVERAGE, EXPECTED_WORLD_SEED, MARGIN, PROFILES, ROOT,
                             YEAR, YEARS, factors, ramp, reconstruct, replay, windows, winter_summary)
from temperature_contrast import census, inputs, summarize
from temperature_variation import adjusted, ordinary
from volatile_sites import BIOMES, choose, load_candidates, option_a

PAD = 168
HEAT, COLD = 17, 20
TIED_SLOPE = 8  # strength of at least MARGIN + 8m, aimed at 80% of short events on the same-date test


def sliding_max(values, width):
    """Maximum of every full window of this width, in order."""
    queue, out = deque(), []
    for i, value in enumerate(values):
        while queue and values[queue[-1]] <= value:
            queue.pop()
        queue.append(i)
        if queue[0] <= i - width:
            queue.popleft()
        if i >= width - 1:
            out.append(values[queue[0]])
    return out


def references(noise, length, pad=PAD):
    """Highest ordinary departure near each start hour of the year, over all sampled years."""
    record = [max(noise[h::YEAR]) for h in range(YEAR)]
    wrapped = record[-pad:] + record + record[:length + pad]
    return sliding_max(wrapped, length + 2 * pad)[:YEAR]


def same_date(noise, hours, hot, length):
    """Options for each eligible start as (gap, ramp weight), one for the plateau and one per ramp hour.

    Gap is the same-date record minus the departure at that hour, at variation 1x. Departures scale with the
    multiplier m, so the strength a start needs is the smallest (m * gap + margin) / weight. See needed().
    """
    sign = 1 if hot else -1
    data = [sign * x for x in noise]
    reference = references(data, length)
    weights = ramp(length, 4.8)
    plateau = [i for i, w in enumerate(weights) if w == 1]
    edges = [(i, w) for i, w in enumerate(weights) if 0 < w < 1]
    best = sliding_max(data, len(plateau))
    starts = []
    for year in range(YEARS):
        for h in hours:
            i = year * YEAR + h
            if i + length <= len(data):
                r = reference[h]
                starts.append([(r - best[i + plateau[0]], 1)] + [(r - data[i + k], w) for k, w in edges])
    return starts


def needed(starts, multiplier):
    return sorted(min((multiplier * gap + MARGIN) / w for gap, w in options) for options in starts)


def share(values, strength):
    return 100 * sum(v <= strength + 1e-9 for v in values) / len(values)


def strengths(factor, multiplier, hot):
    climate = (HEAT if hot else COLD) * factor
    return dict(climate=climate, tied=max(climate, MARGIN + TIED_SLOPE * multiplier))


def volatile_inputs(profile):
    data = json.loads((ROOT / f"volatile-{profile}.json").read_text())
    if ((data["Profile"], data["WorldSeed"], data["Coverage"]) != (profile, EXPECTED_WORLD_SEED, EXPECTED_COVERAGE)
            or [s["Code"] for s in data["Sites"]] != ["V1", "V2", "V3"]):
        raise ValueError("Wrong capture")
    result = {}
    for row, site in zip(data["Rows"], data["Sites"], strict=True):
        if (any(row[k] != site[k] for k in ("Code", "TileId", "Continentality"))
                or len(row["seasonal"]) != YEAR or len(row["outdoor"]) != YEAR * YEARS
                or abs(max(row["seasonal"]) - min(row["seasonal"]) -
                       (site["SummerMaxC"] - site["WinterMinC"])) > .001):
            raise ValueError(f"Invalid capture {site['Code']}")
        swing = site["DiurnalSwingFactor"]
        reconstruct(row, swing)
        base = adjusted(row, swing, 0)
        result[site["Code"]] = (site["TileId"], site["BeltLatitude"], site["Continentality"], factors(site)[-1],
                                None, row["seasonal"], base, [x - y for x, y in zip(row["outdoor"], base)])
    return result


def task(args):
    """One target site against one sampled history."""
    code, (_, lat, inland, factor, _, season, base, _), noise = args
    a = option_a(dict(Continentality=inland, BeltLatitude=lat))
    out = {}
    for arm, m in (("vanilla", 1), ("A", a)):
        series = [x + m * y for x, y in zip(base, noise, strict=True)]
        stats = ordinary(series)
        row = {k: stats[k] for k in ("day_change", "low", "high", "hot_days", "freezing", "severe")}
        out[arm] = row
        if arm == "vanilla":
            continue
        for hot, label in ((True, "H"), (False, "C")):
            for number, hours in enumerate(windows(season, hot), 1):
                for length in DURATIONS:
                    need = needed(same_date(noise, hours, hot, length), m)
                    for rule, strength in strengths(factor, m, hot).items():
                        key = f"{label}{number}-{length}-{rule}"
                        event = replay(series, hours, hot, strength, length)
                        row[key + "-season"] = 100 * (1 - event["inside"]["below"] / event["inside"]["n"])
                        row[key + "-date"] = share(need, strength)
                        edge = [v for v in (event["peak"], event["tail"]) if v is not None]
                        row[key + "-peak"] = max(edge) if hot else min(edge)
                if not hot:
                    for rule, strength in strengths(factor, m, False).items():
                        event = replay(series, hours, False, strength, 84, 48)
                        row[f"{label}{number}-stack-{rule}"] = min(
                            v for v in (event["peak"], event["tail"]) if v is not None)
        for rule, strength in strengths(factor, m, False).items():
            row[f"winter-{rule}"] = winter_summary(series, strength / COLD, 960)["trough"]
    return code, out


def main():
    quick = "--quick" in sys.argv
    sites = inputs(PROFILES[0])[1]
    volatile = volatile_inputs(PROFILES[0])
    if sites != inputs(PROFILES[1])[1] or volatile != volatile_inputs(PROFILES[1]):
        raise ValueError("Different site inputs across profiles")
    first, second = map(load_candidates, PROFILES)
    common = [t for i, t in first.items() if second.get(i) == t]
    if [site[0] for site in volatile.values()] != [choose(common, biome)[0]["TileId"] for biome in BIOMES]:
        raise ValueError("Captured volatile tiles differ from the selection")
    sites |= volatile
    sources = {code: data[-1] for code, data in sites.items()}
    if quick:
        sources = dict(list(sources.items())[:2])
    jobs = [(code, site, noise) for code, site in sites.items() for noise in sources.values()]
    draws = {}
    with ProcessPoolExecutor() as pool:
        for code, out in pool.map(task, jobs, chunksize=1):
            for arm, row in out.items():
                draws.setdefault(code, {}).setdefault(arm, []).append(row)
    report = dict(margin=MARGIN, slope=TIED_SLOPE, histories=len(sources), sites={})
    for code, (tile, lat, inland, factor, _, _, _, _) in sites.items():
        m = option_a(dict(Continentality=inland, BeltLatitude=lat))
        report["sites"][code] = dict(
            tile=tile, latitude=lat, inland=inland, multiplier=m, climate_factor=factor,
            heat=strengths(factor, m, True), cold=strengths(factor, m, False),
            arms={arm: summarize(rows) for arm, rows in draws[code].items()})
    report["census"] = {p: census(json.loads((ROOT / f"contrast-{p}.json").read_text())["Census"], option_a)
                        for p in PROFILES}
    name = "round3-quick.json" if quick else "round3.json"
    (ROOT / name).write_text(json.dumps(report, allow_nan=False, indent=2) + "\n")
    print("Sites", len(sites), "histories", len(sources), "census",
          {p: (g["World"]["calm"], g["World"]["volatile"], g["World"]["n"]) for p, g in report["census"].items()})


if __name__ == "__main__":
    main()
