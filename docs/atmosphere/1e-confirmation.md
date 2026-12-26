# 1E · Confirmation and cost

## Rules fixed before opening the reserved worlds · 27 December 2026 · Claude Code

**Question.** Does the frozen wind model stay stable and behave as it did in development on worlds it has never seen, and what does it cost? The reserved worlds have no observed winds, so they cannot show that the winds are *right*. Accuracy evidence comes from Earth only.

**Models.** Original `M0_baseline` (`1a-baseline-v1`) against frozen [`SC+M2+I`](../../IMPLEMENTATION_PLAN.md#freeze-1t6d), pinned at `e24dbe8`. The cumulative steps between them (`P3_belts`, `U2_broad`, `O3_soft`, `Final`) are reported to show where a change comes from. None can be selected. No tuning.

**Worlds.** The four full exports `parity-beta`, `-earth30`, `-earth40` and `-earth40-warm4`. They are variants of one seed, so they count as one related family, not four independent confirmations.

### Pass marks for each reserved world

1. No non-finite values, and no seam flags or longitude-wrap differences.
2. Annual prevailing-belt error at surface and 850 hPa rises no more than 10° from the original, over all cells.
3. Seasonal prevailing-belt error at surface and 850 hPa rises no more than 10° over open ocean away from monsoon coasts.
4. False jet no more than 5 m/s.

**Choice of ocean measure.** The 1E plan names the 1P open-ocean measure. The owner replaced its seasonal part in [1R-5b](1r5b-monsoon.md) with ocean away from monsoon coasts, and every later freeze was judged that way. Mark 3 uses the later rule. The original all-ocean version is reported beside it. The freeze **already misses that older version on `11-dev`** (850 hPa, 15.78° against 10°), so a miss on a reserved world would not be new. Per-date differences over the full world are reported without a limit.

**Tight margins to watch.** From development worlds: false jet 4.84 of 5 m/s, 850 hPa ocean away from monsoons 9.14 of 10°, and 850 hPa annual belts 7.80 of 10° on `11-dev`, up from 3.22° before 1T-6d. A miss is reported, not repaired.

The 1D Earth criteria for sea temperature and mountain direction cannot be applied to fictional worlds. Earth results reuse the saved common speed scales and must reproduce the saved 1T-6d rows within `1e-9`.

### Determinism

| Check | Tolerance |
|---|---|
| Repeat run, repeated site queries, switching worlds and back, fresh process | Exactly equal |
| Tiles supplied in reversed or shuffled order | `1e-6` relative wind or hPa, `0.001°` bearing on moving air |
| Same date one year later | `1e-9` |

Tile order changes the rounding of sums, and the ocean solver stops at a relative residual of `1e-8`, so exact equality is not expected there. Differences are traced by model step. Changes between consecutive days, including day 59 to day 0, are reported.

**Dates between the four samples.** The frozen model defines ocean warmth only for days 5, 20, 35 and 50. Other dates use the annual ocean anomaly, as the 1T-6d monthly table did. This is a measuring convention, not a new model choice. The report gives its difference from the frozen route on the four dates.

### Cost

Ten fresh processes for cold timing, 30 warm repeats and 10,000 site queries. File decoding, grid building, calculation, queries and rendering are separate. Memory is measured in separate runs. Nothing else runs during timing. The 20-year outlook estimate assumes 1,000 tracks (the proposal's figure), 48 steps per track (the released typhoon path's step count), two steering heights and 60 daily steering fields reused every year. All timings are offline Python and NumPy. They cannot verify the 50 ms target for the game.

### Commands

```bash
python3 -B -m tools.atmosphere.run_1e --check
```

```bash
python3 -B -m tools.atmosphere.run_1e
```

```bash
python3 -B -m tools.atmosphere.cost_1e
```

`--check` uses development worlds only. Before registration it reproduced all 228 saved 1T-6d belt and jet values with zero difference and passed every determinism check on `11-dev`. Outputs go to `.local/atmosphere/1e/`.

## Results · 27 December 2026 · Claude Code

**Confirmation is not clean: three of four reserved worlds pass and the base world misses one mark.** Determinism passes everywhere. Rules were committed at `87cf54d` before any reserved file was read. Each run was made once and nothing was tuned.

### Reserved worlds

Each value is the largest rise over the original model in degrees. The limit is 10°.

| World | Land | Annual surface / 850 | Ocean away from monsoons, surface / 850 | False jet (5 m/s) | Result | All open ocean 850, older rule |
|---|---:|---|---|---:|---|---:|
| `parity-beta` | 59% | −1.04 / 3.43 | 5.83 / **12.30** | 2.47 | **Miss** | **13.96** |
| `-earth30` | 30% | −5.73 / −4.71 | −4.40 / −1.87 | 1.80 | Pass | −1.10 |
| `-earth40` | 39% | −3.85 / −1.88 | −2.40 / 0.84 | 1.79 | Pass | 3.29 |
| `-earth40-warm4` | 39% | −3.82 / −1.83 | −2.40 / 0.85 | 1.79 | Pass | 3.23 |

No world had a non-finite value, seam flag or wrap difference. All four cover the globe with 590,492 tiles. Per-date rises over the full world reach 14.29° at the surface and 17.48° at 850 hPa on `parity-beta` (no limit set).

**The miss** is on day 50 (northern winter) at 850 hPa.

- **It predates 1T-6.** `P3_belts` accounts for 9.49° of the rise, `U2_broad` brings it to 12.03° and `O3_soft` to 12.30°. The 1T-6d changes add nothing on that date.
- **It sits in two places.** In the summer hemisphere at 30–60° (30% of the scored ocean) median error goes from 19° to 40° and wind speed falls by more than half (0.80 to 0.36 relative). Poleward of 60° (14% of the scored ocean) the westerlies extend past Planetsmith's fixed 60° boundary.
- **It is not proof of a wrong wind.** The target is Planetsmith's fixed, year-round belts, which have no seasons. The absolute error, 33.4°, is below the 37° already accepted on `11-dev`. The rise is larger because the original started closer (21° against 28°).
- **It may matter in play.** Only the two land-heavy worlds (59% and 65% land) come close to or pass the limit. That is two seeds, so it is a pattern to watch, not a rule. The slow summer ocean winds agree with an Earth error described below.

### Determinism

| Check | Worst result over four worlds | Tolerance |
|---|---|---|
| Repeat, world switch, repeated queries, fresh process | Exactly equal | Exact |
| Reversed or shuffled tiles | `2.8e-9` relative, `1.3e-7°` | `1e-6`, `0.001°` |
| Same date one year later | `5.5e-14` | `1e-9` |

The tile-order difference enters at the ocean solver, as expected. Earlier steps differ by about `1e-13`. Day 59 to day 0 is an ordinary day's change. The largest one-day changes build evenly through the day, so there are no hidden jumps.

### Earth, original against frozen

Share of the globe with wind within 45° of ERA5, over the four seasons. The 850 hPa row excludes high ground.

| Height | Original | Frozen | Step that did most |
|---|---:|---:|---|
| Surface | 62.8% | 76.4% | `P3_belts` +6.9, 1T-6d +3.3, `U2_broad` +1.9 |
| 850 hPa | 67.4% | 72.5% | `P3_belts` +3.9 |
| 250 hPa | 67.2% | 82.8% | `P3_belts` +15.0 |

Regions that lost direction agreement against the original include Northern Australia (89 to 78%) and Antarctica (51 to 41%) at 850 hPa, and South-East Asian seas (41 to 23%) and the Bay of Bengal (48 to 42%) at 250 hPa. The seven accepted misses are unchanged.

### Cost

Apple M5, macOS 27.3, Python 3.14.8, NumPy 2.5.5, `parity-beta`.

| Part | Samples | Median | 95th percentile |
|---|---:|---:|---:|
| Read the 42 MB export (not needed in the game) | 10 cold | 762 ms | 772 ms |
| Build the coarse grid | 10 cold | 26 ms | 26 ms |
| Pressure and monsoon | 10 cold | 25 ms | 25 ms |
| Ocean currents | 10 cold | 111 ms | 112 ms |
| Surface terms | 10 cold | 49 ms | 49 ms |
| **Grid to first landing answer** | 10 cold | **211 ms** | 212 ms |
| Four dates, warm: original / frozen | 30 | 9.0 / 179 ms | 9.2 / 180 ms |
| One extra date, warm: original / frozen | 30 | 2.2 / 18.5 ms | 2.3 / 18.9 ms |
| **One landing site, four dates, three heights** | 10,000 | **0.044 ms** | 0.050 ms (99th 0.056) |
| 1,000 sites, four dates | 10 | 46 ms | 50 ms |
| Draw one map panel | 10 | 2.3 ms | 2.4 ms |

**Memory.** The four-date result keeps 11.3 MB, of which winds are 2.0 MB. Peak allocation during calculation is 45.6 MB against 13.1 MB for the original. One query allocates about 3 KB.

**20-year outlook, estimated.** About 1.3 s the first time in a world: 0.2 s of preparation, 1.1 s for 60 daily steering fields and 4.5 ms to step 1,000 tracks together. Stepping tracks one at a time in Python takes 150 ms. The fields can be reused for every site in the world. Fewer dates with interpolation would cut the largest part, but that is untested. Storm formation, rain and landfall are not included.

These are Python timings. They do not confirm or rule out 50 ms in the game. The preparation belongs outside the landing click, once per world.

## Problems to settle before later phases

[`diagnose_1e.py`](../../tools/atmosphere/diagnose_1e.py) reads the frozen model against the same ERA5 seasons. The tables are in `.local/atmosphere/1e-diagnosis/`. This follow-up was not registered in advance.

1. **Upper winds in the typhoon region blow the wrong way. Fix before Phase 3.** In the summer NW Pacific (110–160°E, 5–25°N) only 1% of the 250 hPa wind is within 45° of ERA5 and 83% is more than 90° wrong. The model averages 4.9 m/s towards the east and ERA5 4.4 m/s towards the west. Autumn is 24% and 67%. An even blend of 850 and 250 hPa is more than 90° wrong over 63% of the area in summer, so storms steered by it would tend to drift east. The 850 hPa wind alone is usable: 61% within 45° in summer and 80% in autumn. The fault enters at `P3_belts`. The original scored 76% here, but at six times the observed speed. Agreement aloft is better in the autumn North Atlantic (92%) and mixed elsewhere.
2. **Lower winds over midlatitude oceans are too slow. Calibrate in 2B.** At 40–60° the 850 hPa speed is 55–76% of ERA5 in the north and 62–65% in the south, although direction is right. Weather systems carried at that speed would cross too slowly.
3. **Winter trade winds peak too high.** The strongest 5% of surface winds over sea at 5–20°N start at 11.4 m/s in northern winter against 8.2 in ERA5. The mean is 7.1 against 6.1. Watch evaporation and rain in 2C.
4. **Only four dates are fully defined.** Ocean warmth exists for days 5, 20, 35 and 50. Using its annual mean on every date changes the wind on those four by at most 0.11 m/s at the surface, with a median turn of 0.03°. Recommend adopting that rule before 2D.

### Recommendation at Gate A

**Accept the frozen model for Phase 2 with the `parity-beta` miss recorded.** None of these needs a fix before 2A starts. Make item 1 a required short stage before 3A. A change limited to 250 hPa would leave the surface and 850 hPa winds used for rain untouched, so waiting costs little.

| Height | Recommendation |
|---|---|
| Surface | Use. Largest gain in direction. Keep the regional limits visible |
| 850 hPa | Use for moisture and fronts, with speed calibrated outside the tropics. First choice for a steering trial |
| 250 hPa | Use outside the tropics. Do not use for tropical storm steering or tropical high cloud yet |

| Effect | Recommendation |
|---|---|
| Planetary belts (`P3_belts`) | Keep. Largest gain, but also the source of the reserved miss and the tropical upper fault |
| Monsoon (`U2_broad` + 1T-6d timing) | Keep. Restores the reversal and the Bay of Bengal seasons |
| Ocean currents (`O3_soft`) | Keep for sea temperature. Wind changes little and it is half the calculation cost, so first to optimize in Phase 4 |
| High ground and ice | Keep. Antarctic surface agreement 61 to 87%. Reserved worlds have no frozen summits, so summit wind strength is still unconfirmed |
| Equator correction | Keep at the surface. It does nothing aloft |

**Not tested.** Accuracy on fictional worlds, a second independent seed, in-game speed, Windows, real storm tracks and any gameplay. The reserved family has now been used, so it can no longer serve as unseen evidence for a changed model.

Maps for Earth and all reserved worlds are in `.local/atmosphere/1e/maps/`.
