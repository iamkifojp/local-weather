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
