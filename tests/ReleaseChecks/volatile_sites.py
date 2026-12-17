"""Choose round 3 development tiles above 1.25x with a heat window. Run from repository root.

For each biome, take the tile closest to the median belt latitude, continentality and summer
maximum of its volatile tiles. Only tiles with identical data on Core and all DLCs count.
"""
import json
from statistics import median

from incident_replay import EXPECTED_COVERAGE, EXPECTED_WORLD_SEED, PROFILES, ROOT

BIOMES = ("Desert", "TemperateForest", "BorealForest")
KEYS = (("BeltLatitude", 10), ("Continentality", .2), ("SummerMaxC", 5))
WARM = 25  # seasonal heat waves start at 20 C, so this leaves a usable window


def option_a(tile):
    inland, lat = tile["Continentality"], abs(tile["BeltLatitude"])
    if not (0 <= inland <= 1 and 0 <= lat <= 90):
        raise ValueError("Invalid geography")
    return (.60 + .40 * inland) * (.65 + .95 * min(1, max(0, (lat - 20) / 30)))


def choose(tiles, biome):
    pool = [t for t in tiles if t["Biome"] == biome and option_a(t) > 1.25 and t["SummerMaxC"] >= WARM]
    if not pool:
        raise ValueError(f"No volatile {biome} tile with a heat window")
    read = lambda t, k: abs(t[k]) if k == "BeltLatitude" else t[k]
    middle = {k: median(read(t, k) for t in pool) for k, _ in KEYS}
    best = min(pool, key=lambda t: (sum(abs(read(t, k) - middle[k]) / unit for k, unit in KEYS), t["TileId"]))
    return best, len(pool)


def load_candidates(profile):
    data = json.loads((ROOT / f"volatile-{profile}.json").read_text())
    if (data["Profile"], data["WorldSeed"], data["Coverage"]) != (
            profile, EXPECTED_WORLD_SEED, EXPECTED_COVERAGE):
        raise ValueError("Wrong capture")
    return {t["TileId"]: t for t in data["Candidates"]}


if __name__ == "__main__":
    first, second = map(load_candidates, PROFILES)
    common = [t for i, t in first.items() if second.get(i) == t]
    print("Common candidates", len(common), "of", len(first), len(second))
    for number, biome in enumerate(BIOMES, 1):
        tile, pool = choose(common, biome)
        print(f"V{number}", biome, tile["TileId"], "from", pool, {k: round(tile[k], 2) for k, _ in KEYS},
              "winter", round(tile["WinterMinC"], 1), f"{option_a(tile):.3f}x")
