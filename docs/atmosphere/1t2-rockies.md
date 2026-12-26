# 1T-2 · Where the Rockies error appears

## Diagnostic protocol · 26 December 2026

The owner deferred the terrain decision for this investigation. Review of 1T through cbb9ecc, the plan, earlier evidence, Git and GitHub found no unapproved blocker. All 47 sources and 46 outputs matched 1T. No open PRs or listed remote-tip push runs. Earlier approved release carryovers, policy skips, no-freeze outcomes, revised ocean measure and wind caps stand. No model or gameplay changes. Keep 1E sealed.

Run `python3 -B -m tools.atmosphere.run_1t2` against the [1T evidence](1t-terrain.md). Write only to a new `.local/atmosphere/1t2/`. This is explanatory work after seeing the 1T regional results. No candidate or selection rule.

- Verify the saved 1T off sample by coordinate, date, side, speed and angular error. Use the same daily-free O3, unweighted cell-dates, 1D slope ≥10 m/degree, ERA5 1990–2019 seasonal vectors and 1C masks. Surface and 850 hPa require ERA5 ≥1 m/s, 250 hPa ≥2, model ≥0.08 relative. Exclude 850 over grid terrain above 1500 m. Use 1T off speed scales. Report counts, median absolute bearing difference, >45° and >90° tails, vector distance, speed MAE, calm exclusions and reference speed bands below 1, 1–1.5, 1.5–2 and ≥2 m/s. Retain all speeds for vector statistics. Break down by season, side and location. Compare O3 against P0, P3 and observed-air control on common moving cells.
- Compare heights at the same sites. Inspect how much signed turning from aloft to surface differs between model and ERA5. For an independent cross-section take the highest mean terrain cell in each 38–52°N row inside 120–104°W. Compare ±1 cell around this crest, 2–4 cells west/east, and the Pacific (140–130°W) and plains (100–90°W). Use only rows and dates with eastward ERA5 250 hPa at the crest for west-to-east interpretation. Compare paired flanks as well as all cells. These are spatial contrasts, not trajectories.
- Decompose the signed surface direction discrepancy into the rotation of the pressure gradient and the remaining difference in wind angle relative to that gradient, using like-for-like centered spherical gradients of seasonal sea-level pressure. Report circular errors, never add medians. Flag high terrain where reduced pressure is suspect. Compare model-defined side with ERA5 projection on the same smoothed slope.
- Compare tile elevations with cell means, upper percentiles and smoothed slopes. Retain Taiwan and New Zealand and add broad Alps (5–16 E, 44–48 N), Andes (76–65 W, 40–20 S), Himalaya (75–95 E, 26–34 N) and central Japan (136–140 E, 35–38 N) boxes. Use identical slope and wind rules. Report sparse samples. The existing coarse ERA5 cannot validate a valley or settlement.

### Follow-up specified after viewing the diagnostic

P0 and P3 separated in autumn and winter. In summer P3 and O3 separated sharply. Trace the existing P0, P1, P2, P3, U2 and O3 surface winds and pressure gradients at the same 144 Rockies cell-dates with `python3 -B -m tools.atmosphere.trace_1t2`. Compare only common moving directions, and keep the original 1T selection visible. No altered fields or parameter trials.

## Findings · 26 December 2026

**The largest directional discrepancy develops near the ground across the crest and to its east.** The model already misses some incoming winds, but it reproduces the upper flow much better than the surface. The first large increase in the pooled error occurs when P3 changes the pressure belts. U2 adds a separate summer problem. These are measurable effects inside the model. We cannot assign the remaining real-world discrepancy to a particular terrain process with this reference.

### Trace through the existing model

Median absolute direction error in degrees, using exactly the same moving cell-dates at every stage. Observed air uses the existing temperature control with ocean feedback bypassed.

