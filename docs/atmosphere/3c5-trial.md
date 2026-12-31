# 3C-5 · Wider births and storm movement

## Registration · 28 December 2026

Owner approved exploring a 5–10° extension and more irregular tracks. This is one offline comparison. The four [3C-4 misses](3c4-earth-check.md) remain open. No freeze, planet runs, runtime edits or changes to the accepted climate, lifetime or intensity coefficients.

[Input hashes](3c5/inputs.sha256). Use the 3C-4 corrected Earth, seed −1401110502, shared years 40–59, 40 days of warm-up, 200 game and 82 real attempts. Same 1990–2019 IBTrACS filters, with the latitude ceiling matched to each arm. This is a paired sensitivity comparison on previously seen years. Use both calendars. Hold annual attempts fixed to isolate where storms start. Report the cost in total births as the eligible observed population grows.

- Keep the lower edge at 8°. Compare upper edges 20°, 26° and 30° exclusive in both hemispheres. Preserve all existing region IDs. New six-degree rows start at 20° and 26°, with the last clipped at 30° and its open share still divided by a full cell. Retain the deep water, open sea, ≥26°C, seasonal and latitude rules.
- For each ceiling, compare existing regional waves alone and with two independent mean-reverting velocity components per axis. Start at stationary variance. Every six hours multiply by exp(−6/τ) and add a standard Gaussian times σ√(1−exp(−12/τ)). Use (τ hours, σ m/s) of (36, 1.2) and (9, 2.4). Seed PCG64 per storm from the world seed and opportunity ID. Add before the existing 12-hour steering relaxation. Keep beta drift, wind layers, growth and decay fixed.
- Require exact 20° control paths and logs, valid membership, reverse/seam agreement within 1e−12 and no spacing failures or crossings. Compare the 3C-4 marks with observations matched to each ceiling, retaining corrected 4c game minimum and northern gaps. The repeat mark is control reproduction only. Empty equatorial samples remain unverified.
- For recommending a wider range, require the 8–10° and ≥20° shares each within 8 points of matched observations. For drift, require median six-hour turn within 2° of matched observations and the share of turns above 45° within 5 points. Report speed, landfall, survival, latitude tails and any other misses before deciding. No automatic adoption or retuning.

Run with the 1c environment from [3C-4](3c4-earth-check.md). Use `python3 -B -m tools.atmosphere.trial_3c5` then `python3 -B -m tools.atmosphere.score_3c5`. Local files in `.local/atmosphere/3c5/` contain pools by ceiling, paths by ID and counts by calendar/ceiling/drift, and seconds by job. Publish one row per arm, matched observations, mark verdicts and maps of all year 40 game births.

## Results · 28 December 2026

Registered at `7c15bb5`. Both 20° controls reproduced the saved 3C-4 paths and logs exactly. Birth masks, reverse-order drift lookup and longitude seam checks passed. No spacing violations. **No variant qualifies for a freeze.** The following are the same 20 game years in each row. The observed comparison includes only births in the corresponding latitude range.

| Upper edge | Added drift | Births/year | 8–10° | ≥20° | Median turn | Turns >45° | Reach 60° | Crossings |
|---|---|---:|---:|---:|---:|---:|---:|---:|
| 20° | No | 64.65 | 24.21% | 0% | 1.40° | 0% | 0% | 0 |
| 20° | Yes | 65.30 | 23.66% | 0% | 7.85° | 3.64% | 0.69% | 6 |
| 26° | No | 65.65 | 23.31% | 6.85% | 1.44° | 0% | 0.23% | 0 |
| 26° | Yes | 67.20 | 22.02% | 7.74% | 7.75° | 3.61% | 0.97% | 5 |
| 26° | Observed | 78.63 | 12.38% | 9.50% | 8.23° | 4.93% | 0.51% | 0 |
| 30° | No | 67.10 | 22.65% | 9.69% | 1.44° | 0% | 0.37% | 0 |
| 30° | Yes | 69.00 | 21.45% | 10.29% | 7.71° | 3.56% | 1.38% | 5 |
| 30° | Observed | 81.60 | 11.93% | 12.79% | 8.25° | 4.97% | 0.57% | 0 |

[Maps](3c5/tracks.png) · [All measurements](3c5/results.csv) · [All marks](3c5/marks.csv). Drift 1 means added storm-specific motion. Controls retain the existing 6- and 10-day regional waves. Annual attempts are fixed. The wider cohorts also have more observed births, so compare each row with its own reference. The game minimum remains the accepted 63.7 per year.

**Births.** Both extensions restored some game tracks reaching 60° without added drift. Neither resolved the 8–10° excess. Even the smallest gap with drift was 9.52 points against 8 allowed. On the real calendar the 30° arms missed the annual rate (71.30 and 71.35 versus a minimum of 73.44). The 26° arms passed that mark.

**Motion.** Both turn measures passed with added drift at all three ceilings. At 26°, game median speed rose from 4.41 to 4.95 m/s (observed 4.50). The share below 2 m/s rose from 5.96% to 8.74% (observed 12.08%). Day-five survival fell from 64.89% to 59.60% (observed 64.56%). Median peak wind fell from 30.31 to 28.62 m/s. Landfall rose from 48.44% to 49.40% (observed 38.83%).

**Equator.** Without added drift, no crossings and no fixes inside 5° on either calendar. With drift, all game arms passed the near-equator median wind limit, but all had live crossings. Real-calendar drift caused four crossings per arm and median winds of 26.52–28.18 m/s inside 5°, above the 20 m/s limit. The strongest first fix across the equator reached 39.83 m/s. The same four IDs crossed in all three real-calendar arms. The added velocity has no latitude taper, unlike the regional waves. No additional tuning ran.

### Future extratropical births · owner direction after scoring

Allow for extratropical cyclones to form from 25° absolute latitude. [Overlap counts](3c5/overlap.csv) use the first fix only. This descriptive check on saved rows was added after registration. At 26°, 17 of 1,313 game births without drift (1.29%) and 16 of 1,344 with drift (1.19%) started at or beyond 25°. At 30°, this rose to 59 of 1,342 (4.40%) and 60 of 1,380 (4.35%). The observed 8–30° sample includes 115 of 2,448 starts there (4.70%). Latitude alone cannot distinguish these systems.

**Recommendation.** For a simple initial separation, next test a tropical birth ceiling of 25° exclusive. Preserve movement beyond 25° and the existing transition of a living tropical system. A transition should keep its ID and avoid a duplicate birth. If both mechanisms later share a band, use formation conditions and shared spacing to resolve competing starts. A 25° ceiling has not been scored. Keep the 20° control until an owner decision. For movement, test tapering the new velocity toward the equator before considering more changes. Existing velocity relaxation and strength-dependent layer weights stayed in place. No extra drag, pressure systems, intensity changes or generated planets were tried.
