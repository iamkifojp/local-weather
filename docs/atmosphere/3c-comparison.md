# 3C · Twenty-year storm comparison

[Results and owner decision point](3c-results.md) · Neither arm qualified. The pre-run design follows.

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

## Execution registration · 28 December 2026

Codex takes the owner's requested 3C turn. [Input hashes](3c/inputs.json) cover the frozen exports, weather data, IBTrACS, reference adapter and extended calendars. Use the 1B verified Earth cache and 3B grid preparation, including FZ, 2A fronts over the full interval, the original physical latitudes and the 1.1 belt transform on generated worlds. Use seed −1401110502 throughout. No regional tuning.

- Run the 1.1 calendar for years −2 through 20, score 0–19. Reject source inversions exceeding a tile. Use 2C ≥26°C for candidate rolls. Resolve spacing and meetings with adjacent years. Apply 3B's full 336 h crossing check on unrestricted warm rolls, then audit settled motion, including prior survivors. Repeat each world's first warm birth per source at that same seasonal tick in all 20 years, keeping its ID fixed, measuring pairwise day-five great-circle separation among survivors. For both use actual earlier settled wakes, excluding the replayed ID. A busy source has ≥20 five-day tracks. Measure pooled turns per world and busy source, using 3B thresholds. Report smaller groups. Natural pairs use the same source, cyclic seasonal gaps 0–2, 2–5 and >5 days.
- Earth uses first main synoptic tropical fix in 1990–2019, offshore, by SID. Use 3A boxes, split Australia at 155°E, retain outside births separately. Map the year's fractional date to a 60-day season, preserving six-hour elapsed steps per storm. Force all observed starts independently without spacing or meeting censorship. Use the release track constructor with deterministic draws by sorted SID index and the Earth grid's seasonal water extrema. For both, use earlier observed storms' wakes. Mark observed land at DIST2LAND zero and Earth model land at ≥50% grid land. Use ≥50% surface land on generated worlds, ignoring unknown water. Count sea-to-land transitions, coast by 10° cell, consecutive arrival bearings within 30°, temperate from 30° absolute latitude. Report misses when model lifetime ends before first observed landfall separately. This is a timing proxy for early death.
- Use six-hour great-circle headings at matched ages, omit stationary pairs, split at absolute 15° and 30°. Compute model minus observed storm-level landfall share in each populated birth basin. Bootstrap 1,000 paired formation-year samples with seed 310, equal-basin MAE, percentile 95% intervals. Report odd and even separately. Compare USA_WIND one-minute knots × 0.514444 to model peak m/s descriptively. No averaging-period conversion. Keep 1.1 strength dimensionless.
- Stall windows move <2.5° in 24 h, consecutive windows merged. Loop proxy is net ≤10% of path length, repeat reversals use zonal sign changes. Evaluate stage samples at birth, peak wind and last active sample. Use 3B's 4.8° and 38 m/s class boundaries. Pressure, eye and radii use the registered profile. Use identical map projections per row. Shuffle arm order with system randomness once, save key separately. Record the visual verdict before diagnostics. Inspect flagged cases and the highest-error Earth paths in each hemisphere.
- Run from repo root with the [3B Python environment](3b-review.md#reproduction), in order, using `python3 -B -m tools.atmosphere.inputs_3c`, `python3 -B -m tools.atmosphere.run_3c`, then after the blind note `python3 -B -m tools.atmosphere.score_3c`. Write raw per-world tracks keyed by arm and storm, source and tick, timings, masks and map key under `.local/atmosphere/3c/`. Publish maps, world/arm checks, year and source metrics, matched effects, basin errors, structure and case IDs in `docs/atmosphere/3c/`. Stop at misses for an owner decision. No refit.
