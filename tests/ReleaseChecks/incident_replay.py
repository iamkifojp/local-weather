"""Task 11a-4. Replay captured development hours only. Run from repository root."""
import json
import math
from statistics import median

from analyze_storm_fixtures import (DEFAULT_FIXTURES_DIR as ROOT, EXPECTED_COVERAGE,
                                    EXPECTED_WORLD_SEED, LOCKED_SITES, PROFILES)
from temperature_extremes import YEAR, YEARS

MARGIN = 8
DURATIONS = (36, 84)


def factors(site):
    span = site["SummerMaxC"] - site["WinterMinC"]
    if not (0 <= site["Continentality"] <= 1 and 0 <= abs(site["BeltLatitude"]) <= 90
            and site["ExposureScore"] in (0, 1) and math.isfinite(span) and span >= 0):
        raise ValueError("Invalid climate inputs")
    coast = .50 + .30 * site["Continentality"]
    belt = coast + abs(site["BeltLatitude"]) / 600
    contrast = belt + span / 400
    return [coast, belt, contrast, contrast + .10 * (1 - site["ExposureScore"])]


def reconstruct(row, factor):
    if not 0 < factor < 2:
        raise ValueError("Invalid swing")
    solar = [7 * math.cos(math.tau * ((h + .5) / 24 + .32)) for h in range(24)]
    means = [0.] * 8
    for i, t in enumerate(row["seasonal"]):
        group = 2 * (i // 360) + int(not 6 <= i % 24 < 18)
        means[group] += (t + factor * solar[i % 24]) / 180
    error = max(abs(x - y) for x, y in zip(means, row["means"]))
    if error > .001:
        raise ValueError("Solar reconstruction failed")
    return [x - (factor - 1) * solar[i % 24] for i, x in enumerate(row["outdoor"])], error


def windows(season, hot):
    ok = [t >= 20 if hot else 0 < t < 15 for t in season]
    if all(ok):
        return [list(range(len(ok)))]
    result = []
    for i, flag in enumerate(ok):
        if flag and not ok[i - 1]:
            hours = []
            while ok[i % len(ok)]:
                hours.append(i % len(ok))
                i += 1
            result.append(hours)
    return result


def ramp(length, transition):
    return [min(1, age / transition, (length - age) / transition) for age in range(length)]


def stats(values, margin=MARGIN):
    return dict(n=len(values), worst=min(values), median=median(values), best=max(values),
                below=sum(x < margin for x in values))


def replay(series, hours, hot, amplitude, length, stack_age=None, margin=MARGIN):
    # Orient cold temperatures downwards so max and positive exceedance work for both.
    sign = 1 if hot else -1
    data = [sign * x for x in series]
    offsets = [amplitude * w for w in ramp(length, 4.8)]
    if stack_age is not None:
        winter = ramp(180, 20)
        offsets = [x + amplitude * 7 / 20 * winter[stack_age + i] for i, x in enumerate(offsets)]
    starts = [(year * YEAR + h, length if len(hours) == YEAR else min(length, len(hours) - j))
              for year in range(YEARS) for j, h in enumerate(hours)]
    ordinary = max(data[i] for i, _ in starts)
    inside, complete, paired, tails = [], [], [], []
    for i, count in starts:
        if i + length > len(data):
            continue  # never stitch the final year to the first
        base = data[i:i + length]
        event = [t + d for t, d in zip(base, offsets)]
        peak = max(event)
        inside.append(max(event[:count]) - ordinary)
        complete.append(peak - ordinary)
        paired.append(peak - max(base))
        if count < length:
            tails.append(max(event[count:]))
    return dict(ordinary=sign * ordinary, peak=sign * (ordinary + max(inside)),
                tail=sign * max(tails) if tails else None, omitted=len(starts) - len(inside),
                inside=stats(inside, margin), complete=stats(complete, margin), paired=stats(paired, margin))


def winter_summary(base, scale, length):
    # Each hour can occur at ages [max(0,i-last), min(i,length-1)].
    # Choose the age nearest the start of the plateau in that interval.
    weights = ramp(length, 20)
    last = len(base) - length
    trough = min(t - 7 * scale * weights[min(max(i - last, 20), i)]
                 for i, t in enumerate(base))
    return dict(mean=-7*scale*sum(weights)/length, trough=trough)


def analyze(row, site):
    season, data = row["seasonal"], row["outdoor"]
    if (len(season) != YEAR or len(data) != YEAR * YEARS or len(row["means"]) != 8
            or not all(map(math.isfinite, season + data + row["means"]))
            or abs(row["Continentality"] - site["Continentality"]) > .001):
        raise ValueError("Invalid temperature inputs")
    off, err = reconstruct(row, site["DiurnalSwingFactor"])
    scales = factors(site)
    if abs(max(season) - min(season) - (site["SummerMaxC"] - site["WinterMinC"])) > .001:
        raise ValueError("Seasonal span mismatch")
    f = scales[-1]
    result = dict(factors=scales, error=err, offsets=[17*f, -20*f, -7*f], windows={})
    # For unrestricted starts the plateau can cover any interior hour.
    result["winter"] = {}
    for length in (180, 960):
        result["winter"][length] = {
            arm: winter_summary(base, scale, length)
            for arm, base, scale in (("off", off, 1), ("vanilla", data, 1), ("trial", data, f))}
    for hot, name, strength in [(True, "H", 17), (False, "C", 20)]:
        for index, hours in enumerate(windows(season, hot), 1):
            w = dict(first=hours[0], hours=len(hours))
            result["windows"][name + str(index)] = w
            for length in DURATIONS:
                w[length] = {}
                for arm, base, scale in (("off", off, 1), ("vanilla", data, 1), ("trial", data, f)):
                    w[length][arm] = replay(base, hours, hot, strength * scale, length)
                    if not hot and length == 84:
                        for age in (0, 48):
                            w[arm + str(age)] = replay(base, hours, False, 20 * scale, length, age)
            w["sensitivity"] = [replay(data, hours, hot, strength * scale, 84)["inside"]
                                for scale in scales[:-1]] + [w[84]["trial"]["inside"]]
    return result


def load(profile):
    meta = json.loads((ROOT / f"meta-{profile}.json").read_text())
    rows = json.loads((ROOT / f"temperature-{profile}.json").read_text())
    if (meta["WorldSeed"], meta["Coverage"], meta["Profile"]) != (
            EXPECTED_WORLD_SEED, EXPECTED_COVERAGE, profile):
        raise ValueError("Wrong development metadata")
    keys = [(code, tile) for code, _, tile in LOCKED_SITES]
    def keyed(items):
        table = {(r["Code"], r["TileId"]): r for r in items}
        if set(table) != set(keys) or len(items) != len(keys):
            raise ValueError("Missing, duplicate or unexpected development tile")
        return table
    temps, sites = keyed(rows), keyed(meta["Sites"])
    return [(temps[key], sites[key]) for key in keys]


if __name__ == "__main__":
    reports = []
    for profile in PROFILES:
        report = {r["Code"]: analyze(r, s) for r, s in load(profile)}
        (ROOT / f"incidents-{profile}.json").write_text(json.dumps(report, indent=2, allow_nan=False) + "\n")
        reports.append(report)
        print(profile, "maximum mean error", max(r["error"] for r in report.values()), flush=True)
    if reports[0] != reports[1]:
        raise ValueError("Investigate profile differences")
    for code, r in report.items():
        print(code, [round(x, 3) for x in r["factors"]])
        for key, w in r["windows"].items():
            print(key, w["first"], w["hours"], w[84]["trial"]["inside"])
