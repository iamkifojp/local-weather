# 3C review · 28 December 2026

**Decision stands.** Neither variant qualifies for 3D. Codex reviewed `411440b..3bf06fb` against the [registration](3c-comparison.md), [results](3c-results.md), committed tables and saved tracks. This is a self-review. Antigravity takes the independent review at [3C-1 entry](../../IMPLEMENTATION_PLAN.md#atmosphere-3c-1).

All 20 [pinned inputs](3c/inputs.json) matched. The three [overlap rows](3c/overlap.csv) report zero differences. Direct inspection of saved latitudes confirms the same eight active Earth crossings per variant. Two with both trails and one with none first crossed on the terminal sample. Excluding those still leaves six and seven crossings respectively. The 42 unrestricted crossings per arm include the eight. No change to the registered verdict or thresholds.

## Why the maps look sparse

| Generated world | Births 1.1 / none / both | Distinct birth coordinates 1.1 / none / both | Reached 120 h 1.1 / none / both |
|---|---:|---:|---:|
| 11-dev | 892 / 724 / 710 | 78 / 55 / 55 | 361 / 202 / 201 |
| 11-dev-earth30 | 954 / 751 / 746 | 132 / 96 / 97 | 655 / 255 / 251 |
| 11-dev-earth40 | 944 / 758 / 752 | 122 / 88 / 89 | 578 / 222 / 223 |

Counted tracks born in years 0–19. Duration uses last saved tick minus first, including a terminal sample. Across these worlds 1.1 has 2,790 births, none 2,233 and both 2,208. Of the 582 fewer births with both, 557 are already missing with trails off. This contrast includes spacing and lifetime feedback. It cannot isolate the effect of water alone.

[The 1.1 adapter](../../tools/atmosphere/reference_3a/Program.cs#L83) selects one open tile per eligible 10° × 6° belt cell. [3C](../../tools/atmosphere/run_3c.py#L109) inherits the successful release rolls, then [filters by 2C water](../../tools/atmosphere/run_3b.py#L81). A wake can suppress a birth but cannot move it. A different seed still selects from those fixed coordinates. The [shared-source map](3c/sources.png) deliberately holds one birthplace fixed. The table above measures the separate, real concentration across the full run.

All 2,921 Earth starts were supplied to every arm. Earth does not measure generation frequency. With both, 1,268 storms never exceeded the initial 14 m/s. Distinguish failure to intensify from rapid weakening after peak. Do not interpret the full observed record after the first tropical fix as time spent at typhoon strength.

## Crossing severity

The owner questioned the gameplay significance. Both variants crossed on 8 of 2,921 Earth starts (0.27%) and zero generated tracks. From the first six-hour fix across the equator to the terminal weak sample, the sorted durations were 0, 0, 12, 12, 18, 24, 30 and 54 hours with both trails and 0, 12, 12, 12, 18, 24, 30 and 54 hours with none. The exact crossing occurs between fixes. All eight ended weak. The maximum sampled wind after crossing was 13.05 m/s with both and 13.16 m/s with none. The longest case, `2014275N06166`, reached about 2.93°S.

These are a low gameplay priority in the current model. Longer lifetimes may expose stronger crossings. Review again after 3C-2 before changing steering or accepting an exception.

## Open findings for the correction rounds

1. **Earth wake timing · high · 3C-2 and 3C-4.** [Observed dates](../../tools/atmosphere/run_3c.py#L67) compress a calendar year into 60 days, then add actual elapsed hours within each track. The [wake ledger](../../tools/atmosphere/run_3c.py#L140) therefore sees roughly six days between storms that formed 36 days apart. The 24-day window can include storms far older than 24 real days. Keep a real elapsed clock for deposits and queries, with a separate seasonal coordinate. Treat the Earth difference between both and none as provisional. This cannot explain the no-trail crossings.
2. **Impact year and coastline · 3C-4.** [Annual impacts](../../tools/atmosphere/score_3c.py#L143) use Earth formation year. Adding actual elapsed time to each observed start moves 4 release landfalls and 22 per new arm across year boundaries. Keep the paired ranking by formation year. Separately, 29 offshore starts fall in majority-land model cells in each arm. Report these cases and pre-register treatment of first transitions and missing coast data. Preserve the common start set.
3. **Partial meeting steps · 3C-1 onward.** [Movement audit](../../tools/atmosphere/run_3b.py#L168) infers five days from row count. On earth30, storm `6920052310822507544` ended at 116.9564 hours on row 21 in both arms. Use actual elapsed ticks for eligibility and require a true day-five sample for separation. Preserve the original [gate table](3c/gates.csv) as historical evidence.
4. **Local variety and replay evidence · 3C-1 and 3C-4.** No tile had 20 five-day storms. Variable birthplaces make per-tile cohorts smaller still. Retain the tile breakdown and pre-register stable region cohorts. [Cold checks](../../tools/atmosphere/run_3c.py#L259) compare ten no-trail tracks per world. [Reverse reads](../../tools/atmosphere/audit_3c.py#L21) use saved rows. Neither establishes a cold, order-independent rebuild of the settled wake history. Verify that separately before relying on it.

Review used saved data and source only. No scoring rerun, physics change, fallback or exception approval. The [four correction rounds](../../IMPLEMENTATION_PLAN.md#atmosphere-3c-1) carry these items forward.
