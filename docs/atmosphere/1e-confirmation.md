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
