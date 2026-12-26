# Assumptions review before Phase 2

27 December 2026 · Claude Code. Checks behind the [revised roadmap](../../IMPLEMENTATION_PLAN.md#atmosphere-roadmap). Nothing was tuned or selected. All use the base wind, `SC+M2+I` followed by [`FZ`](1u-upper-wind.md).

```bash
python3 -B -m tools.atmosphere.review_assumptions
```

Outputs go to `.local/atmosphere/assumptions/`.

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