| Season | n | P0 baseline | P1 drag | P2 vertical | P3 belts | U2 monsoon | O3 ocean | Observed air |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Spring | 11 | 30.49 | 30.72 | 30.72 | 31.25 | 31.25 | 29.93 | 29.61 |
| Summer | 9 | 21.61 | 22.19 | 22.19 | 15.56 | 83.15 | 82.08 | 67.40 |
| Autumn | 17 | 34.34 | 35.03 | 35.03 | 54.49 | 54.49 | 53.91 | 36.06 |
| Winter | 20 | 47.67 | 45.19 | 45.19 | 64.59 | 64.59 | 63.85 | 68.32 |
| Pooled | 57 | 33.78 | 32.75 | 32.75 | 52.56 | 53.59 | **53.03** | 42.61 |
| Count over 45° | 57 | 13 | 12 | 12 | 34 | 37 | 37 | 27 |

- **P3 changes the balance of the pressure gradients.** Compared with P2, [the geography-aware belt profile](../../tools/atmosphere/planetary_1p.py#L146) reduces the median northward pressure derivative in magnitude from −0.907 to −0.338 relative hPa/degree in autumn and −0.668 to −0.298 in winter. The eastward derivatives change little (+0.231 → +0.237 and +0.352 → +0.353). With the same drag the resulting winds come more from the south. Winter median source bearing moves from 203° to 181° against ERA5's 249°. Errors worsen for 17/17 autumn and 19/20 winter samples. P3 changes several belt terms together, so this does not identify an individual coefficient.
- **U2 extends a summer pressure correction into the southern Rockies.** Its [heated land and plateau trough](../../tools/atmosphere/regional_1r5b.py#L50) tapers between 32° and 58°. It worsens eight of nine summer directions and reverses the northward gradient in three. At 41.25°N, 106.25°W the northward derivative changes from −0.10 to +0.06. The source bearing moves from 237° to 6° against 233° observed. The median individual U2 turn is 22.72°, smaller than the jump between the two error medians because the samples change rank. Only nine summer observations qualify.
- **The ocean adjustment is small.** The median absolute U2 → O3 turn is 0.84°. The 1T uphill correction acts even later. It cannot explain this baseline error. Observed air helps particularly in autumn but leaves 68.32° in winter. This control changes the temperature inputs and ocean treatment together.
- The mean absolute errors on the common 57 are 35.47°, 34.93°, 34.93°, 49.55°, 55.26° and 54.40° from P0 to O3. The mean confirms the direction of the main changes. Differences of medians cannot be interpreted as shares of the 53.03°.

### Position and height

All 24 row-seasons had eastward upper winds at the highest grid cell. The section is wider than the original box. Each column below uses the same surface-moving samples where the corresponding level is valid. The western and eastern bands have different observations.

| Zone | Surface n | Surface | 850 hPa (n) | 250 hPa | Surface vector distance, all speeds (m/s) |
|---|---:|---:|---:|---:|---:|
| Pacific | 96/96 | 15.21° | 11.50° (96) | 6.89° | 1.17 |
| West | 22/72 | 19.97° | 15.25° (16) | 11.73° | 1.13 |
| Crest band | 32/72 | 52.34° | 20.82° (8) | 4.39° | 1.02 |
| East | 32/72 | 67.05° | 36.08° (27) | 5.77° | 1.40 |
| Plains | 19/80 | 58.05° | 32.95° (19) | 10.94° | 0.99 |

Only eight surface pairs at opposite offsets on the same row and date survive both calm masks. Five worsen eastward (median paired change +56.02°). At 850 hPa the median paired change is +2.80° across 43 pairs and at 250 hPa −1.53° across 72. In winter alone the surface medians progress from 8.50° over the Pacific through 20.32°, 57.68° and 91.47° to 64.34° on the plains (24, 5, 12, 15, 15 samples). East of the crest need not be downwind at the surface. The crest proxy follows one high cell per latitude, missing secondary ranges.

In the original box, 250 hPa error is 10.13° on the same 57 samples with 53.03° surface error. Median error in the change of direction from 250 hPa to the surface is 48.98°. At the 25 sites and dates with valid 850 hPa, errors are 27.10° aloft versus 59.98° at the surface. The other 32 are above the terrain mask. The median model versus ERA5 sea-level gradient angle differs by 84.25° (52.75° on lower ground). The median remaining wind-angle difference relative to that gradient is 58.35°. These rotations can cancel. Sea-level pressure over elevated terrain is a reduced quantity and weak gradients have unstable directions. The stage trace provides firmer evidence than the pressure comparison alone.

### Sample selection and terrain

- ERA5 excludes 87 of 144 cell-dates below 1 m/s. The five model calms are among them. At the common 1 m/s cutoff using the global O3 scale, the model has 30 below threshold and the remaining 54 paired directions still miss by 52.36°. Across all 144 the median speeds are 1.51 model versus 0.91 m/s observed, speed MAE 0.61 m/s and median vector distance 1.12 m/s. Seasonal vector averages can hide reversing winds.
- At 1–1.5 m/s the median error is 51.98° (42), at 1.5–2 it is 60.11° (14) and only one reaches 2 m/s. Weak vectors amplify angular differences, but the lowest speed band alone does not account for the miss. Summer has the highest median angle and the lowest all-cell vector distance (0.54 m/s). Winter has the largest distance (1.64 m/s).
- Model and ERA5 agree on slope side for 53/57. ERA5-defined downhill flow has 55.01° median error (42) versus 24.87° uphill (15). The two easternmost columns contribute 24 of 37 errors above 45°. Slope side describes local motion on smoothed terrain, not air crossing a continuous barrier.
- The 36 original cells contain a median 62.5 source tiles. Within-cell 95th percentile relief above the cell mean has a median of 498 m. The smoothed mean cannot preserve pass geometry. This quantifies lost detail without establishing how much error it causes.
- Other surface medians are Andes 49.51° (79/128), Himalaya 53.90° (39/128), Taiwan 9.80° (24/24) and New Zealand 11.39° (65/68). Andes matched median observed speed is 2.91 m/s. Upper errors there and in the Himalaya are 5.04° and 3.19° respectively. Central Japan has only three matches, the Alps none. These boxes differ in latitude, coast exposure, season and wind strength. No settlement accuracy claim follows.

### Decision and evidence

Keep the existing elevation effects and O3 comparison. Before choosing extra ridge deflection, investigate the continental pressure field and the summer trough's reach separately, preserving the accepted monsoon and planetary checks. Evaluate mountain-edge exposure against finer terrain and wind data before claiming valley accuracy. No parameter change, terrain selection or freeze was made.

Registered at `bf00fbe`. The primary command reproduced all 236 original 1T off rows including the 57 moving Rockies samples. The subsequent stage trace is exploratory. Both runner hashes and the four CSV hashes were checked. Evidence under `.local/atmosphere/1t2/` includes `cells.csv`, `summary.csv`, `paired.csv`, `trace/stages.csv` and manifests. Signed errors use model minus reference wrapped to [−180°,180°). Blank directions are excluded. Run `python3 -B -m tools.atmosphere.view_1t2` after the trace to generate `rockies.html`. Its 24 season/stage combinations and cell selection were exercised using a Node DOM stub. Browser layout was not inspected.

## Independent review · 26 December 2026 · Claude Code

The stage trace is reproduced from the saved rows, including medians, means and counts over 45°. The Rockies diagnosis stands. Two omissions affect how it should be used.

- **P3 worsens direction but removes excess speed.** Over all 144 Rockies cell-dates on the common O3 scale, mean speed bias falls from +2.01 m/s at P2 to +0.46 at P3 and median vector error from 2.32 to 1.10 m/s. If each stage instead gets its own best Rockies scale, vector error rises from 0.48 to 0.61 m/s and vector similarity falls from 0.753 to 0.593. P3 therefore harmed the direction pattern while correcting the strength. Removing it locally would restore the excess speed.
- **The P3 explanation does not cover every range.** Median error from P0 to P3 rises in the Rockies (33.8° → 52.6°) and Himalaya (40.2° → 51.4°), but falls in the Andes (65.6° → 58.6°), New Zealand (20.7° → 11.3°) and Taiwan (21.2° → 10.8°). The Andes error predates P3.

**Drag is a lead only.** Solving the saved O3 gradients again without the elevation and roughness drag lowers the pooled Rockies median from 53.0° to 45.1° but raises summer from 82.1° to 91.4°. This post hoc sensitivity is not an attribution. 1T-3 should test it.

The trace manifest names `bf00fbe`, while `trace_1t2.py` was first committed in `c0919dd`. The runner hash matches. `rockies.html` layout remains uninspected.
