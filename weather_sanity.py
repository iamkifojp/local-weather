"""Standalone sensitivity check for warm Core TropicalRainforest, RimWorld 1.7.5028.
Fixed eligible set after day 8, no conditions, DLC, fire, mutators or transitions.
Simulate selected weather durations, not precipitation volume or plant growth.
Run with python3 weather_sanity.py. No game files or packages required.
"""
import math
import random

DAY = 60000
YEAR = 60 * DAY
SEEDS = 100
YEARS = 30


def sample(rainfall, strength, mode, seed):
    rng = random.Random(seed)
    # Core Biomes_Warm.xml and Weathers.xml. Valid over 1300..4000 mm.
    assert 1300 <= rainfall <= 4000
    x = (rainfall - 1300) / 2700
    # Clear, Fog, DryThunderstorm, Rain, RainyThunderstorm, FoggyRain
    base = [18, 1, .3, 2 * (1 + 2*x), 1.7 * (1 + x), 1]
    share = min(1, 1400 * strength / rainfall)  # default tuning
    wet = [0, 0]
    t, previous = 0, 0
    while t < YEARS * YEAR:
        phase = math.sin(2 * math.pi * (t % YEAR) / YEAR)
        clear = rain = 1
        if mode == 'proposal':
            s = strength * phase if strength > .1 else 0
            clear = 1 - (.65 if s > 0 else 1.5) * s
            rain = 1 + (2 if s > 0 else .75) * s
        elif mode == 'trial':
            rain = 1 + .75 * share * phase
        weights = [base[0]*clear, *base[1:3], *(v*rain for v in base[3:])]
        if previous != 0:
            weights[previous] = 0
        previous = rng.choices(range(6), weights)[0]
        duration = rng.randint(15000, 40000) if previous in (2, 4) else rng.randint(16000, 160000)
        end = min(t + duration, YEARS * YEAR)
        while t < end:
            half = t // (YEAR // 2)
            stop = min(end, (half + 1) * (YEAR // 2))
            if previous >= 3:
                wet[half % 2] += stop - t
            t = stop
    return [200 * ticks / (YEAR * YEARS) for ticks in wet]


if __name__ == '__main__':
    print('mm  strength mode       summer% winter% annual%')
    for mm, strength in [(1400, 1), (2600, .6), (4000, 1), (2600, 0)]:
        for mode in ('baseline', 'proposal', 'trial'):
            runs = [sample(mm, strength, mode, seed) for seed in range(SEEDS)]
            a, b = (sum(values) / SEEDS for values in zip(*runs))
            print(f'{mm} {strength:8.1f} {mode:10} {a:6.2f} {b:7.2f} {(a+b)/2:7.2f}')
