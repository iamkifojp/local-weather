# 3A-2 · Trade winds in the typhoon band

## Brief for Antigravity · 28 December 2026

**Question from the owner.** How should we bring the trade winds over the southwest Pacific, 155–180°E, back into a realistic range? The owner expects that a sound fix for one region will improve others. Please test that expectation against the saved data as well.

Read-only review. Return findings here under a new heading and stop for the owner. Codex runs the [approved round](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-trades) only after that.

### What is known

- [Equator crossings and their link to the southwest Pacific](3a-limited.md#claude-review). Low-level trades there are too strong by 3–4 m/s westward at 5–16°, and by 3.8 m/s toward the equator at 5–9°. Beside Australia, 110–<155°E, they are nearly right.
- [Earlier southwest Pacific review](3a-pacific-review.md#claude-review). East of about 160–170°E our wind barely changes with longitude, while ERA5 does. Supplying only ERA5's east–west pattern fixed that sector but harmed Australia and NW Pacific typhoons, so some present agreement comes from cancelling errors.
- The Earth input has no west Pacific warm pool. Part of the miss may belong to the test input, not the wind model.
- At 16–22°S the upper wind is the larger error. Keep it separate from the trades.

### Please check

1. **Is the excess real?** Reproduce the table from `.local/atmosphere/3a/pairs.csv` (`model850_*`, `era850_*`) by basin, latitude and local season, even and odd years separately. The 5–9° samples are small in the south, 58 and 43 pairs. Compare with an ocean-area mean, since storms sample only part of the region.
2. **What kind of error is it?** Separate wrong strength, wrong direction, and trades that reach too far in latitude or longitude. Each needs a different correction.
3. **What causes it?** Consider the missing warm pool, the pressure gradient, and the friction or damping used near the equator, in [model.py](../../tools/atmosphere/model.py). Say what the saved data can and cannot settle.
4. **How should it be corrected?** Compare simple forms by arithmetic on the saved pairs, for example a strength factor by latitude, a north–south factor only, or one tied to sea warmth or distance from land. Size on even years, check on odd.
5. **Does fixing this region help the rest?** Show every basin before and after, with the SW Pacific split at 155°E. Name any that get worse, especially Australia, SW Indian and NW Pacific typhoons at ≥64 kt.

### Limits

- The correction acts inside the typhoon band only. The frozen winds stay unchanged. If the cause lies in them, say so as a separate proposal.
- It must work on generated worlds, which have other continents and no ERA5. Use quantities every world has, never a longitude box or a Pacific constant.
- Keep the 1× wobble, drift, inertia and upper-wind weights as they are. No track runs, game or regression checks.
- Recommend one form and value for Codex to register, or explain why none is ready.
