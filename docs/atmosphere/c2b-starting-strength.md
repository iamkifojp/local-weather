# Trial C2b: storms that start at different strengths

Registered 28 December 2026 by Claude Code, before the 20-year run. Offline, on Earth. The owner accepted the two misses in [C2a](c2-storm-width.md) and asked for this next. The frozen model files are not edited. The trial swaps one number, the fixed 14 m/s at birth.

## What the records say

2,333 recorded storms, 1990–2019, born 8–25° from the equator:

| | Lowest tenth | Middle | Highest tenth |
|---|---|---|---|
| Recorded wind at the first fix | 10.3 m/s | 12.9 | 15.4 |
| Game | 14 | 14 | 14 |
| Recorded, two days later | 13 | 21 | 39 |
| Game, two days later | 13 | 24 | 40 |

**Real storms barely differ at birth, and their starting strength says nothing about their peak** (correlation −0.04). Agencies start a record when a storm reaches roughly this strength, which is part of the reason. The variety comes from how storms grow, and the game already matches that. Speed at birth already varies too: 2.3–9.1 m/s in the game against 1.6–7.8 recorded.

So a small effect is expected.

## Rule

Each storm draws its start once, from its own seed: middle 13 m/s, usual spread 2.2, never under 10.5 or over 21. Under 10 the model ends a storm at once. Size already varies from birth through C2a.

## Marks

20 years, scored once against the saved run and the records.

1. No path measure from 3C-6 that passed before now fails, on the same 20 years.
2. Starting strengths within 1.5 m/s of recorded at the low, middle and high tenth. This holds almost by construction.
3. Strengths on days 1, 2 and 4 within 20% of recorded at the same three points.
4. Forecast misses at 24–120 hours within 10% of before, and `extrapolate_systems` still best of the four methods.
5. The C2a and C1 marks again, reported. Their two accepted misses may repeat.

Also reported: gale warnings at the 12 test colonies with recorded widths, before and after.

**Seen before registering:** the tables above, one test year, and the saved run. If mark 1, 3 or 4 fails, the result goes to the owner without retuning.

```bash
python3 -B -m tools.atmosphere.start_c2b test
python3 -B -m tools.atmosphere.start_c2b storms
python3 -B -m tools.atmosphere.start_c2b paths    # also errors and towns, side by side
```
