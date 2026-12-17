"""Score the frozen 10d-2 trial. Exit 1 on a miss, 2 on incomplete coverage alone."""
import json
import sys
from pathlib import Path

from compare_wind_energy import ARMS, CONTROL, LIMITS, WORLDS, histories


def evaluate(folder):
    worlds = json.loads((folder / "sites.json").read_text())
    seeds = list(WORLDS) + [f"local-weather-10d-monsoon-{i:02}" for i in range(1, 5)]
    if not 5 <= len(worlds) <= 7 or [w["seed"] for w in worlds] != seeds[:len(worlds)]:
        raise ValueError("Unexpected seeds or order")

    print("Summer limit: seed, land, weight, clipped, total removed, mean on clipped, max, % of all Monsoon lost")
    for w in worlds:
        for lim in w["limits"]:
            loss, count = lim["Removed"], lim["Clipped"]
            print(w["seed"], w["land"], lim["Weight"], count,
                  f"{loss:.6f} {loss/max(1,count):.6f} {lim['MaximumLoss']:.6f} {100*loss/lim['Total']:.6f}")

    misses = south = 0
    arms = ARMS + ["candidate"]
    for index, w in enumerate(worlds):
        seed, roles = w["seed"], w["roles"]
        if index < 3:
            if roles["tuning"]["Id"] != WORLDS[seed][7]:
                raise ValueError(f"Tuning site changed on {seed}")
        else:
            if index >= 5 and south >= 2:
                raise ValueError("Unscheduled extra world")
            south += int("south" in roles)
        sites = {}
        for role, site in roles.items():
            if (site["Scores"]["MonsoonSummer"] < 0.45 or
                    (role == "south" and site["Latitude"] >= 0) or
                    (role == "north" and site["Latitude"] <= 0) or
                    (role == "exposed" and site["Scores"]["Exposure"] != 1)):
                raise ValueError(f"Ineligible {role} on {seed}")
            sites.setdefault(site["Id"], []).append(role)
        if not sites:
            print(seed, "no eligible sites")
            continue
        expected = {"_".join(names): tile for tile, names in sites.items()}
        print(seed, "role tile mode k annual% spread peakFactor cap% result")
        for name, mode, label, energy, rows in histories(folder, seed, expected, arms):
            control = energy[CONTROL]
            site = roles[name.split("_")[0]]
            for k, threshold in LIMITS.items():
                if energy["neutral", k] != control or energy["full", k] != energy["live", k]:
                    raise ValueError(f"Baseline mismatch {label} {k}")
                for arm in arms:
                    if abs(energy[arm, k][0] / control[0] - 1) > float(k):
                        raise ValueError(f"Ceiling breach {label} {arm} {k}")
                increments = [100 * (a - b) / c for a, b, c in
                              zip(energy["candidate", k], energy["pair", k], control)]
                spread = max(increments[1:]) - min(increments[1:])
                peak = 1 + float(k) * min(1, site["Peak"])
                misses += int(spread < threshold)
                print(name, site["Id"], mode, k, f"{increments[0]:.3f} {spread:.3f} {peak:.6f}",
                      rows["candidate", k]["capPct"], "MISS" if spread < threshold else "PASS")
    print(f"{misses} misses. Southern selections {south} of 2 required.")
    return 1 if misses else 2 if south < 2 else 0


if __name__ == "__main__":
    sys.exit(evaluate(Path(sys.argv[1])))
