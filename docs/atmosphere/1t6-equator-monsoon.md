# 1T-6 · Equator and monsoon timing

26 December 2026 · Claude Code. The owner put 1E on hold after a whole-planet ranking found two large errors in the frozen candidate. **Diagnosis only. No model change has been made.**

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

## Reproduce

`python3 -m tools.atmosphere.diagnose_1t6` from the repository root, with the [1P](1p-core-physics.md) inputs and [1T](1t-terrain.md) results. Output is saved in `.local/atmosphere/1t6/diagnosis.txt`. [ERA5 credits](1c-earth-comparison.md#credits).
