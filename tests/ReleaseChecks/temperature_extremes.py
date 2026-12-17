"""Gate A sensitivity study. Conditional hourly extremes, not storyteller probabilities."""
import json
import math

from analyze_storm_fixtures import DEFAULT_FIXTURES_DIR, LOCKED_SITES, PROFILES

YEAR = 60 * 24
YEARS = 20
SAFE = (6, 36)


def clamp(x):
    return min(1, max(0, x))


def caps(row):
    # Trial coefficients only. Compare coast alone, seasonal contrast, then effective moisture.
    c = row["Continentality"]
    dry = clamp(1 - row["AridityRatio"] / 0.8)
    span = max(row["seasonal"]) - min(row["seasonal"])
    contrast = c * clamp(span / 30)
    return [1, 0.25 + 0.75*c, 0.25 + 0.75*contrast, 0.25 + 0.60*contrast + 0.15*dry]


def exposure(seasonal, hot):
    # Longest ordinary duration (84 h), 4.8 h ramps. Test every temperature-eligible
    # hourly start, including starts in the preceding quadrum/year. No chained events.
    weights = [0.0] * YEAR
    for i, temp in enumerate(seasonal):
        if not (temp >= 20 if hot else 0 < temp < 15):
            continue
        for age in range(1, 84):
            j = (i + age) % YEAR
            weights[j] = max(weights[j], min(1, age / 4.8, (84 - age) / 4.8))
    return weights


def guarded_offset(x, requested, exposure_factor):
    # x is positive outside the safe boundary. Only reduce the incident contribution.
    if requested <= 0:
        return 0.0
    room = max(0, -x)
    mild = requested * (-math.expm1(-room / requested))
    return mild + exposure_factor * (requested - mild)


def summarize(row, hot):
    baseline = row["outdoor"]
    weights = exposure(row["seasonal"], hot)
    if not any(weights):
        return None
    sign, limit, amplitude = (1, SAFE[1], 17) if hot else (-1, SAFE[0], 20)
    # Work in degrees beyond the matching safe boundary for both directions.
    pairs = [(sign * (t-limit), weights[i % YEAR] * amplitude)
             for i, t in enumerate(baseline) if weights[i % YEAR] > 0]
    results = []
    for factor in caps(row):
        changed = [x + w*factor for x, w in pairs]
        results.append(round(limit + sign*max(changed), 2))
    # Test an empirical definition of an ordinarily mild climate, independent of the event.
    _, low, high, _ = band(baseline)
    # Harsh winters must not independently increase summer heat risk or vice versa.
    factor = clamp(((high-SAFE[1]) if hot else (SAFE[0]-low)) / 10)
    cap = caps(row)[-1]
    shifts = [guarded_offset(x, w*cap, factor) for x, w in pairs]
    guarded = [x + shift for (x, _), shift in zip(pairs, shifts)]
    added = sum(x <= 0 < y for (x, _), y in zip(pairs, guarded))
    if factor == 0 and added:
        raise ValueError("Mild site gained unsafe hours")
    potential = [t + sign * guarded_offset(sign*(t-limit), weights[i % YEAR]*amplitude*cap, factor)
                 if weights[i % YEAR] else None for i, t in enumerate(baseline)]
    quadrums = []
    for q in range(4):
        values = [v for i, v in enumerate(potential) if i % YEAR // (YEAR//4) == q and v is not None]
        quadrums.append(round((max if hot else min)(values), 2) if values else None)
    return dict(quadrums=quadrums, eligible_exposure_hours=len(pairs), vanilla=results[0], coast=results[1],
                contrast=results[2], moisture=results[3],
                geographic_offset=round(sign*amplitude*cap, 2),
                guarded=round(limit + sign*max(guarded), 2),
                max_added=round(sign*max(shifts), 2), new_unsafe_hours=added)


def band(samples):
    ordered = sorted(samples)
    n = len(ordered)
    return [round(ordered[i], 2) for i in (0, n//20, n-1-n//20, n-1)]


def analyze(rows):
    if [(r["Code"], r["TileId"]) for r in rows] != [(c, t) for c, _, t in LOCKED_SITES]:
        raise ValueError("Expected nine locked sites in fixture order")
    result = {}
    for row in rows:
        series = row["outdoor"]
        if (len(series) != YEARS * YEAR or len(row["seasonal"]) != YEAR or len(row["means"]) != 8
                or not 0 <= row["Continentality"] <= 1 or not 0 <= row["AridityRatio"] <= 3
                or not all(map(math.isfinite, series + row["seasonal"] + row["means"]))):
            raise ValueError(row["Code"])
        result[row["Code"]] = dict(
            ordinary=band(series), means=row["means"],
            quadrums=[band([t for i, t in enumerate(series) if i % YEAR // (YEAR//4) == q])
                      for q in range(4)],
            heat=summarize(row, True), cold=summarize(row, False))
    return result


if __name__ == "__main__":
    for profile in PROFILES:
        path = DEFAULT_FIXTURES_DIR / f"temperature-{profile}.json"
        report = analyze(json.loads(path.read_text()))
        path.with_suffix(".summary.json").write_text(json.dumps(report, indent=2) + "\n")
        print(profile, "ordinary min/p05/p95/max | heat and cold: vanilla/coast/contrast/moisture/guarded/max added")
        for code, data in report.items():
            print(code, data["ordinary"], *[
                [data[k][v] for v in ("vanilla", "coast", "contrast", "moisture", "guarded", "max_added")]
                if data[k] else "-" for k in ("heat", "cold")])
