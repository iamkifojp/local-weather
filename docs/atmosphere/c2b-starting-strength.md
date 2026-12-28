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

## Results · 28 December 2026

Scored once. **Marks 1–4 all passed.** The change is small, as expected. 1,354 storms in 20 years, against 1,346.

[Path marks](c2b/marks-paths.csv) · [all path measures](c2b/path-measures.csv) · [strengths by day](c2b/strengths.csv) · [forecast marks](c2b/marks-errors.csv) · [gale warnings](c2b/alerts.csv) · [forecast tables](c2b/forecasts) · [width and rain again](c2b/width)

| Wind in m/s, low / middle / high tenth | Before | Now | Recorded |
|---|---|---|---|
| At birth | 14 / 14 / 14 | 10.5 / 13 / 15.7 | 10.3 / 12.9 / 15.4 |
| After 2 days | 13 / 24 / 40 | 13 / 24 / 39 | 13 / 21 / 39 |
| After 4 days | 12 / 26 / 52 | 12 / 26 / 51 | 13 / 28 / 54 |

- **Paths:** nothing that passed before now fails. The one measure with an existing miss, storms near the equator, has not changed (50.2 and 50.0).
- **Forecasts:** misses are the same to within 1%: 2.0° at two days and 5.4° at five.

### Passing times, with real widths

At the 12 test colonies, a storm that brings gales now brings **12 hours of them in the middle case**. The earlier 63 hours counted first to last rain with storms that were too wide.

### Repeated marks

- The two accepted misses repeat: gales in Japan (24 h over nine hits, limit 18) and light storms near 980 hPa (79%, limit 60%).
- **One new miss:** typhoons bring 9.6% of Taiwan's yearly rain, just under the 10% floor. It was 10.5% before. This is the known shortage of storms in the northwest Pacific.
- In these 20 years no typhoon beats Numazu's wettest ordinary day (387 mm). In C2a one did. A single storm decides this.

### Warnings are less certain with narrow storms

| Gale warnings at 12 colonies | Before | Now |
|---|---|---|
| Gales warned at least 12 h ahead | 92% | 93% |
| Middle notice | 54 h | 53 h |
| False, issued under 24 h ahead | 14% | 17% |
| False, 24–48 h | 42% | 44% |
| False, 48–72 h | 58% | 60% |

Both columns use real widths. [3D-1](3d1-forecasts.md) called 0–48 hours reliable, with about one strike in five false (nearly one in three for gales), using storms that were too wide. **Only the first 24 hours now earn that.** Forecast paths did not get worse; a narrow storm is simply easier to miss. The player forecast should speak of a chance beyond one day. That belongs to Phase 5.
