"""Render the round 3 review tables to stdout from the local replay."""
import json

from contrast_tables import interval
from incident_replay import ROOT

RULES = ("vanilla", "proportional")


def tables(report):
    yield "# Ordinary temperature variation · Round 3 measurements"
    yield ""
    yield "[Interpretation and methods](TEMPERATURE_VARIATION.md#round-3)"
    yield ""
    yield f"Medians [minimum, maximum] over {report['histories']} histories. Temperatures in °C. Proportional strength is {report['per_variation']}m for heat and {report['per_variation']*20/17:.1f}m for cold, where m is the ordinary variation multiplier. Vanilla is 17 and 20 everywhere."
    for profile, groups in report["census"].items():
        yield ""
        yield f"## Settleable tiles · {profile}"
        yield ""
        yield "| Group | Tiles | Calm % | Middle % | Volatile % | Median × |"
        yield "|---|---:|---:|---:|---:|---:|"
        first = ["World", "<30", "30–<60", "60+"]
        for name in first + sorted(set(groups) - set(first)):
            r = groups[name]
            n, c, v = r["n"], r["calm"], r["volatile"]
            yield f"| {name} | {n} | {100*c/n:.1f} | {100*(n-c-v)/n:.1f} | {100*v/n:.1f} | {r['median']:.3f} |"
    yield ""
    yield "## Ordinary temperatures"
    yield ""
    yield "| Site | Tile | Belt ° | Inland | Arm | × | Change | Low | High | Days ≥50 | Hours <0 | Hours <−10 |"
    yield "|---|---:|---:|---:|---|---:|---:|---:|---:|---:|---:|---:|"
    for code, site in report["sites"].items():
        for arm, s in site["arms"].items():
            scale = 1 if arm == "vanilla" else site["multiplier"]
            cells = [interval(s[k], 1) for k in ("day_change", "low", "high")]
            cells += [interval(s[k], 0) for k in ("hot_days", "freezing", "severe")]
            yield (f"| {code} | {site['tile']} | {site['latitude']:.1f} | {site['inland']:.2f} | {arm} | {scale:.2f} | "
                   + " | ".join(cells) + " |")
    yield ""
    yield "## Heat waves and cold snaps under A"
    yield ""
    yield "Date, raw and season give the percentage of eligible starts that break a 20-year record on each measure. Strength is in °C. Beats by is how far the median 36 h event passes the same-date record. Extreme is the hottest or coldest hour of any event, including its tail. The game row uses vanilla incidents on vanilla variation, with Balanced day–night swing."
    yield ""
    yield "| Site | Window | × | Rule | Strength | Date 36 h | Date 84 h | Raw 36 h | Raw 84 h | Season 36 h | Season 84 h | Beats by | Extreme 84 h |"
    yield "|---|---|---:|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|"
    for code, site in report["sites"].items():
        s = site["arms"]["A"]
        for window in [k.split("-")[0] for k in s if k.endswith("-36-vanilla-date")]:
            game = interval(site["arms"]["vanilla"][f"{window}-game-peak"])
            yield f"| {code} | {window} | 1.00 | game | {17 if window[0] == 'H' else 20:.1f} |" + " |" * 7 + f" {game} |"
            for rule in RULES:
                size = site["heat" if window[0] == "H" else "cold"][rule]
                cells = [interval(s[f"{window}-{n}-{rule}-{m}"], 0) for m in ("date", "raw", "season") for n in (36, 84)]
                yield (f"| {code} | {window} | {site['multiplier']:.2f} | {rule} | {size:.1f} | " + " | ".join(cells)
                       + f" | {s[f'{window}-36-{rule}-by'][0]:.1f} | {interval(s[f'{window}-84-{rule}-peak'])} |")
    yield ""
    yield "## Volcanic winter under A"
    yield ""
    yield "Lowest hour of a 40-day winter alone, and of an 84 h cold snap starting 48 h into a winter. Cooling is the full winter offset in °C. The vanilla row uses vanilla cold snaps, the others proportional ones. Climate keeps the 11a-4 winter strength. A dash means no cold-snap window."
    yield ""
    yield "| Site | Winter rule | Cooling | Winter alone | With cold snap |"
    yield "|---|---|---:|---:|---:|"
    for code, site in report["sites"].items():
        s = site["arms"]["A"]
        for rule, cooling in site["winter"].items():
            stack = [interval(v) for k, v in s.items() if k.endswith(f"-stack-{rule}")]
            yield f"| {code} | {rule} | {cooling:.1f} | {interval(s[f'winter-{rule}'])} | {' / '.join(stack) or '—'} |"


if __name__ == "__main__":
    print("\n".join(tables(json.loads((ROOT / "round3.json").read_text()))))
