# 6C-3 · Ordinary wind recalibration

30 December 2026 · Claude Code. Follows the [release plan](6-release-plan.md#6c-3--recalibration). The 1.2 freeze from 6C-2 is the control.

## Limits registered before tuning

Committed before any candidate was run. The day-to-day limit and Casey Station's separate treatment were approved by the owner. The rest are the [6C-2 proposals](6c2-wind-diagnosis.md#proposed-targets-before-tuning--30-december-2026), unchanged, with their open details fixed here.

| Measure | Limit |
|---|---|
| Hourly mean speed | Mean absolute city error ≤0.6 m/s and absolute set bias ≤0.3 m/s |
| Strong wind | Mean absolute error ≤8 percentage points for hours ≥5 m/s and ≤1.5 m/s for the 95th percentile |
| Calm share | Mean absolute error ≤10 percentage points for hours below 3 m/s |
| Persistence | Median absolute error in median calm and strong spells ≤3 h each, where both records have ≥30 spells. A missing strong record where ERA5 has ≥30 is a failure |
| Day-to-day change | Mean of the cities' median absolute 24 h changes ≥0.6 m/s |
| Direction | Median bearing error ≤35° over city seasons where the ERA5 resultant is ≥1 m/s. A model resultant below 0.5 m/s counts as 180° |
| Terrain | Mean speed within 0.5 m/s of ERA5 in each of five groups, mountain and hill edges first |
| Global pattern | Each season ≤45° and no more than 2° worse than the control |

**Fixed details**

- **Speed** is the final speed at the colony, with terrain, breezes and typhoons. Ordinary weather alone is reported beside it.
- **Cities** are the ten calibration cities, weighted equally. Casey Station is always reported separately.
- **Sample** is seeds 0, 1 and 2, ten 60-day years each. Each city measure is averaged over the seeds before the error is taken. Spells are counted per seed.
- **Terrain** uses the 320 sites of 6C-2, seed 0, years 0–2.
- **Check cities** stay sealed. Scripts drop them before reading any series. They are scored once, after one candidate is locked and committed, under the same limits.
- **Choice.** Take the smallest change that meets the limits. If two targeted corrections fail to close a gap, stop and show it.
- **No city or region multipliers.** Rain, typhoon steering and the 250 hPa seasonal winds stay fixed. Report wet hours and dry spells.
