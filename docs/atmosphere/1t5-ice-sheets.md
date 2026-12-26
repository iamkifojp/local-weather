# 1T-5 · Winds on ice sheets

## Protocol registered before scoring · 26 December 2026 · Claude Code

**Owner direction.** Players who settle ice sheets want a challenge, so the wind there should be right. Add a step for Antarctica and Greenland before the final freeze. This adds missing physics. The e5 mountain settings stay as they are.

**Phase gate.** 1T-4 is reviewed by Codex and Claude Code, and the owner accepted its missed criteria. Nothing blocks this step. The final freeze is on hold. Earlier exceptions and policy skips stand. No open PR. `parity-beta*` stays sealed.

**Why.** A whole-Earth comparison after the 1T-4 reviews found that e5 lowers the share of Antarctic surface wind within 45° of ERA5 from 60% to 42%. Greenland was already at 15% and falls to 12%. The 1T-4 scores stopped at 60°S, so neither review saw this. Ice chills the air above it, and the heavy air drains downhill. The model has no such wind.

**Already seen.** An untuned drainage wind on its own reached 94% in Antarctica and 81% in Greenland. Every 1T-4 mountain option lowered Antarctica. Temperatures, heights and slopes of Earth and development ice were inspected to set the ice test. Everything here is therefore development evidence.

### Rule

`ice_1t5.py`, applied after O3 and e5. It uses no coordinates, region names or biomes.

- **Ice.** Weight 1 where the summer temperature at ground level is 0 °C or below, falling to 0 at 5 °C, times the land share.
- **Mountain layer.** Fades out with the ice weight, leaving O3.
- **Drainage.** Add the wind driven by g·(deficit / 270 K)·slope, converted to the model's pressure units with air density 1.25 kg/m³. It uses the same balance and drag as O3. The slope is the 2.5° smoothed ground. No strength is fitted.

| Option | Cold-air deficit | Mountain layer on ice |
|---|---|---|
| `mountain_off` | none (control) | off |
| `steady` | 20 K | off |
| `seasonal` | 0.4 K for each °C below freezing on the date, 0 to 25 K | off |
| `seasonal_with_mountain` | as `seasonal` | on |

### Pass marks

Seasonal 2.5° ERA5 10 m winds, four dates, the fixed 1T surface scale. Greenland is land at 59°N and above from 75°W to 10°W. Antarctica is land south of 60°S. A model wind below 0.3 m/s counts as a direction miss.

1. Similarity above both O3 and e5 in each region, with a block interval above zero in Antarctica.
2. Share within 45° at least equal to both, in each region and every season.
3. Vector RMSE below both, in each region. The calm forecast is reported.
4. Mean speed between half and twice ERA5 in each region.
5. All 14 inherited checks at the current caps.
6. No seasonal mean above 15 m/s on ice in the three development worlds.
7. Open ocean and all land without ice match e5 exactly. The run stops otherwise.

Choose the passing option with the highest similarity averaged over both regions, preferring the earlier in the table within 0.01. If none passes, report to the owner. Score once, with no search afterwards.

**Generated worlds.** Ice there is much lower and flatter (typical height 331–399 m and slope 36–41 m per degree, against 2,459 m and 181 in Antarctica). Report wind on ice above and below 1,000 m. There is no observed wind to compare with, so this describes strength and does not validate it.

**Limits known in advance.** Seasonal averages cannot show blizzards, gusts or how a day feels. Those belong to Phases 2 and 4. Only two real ice sheets exist to test against.

```bash
python3 -B -m tools.atmosphere.run_1t5
```

## Results · 26 December 2026

**`seasonal_with_mountain` passed every mark and is the registered choice.** `seasonal` also passed. Scored once at `cf448e4` into `.local/atmosphere/1t5/`. Nothing was changed after scoring.

