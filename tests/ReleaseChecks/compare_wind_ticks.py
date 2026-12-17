"""Summarize four paired 10e launches per profile. Usage: compare_wind_ticks.py ROOT [1|3]."""
import json
import sys
from collections import defaultdict
from pathlib import Path
from statistics import mean, median

STATES = ("ApiOnly", "Off", "Balanced", "Maximum")


def measure(root, maps):
    rounds = defaultdict(list)
    noise = defaultdict(list)
    ticks = set()
    for r in range(1, 5):
        results = defaultdict(list)
        order = STATES[r - 1:] + STATES[:r - 1]
        for profile, modes in (("absent", ("Absent",) * 2), ("present", order + order[::-1])):
            for block, mode in enumerate(modes, 1):
                path = root / f"{r}-{profile}" / f"wind-{maps}-{block}.json"
                data = json.loads(path.read_text())
                first = data["initial"]["Tick"]
                ticks.add(first)
                if (data["round"], data["block"], data["mode"], data["maps"]) != (r, block, mode, maps):
                    raise ValueError(f"Wrong run in {path}")
                if (data["tiles"] != [27273, 44729, 703][:maps] or data["WarmTicks"] != 9000
                        or data["start"]["Tick"] != first + 9000 or data["end"]["Tick"] != first + 18000
                        or len(data["elapsed"]) != 9000 or data["bytes"] < 0):
                    raise ValueError(f"Incomplete or wrong save in {path}")
                values = sorted(t * 1e6 / data["Frequency"] for t in data["elapsed"])
                results[mode].append((median(values), values[8549], values[8909], data["bytes"] / len(values)))
        for mode, pair in results.items():
            noise[mode].append(abs(pair[0][0] - pair[1][0]))
            rounds[mode].append(tuple(map(mean, zip(*pair))))

    print(f"Map count {maps}, initial ticks {sorted(ticks)}")
    print("Median across rounds of two-block averages (microseconds, bytes/tick)")
    print("mode       p50     p95      p99      bytes  max repeat gap (us)")
    for mode, rows in rounds.items():
        print(f"{mode:9}", *(f"{median(col):8.3f}" for col in zip(*rows)), f"{max(noise[mode]):7.3f}")
    for control, variants in (("Absent", STATES), ("Off", STATES[2:])):
        for mode in variants:
            pairs = list(zip(rounds[mode], rounds[control]))
            gaps = [a[0] - b[0] for a, b in pairs]
            relative = [100 * g / b[0] for g, (_, b) in zip(gaps, pairs)]
            repeat = max(noise[mode] + noise[control])
            threshold = median(b[0] for _, b in pairs) * 0.01
            print(f"{mode} vs {control}: {median(gaps):+.3f} us, {median(relative):+.2f}% "
                  f"({', '.join(f'{v:+.2f}' for v in relative)}%), "
                  f"repeat {repeat:.3f} us, 1% {threshold:.3f} us",
                  "inconclusive" if repeat > threshold else "review paired results")


if __name__ == "__main__":
    for count in ([int(sys.argv[2])] if len(sys.argv) > 2 else [1, 3]):
        measure(Path(sys.argv[1]), count)
