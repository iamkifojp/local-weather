# Assumptions review before Phase 2

27 December 2026 · Claude Code. Checks behind the [revised roadmap](../../IMPLEMENTATION_PLAN.md#atmosphere-roadmap). Nothing was tuned or selected. All use the base wind, `SC+M2+I` followed by [`FZ`](1u-upper-wind.md).

```bash
python3 -B -m tools.atmosphere.review_assumptions
```

Outputs go to `.local/atmosphere/assumptions/`.

## How far has the wind model come?

Share of the world within 45° of ERA5, with the share more than 90° wrong after the slash. All four dates.

| Model | Surface | Surface, land | 850 hPa | 250 hPa |
|---|---:|---:|---:|---:|
| Planetsmith's fixed belts | 67 / 18 | 52 / 27 | 71 / 20 | 49 / 48 |
| `M0` original | 63 / 14 | 52 / 18 | 67 / 13 | 67 / 23 |
| `M5` | 64 / 13 | 57 / 16 | 67 / 12 | 67 / 22 |
| `P3` | 69 / 12 | 55 / 15 | 70 / 11 | 82 / 8 |
| `U2` | 71 / 11 | 59 / 13 | 71 / 10 | 83 / 8 |
| `O3` | 72 / 11 | 59 / 13 | 71 / 10 | 83 / 8 |
| `Final` | 73 / 10 | 66 / 10 | 71 / 10 | 83 / 8 |
| `SC+M2+I` | 76 / 8 | 68 / 8 | 71 / 10 | 83 / 8 |
| **`FZ`** | **76 / 8** | **68 / 8** | **71 / 10** | **87 / 6** |
| ERA5 averaged along each latitude | 74 / 9 | 56 / 15 | 76 / 11 | 87 / 6 |
| ERA5 averaged over the year | 92 / 4 | 92 / 3 | 91 / 4 | 92 / 4 |

`FZ` is about as good overall as knowing Earth's belts perfectly, and clearly better over land at the surface. 850 hPa points the right way no more often than Planetsmith's belts, although it is badly wrong half as often. The last row shows that most of the remaining gap is regional pattern. **Stop tuning here.** Gains have become small, and players will notice moving weather more.

## Does the wind need accurate temperatures?

Mostly no. Share within 45° of ERA5 over the world, all four dates:

| Temperature given to the model on Earth | Surface | 850 hPa | 250 hPa | 250 hPa speed against ERA5 |
|---|---:|---:|---:|---:|
| Usual test input | 76% | 72% | 87% | 0.95 |
| Observed sea temperature | 76% | 71% | 84% | 1.10 |
| Observed temperature everywhere | 76% | 71% | 84% | 1.09 |
| Planetsmith's latitude pattern | 77% | 72% | 84% | **1.36** |

Surface agreement over land falls from 68% to 63–64% with observed temperatures. The missing [west Pacific warm pool](1u2-steering.md#claude-review) hardly affects the wind, and more ocean tuning would bring little. Upper winds are too strong with Planetsmith's steeper pattern.

## Does the wind agree with Planetsmith's rain?

Often not. Planetsmith places rain shadows and wet coasts with its own fixed belts. Compared with our yearly average surface wind over land:

| World | Within 45° | Over 90° apart |
|---|---:|---:|
| `11-dev` | 40% | 22% |
| `11-dev-earth30` | 52% | 16% |
| `11-dev-earth40` | 48% | 19% |

These are yearly averages, so places where the wind reverses with the season raise the second column. The world's rainfall therefore stays the yearly total, and the weather model decides timing.

## What if a world supplies only the basics?

The same three worlds were run again without Planetsmith's extra fields. Straight wind belts replaced the bent storm track. RimWorld's seasonal curve replaced the seasonal temperatures. Share of moving air that turns by more than 45° over land:

| Left out | Surface | 850 hPa | 250 hPa |
|---|---:|---:|---:|
| Seasonal temperatures | 3% | 0% | 0% |
| Bent storm track | 16–26% | 15–17% | 0% |
| All optional fields | 20–28% | 16–18% | 0% |

The last row also removes distance inland and dryness, which the wind never reads. The replacement seasonal temperatures differ from the supplied ones by about 3 °C on average and 7 °C at most, so the small effect is real.

With everything optional left out, typical wind speeds over land are 4–10% lower at the surface and 850 hPa. The model runs on basic data, and the storm track is the only extra field that matters much for wind. A replacement could bend the belts using the world seed and land, as the [standalone proposal](../STANDALONE_PROPOSAL.md) suggests.

**Limits.** The seasonal curve was entered from memory (3 °C at the equator, 4 °C a tenth of the way to the pole, 28 °C at the pole) and must be checked against the game in T1. Yearly temperature is the midpoint of the exported winter and summer values. These are still Planetsmith worlds with fields removed. No world from vanilla or Worldbuilder generation has been tested, and rain, storms and temperature swings were not checked with basic data.

<a id="phase-2-recommendations"></a>
## Recommendations for the Phase 2 plan

These are Claude Code's suggestions for Codex, who writes the plan. The [roadmap](../../IMPLEMENTATION_PLAN.md#atmosphere-roadmap) holds the owner's decisions.

1. **Settle the time scale first.** A RimWorld year has 60 days, so a real year of passing lows cannot fit at its natural pace. Set passage length and spacing in game days, by what a player can follow. Ask the owner to choose from two or three sample timelines.
2. **Keep systems stateless.** Seed, date and position must give the same high, low or front in any query order, after a reload and across the year end. The 1.1 typhoon schedule already works this way.
3. **Choose what moves the systems.** The base wind is slow at 850 hPa over midlatitude oceans and too strong at 250 hPa on Planetsmith worlds. Compare a capped or blended steering speed against both. Do not reopen the base wind for this.
4. **Name the evidence before scoring.** The saved ERA5 reference holds seasonal averages, which cannot show how often fronts pass. Use a published range, or ask the owner before downloading daily data.
5. **Fix the sites early.** Pick one coast, one inland and one mountain-edge colony per development world before any results are seen. Use them in every stage.
6. **Give 2B two separate checks.** One for the yearly rain total and one for its timing. A scaling step that repairs the total can hide bad timing.
7. **Set few marks and a stopping rule.** Write pass marks before running, allow one correction round per stage, then bring a miss to the owner. Phase 1 took many rounds for small gains.
8. **Show the owner something at each stage.** A ten-day strip of wind, pressure, cloud and rain for the three sites is easier to judge than scores.
