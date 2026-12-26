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

## Results · 27 December 2026 · Claude Code

**`FZ` fixes the jet and passes 9 of 10 marks. It misses NW Pacific steering.** Rules were committed at `541b9be` before scoring, and nothing was retuned.

| Model | Marks | World within 45° | Tropics within 45° | Vector error | Misses |
|---|---:|---:|---:|---:|---|
| `frozen` | 4/10 | 82.8% | 67% | 10.17 m/s | 3, 4, 5, 7, 8, 10 |
| `F` | 5/10 | 82% | 66% | 9.35 m/s | 3, 4, 6, 7, 10 |
| **`FZ`** | **9/10** | **87%** | **76%** | **8.253 m/s** | 10 |
| `FL` | 9/10 | 87% | 76% | 8.259 m/s | 10 |

`FZ` and `FL` are almost tied. The registered tiebreak picks `FZ`, which is also simpler. Finding the warmest latitude separately for each longitude added nothing useful.

### The jet

Strongest winter average wind, northern winter / southern winter:

| World | Frozen latitude | `FZ` latitude | `FZ` speed |
|---|---:|---:|---:|
| Earth (ERA5 31° / 29°, 38 / 38 m/s) | 36° / 66° | 36° / 36° | 40 / 34 m/s |
| Three development worlds | 14° / 14° | 34° / 34° | 48–49 / 47 m/s |
| Four reserved worlds | 14° / 14° | 34° / 34° | 49 / 49–50 m/s |

**The 34° latitude is largely set by the fix itself.** Full temperature slope starts at 30° and the overturning fades from 30°, so the peak lands just beyond that on any similar world. Marks 3 and 4 on generated worlds show that the fix applies consistently. They do not show that the latitude is right for those worlds.

All four reserved worlds pass marks 1–5. They helped reveal the fault, so this is not unseen confirmation. The strongest 250 hPa wind on any world and date fell from 71 to 56 m/s. Surface wind, 850 hPa wind and all pressures are exactly equal to the frozen model on all eight worlds, so the 1E results for those heights stand. `run_1e --check` still passes.

### The miss: NW Pacific steering

Even blend of 850 and 250 hPa over sea, 110–160°E and 5–25°N:

| Share of area | Frozen, within 45° | `FZ`, within 45° | Frozen, over 90° wrong | `FZ`, over 90° wrong |
|---|---:|---:|---:|---:|
| Even blend, summer | 23% | 57% | 63% | **38%** (limit 25%) |
| Even blend, autumn | 35% | 62% | 49% | **29%** (limit 25%) |
| 250 hPa alone, summer | 1% | 38% | 83% | 53% |
| 250 hPa alone, autumn | 24% | 39% | 67% | 51% |

The 250 hPa rows were added after scoring, using the 1E measure that first showed the fault. The average summer wind there still points slightly east (1.3 m/s, ERA5 4.4 m/s west).

The remaining error depends on latitude. At 5–15°N the average blend now points west as it should, with 20% of cells opposed in summer and at most 12% in autumn. At 20–25°N in summer it still points east everywhere (1.8 m/s, ERA5 1.8 m/s west). In autumn the same happens at 15–20°N. Typhoons steered this way would turn away from Asia too far south. The real summer high over Asia and the west Pacific is missing at this height.

### What got worse

- **Equatorial Pacific:** share over 90° wrong rose from 28% to 44%, and to 77% in northern winter. ERA5 has westerlies there, driven by the difference between the warm west and cool east Pacific. The overturning term gives easterlies at every longitude.
- **Equatorial Atlantic:** 20% to 33%, and 87% in northern winter. Summer improved to 90% within 45°.
- Winds at the equator are weak in both cases (about 4 m/s).

Large gains elsewhere: Equatorial Indian Ocean 2% to 80% within 45°, Maritime Continent 6% to 75%, South China Sea 23% to 58%.

### Through the year

On `11-dev`, checked after scoring, the largest one-day change at any point is 1.9 m/s, down from 3.2 m/s. Changes build evenly within a day and the year wraps to within `1e-12`.

## Recommendation

