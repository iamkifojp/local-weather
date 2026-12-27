# 3C · Twenty-year storm comparison

## Design freeze · 28 December 2026

Start from the [corrected 3B replay](3b-review.md) at `b2de29a`. The owner assigned the long comparison to Claude Code. This freezes the choices below ahead of implementation. No long-window scores or maps have been opened.

### Comparisons

| Arm | Role | Rules |
|---|---|---|
| 1.1 | Released reference | Use the isolated .NET reference and its own formation, water, tracks and lifetime. |
| none | No-trail control | Frozen T0+UV, 1× wobble, 2C water, independent 3B size and intensity, coupled steering and drift. |
| both | Candidate | Same as none with 576 h of cooling and drying, using the corrected settlement replay. |

Keep 1.1 as a benchmark. Compare both against none on matched paths to isolate trail effects, then from birth to measure feedback. Use the same 3A-2 UV trajectories with seasonal and 2C water to isolate ocean effects. Compare fixed UV steering and coupled steering with 2C water held fixed. These diagnostic comparisons cannot enter selection.

### Cohorts and boundaries

- Generate years 0–19 for 11-dev, 11-dev-earth30 and 11-dev-earth40 on seed −1401110502. Report development years 0–2 and years 3–19 separately. The worlds share a seed. Group births by formation year and impacts by occurrence year. Preserve prior survivors and finish all tails.
- Extend the reference rolls, the calendar resolution windows and the 2A low index before generating maps. The current rolls beyond year 3 are selected examples. The short runner's fixed year limits cannot supply the long comparison. Verify the overlapping development window, reverse rebuild, seam, year boundary and absence of deposits from blocked or ended storms before scoring.
- On Earth use the pinned IBTrACS main tracks for 1990–2019 and observed formation locations and dates for every arm. Keep those births fixed even under a wake. Separate the even years used for 3A-1 selection from odd years. Report USA_WIND one-minute knots and conversions, missing pressure and radii, and sample coverage. Keep real and game years separate.

### Order and decision

1. Render anonymous maps on identical scales for every steering basin, Australia in DJF, equatorial controls and comparable generated coasts. Include empty regions. Record a judgement on repetition before opening labels or diagnostics.
2. Apply the [3A-2 and 3B safeguards](3b-structure.md#coupled-steering-replay) across the full window. Require zero crossings, jumps, invalid steps, oscillations and all-land gains, speed below 30 m/s, median day-five separation ≥4°, pooled turns 15–85% and 90th–10th percentile spread ≥6°. Report hemisphere and busy-source breakdowns and flag groups below 20 five-day storms. Westward share at 48 h remains descriptive.
3. Report yearly spread, direction repeats on each coast, stalls, loops, recurvature, speed changes, lifetime, first and repeat landfalls, temperate reach and decay latitude. Compare peak wind, deficit and radii at matched life stages, including broadening during weakening. Inspect worst tracks in each hemisphere.
4. Exclude failed arms. Rank eligible arms by equal-basin mean absolute landfall-share error, then median six-hour heading error by latitude band. Report paired year uncertainty, early deaths separately from steering misses and every basin over five percentage points worse than 1.1. Stop for owner review if none qualifies. No automatic fallback or retuning.

### Before execution

Register the extended input hashes, masks, matching and sampling rules, busy-source and coast definitions, heading tolerance, uncertainty method, blind key handling, commands and output schemas before scoring. Save raw evidence under `.local/atmosphere/3c/`. The [phase plan](../../IMPLEMENTATION_PLAN.md#atmosphere-3c) governs the final handoff.
