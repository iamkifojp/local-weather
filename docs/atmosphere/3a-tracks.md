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
