# 1U · Upper wind fix

## Rules fixed before scoring · 27 December 2026 · Claude Code

**Question.** Can the 250 hPa wind be corrected on generated worlds without touching the accepted surface and 850 hPa winds? The owner accepted the `parity-beta` miss at Gate A and asked for this fix before Phase 2.

### Cause

[1E](1e-confirmation.md#1-the-upper-jet-is-in-the-tropics-on-every-generated-world) found the jet at 14° latitude on every generated world. Splitting the 250 hPa wind of `P3_belts` into its parts explains it:

| Eastward wind at 15° / 30° in the winter hemisphere, southern winter | Earth | `11-dev` |
|---|---:|---:|
| Annual temperature slope | 15.5 / 15.7 m/s | 35.3 / 27.4 m/s |
| Seasonal temperature change | 7.6 / 3.2 m/s | 11.0 / 6.0 m/s |
| Planetary belts | −2.3 / 2.5 m/s | −2.2 / 0.6 m/s |

- Annual temperature falls 13 °C between 5° and 30°N on `11-dev`, against 4 °C on Earth. The model copies that surface slope straight up to 250 hPa.
- The wind equation responds twice as strongly at 10–14° as at 30°.
- Real tropical air aloft stays nearly even in temperature, and a planet spinning like Earth limits the average eastward wind to about 28 m/s at 14°. The model exceeds that.

Earth has the same fault in a milder form. The frozen southern winter wind is flat at about 21 m/s from 15° to 45°, where ERA5 rises from 12 to 37 m/s between 15° and 30°.

### Candidates

[`upper_1u.py`](../../tools/atmosphere/upper_1u.py) runs after the frozen model and replaces only the 250 hPa wind. The 250 hPa *pressure* stays as frozen, because surface wind over high ground reads it. Each candidate adds to the one before.

| Name | Change |
|---|---|
| `frozen` | Control |
| `F` | Reduce the upper pressure slope towards the equator, in proportion to sin(latitude), with the full slope from 30° |
| `FZ` | `F` plus 12% of the wind that air would carry if it left the warmest latitude and kept its spin. Stronger towards the winter side, fading out between 30° and 50° |
| `FL` | `FZ`, with the warmest latitude found separately at each longitude |

The 12% share was estimated from ERA5's average winds before this registration, so Earth is not independent evidence for it. No other value will be tried. Raising the belt share aloft is excluded: it contributes little to the fault, and 1P reduced it to stop upper trades blowing the wrong way. The common speed scale (23.19 m/s) is not refitted.

### Pass marks

On Earth and all three development worlds:

1. Surface wind, 850 hPa wind and all pressures exactly equal to the frozen model. The run stops otherwise.
2. No non-finite values, seam flags or wrap differences.
3. Strongest winter average wind between 22° and 42° latitude.
4. Average winter wind at 15° no more than 0.6 of that at 30°. ERA5 has 0.33 and 0.39.
5. Average eastward wind between 10° and 30° within the spin limit on all four dates.

On Earth only, at 250 hPa:

6. World direction agreement (within 45° of ERA5) no lower than frozen, 82.8%.
7. 30–60° agreement no more than 1 point lower. Tropical agreement higher.
8. Vector error averaged over four dates lower than frozen.
9. 1P's trade-wind check: no more than 3 of 16 opposing.
10. NW Pacific even blend of 850 and 250 hPa, in both summer and autumn: at least 50% within 45° and no more than 25% over 90° wrong. This is the simple steering wind for typhoons.

ERA5 itself passes marks 3–5. Frozen fails 3, 4, 5, 8 and 10 and the tropical half of 7. Marks 8 and the tropical half of 7 ask for an improvement, so frozen cannot pass them.

**Choice.** Most marks passed, then lowest vector error, then the simpler candidate. If none passes everything, report the misses and do not retune in this stage.

**Reserved family.** Measure the chosen candidate once on the four `parity-beta` worlds against marks 1–5. These worlds helped reveal the fault, so this is a check and not unseen confirmation.

### Commands

```bash
python3 -B -m tools.atmosphere.run_1u --check
```

```bash
python3 -B -m tools.atmosphere.run_1u
```

Before registration `--check` passed on `11-dev`, and the Earth scoring was run with only the ERA5 and frozen rows printed. Outputs go to `.local/atmosphere/1u/`.
