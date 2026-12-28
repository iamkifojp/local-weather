# 3C-6 · Tapering storm motion near the equator

## Owner freeze

On 28 December 2026 the owner froze the offline typhoon model at `6223da4` for 3D-1. Use the **taper** arm of [trial_3c6.py](../../tools/atmosphere/trial_3c6.py), including its pool construction and storm-specific steering. The generic birth runner defaults to the older 20° limit and omits this added motion.

- Build pools with `births_3e.pools(env, 25)`. Include 8° and exclude 25° in either hemisphere. This only restricts new tropical births. Keep the existing identity and transition rules as storms move beyond 25°.
- Use `births_3e.season` with `storm_band=Taper`, regional UV steering, `calibrate_3e.edge()`, existing structure, wakes, spacing and meetings. Keep the [two drift components](3c5-trial.md) and the six-hour taper below. Leave the regional waves and beta drift unchanged.
- The corrected Earth reference retains 200 game and 82 real attempts per year. Generated-world rates and caps remain deferred to 6C.
- The owner accepts both game-calendar exceptions in the [results](#results--28-december-2026). The 8–10° share missed its tolerance. The wind check inside 5° remains unverified because there were no samples.

## Registration · 28 December 2026

Owner approved one offline trial. Keep [3C-5](3c5-trial.md) rules, seed −1401110502, corrected Earth, years 40–59 with 40 warm-up days, and 200/82 annual attempts. Use the same years for paired comparisons, with no claim of a new holdout. [Input hashes](3c6/inputs.sha256).

- Use 8° ≤ absolute birth latitude < 25° for all three arms and the 1990–2019 observations. Rebuild the warm, deep, open-water pools with a cutoff before subcell selection. Retain full six-degree area normalization for the clipped 20–25° row. No restriction on subsequent movement.
- Compare regional waves alone, full 3C-5 drift and tapered drift. At each six-hour fix, multiply only the two added velocity components by x²(3−2x), where x is (absolute latitude − 4°)/8° clipped to [0,1]. Half strength at 8°, zero through 4°, full at and beyond 12°. Retain the 12-hour velocity relaxation. No intensity or wind refit.
- Require valid birth pools and starts, both hemisphere endpoint checks, reverse and date-line equality within 1e−12. Keep all [3C-5 marks](3c5-trial.md) including zero crossings and spacing violations, median turn within 2°, turns over 45° within 5 percentage points, ≥20° and 8–10° birth shares each within 8 points. The corrected 4c northern tolerances and game floor stand. No near-equator fixes means unverified. Compare full and tapered arms for crossing IDs, wind, turn, speed, landfall and day-five survival. Hold for owner on any miss.
- Use the 1c PYTHONPATH and run `python3 -B -m tools.atmosphere.trial_3c6` followed by `python3 -B -m tools.atmosphere.score_3c6`. Save pools, paths by storm ID, logs and job seconds under `.local/atmosphere/3c6/`. Publish rows by calendar and arm, mark bounds and game year 40 maps.

## Results · 28 December 2026

**Tapered wobble passed 39 of 41 marks** (18/20 game, 21/21 real). Registered at `df416bb`. The owner accepted the taper and both exceptions on 28 December 2026. This was one paired comparison on previously used years, not independent validation.

[Year 40 maps](3c6/tracks.png) · [All scores](3c6/marks.csv) · [Measurements](3c6/results.csv) · [Crossing IDs](3c6/crossings.csv) · [Runner](../../tools/atmosphere/trial_3c6.py) · [Scorer](../../tools/atmosphere/score_3c6.py)

| Game calendar, years 40–59 | Observed | Regional only | Full wobble | Tapered |
|---|---:|---:|---:|---:|
| Births per year | 77.77 | 65.65 | 67.20 | 66.75 |
| Births at 8–10° | 12.52% | 23.31% | 22.02% | 22.25% |
| Births at 20–25° | 8.49% | 6.85% | 7.74% | 7.49% |
| Median turn per six hours | 8.22° | 1.45° | 7.75° | 7.47° |
| Turns above 45° | 4.91% | 0.00% | 3.62% | 3.28% |
| Median speed, m/s | 4.51 | 4.41 | 4.95 | 4.95 |
| Alive at 120 hours | 64.72% | 64.97% | 59.82% | 60.45% |
| Median peak wind, m/s | 33.44 | 30.31 | 28.62 | 28.78 |
| Landfall | 38.62% | 48.51% | 49.40% | 49.59% |
| Reach 60° | 0.51% | 0.15% | 0.97% | 0.97% |
| Cross the equator | 0 | 0 | 5 | 0 |

**Real calendar.** Regional / full / tapered turns were 1.59° / 7.88° / 7.61°. Crossings fell from four at full strength to zero with the taper. The tapered run averaged 71.35 births per year with 14.02% at 8–10°. Median speed was 4.97 m/s, landfall 52.49% and survival at 120 hours 62.09%. Landfall remains high on both calendars. Game births passed the accepted floor of 63.7 but remained 14.2% below the matched observed count.

**Matched storms.** Every crossing ID from the two full runs also appeared in its tapered run. Their closest recorded approaches were 6.10°–9.24° from the equator. The tapered runs produced no crossings or spacing violations across 1,335 game and 1,427 real-calendar storms. The 25° boundary applies only at birth. All pool members and births passed that check. The taper endpoints, reverse lookup and longitude seam passed in both hemispheres.

**Two game-calendar misses accepted by the owner.** Births at 8–10° exceeded observations by 9.73 percentage points against 8 allowed. No game fixes inside 5° means no wind estimate there. On the real calendar only six tapered fixes supplied the 11.43 m/s median (limit 20), down from 274 fixes and 27.93 m/s with full wobble. This is limited evidence about near-equator wind. No automatic retuning, generated-world simulations, game launch or runtime changes.

![Regional, full and tapered motion in game year 40](3c6/tracks.png)
