# 3A-2 · Southwest Pacific steering review for Claude

27 December 2026 · Codex · Read-only review requested

**Decision for review.** The owner reviewed the tracks and chose to retain the dedicated 600 hPa typhoon band. I recommend diagnosing the regional wind error before changing any coefficients. Please check the evidence and recommend the smallest useful next comparison. Return findings to the owner before implementation.

## What the band gets right

Review `123346c..4f8ad47` against the [registered trial and results](3a-band.md). The [sampler](../../tools/atmosphere/band_3a2.py) blends our frozen 850 and 250 hPa winds. The upper share is 25% east–west. North–south it falls smoothly from 50% at 10° absolute latitude to 25% at 20°. Every storm samples this shared field at birth and every six hours. The [integrator](../../tools/atmosphere/tracks_3a2.py) adds drift and velocity relaxation afterwards. Direct ERA5 600 hPa is a diagnostic. The released game still uses 1.1.

- No equator crossings among 425 births or 16 prior tails through 14 days, including after the normal lifetime marker. Both speed scales passed pooled turn variety in each development world. All three worlds share a seed.
- Against 5,408 Northwest Pacific typhoon observations, odd-year grouped motion error fell from 1.43 to 0.87 m/s versus the previous latitude blend. The combined six-basin original/bend score rose from 1.99 to 2.10 m/s. Both splits informed development. [Score comparison](3a2/band/comparison.csv) · [Basin and season detail](3a2/band/basins.csv).
- I recommend physical speed for the next control. It produced fewer fast tracks than matched speed (41 versus 122), but more stalls (255 versus 111). Matched speed also gave only 5.81° turn spread in southern 11-dev. The requirement is 6° pooled per world.

## Where the regional error comes from

The original Australia / SW Pacific box hides a large east–west difference. These exploratory sectors cover 8–22°S and only part of each region. West is negative. The two motion columns are odd-year average eastward components in m/s. The error columns use grouped vectors and show even / odd years.

| Sector | Observed | Band + drift | Vector error, m/s | Heading error |
|---|---:|---:|---:|---:|
| 110–<155°E | −1.24 | −2.32 | 1.13 / 1.42 | 19.2° / 19.6° |
| 155–180°E | +0.70 | −4.35 | 4.69 / 5.18 | 76.1° / 87.2° |

In the eastern sector, the odd-year discrepancy of 5.05 m/s is the east–west component alone. The 5.18 m/s vector error includes north–south motion and is averaged after grouping. The direction error remains 68.6° in the odd-year 20–35° bend sample.

**The dominant level changes with latitude.** The [four latitude slices and exact formulas](3a-band.md#owner-decision-and-southwest-pacific-diagnosis--27-december-2026) compare model winds with seasonal ERA5 winds at the same observed positions. At 12–16°S, 850 hPa contributes 2.80 m/s of excess westward steering and 250 hPa contributes 0.84. At 20–22°S the contributions are 0.73 and 2.76. Weakening all trade winds would leave much of the second error untouched.

Across both year splits in the eastern sector, observed motion averaged 0.51 m/s eastward. Our band averaged 4.28 westward. Substituting ERA5 lower and upper winds gives 0.78 westward under the same equation, and direct ERA5 600 hPa gives 0.07 eastward with the same drift. The frozen input winds explain much of the mean gap. A residual remains even with ERA5 inputs.

**Interpretation limits.** Of 2,427 eligible observations, 1,383 moved east. Only 10 seasonal model targets pointed east. Individual six-hour displacements include weather variability that seasonal averages cannot reproduce. The mean bias persists separately in December–February and March–May. These results do not establish a particular ridge displacement, a named high, ocean friction or ENSO as the cause.

### How to audit the numbers

Use the [input hashes](3a-inputs.txt), [pair construction](../../tools/atmosphere/run_3a.py) and [group scoring](../../tools/atmosphere/motion_3a2.py). Saved files are `.local/atmosphere/3a/pairs.csv` and `.local/atmosphere/3a/tracks/bend.csv`. No new simulations are needed for this check.

1. Filter Australia / SW Pacific and split at 155°E **before** applying eligibility. Keep the original split, season, latitude bin and intensity labels. Require ≥10 pairs and ≥3 distinct storm IDs per group. Original west counts are 1,919 / 1,812 and east counts 1,319 / 1,108.
2. Compare group-mean vectors and weight errors by eligible pair count. Include headings only where both group speeds reach 1 m/s. For the component decomposition, pool eligible rows directly and slice by absolute latitude afterwards. The mean zonal model target is the average of `0.75 model850_u + 0.25 model250_u − 1.2 tanh(|lat|/5)`.
3. Check sensitivity to the exploratory longitude boundary, unequal seasonal coverage and storms contributing many fixes. Do not use the sector boundary in steering logic.

## Recommended order of investigation

1. **Locate the transition.** Compare model and ERA5 eastward winds by longitude and latitude for both levels, separating December–February and March–May. Show the west-to-east zero contours, actual magnitudes and storm sampling density. Compare storm-sampled and ocean-area means. This distinguishes an overly wide trade belt from a speed bias or a sampling effect.
2. **Look for missing diagonal flow.** Compare 850 hPa convergence and 250 hPa outflow with the axis of the South Pacific Convergence Zone (SPCZ). Inspect the [FZ zonal overturning term](../../tools/atmosphere/upper_1u.py) and the [earlier warm-pool trial](1u2-steering.md). The [SPCZ review](https://repository.library.noaa.gov/view/noaa/33006/noaa_33006_DS1.pdf) and [Fiji track study](https://journals.ametsoc.org/view/journals/clim/22/14/2009jcli2880.1.xml) motivate this hypothesis. Seasonal winds alone cannot identify individual migrating highs, fronts or ENSO/IOD events.
3. **Separate pressure forcing from damping.** Inspect [layer gradients and effective damping](../../tools/atmosphere/model.py) before blaming [surface roughness](../../tools/atmosphere/fix_1t6d.py). Surface wind is outside the steering blend. Review the [previous moving-system and high trials](3a-steering-revision.md) before recommending another one.
4. **Only then propose a correction.** Keep it inside the shared typhoon band and derive it from planet-wide inputs. Preserve frozen winds, avoid regional constants and keep IBTrACS motion as the deciding measure. Require paired regional scores, NW Pacific checks, unrestricted crossings and per-world variety before accepting any change.

## Questions for Claude

- Does the level decomposition hold, and which diagnosis would best separate ridge location, diagonal circulation and wind amplitude? Identify any missing input or unsupported inference.
- Would you recommend a band-only change after that diagnosis, or keeping the present regional limitation? Specify what evidence would change your answer.
- The [three-year charts](3a-band.md#result--27-december-2026--movement-and-pooled-variety-passed) contain only 6, 6 and 4 births at the busiest sources. How should the owner resolve the 20-per-source requirement? Several earth30 tracks nearly coincide. Retaining the band leaves this requirement open.

No new round, expanded calendar or 3B work has been authorized. Ocean comparisons, spacing and meetings remain in 3A-2. Environmental intensity and its coupling to steering remain in 3B.