| | Within 45° | Similarity | Vector RMSE, m/s | Mean speed, m/s |
|---|---:|---:|---:|---:|
| **Antarctica** · O3 | 60% | 0.584 | 5.15 | 1.38 |
| e5 | 42% | 0.373 | 5.57 | 0.95 |
| `mountain_off` | 60% | 0.584 | 5.16 | 1.38 |
| `steady` | 90% | 0.862 | 3.76 | 6.72 |
| `seasonal` | 86% | 0.873 | 2.88 | 4.56 |
| **`seasonal_with_mountain`** | **87%** | **0.876** | **2.91** | **4.07** |
| Observed (calm forecast RMSE) | | | 5.90 | 5.44 |
| **Greenland** · O3 | 15% | −0.168 | 4.09 | 1.10 |
| e5 | 12% | −0.096 | 3.90 | 0.77 |
| `mountain_off` | 15% | −0.171 | 4.09 | 1.10 |
| `steady` | 74% | 0.768 | 4.06 | 5.30 |
| `seasonal` | 53% | 0.625 | 2.92 | 2.23 |
| **`seasonal_with_mountain`** | **63%** | **0.716** | **2.58** | **2.09** |
| Observed (calm forecast RMSE) | | | 3.70 | 3.12 |

- **Similarity gain over O3.** Antarctica +0.219 to +0.379, Greenland +0.504 to +1.131. Greenland has only 127 cells.
- **It beats a calm forecast on both ice sheets.** No 1T-3 or 1T-4 candidate did that at mountain edges.
- **Why `steady` failed.** It has the best directions but is 1.7 times too strong over Greenland, so its vector error is worse than e5.
- **The mountain layer can stay on.** I expected the opposite when planning this. `mountain_off` restores Antarctica to 60% and no further. Once drainage is present, keeping e5 gives slightly better directions in both regions.
- **Whole planet.** Surface wind within 45° rises from 71% to 73%, and similarity from 0.731 to 0.756. Other land is unchanged at 62%.
- **Inherited checks.** All 14 pass at the current caps, with the same headroom as O3.

### Ice sheets on generated worlds

Seasonal mean wind in m/s, e5 → `seasonal_with_mountain`. This has no observations behind it.

| Development world | All ice, winter | Below 1,000 m, winter | From 1,000 m, winter | Strongest seasonal mean |
|---|---:|---:|---:|---:|
| `11-dev` | 1.1 → 2.7 | 1.1 → 2.2 | 1.1 → 3.4 | 3.2 → 8.4 |
| `earth30` | 1.5 → 3.0 | 1.5 → 2.7 | 1.3 → 3.6 | 3.2 → 8.2 |
| `earth40` | 1.3 → 2.9 | 1.3 → 2.5 | 1.2 → 3.4 | 2.9 → 8.1 |

Winter wind on generated ice roughly doubles, and high or steep ice becomes the windiest. Flat, low ice gains least.

### Limits

- Wind is still a quarter too weak over Antarctica and a third too weak over Greenland. Greenland's summer is the weakest season.
- The ice test also finds 55–77 frozen summit cells outside 60° latitude on each development world. They gain drainage wind too. Earth has five such cells with any ice weight, so this is almost untested.
- Two real ice sheets were both seen before registration. This is development evidence.
- These are seasonal averages. They set how windy an ice sheet is in general and do not produce blizzards. Phases 2 and 4 must supply those, using this wind as the base.

### Recommendation

Add `seasonal_with_mountain` to the tentative freeze. The candidate becomes `P3_belts + U2_broad + O3_soft + p3d_1000_2500_e5 + seasonal_with_mountain`. Have another tool review this stage before the final freeze, because I wrote, ran and judged it. Keep 1E blocked and `parity-beta*` sealed until then.

### Owner decision · 26 December 2026

The owner approved adding `seasonal_with_mountain` to the **tentative freeze**, now `P3_belts + U2_broad + O3_soft + p3d_1000_2500_e5 + seasonal_with_mountain`. The ice rule is `ice_1t5.OPTIONS[3]`, scored at `cf448e4`. After the Codex review, the owner approved the [final freeze and handoff to 1E](../../IMPLEMENTATION_PLAN.md#final-1e-freeze). The plan records the Greenland region and frozen summit limitations.
