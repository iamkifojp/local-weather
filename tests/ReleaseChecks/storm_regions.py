"""Render 11b development tables from the climate console and Pickle captures."""
import json
from statistics import fmean

from incident_replay import ROOT, PROFILES, YEAR, load, ramp
from temperature_variation import adjusted
from volatile_sites import option_a

LABELS = "Thunder Monsoon Marine CoastSnow InlandSnow Dry Dust Cyclone Settled Squall Blizzard".split()
PRIMARY = dict(zip("1 2 3 4a 4b 5 6 7 8".split(), LABELS))
RADII = (1, 3, 6, 12)


def contrasts(samples, field):
    """Center-to-endpoint mean absolute difference and opposite-sector mean gap."""
    center = next(t[field] for t in samples if t["radius"] == 0)
    result = []
    for radius in RADII:
        ring = {s["i"]: s[field] for s in samples if s["radius"] == radius}
        result.append(fmean(abs(v - center) for v in ring.values()) if ring else None)
    sectors = []
    for i in range(4):
        values = [s[field] for s in samples if s["sector"] // 2 == i and s["radius"] >= 6]
        sectors.append(fmean(values) if values else None)
    result.append(None if None in sectors else max(abs(sectors[0]-sectors[2]), abs(sectors[1]-sectors[3])))
    return result


def bands(row, site, offsets):
    # Bind the preview to this site's own history. Keep the full event tail across quadrums.
    base = adjusted(row, site["DiurnalSwingFactor"], 0)
    m = offsets["Variation"]
    assert abs(option_a(site) - m) < 1e-5
    series = [a + m*(b-a) for a, b in zip(base, row["outdoor"], strict=True)]
    high, low = [None]*4, [None]*4
    for hot, values, name in ((True, high, "Heat"), (False, low, "Cold")):
        weights = ramp(84, 4.8)
        pick = max if hot else min
        for i in range(len(series)-83):
            t = row["seasonal"][i % YEAR]
            if not (t >= 20 if hot else 0 < t < 15):
                continue
            for age, weight in enumerate(weights):
                if not weight:
                    continue
                q = (i + age) % YEAR // 360
                value = series[i+age] + offsets[name]*weight
                values[q] = value if values[q] is None else pick(values[q], value)
    for q in range(4):
        ordinary = [v for i, v in enumerate(series) if i % YEAR // 360 == q]
        fmt = lambda x: "—" if x is None else f"{x:.1f}"
        yield (f"{min(ordinary):.1f} to {max(ordinary):.1f}", fmt(high[q]), fmt(low[q]),
               fmt(min(ordinary) + offsets["Volcanic"]))


def render():
    rows = [json.loads(line) for line in (ROOT / "regions.jsonl").read_text().splitlines()]
    data = {(r["profile"], r["code"], r["a"]["Season"]): r["a"] for r in rows}
    assert len(rows) == len(data) == 72
    print("# Regional climate trial · development measurements\n")
    print("[Rules and preview wording](STORM_REGIONS.md)\n")
    print("## Local season candidates\n")
    print("Profiles show only supported candidates. A dash means no selected family in this trial. "
          "All active masks are zero. The columns follow local seasons in either hemisphere.\n")
    print("| Site | Profile | Spring | Summer | Autumn | Winter |\n|---|---|---|---|---|---|")
    for code, primary in PRIMARY.items():
        for profile in PROFILES:
            cells = []
            for q in range(4):
                a = data[profile, code, q]
                assert a["Active"] == 0 and a["Available"] == 2047
                assert a["Climate"] == data["core", code, q]["Climate"]
                names = [n for i, n in enumerate(LABELS) if a["Climate"] & a["Supported"] & (1 << i)]
                if profile == "core":
                    assert not {"Blizzard", "Dust"}.intersection(names)
                cells.append(", ".join(names) or "—")
            if profile == "all-dlcs" or code != "6":
                assert any(primary in cell.split(", ") for cell in cells)
            print("|", code, "|", profile, "|", " | ".join(cells), "|")
    print("\n## Elevation-corrected gradients\n")
    print("Each cell lists winter °C / summer °C / annual moisture ratio. Counts include the center and "
          "repeated directions. Missing sectors are unavailable.\n")
    print("| Probe | Samples | 1 | 3 | 6 | 12 | Opposite sectors |\n|---|---:|---|---|---|---|---|")
    captures = [json.loads((ROOT / f"regions-{p}-{stage}.json").read_text())
                for p in PROFILES for stage in ("fresh", "reload")]
    samples = captures[0]["samples"]
    assert all(c["samples"] == samples and c["Width"] == c["cooling"] == 1 for c in captures)
    for code in [*PRIMARY, "ocean", "polar", "edge"]:
        group = [s for s in samples if s["code"] == code]
        assert 1 <= len(group) <= 33
        cols = zip(*(contrasts(group, field) for field in ("winter", "summer", "moisture")))
        cells = [" / ".join(f"{v:.2f}" if v is not None else "—" for v in col) for col in cols]
        print("|", code, "|", len(group), "|", " | ".join(cells), "|")
    print("\n## Sampled hourly temperatures (°C)\n")
    print("Q1–Q4 are Aprimay through Decembary. Columns show ordinary low to high and separate "
          "conditional extremes. A dash means no eligible contribution in that quadrum.\n")
    print("| Site | Quarter | Ordinary | Heat high | Cold low | Volcanic low |\n|---|---|---|---:|---:|---:|")
    for row, site in load("core"):
        code = row["Code"]
        for q, values in enumerate(bands(row, site, data["core", code, 0]["Temperature"]), 1):
            print("|", code, "|", q, "|", " | ".join(values), "|")


if __name__ == "__main__":
    render()
