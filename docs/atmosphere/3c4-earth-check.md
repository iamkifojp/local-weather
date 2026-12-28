# 3C-4 · Final Earth check

## Registration · 28 December 2026

Owner accepted the [corrected 4c reference](3e-earth.md#corrected-4c-comparison--28-december-2026). Keep the corrected code at `6bf99dd`, seed, corrected all-Earth climate, edge rules, trails, cancellations and 200/82 attempts. Score once on years 40–59. Use a continuous 20-year run per calendar with 40 days of prior history to include interactions across every internal boundary. The earlier four-year blocks are retained for reproducing corrected 4c. These are new draws on the same climate and against the same observations.

Use 4c's 1990–2019 IBTrACS subset starting at 8° ≤ |latitude| < 20°, through the last 20 kt fix or 336 h. Use 4c month bins and unrounded values. All percentage differences below are absolute percentage points unless relative.

### 36 marks

For each calendar apply the following 17 marks.

- Annual births within 10% relative to observed, except game lower bound 63.70 per year. No crossing of the equator and no birth within 13.5° of a living storm, checked again from finished paths.
- Median and 90th percentile peak wind each within 20% relative. Share reaching 30° within 5 points. Births below 10° within 8 points and in small sea pockets within 6 points.
- Quiet months at most 5% per hemisphere (north Jan–Mar, south Jul–Sep). Southern Jan–Mar within 15 points game and 10 real. Northern Aug–Oct within the exact absolute gap in the accepted tracks on each calendar (about 18.319 and 10.348 points).
- From step 2b, at most 100 m/s maximum, at most 1.5% peaking above 80 m/s, share reaching 55° within 2 points, greater than zero and at most 2.5% reaching 60°, median nonzero wind inside 5° at most 20 m/s. Use both hemispheres. An empty near-equator sample cannot pass.

Also require an identical game repeat and real cancellations at most 15% of raw tries. Any miss stops for owner review. No retuning.

### Review checks

- Rebuild the climate, tile table and birth chances in an empty directory. Reproduce all saved corrected 4c paths and compare both complete new runs with independent runs from the existing cache, including logs. Compare text representations to handle missing sea temperatures.
- Compare year 44 against starts in year 40 and at 0, 1, 5, 10, 20, 30, 38, 40 and 60 days before year 44, same end at year 60 or at least one year of following history. Count missing, added or changed storm IDs and full paths. Report the shortest tested stable warm-up per calendar. This is empirical, not a guarantee for all seeds.
- Check wrapped date-line interpolation, year transitions, tick ages including hour 120, finite wind over missing sea cells, and self versus foreign trail response. Report landfall, geographic and seasonal biases, track roughness and peaks against 4c for context. No new ERA5 run.
- Blind verdict before scores. Randomize four identical maps for year 40 on each calendar and 1990 observed and 1.1 tracks. Show all tracks and birthplace dots. The saved 3C Earth adapter runs 1.1 from observed starts, so it only compares movement. Record the verdict before opening the key. Freeze requires owner acceptance.