**Freeze `FZ` as the 250 hPa wind.** The owner froze it after the Codex review on 27 December 2026. The steering miss goes to [1U-2](../../IMPLEMENTATION_PLAN.md#atmosphere-1u-2). 2A can use the upper wind for high cloud, except near the equator over the Pacific and Atlantic and in the tropical NW Pacific. 2B can use it for lows and fronts. Do not hide the steering error by giving 850 hPa more weight ([follow-up](#follow-up)).

**Limits.** The 12% share and the 30° and 50° edges are based on Earth, so the Earth jet is not independent proof. Accuracy was scored on the four sample dates only. The summer-side jet and its seasonal shift had no mark. Extra cost was not measured. No gameplay tests, not needed for offline work. A new unseen world would need a game launch and the owner's approval.

<a id="follow-up"></a>
## Follow-up · FZ against FL, and the steering error · 27 December 2026 · Claude Code

Run after scoring with [`diagnose_1u.py`](../../tools/atmosphere/diagnose_1u.py). It selects nothing. Outputs go to `.local/atmosphere/1u-diagnosis/`.

```bash
python3 -B -m tools.atmosphere.diagnose_1u
```

### FZ against FL

`FZ` uses one warmest latitude for the whole planet. `FL` finds it separately at each longitude. The average difference is 0.1–0.5 m/s on Earth and the development worlds, and the largest at any point is 3.4 m/s. `FL` is better over the Arabian Sea and West Africa in spring (9 points each) and the North Pacific trades in summer (9 points). It is worse over central Africa in spring (29 points), the Atlantic trades in summer (11 points) and Southeast Asia in autumn (9 points). NW Pacific steering is about the same. `FL` has no overall gain to justify the extra step.

### What the steering error is made of

Splitting the 250 hPa wind into its average along each latitude and the east–west differences around that average, over the NW Pacific:

| Eastward wind | `FZ` latitude average | ERA5 | `FZ` east–west difference | ERA5 | Within 45° now | With ERA5's latitude average | With ERA5's east–west differences |
|---|---:|---:|---:|---:|---:|---:|---:|
| Summer | −0.7 | −3.3 | **1.9** | **−1.1** | 38% | 39% | **64%** |
| Autumn | 4.0 | 2.8 | **1.3** | **−4.5** | 39% | 48% | **98%** |

The missing part is mostly the east–west pattern: high pressure aloft over warm water and the summer monsoon. `F`, `FZ` and `FL` mainly correct the latitude average, so none could supply it. The same gap probably explains the wrong winds over the Equatorial Pacific, which has not been tested.

### Why more weight on 850 hPa is not the answer

Share within 45° of ERA5's even blend as the model's 850 hPa weight changes, `FZ`:

| Basin and season | 50% | 70% | 100% |
|---|---:|---:|---:|
| NW Pacific, summer | 57% | 73% | 75% |
| NW Pacific, autumn | 62% | 80% | 83% |
| N Atlantic, autumn | 59% | 37% | 18% |
| SW Indian, autumn (southern) | 73% | 38% | 37% |
| Australia / SW Pacific, summer (southern) | 28% | 0% | 0% |

It would pass the missed mark while harming other basins. The even blend is itself only an assumption, because the saved ERA5 data has no winds between 850 and 250 hPa. **Australia in southern summer is already poor** with the even blend: 28% within 45° and 58% over 90° wrong. Mark 10 looked only at the NW Pacific and did not catch this.

## Codex review

27 December 2026 · Agree with conditions. Reviewed ea0c470..ebbc242. Reproduced `run_1u --check`, `run_1u` and `diagnose_1u` in a temporary output tree. Outputs and manifests matched. High-ground pressure and lower winds remain frozen. The 12% share and latitude edges give a plausible prescribed jet. The longitudinal swap supports testing the missing pattern, but does not establish its cause.

Reserved hashes matched without rerunning confirmation. The runner saved every candidate on the four reserved worlds while issuing a verdict only for FZ. The owner accepted this limitation. Do not use these as independent comparisons.

For 2A, flag tropical NW Pacific and equatorial Pacific and Atlantic cloud transport. Northern winter ERA5 averages 9.8 and 7.2 m/s in the two equatorial regions against FZ's 3.7 and 3.8. The owner froze FZ and approved [1U-2](1u2-steering.md) with Atlantic protection and direct blend scoring.
