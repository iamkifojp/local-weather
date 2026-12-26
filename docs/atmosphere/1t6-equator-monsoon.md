# 1T-6 · Equator and monsoon timing

26 December 2026 · Claude Code. The owner put 1E on hold after a whole-planet ranking found two large errors in the frozen candidate. The owner approved the fix on 26 December 2026. Antigravity implements it and Codex may review it. **No model change has been made yet.**

## Findings

Share of area with surface wind within 45° of ERA5. Spring is March–May and autumn is September–November.

| | Bay of Bengal, spring / summer / autumn / winter | Arabian Sea, same order | Equatorial sea, 8°S–8°N |
|---|---|---|---:|
| 1A original | 0 / 0 / 0 / 83% | 14 / 0 / 0 / 97% | 32% |
| 1M `M5_heat` | 6 / 5 / 0 / 83% | 32 / 11 / 0 / 95% | 32% |
| 1P `P3_belts` | 0 / 10 / 0 / 85% | 8 / 13 / 0 / 94% | 39% |
| 1R-5b `U2_broad` | 0 / 100 / 0 / 85% | 8 / 82 / 0 / 94% | 40% |
| Final candidate | 0 / 100 / 0 / 85% | 8 / 81 / 0 / 94% | 41% |
| Observed pressure, same wind equation | 82 / 93 / 86 / 90% | 87 / 95 / 75 / 97% | 66% |

All rows use the daily-free `1b_seasonal` inputs adopted in 1P. 1M was judged on the earlier inputs. The `M5_heat` row reproduces the frozen 1M winds.

1. **Spring and autumn were never fixed over these seas.** Both have been mostly wrong since 1A. 1M required summer direction and a summer-to-winter turn. Its other checks only stopped regions that agreed in 1C from getting worse, so a region wrong from the start raised no flag.
2. **Rebuilding from 1A in 1P lost some of 1M's gains.** The final model does not descend from `M5_heat`. India's land in spring fell from 56% to 13% and the Arabian Sea in spring from 32% to 8%. The 1M summer turn was also fragile. It covered 40% of the Arabian Sea and 32% of the Bay of Bengal by area on 1M's own inputs, and 11% and 5% after the inputs were corrected. 1R-5b is what fixed summer.
3. **Monsoon timing is a pressure fault.** Observed pressure in the unchanged wind equation gives 75–87% in spring and autumn. The [1R-5b trough](../../tools/atmosphere/regional_1r5b.py) scales with the square of the summer phase and is zero for the other half of the year. The Bay of Bengal therefore turns southwesterly in June and back by October. In ERA5 it turns by April and is still weakly southwesterly in October. The winter northeasterlies also stay too strong in March, April and October.
4. **The equator has at least two faults, probably three.**
   - **Pressure.** Observed pressure raises direction from 41% to 66%, so the seasonal pressure pattern pushes too hard across the equator.
   - **Friction.** Removing the extra equatorial drag, recalibrated in 1P, raises that to 76% overall and 80% in the Pacific.
   - **A missing westward push.** Even then the Pacific wind in spring is 1.1 m/s against 4.1. About 2 m/s remains unexplained within 10° of the equator. The likely cause is trade winds carrying their momentum toward the equator, which the equation omits. This is a hypothesis.

These faults partly cancel. The current cross-equator flow has about the right strength only because strong pressure meets strong friction, so correcting one alone could look worse.

**Probe.** Sharing the final wind between neighbouring latitudes near the equator, at widths of 4, 6, 8 and 10°, gives 51, 56, 60 and 62% over the equatorial sea. December–February stays at 39–41%. These were seen before any registration and none is a candidate.

**Not diagnosed.** Causes at 850 and 250 hPa, where equatorial winds are also poor (31% and 27%), and the smaller weak regions such as the Mediterranean and Central Asia.

## Proposed fix, to register before scoring

General rules only, with no region names or Earth coordinates.

- **Equator.** Treat pressure, friction and momentum carry-over as one coupled correction. Report each part alone for information and judge the combination.
- **Monsoon season.** Follow the land heating so the trough builds in spring and fades through autumn.

Keep summer and winter South Asia, the trades, the ice sheets and all 14 inherited checks. Add spring, autumn and equatorial marks. Rank the whole planet by region and season before any freeze, so a region that is wrong from the start is reported. With observed pressure this wind equation reaches 66–76% near the equator, so about 60–75% is a realistic aim there.

## Protocol for Antigravity

1. **Register.** Put the equations and every constant in a new `equator_1t6.py` and add them here. Commit before scoring. Register at most three equator strengths, three monsoon season shapes and one rule for combining them. Leave earlier model files unchanged.
2. **Baseline.** Use the [frozen configuration](../../IMPLEMENTATION_PLAN.md#final-1e-freeze). State where each correction enters, because surface wind also drives the O3 ocean currents, e5 and the ice rule.
3. **Check structure without scores.** Winds are finite, seams are clean, and the equator correction fades out by 20° latitude. Hemispheres mirror each other when geography and season are swapped.
4. **Score once.** Score the equator correction, the monsoon season and the combination. No changes afterwards. The probe widths above were already seen, so disclose any that are reused.

**Marks for the combination.** Surface wind on `1b_seasonal`, share of area within 45° of ERA5, using the regions in `diagnose_1t6.py` and the scoring in `run_1t5.py`.

| Region | Now | Required |
|---|---|---:|
| Equatorial sea, all seasons | 41% | ≥ 60% |
| Equatorial sea, each season | 34 / 55 / 38 / 36% | none lower, and December–February ≥ 45% |
| Equatorial Pacific, all seasons | 21% | ≥ 50% |
| Bay of Bengal, spring and autumn | 0 / 0% | ≥ 50% each |
| Arabian Sea, spring and autumn | 8 / 0% | ≥ 50% each |
| India land, spring | 13% | ≥ 50% |
| Both seas, summer and winter | 81–100% | no more than 5 points lower |
| Trades sea, 10–25° | 89% | ≥ 86% |
| Antarctica and the Greenland region | 87 / 63% | no more than 2 points lower |
| World | 73% | no lower |

- All 14 inherited checks pass at the current caps. The false jet has 0.16 m/s of room and one development-world belt has 0.86°.
- Equatorial sea at 850 and 250 hPa falls no more than 2 points from 31% and 27%. Report any gain.
- Report mean speed beside each direction score, month-by-month wind over both seas, and a ranking of the whole planet by region and season. Run the three development worlds and show where monsoons and equatorial winds change.

**Exit.** Record passes and misses, commit, and stop for the owner. If no combination passes, report the closest one and do not search further. Do not freeze anything. Keep 1E blocked and `parity-beta*` sealed. No downloads, runtime changes or game launches.

## Reproduce

`python3 -m tools.atmosphere.diagnose_1t6` from the repository root, with the [1P](1p-core-physics.md) inputs and [1T](1t-terrain.md) results. Output is saved in `.local/atmosphere/1t6/diagnosis.txt`. [ERA5 credits](1c-earth-comparison.md#credits).
