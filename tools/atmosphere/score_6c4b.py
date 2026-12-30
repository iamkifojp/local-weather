# SPDX-License-Identifier: GPL-3.0-or-later
"""Score the pre-registered 6C-4b typhoon-birth and autumn trial from .local/atmosphere/6c4b/."""
import csv
from pathlib import Path
import numpy as np

from .report_6c4 import BASINS, load_3c6_observed, load_storms, spacing_violations, storm_metrics

OUT = Path(".local/atmosphere/6c4b")
ARMS = [
    ("B0_control", 13.5),
    ("B1_late4", 13.5),
    ("B2_late5", 13.5),
    ("B3_wake", 13.5),
    ("B4_wake_space", 10.0),
    ("B5_wake_spin", 10.0),
]
C3_BOUNDS = {
    "Taiwan": (10.0, 50.0),
    "Luzon": (15.0, 50.0),
    "Hainan": (15.0, 50.0),
    "HongKong": (10.0, 50.0),
    "EastKyushu": (6.0, 40.0),
    "PuertoRico": (4.5, 50.0),
    "PortHedland": (17.5, 50.0),
    "BajaSur": (17.5, 50.0),
    "GulfCoast": (3.0, 20.0),
}


def main():
    obs = load_3c6_observed()
    rates = {r["arm"]: r for r in csv.DictReader((OUT / "rates.csv").open())}
    res, extra, bmarks = {}, {}, {}

    for arm, apart in ARMS:
        storms = load_storms(OUT / f"storms-{arm}-y40_59.csv")
        m = storm_metrics(storms, 20)
        m["spacing_viol"] = spacing_violations(storms, apart=apart)
        peaks = [max(q["v"] for q in p) for p in storms.values()]
        m["over80"] = 100.0 * float(np.mean(np.array(peaks) > 80.0))
        m["basin_l1"] = float(sum(abs(m[f"basin:{bn}"] - obs[f"basin:{bn}"]) for bn in BASINS))
        res[arm] = m
        bmarks[arm] = {r["place"]: 100.0 * float(r["set_aside"]) for r in csv.DictReader((OUT / f"benchmarks-{arm}.csv").open())}

        checks = {
            "crossings==0": m["crossings"] == 0,
            "spacing==0": m["spacing_viol"] == 0,
            "births_yr": 63.7 <= m["births_yr"] <= 85.5,
            "quiet_n<=5": m["n_jan_mar"] <= 5.0,
            "quiet_s<=5": m["s_jul_sep"] <= 5.0,
            "turn_med": 6.22 <= m["turn_med"] <= 10.22,
            "turn_gt45": 0.0 <= m["turn_gt45"] <= 9.91,
            "band_20_25": 0.49 <= m["band_20_25"] <= 16.49,
            "alive120": 57.72 <= m["alive120"] <= 71.72,
            "past30": 22.43 <= m["past30"] <= 32.43,
            "past55": 0.0 <= m["past55"] <= 3.03,
            "past60": 0.0 < m["past60"] <= 2.5,
            "peak_med": 26.75 <= m["peak_med"] <= 40.13,
            "peak_p90": 51.45 <= m["peak_p90"] <= 77.17,
            "peak_max<=100": m["peak_max"] <= 100.0,
            "over80<=1.5": m["over80"] <= 1.5,
        }
        for place, (lo, hi) in C3_BOUNDS.items():
            v = bmarks[arm][place]
            checks[f"c3:{place}"] = lo <= v <= hi
        extra[arm] = checks

    # Print calibrated rates
    print("=== CALIBRATED RATES ===")
    for arm, _ in ARMS:
        r = rates[arm]
        print(f"  {arm:<14} late={r['late']} wake={r['sea_decay_h']}/{r['air_decay_h']}/{r['oldest_h']} apart={r['apart_deg']} rise={r['rise']} rate={float(r['rate']):.8f} y40-59={r['births_y40_59_yr']}/yr")

    # Summary metrics
    print("\n=== HELD-OUT YEARS 40-59 METRICS ===")
    keys = [
        ("births_yr", "Births/yr"),
        ("edge_8_10", "Births 8-10 deg %"),
        ("band_20_25", "Births 20-25 deg %"),
        ("n_jan_mar", "N Jan-Mar (quiet) %"),
        ("n_aug_oct", "N Aug-Oct (busy) %"),
        ("n_jul_sep", "N Jul-Sep %"),
        ("s_jul_sep", "S Jul-Sep (quiet) %"),
        ("s_jan_mar", "S Jan-Mar (busy) %"),
        ("turn_med", "Median turn/6h deg"),
        ("turn_gt45", "Turns >45 deg %"),
        ("alive120", "Alive 120h %"),
        ("peak_med", "Median peak m/s"),
        ("peak_p90", "P90 peak m/s"),
        ("peak_max", "Max peak m/s"),
        ("over80", "Over 80 m/s %"),
        ("landfall", "Landfall %"),
        ("past30", "Past 30 deg %"),
        ("past55", "Past 55 deg %"),
        ("past60", "Past 60 deg %"),
        ("crossings", "Equator crossings"),
        ("spacing_viol", "Spacing viol"),
        ("basin_l1", "8-basin L1 error"),
    ]
    print(f"{'Metric':<22} {'Obs':>7} " + " ".join(f"{a[:11]:>11}" for a, _ in ARMS))
    for k, label in keys:
        ov = obs.get(k, float("nan"))
        os_ = f"{ov:7.2f}" if np.isfinite(ov) else f"{'-':>7}"
        print(f"{label:<22} {os_} " + " ".join(f"{res[a][k]:11.2f}" for a, _ in ARMS))

    print("\n=== BASIN BIRTH SHARES (%) ===")
    print(f"{'Basin':<14} {'Obs':>7} " + " ".join(f"{a[:11]:>11}" for a, _ in ARMS))
    for bn in BASINS:
        k = f"basin:{bn}"
        print(f"{bn:<14} {obs[k]:7.1f} " + " ".join(f"{res[a][k]:11.1f}" for a, _ in ARMS))

    print("\n=== C3 BENCHMARKS (set_aside %, y0-19) ===")
    print(f"{'Place':<12} {'Range':>10} " + " ".join(f"{a[:11]:>11}" for a, _ in ARMS))
    for place, (lo, hi) in C3_BOUNDS.items():
        print(f"{place:<12} {f'{lo:.0f}-{hi:.0f}':>10} " + " ".join(f"{bmarks[a][place]:11.1f}" for a, _ in ARMS))

    print("\n=== HARD-GATE VERDICTS ===")
    b0_n = res["B0_control"]["n_aug_oct"]
    for arm, _ in ARMS:
        ch = extra[arm]
        fails = [k for k, ok in ch.items() if not ok]
        n_gain = res[arm]["n_aug_oct"] - b0_n
        s_ok = res[arm]["s_jan_mar"] >= 54.0
        print(f"  {arm:<14} {sum(ch.values())}/{len(ch)} hard gates | dN_ASO={n_gain:+.2f}pt S_JFM={res[arm]['s_jan_mar']:.1f}%({'OK' if s_ok else 'LOW'}) L1={res[arm]['basin_l1']:.1f} | fails={fails or 'none'}")


if __name__ == "__main__":
    main()
