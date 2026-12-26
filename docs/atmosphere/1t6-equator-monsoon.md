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

All rows use the daily-free `1b_seasonal` inputs adopted in 1P. 1M was judged on the earlier inputs.

1. **Spring and autumn were never fixed.** Later stages did not reverse them. 1M required summer direction and a summer-to-winter turn. Its other checks only stopped regions that agreed in 1C from getting worse, so a region wrong from the start raised no flag. 1R-5b is what fixed summer.
2. **Monsoon timing is a pressure fault.** Observed pressure in the unchanged wind equation gives 75–87% in spring and autumn. The [1R-5b trough](../../tools/atmosphere/regional_1r5b.py) scales with the square of the summer phase and is zero for the other half of the year. The Bay of Bengal therefore turns southwesterly in June and back by October. In ERA5 it turns by April and is still weakly southwesterly in October. The winter northeasterlies also stay too strong in March, April and October.
3. **The equator has two faults.** Observed pressure raises direction from 41% to 66%, so the seasonal pressure pattern pushes too hard across the equator. The remaining wind is far too weak, 0.6 against 4.1 m/s in the Pacific in spring. The equation is missing an easterly push of about 2 m/s within 10° of the equator. It has no term for trade winds carrying their momentum toward the equator. Coriolis turning vanishes there, so pressure alone cannot supply it.

**Probe.** Sharing wind between neighbouring latitudes near the equator, at a width of 8°, raises the equatorial sea from 41% to 60% and the Pacific from 21% to 60%. December–February reaches only 40%, which points to the pressure half of the fault. This was seen before any registration and is not a candidate.

## Proposed fix, to register before scoring

Two general rules with no region names and no Earth coordinates. Score each alone, then together.

- **Momentum carry-over near the equator.** Add the missing exchange at all three heights. Test a smaller seasonal swing of the equatorial low over open ocean beside it.
- **Longer monsoon season.** Follow the land heating so the trough builds in spring and fades through autumn.

Keep summer and winter South Asia, the trades, the ice sheets and all 14 inherited checks. Add spring, autumn and equatorial marks at all three heights. Rank the whole planet by region and season before any freeze, so a region that is wrong from the start is reported.

## Reproduce

`python3 -m tools.atmosphere.diagnose_1t6` from the repository root, with the [1P](1p-core-physics.md) inputs and [1T](1t-terrain.md) results. Output is saved in `.local/atmosphere/1t6/diagnosis.txt`. [ERA5 credits](1c-earth-comparison.md#credits).
