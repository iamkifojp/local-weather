"""11a-4 follow-up. Scale only the captured ordinary variation, holding incidents fixed."""
import json
import math
from statistics import fmean, median, pstdev

from incident_replay import (DURATIONS, PROFILES, ROOT, YEAR, YEARS, factors,
                             load, reconstruct, replay, windows, winter_summary)


def multipliers(site):
    factors(site)  # validate the shared climate inputs
    coast = 1 - site["Continentality"]
    span = site["SummerMaxC"] - site["WinterMinC"]
    mild = max(0, 1 - span / 30)
    return dict(current=1, distance=1 - .5 * coast,
                geography=1 - coast * (.30 + .10 * site["ExposureScore"] + .35 * mild))


def adjusted(row, swing, scale):
    if not 0 <= scale <= 1 or not 0 < swing < 2:
        raise ValueError("Invalid scale")
    if scale == 1:
        return row["outdoor"]
    expected = [t + swing * 7 * math.cos(math.tau * ((i % 24 + .5) / 24 + .32))
                for i, t in enumerate(row["seasonal"])]
    return [expected[i % YEAR] + scale * (x - expected[i % YEAR])
            for i, x in enumerate(row["outdoor"])]


def ordinary(series):
    days = [series[i:i+24] for i in range(0, len(series), 24)]
    highs = list(map(max, days))
    means = list(map(fmean, days))
    return dict(low=min(series), high=max(series), mean=fmean(series),
                yearly=[fmean(series[i:i+YEAR]) for i in range(0, len(series), YEAR)],
                median_high=median(highs), hot_days=sum(x >= 50 for x in highs),
                warm_high=max(median(x for i, x in enumerate(highs) if i % 60 // 15 == q)
                              for q in range(4)),
                day_change=fmean(abs(a - b) for a, b in zip(means, means[1:])),
                freezing=sum(x < 0 for x in series), severe=sum(x < -10 for x in series),
                hot=sum(x >= 40 for x in series))


def simulate(series, season, f):
    events = {}
    for hot, label, strength in ((True, "H", 17), (False, "C", 20)):
        for i, hours in enumerate(windows(season, hot), 1):
            case = {str(n): replay(series, hours, hot, strength*f, n) for n in DURATIONS}
            if not hot:
                for age in (0, 48):
                    case["stack" + str(age)] = replay(series, hours, False, 20*f, 84, age)
            events[label + str(i)] = case
    winter = {str(n): winter_summary(series, f, n) for n in (180, 960)}
    return dict(events=events, winter=winter)


def study(row, site):
    swing = site["DiurnalSwingFactor"]
    if (len(row["outdoor"]) != YEARS * YEAR or len(row["seasonal"]) != YEAR
            or len(row["means"]) != 8
            or not all(map(math.isfinite, row["outdoor"] + row["seasonal"] + row["means"]))
            or abs(row["Continentality"] - site["Continentality"]) > .001
            or abs(max(row["seasonal"]) - min(row["seasonal"])
                   - (site["SummerMaxC"] - site["WinterMinC"])) > .001):
        raise ValueError("Incomplete or mismatched series")
    off, error = reconstruct(row, swing)
    no_noise = adjusted(row, swing, 0)
    result = dict(off=ordinary(off), solar_error=error, no_noise=ordinary(no_noise))
    f = factors(site)[-1]
    for arm, scale in multipliers(site).items():
        series = adjusted(row, swing, scale)
        noise = [x-y for x, y in zip(series, no_noise)]
        result[arm] = dict(scale=scale, noise_sd=pstdev(noise), ordinary=ordinary(series),
                           **simulate(series, row["seasonal"], f))
    return result


def verify_control(data, reference):
    for code, site in data.items():
        prior = reference[code]
        current = site["current"]
        for key, case in current["events"].items():
            for duration, result in case.items():
                w = prior["windows"][key]
                expected = w[duration]["trial"] if duration.isdigit() else w[duration.replace("stack", "trial")]
                if result != expected:
                    raise ValueError(f"Changed control {code} {key} {duration}")
        for n, result in current["winter"].items():
            if result != prior["winter"][n]["trial"]:
                raise ValueError(f"Changed winter control {code}")


if __name__ == "__main__":
    reports = []
    for profile in PROFILES:
        rows = load(profile)
        reference = ROOT / f"incidents-{profile}.json"
        if not reference.exists():
            raise SystemExit("Run incident_replay.py first")
        data = {row["Code"]: study(row, site) for row, site in rows}
        verify_control(data, json.loads(reference.read_text()))
        (ROOT / f"variation-{profile}.json").write_text(json.dumps(data, indent=2, allow_nan=False) + "\n")
        reports.append(data)
        print(profile, "original events reproduced", flush=True)
    if reports[0] != reports[1]:
        raise ValueError("Profile mismatch")
    print("Core and all-DLC results identical")
