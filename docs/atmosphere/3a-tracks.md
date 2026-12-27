# 3A-2 · Steering and free tracks

Registered 27 December 2026 on be4ccb1. The [review](3a-steering.md#claude-review) already showed drift results on both splits. This is an exploratory comparison. No blind validation claim. Keep all three weights through mapping.

## Inputs and commands

Use [3A-1 inputs and masks](3a-steering.md), [SHA-256 list](3a-inputs.txt), identical development worlds and seed −1401110502. Under .local/atmosphere/3a use pairs.csv (dfd976d5eb75f8df2d0585e8d21a7ed7b50ddb0db5021a9c8044a1bb383ddf00) and calendar.csv (a59c84fab410be128ee392ff758deb6452ec8685f0525f8eedfd5d3d26a36ff8). No new downloads. From root run in order

```sh
export PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages
python3 -B -m tools.atmosphere.motion_3a2
python3 -B -m tools.atmosphere.tracks_3a2
```

## Motion first

1. Original offshore pairs and separately 20–35° inclusive in the same hemispheres and longitude boxes. Re-read the hashed raw fixes because the original boxes truncate the bend. Same main TS synoptic pairs, USA one-minute knots, dates, seasons and filters. Split bend at 25 and 30°. Use the original bilinear seasonal centre winds. Cross fixed upper fractions 1/4, 3/8, 5/12 with drift magnitudes 0, 1, 2 m/s using the 3A-1 vector and equatorial taper.
2. Use the [original group eligibility, averaging, equal basin errors and miss flags](3a-steering.md). Minimize the mean of original and bend even-year scores, report odd separately. Break exact ties by lower weight then drift. Show all basin-seasons, including sparse coverage. Map all weights at chosen drift on each generated world.
3. Before combining anything, report individual changes against that drift at both 1/4 and 3/8. Shear multiplies w by 1/(1+level difference in m/s divided by 20). Divide upper by 1.36 on generated worlds only. For highs place a clockwise northern (reverse southern) Gaussian circulation at the centre of each contiguous majority-ocean interval ≥20° wide along the ±28° belt shifted 4° toward the summer pole. Peak 3 m/s at one radius (10° meridional, quarter interval zonal). Use 2A moving pressure systems independently. Only combine changes lowering even error in both weights without raising odd error. Keep generated-only sensitivity separate.

## Integration and stopping rules

First check the bend and movement safeguards in isolation. Centre bilinear neighbourhood (four cells), cyclic linear seasons, no local wind. At birth take steering plus drift directly, then relax exponentially with 12 h time constant. Cap at 30 m/s, advance by great circle, parallel transport velocity and interpolate by great circle. Six hours = 15000 ticks. Compare twelve hours by matched separation. Fixture trades u = clip(abs(latitude) − transition, −6, 6), v = 0 m/s, start ±12°, transition 20° and 24°, drift 2 vs zero. Require later and higher turn, no undrifted turn, mirror within 1e−8°. Verify seam, year wrap and cold reverse order within 1e−8.

First pair accepted 1.1 births including prior tails, years 0–2, follow through death. Compare 0.0324°/h per m/s and one common ratio of pooled median 1.1 speed to median physical baseline steering speed at the same six-hour starts at 10–25° physical before inspecting landfalls. Use pooled 1.1 speed in degrees/hour for time-based Advance losses, 26°C threshold, .07 land loss per tile, vigour .825 (midrange control), initial .18, stop below .05 or at 336 h with linear last-day fade. Use 1.1 seasonal water first. No heat from unknowns. Compare crossings against the same ID in 1.1, flag any new geographic crossing, nonfinite point, wrapped jump beyond speed bound, strength gain on land or three alternating zonal reversals within 24 h. Stop on a required miss for owner decision before further variants or tuning.

If clear, compare fixed paths with interpolated 2C water (anomaly once), then scale weight from 1/8 to nominal over strength .18–.55 and replay. Compare moving systems then shared high displacement and amplitude wobble (world-seeded sinusoid, 11 day period, ±4°, ±30%). Repeat with spacing and meetings. Use [§5 exit marks](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2) unchanged, first west to east sign change for turns. Stop before 3B.

Save CSV under .local/atmosphere/3a/tracks for grouped observed and model vectors, counts, errors, basin-season flags, rankings, fixtures and tracks (world, variant, ID, absolute tick, geographic and belt position, velocity, two winds, drift, strength, sea, land, end reason). Save maps, timings and JSON manifests beside them. Commit summaries and report omissions.

## 27 December result · stopped at the crossing safeguard

**The same 19 of 425 births crossed the geographic equator at both speed scales.** None crossed in the sampled 1.1 control. Both speeds produced 3/132 on 11-dev, 9/146 on earth30 and 7/147 on earth40. The 16 prior tails added no crossings. [Per-storm checks](3a2/checks.csv) include all IDs and both speeds. Treat IDs as strings.

At every first crossing the blended wind pointed toward the equator more strongly than drift pushed away. Across the 38 runs the median opposing components at the preceding fix were 5.34 and 0.18 m/s respectively. Birth latitudes ranged from 5.53° to 12.24° absolute. For example, 11-dev storm 2198317420668711477 went from 0.850°N to 0.175°S between ticks 6593360 and 6608360 at physical speed. Lower wind was 8.95 m/s southward, upper 0.96 northward, drift 0.27 northward. Strength was 0.499 over 27.55°C water. Slowing translation alone did not prevent this failure.

**Initial proposal, superseded by the [Antigravity review request](#antigravity-review).** Register one comparison of smooth tropical weakening against this unchanged baseline. Below 5° absolute geographic latitude cap strength by its previous value times exp(−hours × (1−|latitude|/5)/12), terminating any remaining circulation at the interpolated equator. Report early deaths, including the strength immediately before termination, survival, crossings and turn variety on the same births at both speeds. This would change lifetime and could hide wind errors. Keep the unconstrained trajectory as a diagnostic. No such change has been applied.

### Motion

[All nine combinations](3a2/rank.csv) · [errors](3a2/scores.csv) · [seasonal misses and coverage](3a2/basins.csv). All input digests matched. 40,745 original pairs and 14,069 bend pairs, partly overlapping. Both samples retained all six basins. Empty means no eligible groups. The two splits had already been seen in the drift review.

| Upper fraction at 2 m/s drift | Original even / odd | Bend even / odd | Combined even / odd |
|---|---:|---:|---:|
| 1/4 | 1.76 / 1.90 | 2.51 / 2.41 | 2.13 / 2.16 |
| 3/8 | 1.59 / 1.74 | 2.81 / 2.85 | 2.20 / 2.29 |
| 5/12 | 1.66 / 1.79 | 3.03 / 3.08 | 2.34 / 2.43 |

Mean vector errors in m/s. Each weight did best at 2 m/s drift. 1/4 won the registered combined score. Odd-year basin flags at that drift follow. Seasonal flags can occur even where a pooled basin clears.

| Weight | Original misses | Bend misses |
|---|---|---|
| 1/4 | N Indian, SW Indian, Australia / SW Pacific | All except NW Pacific |
| 3/8 | N Atlantic | All except N Indian |
| 5/12 | NW Pacific, N Atlantic | All except N Indian |

Seasonal maps for [11-dev](3a2/11-dev.png), [earth30](3a2/11-dev-earth30.png) and [earth40](3a2/11-dev-earth40.png). All use the selected drift.

### Movement

[Fixtures](3a2/fixtures.csv) passed. At six hours the first turn was at 21.90° after 198 h. Without drift there was no turn. Moving the transition from 20° to 24° delayed the turn to 282 h at 25.92°. The south mirrored the north. Twelve-hour sampling saw both turns six hours earlier.

The pooled reference median was 0.14202°/h, giving a 1.45118 multiplier. At physical speed 272/425 reached 14 days, compared with 227/425 at matched speed. The six-hour paths were finite with no flagged oscillations, jumps or all-land gains. Stationary cold and land decay, repeat integration in reverse birth order with freshly loaded winds, and the combined seam/year wrap check passed. The cold replay reused the surface table. Six-hour and twelve-hour comparisons show the median and worst maximum simultaneous separation in degrees for overlapping subsets of years 0–2.

| Subset | Physical count and median / worst | Matched count and median / worst |
|---|---:|---:|
| Turns | 200 · 0.32 / 2.43 | 201 · 0.64 / 7.79 |
| Stalls | 306 · 0.27 / 1.69 | 152 · 0.51 / 7.79 |
| Any land exposure | 343 · 0.27 / 2.43 | 401 · 0.50 / 4.83 |

The registered commands took 5.32 s and 2.65 s respectively. Raw pairs, groups, winds, steps, motion.json and integration.json are in the registered local folder. The integration command reports failed marks in its manifest even when the process exits normally. The crossing stop precedes corrections, ocean comparisons, interactions, full variety and believable-motion review, and owner track pages. No runtime, game or regression checks. No 3B handoff.

<a id="antigravity-review"></a>
## Antigravity review request · 27 December 2026

**Recommendation for review.** Move the minimum intensity growth and decay work needed for steering from 3B into 3A-2 before choosing a final steering weight. Keep independent size, size-dependent drift, pressure deficit and radial wind geometry in 3B. The owner wants observations to guide the physics. Keep 1.1 for gameplay pacing and impact comparisons. The phase change awaits an owner decision.

### Evidence to check

Review `be4ccb1..cba5328` against the registration. These exploratory calculations used saved rows after the crossing stop. They are not new acceptance thresholds.

- **Steering.** All 19 crossing storms started equatorward at 1/4, with lower winds toward the equator and upper winds away. At the same birth positions, recomputing only the initial northward component as `(1−w) low_v + w high_v + dv` leaves 5 moving equatorward at 3/8 and 4 at 5/12. These are initial directions, not crossing counts. [Fixed steering](../../tools/atmosphere/tracks_3a2.py#L150) ignores strength, so changing intensity alone could hide crossings by ending tracks early.
- **Growth and decay.** [The experiment](../../tools/atmosphere/tracks_3a2.py#L47) starts at 0.18, omits [1.1’s maturity cap](../../src/Climate/TyphoonSchedule.cs#L410), fixes vigour at 0.825 and only approaches the warm-water target from below. In local `tracks.csv`, take physical speed, years 0–2 births, consecutive six-hour steps starting before age 312 h, land = 0 and sea ≥26°C. Of 9,034 steps, 4,017 gained strength and 5,017 stayed above target unchanged. None weakened. Pressure, humidity and shear have no direct role in this update.
- **Observed comparison.** In the [saved IBTrACS file](../../IMPLEMENTATION_PLAN.md#best-track-decision), select 1990–2019 main tropical fixes at 00/06/12/18 UTC with [one-minute USA_WIND](https://www.ncei.noaa.gov/sites/g/files/anmtlf171/files/2025-09/IBTrACS_v04r01_column_documentation.pdf). Keep storms whose first ≥34 kt fix was offshore at 34–39 kt with complete tropical wind observations every six hours through +24 h. At +24 h, 333/2,141 (15.6%) reached or exceeded 64 kt, versus 247/425 (58.1%) at or above 0.55 in the physical run. The [3A-1 proxy](3a-steering.md) is provisional. Model birth and first observed threshold attainment differ, as do geography and exposure. This signals a calibration issue without establishing a growth rate.

### Questions for the reviewer

1. Should we isolate steering first by comparing full tracks at the three registered weights on identical births and drift? Check the near-equator drift taper and geographic versus belt latitude. Keep unconstrained paths visible. I withdraw the proposed automatic equator cutoff as the next experiment.
2. Is a two-way intensity response needed before coupling intensity to steering depth? Consider separate bounded growth and decay rates with memory, testing sea warmth, land, moisture and vertical shear on fixed paths before coupling. Check which inputs actually exist. Seasonal ERA5 fields cannot resolve individual storm environments.
3. How should we match observed starting intensity, latitude and land exposure, then compare six-hour changes, 24-hour distributions and early deaths? Preserve the basin and season comparisons at 1/4 and 3/8 and the 20–35° bend check. Report whether the proposed scope should change before a new registration.

Read-only review requested. Return findings to the owner. The crossing stop remains in force. No retuning, new simulations or 3B work authorized by this note.
