# 3C-6 · Tapering storm motion near the equator

## Registration · 28 December 2026

Owner approved one offline trial. Keep [3C-5](3c5-trial.md) rules, seed −1401110502, corrected Earth, years 40–59 with 40 warm-up days, and 200/82 annual attempts. Use the same years for paired comparisons, with no claim of a new holdout. [Input hashes](3c6/inputs.sha256).

- Use 8° ≤ absolute birth latitude < 25° for all three arms and the 1990–2019 observations. Rebuild the warm, deep, open-water pools with a cutoff before subcell selection. Retain full six-degree area normalization for the clipped 20–25° row. No restriction on subsequent movement.
- Compare regional waves alone, full 3C-5 drift and tapered drift. At each six-hour fix, multiply only the two added velocity components by x²(3−2x), where x is (absolute latitude − 4°)/8° clipped to [0,1]. Half strength at 8°, zero through 4°, full at and beyond 12°. Retain the 12-hour velocity relaxation. No intensity or wind refit.
- Require valid birth pools and starts, both hemisphere endpoint checks, reverse and date-line equality within 1e−12. Keep all [3C-5 marks](3c5-trial.md) including zero crossings and spacing violations, median turn within 2°, turns over 45° within 5 percentage points, ≥20° and 8–10° birth shares each within 8 points. The corrected 4c northern tolerances and game floor stand. No near-equator fixes means unverified. Compare full and tapered arms for crossing IDs, wind, turn, speed, landfall and day-five survival. Hold for owner on any miss.
- Use the 1c PYTHONPATH and run `python3 -B -m tools.atmosphere.trial_3c6` followed by `python3 -B -m tools.atmosphere.score_3c6`. Save pools, paths by storm ID, logs and job seconds under `.local/atmosphere/3c6/`. Publish rows by calendar and arm, mark bounds and game year 40 maps.
