"""Render the review tables to stdout from the local round 2 replay."""
import json

from incident_replay import ROOT


def interval(values, digits=1):
    middle, low, high = [f"{v:.{digits}f}" for v in values]
    return middle if low == high else f"{middle} [{low}, {high}]"


def tables(report):
    yield "# Ordinary temperature variation · Round 2 measurements"
    yield ""
    yield "[Interpretation and methods](TEMPERATURE_VARIATION.md#round-2)"
    yield ""
    yield "## Settleable surface tiles"
    yield ""
    yield "Shares in percent. Calm is below 0.75× and volatile is above 1.25×. Middle includes both boundaries. Belt rows use absolute saved belt latitude in degrees."
    for profile, groups in report["census"].items():
        yield ""
        yield f"### {profile}"
        yield ""
        yield "| Group | Tiles | Calm | Middle | Volatile | Median × |"
        yield "|---|---:|---:|---:|---:|---:|"
        for name in ["World", "<30", "30–<60", "60+"] + sorted(set(groups) - {"World", "<30", "30–<60", "60+"}):
            r = groups[name]
            n, c, v = r["n"], r["calm"], r["volatile"]
            yield (f"| {name} | {n} | {100*c/n:.2f} | {100*(n-c-v)/n:.2f} | "
                   f"{100*v/n:.2f} | {r['median']:.3f} |")
    yield ""
    yield "## Ordinary temperatures"
    yield ""
    yield "Median [minimum, maximum] over 15 histories, rounded. Single values have equal rounded endpoints. SD measures noise alone. Change measures the mean absolute difference between consecutive daily means. Temperatures in °C. Counts cover 20 years."
    yield ""
    yield "| Site | Tile | Belt ° | Inland | Arm | × | SD | Change | Low | High | Days ≥50 | Hours <0 | Hours <−10 |"
    yield "|---|---:|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|"
    for code, site in report["sites"].items():
        for name, arm in site["arms"].items():
            s = arm["summary"]
            fields = [interval(s[k], 2) for k in ("sd", "day_change", "low", "high")]
            fields += [interval(s[k], 0) for k in ("hot_days", "freezing", "severe")]
            yield (f"| {code} | {site['tile']} | {site['latitude']:.2f} | {site['inland']:.2f} | "
                   f"{name} | {arm['scale']:.3f} | " + " | ".join(fields) + " |")
    yield ""
    yield "## Heat waves and cold snaps"
    yield ""
    yield "Median [minimum, maximum] across histories. H and C number separate eligible heat and cold windows. Missing windows have no starts. Seasonal and paired columns give percentages clearing 8 °C. Best is the strongest in-window exceedance in °C."
    yield ""
    yield "| Site | Window | Arm | Seasonal 36 h | Seasonal 84 h | Paired 36 h | Paired 84 h | Best 36 h | Best 84 h |"
    yield "|---|---|---|---:|---:|---:|---:|---:|---:|"
    for code, site in report["sites"].items():
        for key in site["arms"]["current"]["summary"]:
            if not key.endswith("-36"):
                continue
            window = key.split("-")[0]
            for name, arm in site["arms"].items():
                fields = [interval(arm["summary"][f"{window}-{n}{suffix}"])
                          for suffix in ("", "-paired", "-best") for n in (36, 84)]
                yield f"| {code} | {window} | {name} | " + " | ".join(fields) + " |"


if __name__ == "__main__":
    print("\n".join(tables(json.loads((ROOT / "round2.json").read_text()))))
