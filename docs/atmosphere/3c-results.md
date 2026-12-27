# 3C · Twenty years of storm tracks

**28 December 2026 · Neither variant qualifies.** Both passed the pooled movement checks on all three generated worlds. On Earth, both crossed the equator on the same eight active tracks. Neither can be frozen for 3D under the [registered rules](3c-comparison.md). The release curve remains a comparison only.

**Owner follow-up.** [Four correction rounds](../../IMPLEMENTATION_PLAN.md#atmosphere-3c-1) approved. The [review](3c-review.md) records timing limitations and explains why formation and survival come first.

**Original recommendation.** Keep the two variants paired for diagnosis. First trace the shared equatorward steering on the eight cases below. Separately investigate why so few storms reach temperate coasts. The wake changes intensity and survival, but switching it off leaves all eight crossings. No retuning or new run has been made.

## What a player would see

The [blind verdict](3c/blind.md) was recorded before opening the [key](3c/manifest.json) or results. B (1.1) repeated a distinctive poleward hook. A (none) and C (both) showed a wider fan from the same birthplace, but often followed narrow corridors on Earth. They were hard to distinguish from each other. See [opening years](3c/blind.png), [shared sources](3c/sources.png), [basins including Australia in DJF](3c/basins.png) and [all tracks](3c/all.png).

The improvement in variety comes with a loss of geographic reach. With both trails, only 1.8% of 11-dev storms made a landfall at or beyond 30° absolute latitude, and none did on the other two worlds. The release reached those latitudes on 29–33% of storms. A colony on a temperate coast would see a very different game.

## Generated worlds · years 0–19

| World | Births 1.1 / none / both | Annual range, both | Mean life in hours 1.1 / none / both | Day-five separation none / both | Turn share none / both |
|---|---:|---:|---:|---:|---:|
| 11-dev | 892 / 724 / 710 | 27–45 | 107 / 94 / 94 | 4.65° / 4.80° | 53% / 53% |
| 11-dev-earth30 | 954 / 751 / 746 | 26–44 | 136 / 106 / 106 | 4.63° / 4.67° | 58% / 58% |
| 11-dev-earth40 | 944 / 758 / 752 | 29–49 | 128 / 99 / 99 | 4.75° / 4.79° | 61% / 61% |

- [Movement](3c/gates.csv) includes prior survivors. No generated crossings, invalid steps, jumps, oscillations or all-land gains. Maximum active speed 12.37 m/s. Pooled turn spreads 8.91–10.70°. The [hemisphere splits](3c/hemispheres.csv) are descriptive. These worlds share a seed.
- **No individual birthplace reached 20 five-day storms.** [Source rows](3c/sources.csv) are underpowered. At 11-dev source 239210, 17 of 18 turned with both trails. At 372748, none of 16 did. A pooled pass cannot establish local variety. For [natural pairs](3c/natural.csv) born under two seasonal days apart, both separated by 4.14–5.06° versus 2.98–3.45° for 1.1.
- [Consecutive arrivals within 30°](3c/arrivals.csv) fell from 87–90% to 81–87% with both. The 10° coastal cells are an approximation. [Annual counts](3c/years.csv) separate births from impacts. [Development and later periods](3c/periods.csv) include lifetime, speed changes, stalls and duration, decay latitude, repeat landfalls, broadening and westward share at 48 h. No closed loops met the 10% displacement criterion. A 24 h stall occurred on 47–55% with both, similar to 46–57% for 1.1.
- [Matched comparisons](3c/effects.csv) show 2C shortened the original UV lifetime by 10–15 hours on average. At the last common sample up to day five, coupled paths differed by 1.14–1.33° on average. Fixed-path trails removed 38 births and cut peak wind among survivors by 0.25–0.35 m/s. After steering and spacing feedback, net births fell by 25. Coupled lifetime changes also include the new decay and meeting rules.
- [Regional rows](3c/regional.csv) retain zeros. Generated labels give hemisphere and 60° longitude sector east from 0°. Coast cells and source IDs provide the local comparison without imposing Earth geography.

## Earth · 1990–2019

All three arms used the same 2,921 observed starts. The seven scoring boxes contain 2,000 storms, with 64 equatorial controls and 857 other starts reported separately. The table gives **signed landfall-share error in percentage points**, model minus observed. Bold entries exceed the release's absolute error by more than five points.

| Birth basin | n | Observed | 1.1 | none | both |
|---|---:|---:|---:|---:|---:|
| NW Pacific | 730 | 65.5% | −1.2 | **−26.6** | **−29.0** |
| NE Pacific | 474 | 14.6% | +68.4 | −4.9 | −5.7 |
| N Atlantic | 186 | 32.8% | +15.6 | −9.7 | −10.2 |
| N Indian | 141 | 69.5% | +7.8 | **−37.6** | **−38.3** |
| SW Indian | 185 | 20.5% | −2.7 | **+41.1** | **+41.1** |
| Australia | 175 | 60.6% | +9.1 | −9.7 | −9.1 |
| SW Pacific | 109 | 27.5% | +19.3 | **+45.0** | **+43.1** |

[Equal-basin mean absolute errors](3c/rank.csv) were 17.73, 24.92 and 25.23 points respectively. Paired 95% year-bootstrap intervals for excess error versus 1.1 were +2.63 to +11.02 for none and +2.63 to +11.51 for both. On even years used for weight selection the scores were 16.30 / 25.84 / 25.77. On odd years they were 19.02 / 24.15 / 24.83, with both paired intervals including zero. The equatorial control also worsened by over five points.

[Misses](3c/basins.csv) divide into 249 endings before observed landfall and 229 other misses for both, compared with 216 and 243 for none in the seven boxes. Early ending is a timing proxy. The remaining misses include steering, coast resolution and sampling errors. The Earth grid lacks the western Pacific warm pool. Six-hour observations and grid land fractions can miss short crossings. The forced 1.1 reference uses Earth seasonal water, straight belts and deterministic draws in the release constructor. It does not simulate Earth formation.

[Median heading errors](3c/heading.csv) below 15° improved from 42.4° to 23.1° and 22.9°. At 15–30° the figures were 44.1°, 34.9° and 35.1°. At ≥30° they were 42.9°, 45.5° and 46.3°. Each comparison uses shared six-hour steps, so shorter tracks change the sample.

## Track inspection and structure

- [Flags](3c/flags.csv) count 42 unrestricted crossings per arm through hour 336. The [eight active crossings](3c/crossings.csv) are a subset. All began north of the equator, seven below 3°N. None of their observed tracks crossed. Two with both trails and one with none first cross on the final weak sample. [Case maps](3c/crossings.png) show 2014275N06166 starting at 5.9°N and bending south after travelling west, crossing at hour 216 while still at 13.0 m/s. A near-equator start alone does not explain this case.
- [Worst shared endpoints](3c/worst.png) show the northern 2014210N10323 missing the observed turn east and continuing toward Central America, 61.2° astray. Southern 2019359S08175 went west where observations went east, 56.9° astray. The release's largest errors were premature poleward hooks on 2003226N07156 and 2000032S11116. [Turn maps](3c/turns.png) show the two hemispheres against seasonal pressure at the turn. They illustrate the broad ridge, without resolving the actual synoptic high on the observed date.
- [Stage medians](3c/structure.csv) cover wind, pressure deficit, eye, maximum-wind, gale, destructive, outer and rain radii. With both, 74–78% of generated storms broadened during at least one weakening step. [Matched examples](3c/pairs.csv) include 11-dev sector N1 at 39.2 and 38.8 m/s with outer radii 4.29° and 5.24°. See [11-dev](3c/11-dev-size.png), [earth30](3c/11-dev-earth30-size.png), [earth40](3c/11-dev-earth40-size.png) and [Earth](3c/Earth-size.png). Peaks need not coincide.
- Earth strength is weak. NW Pacific median peak with both was 18.1 m/s versus 36.0 m/s observed. [Coverage](3c/coverage.csv) includes 77,663 wind and 55,416 pressure values across 88,289 fixes. Only 208,628 of 1,059,468 quadrant radius slots were populated. Missing data were not filled. USA_WIND uses one-minute knots converted to m/s. The model has no equivalent averaging period and 1.1 strength has no wind calibration.

## Reproduction and limits

Use the [registered commands](3c-comparison.md#execution-registration) in a fresh output directory. After the blind note and scoring, run `python3 -B -m tools.atmosphere.report_3c`, `python3 -B -m tools.atmosphere.cases_3c` and `python3 -B -m tools.atmosphere.audit_3c` with the same PYTHONPATH. The local map key protects the original review from accidental replacement. [Timings and key](3c/manifest.json) accompany [input hashes](3c/inputs.json).

The .NET 10 reference built cleanly and matched 3A rolls and positions in the overlap, including a cold reverse-year rebuild. The wind seam and ten reverse-order candidate samples per world passed. [Saved development-window checks](3c/overlap.csv) exactly reproduced the corrected 3B-2 counts, peak speed, turn fraction and spread. This last comparison ran after the map review. The forced Earth start check passed for all arms. The westward-share diagnostic was corrected for longitude sign using saved rows. No trajectories were rerun. No game, save, mod API or runtime tests were involved.
