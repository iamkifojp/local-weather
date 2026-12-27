# 3A-2 · Regional wobble with and without limited moving systems

## Registration · 27 December 2026

One [approved round](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-limited) on the [previous inputs and motion](3a-wobble.md). Band and unlimited regional pair at 1× as controls. Scale both regional components by 1, 1.5 and 2 with and without limited systems. Leave world and date phases intact. Change steering only.

After blending the moving wind m, use m / sqrt(1 + |m|² / 3²) in m/s before adding wobble. Set aside one sixth of the band's prior 18.3 m/s peak for transient systems, rounded to 3 m/s. This preserves direction and weak winds and smoothly bounds the entire vector everywhere, including tropical low rings.

- Repeat [variety safeguards](3a-variety.md) at physical speed. Require ≥4° pooled day-five median on identical dates, report above 6°, retain ≥2.5° in both close natural bins. Use common survivors and show own cohorts. Compare active peaks by ID including all previous ≥19 m/s cases. Reject cap contact, flag speeds above 20 m/s as outside the band's envelope. No crossings through 336 hours.
- Repeat matched day-five trajectories for wobble alone using seeds 1–5 in place of the common world seed. Compare strengths on survivors common to all three within each seed.
- Use the review's original/bend mean and NW typhoons, even and odd separately. Unfold 1990–2019 March years for wobble seeds 0–19. Moving systems still repeat three synthetic years at seed 0. Report mean and range. Treat a rise above 0.05 m/s in both original/bend parity means as clear deterioration. Prefer the strongest passing strength, alone for similar results. No refit.

## Result · 27 December 2026

**The owner retained 1× wobble alone (W1) for offline steering on 28 December 2026.** It clears the movement and separation gates. Limited systems (L1) add 0.15° of separation and one fast track. Both higher strengths cross the equator with or without systems. Only the unlimited control hits the speed cap.

[11-dev maps](3a2/limited/11-dev.svg) · [Earth30 maps](3a2/limited/11-dev-earth30.svg) · [Earth40 maps](3a2/limited/11-dev-earth40.svg). Each row compares the three strengths for one birth year. Orange follows the same flagged IDs, including past extremes, across all variants. Colours identify cases for inspection, not failures in every panel.

### Separation and movement

882 comparisons from 294 birth templates surviving to day five in all years and variants. Middle half in parentheses. Speed and combined added wind are active maxima in m/s over 425 births. Counts exclude 16 prior tails per arm.

| Variant | Day five, degrees | Crossings | Stalls | Fast | Added wind | Speed |
|---|---:|---:|---:|---:|---:|---:|
| Band | 0 | 0 | 255 | 41 | 0 | 18.26 |
| Unlimited 1× | 5.69 (3.61–8.09) | 0 | 238 | 61 | 54.49 | 30.00 |
| W1 | 5.18 (3.42–7.47) | 0 | 235 | 49 | 2.58 | 18.67 |
| W1.5 | 7.72 (5.05–11.02) | 2 | 237 | 55 | 3.98 | 19.21 |
| W2 | 10.12 (6.53–14.30) | 4 | 235 | 62 | 5.32 | 18.36 |
| L1 | 5.33 (3.45–7.60) | 0 | 233 | 50 | 4.82 | 18.62 |
| L1.5 | 7.67 (5.08–11.09) | 2 | 236 | 56 | 5.79 | 19.17 |
| L2 | 10.11 (6.55–14.34) | 4 | 236 | 62 | 6.35 | 18.36 |

[Audit](3a2/limited/audit.csv) · [World and hemisphere results](3a2/limited/summary.csv) · [Peaks by ID](3a2/limited/peaks.csv) · [Flagged cases](3a2/limited/flagged.csv). The 3 m/s limit applies only to moving wind. Including post-lifetime motion through hour 336 and tails, W1 and L1 peak at 19.51 and 19.12 m/s. Stronger variants exceed 20 in extended paths. All world groups passed pooled turn variety. No invalid paths, jumps, oscillations, loops or land gains. Input hashes, seam checks and all 24 reverse replays passed. Both control audits match the prior export.

- In 11-dev year 1, storm 2586067549248937058 fell from 30 to 5.18 m/s with W1 and 8.15 with L1. No candidate birth exceeded 20 m/s while active.
- In Earth30 year 1, storms 9765327931802044758 and 15458694169859307631 crossed at 126 and 132 hours at 1.5×, then 96 and 114 hours at 2×. Earth40 added two cases at 2×. Limiting systems left these timings unchanged.
- [Five additional seeds](3a2/limited/seeds.csv) gave W1 medians of 4.55–5.18°, W1.5 6.60–7.56° and W2 8.77–9.89°. These are separation checks only.

[Matched and own cohorts with quartiles](3a2/limited/separation.csv) · [Pair data](3a2/limited/pairs.csv). Natural same-source gaps use circular dates. Small samples still limit local conclusions.

| Gap in days | Pairs | 1.1 | W1 | L1 |
|---|---:|---:|---:|---:|
| 0–2 | 11 | 4.22° | 7.62° | 7.65° |
| >2–5 | 14 | 4.11° | 3.74° | 3.74° |
| >5–10 | 34 | 3.90° | 5.11° | 5.11° |
| >10 | 52 | 4.78° | 7.02° | 7.26° |

### Earth sensitivity

[Means and ranges for every variant and split](3a2/limited/earth.csv). Grouped motion error over 20 seeds and 30 distinct wobble years, m/s. Moving systems still reuse three synthetic years. These measure sensitivity, not forecast accuracy.

| Original/bend average | Even | Odd |
|---|---:|---:|
| Band | 2.088 | 2.104 |
| W1 | 2.100 (1.996–2.180) | 2.151 (2.036–2.230) |
| L1 | 2.086 (1.983–2.168) | 2.145 (2.029–2.225) |

W1 raises the mean by 0.012 and 0.047 m/s, below the registered threshold but close on odd years. NW Pacific typhoons rise from 0.801/0.870 to 0.802/0.908. Both 2× variants exceed the threshold on both splits.

### Reproduction

Registration 4dee416. The four functions ran once in order, in separate invocations for tracks, Earth plus seeds, and reporting. Equivalent command from the root

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.limited_3a2
```

Raw tracks, repeat endpoints and manifest in .local/atmosphere/3a/limited. No refit, game changes or regression checks.

<a id="claude-review"></a>
## Claude Code review · 28 December 2026

**W1 is the right choice, but its equator safeguard holds only for the seed that was tested.** Reviewed `40dc7f1..a4b59b2`. Rerunning all four functions gave identical tracks, tables and maps. The code matches the registration and I found no defect in it. Every claim checked in the result holds as written.

### W1 crosses the equator on some other seeds

The five extra seeds were scored for separation only. Repeating those same W1 tracks through hour 336 and checking latitude gives

| Wobble seed | Paths | Crossings while alive | After its end | Fastest, m/s |
|---|---:|---:|---:|---:|
| Worlds' own | 1,275 | 0 | 0 | 18.7 |
| 1 | 1,275 | 0 | 0 | 19.6 |
| 2 | 1,275 | 1 | 0 | 19.1 |
| 3 | 1,275 | 0 | 0 | 19.5 |
| 4 | 1,275 | 0 | 1 | 19.1 |
| 5 | 1,275 | 2 | 0 | 18.9 |

- That is 3 living storms in 6,375 on the extra seeds, from two births at 6.3°S and 7.8°N on earth30. It is rare, but every player's world has its own seed, and the safeguard asks for none.
- In all four cases the seasonal wind already pushed toward the equator. The storm's poleward drift alone holds these births back, and the wobble averaged 0.5–0.6 m/s against it.
- The wobble fades to zero only at the equator itself. At 6° it still has 84% of its strength. The band alone does not cross on any of these births.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.review_limited_3a2
```

### Other points

- Leaving moving systems out is supported. With the 3 m/s limit they add 0.15° and one fast track.
- 1.5× and 2× cross on the trial seed as well, so 1× remains the strongest usable setting with this fade.
- Odd-year Earth error rises 0.047 m/s against a limit of 0.05. It passes narrowly.

### Where the crossing storms are born

The owner asked whether this is one region before changing global values. It is two places, in one season. The three living W1 crossings are two births, one of them crossing in two different years. These five births account for every W1 crossing on any seed tried, and every crossing at any strength on the worlds' own seed. At 1.5× on seed 2, births near 12.5° also crossed, late in life:

| Birth | World | Day of year | Poleward push at birth, m/s |
|---|---|---:|---:|
| 174.5°E, 5.9°N | earth40 | 34 | 0.35 |
| 175°W, 7.8°N | earth30 | 38 | 0.37 |
| 130°E, 6.3°S | earth30 | 12 | 0.66 |
| 165°W, 8.5°N | earth30 | 41 | 0.89 |
| 174°W, 7.8°N | earth40 | 38 | 1.03 |

- The push is the seasonal band plus drift, before any wobble. These five are the weakest of the 99 births within 10° of the equator. The sixth has 1.57. A few births farther out start with less, but have more room.
- Three sites lie together near the date line in the north. The other is near 130°E in the south. All five births fall in local autumn. The 130°E site's other five births fall in other weeks and start with 2.2–3.2 m/s.
- There the 850 hPa wind blows 3.4–8.2 m/s toward the equator, and only the upper wind and drift oppose it.

**Our lower wind is too strong toward the equator.** At observed storms 5–9° from the equator, poleward means in m/s:

| Local season | Pairs | 850 hPa, ours / ERA5 | Band + drift, ours / ERA5 | Observed motion |
|---|---:|---:|---:|---:|
| Spring | 465 | −3.85 / −0.86 | 1.04 / 2.16 | 1.41 |
| Summer | 242 | −1.87 / 0.32 | 0.50 / 1.27 | 1.42 |
| Autumn | 394 | −2.52 / −0.11 | 0.05 / 1.36 | 1.41 |
| Winter | 463 | −5.62 / −1.95 | 0.06 / 1.96 | 0.99 |

With ERA5 winds the same band and drift would hold these storms firmly, close to how they really moved in autumn. With ours almost nothing holds them, so a small wobble decides. The wobble is the trigger, not the cause. The Earth comparison shows the bias, but does not prove how much of it applies at the two generated sites. Why those longitudes are the strongest was not traced.

### Link to the southwest Pacific miss

The owner asked whether this is connected to the [earlier regional error](3a-pacific-review.md). In part. The three test worlds have their own continents, so 130°E there is not Australia, and matching longitudes mean nothing by themselves. On the Earth input both errors include low-level trades that are too strong. Excess 850 hPa wind at observed storms, ours minus ERA5, m/s:

| Region | Latitude | Pairs | Too far west | Too far toward equator |
|---|---|---:|---:|---:|
| SW Pacific, 155–180°E | 5–9° | 58 | 3.4 | 3.8 |
| SW Pacific, 155–180°E | 12–16° | 979 | 3.7 | 1.1 |
| Australia, 110–<155°E | 5–9° | 43 | 0.3 | 0.6 |
| NW Pacific | 5–9° | 929 | 1.7 | 3.7 |
| N Indian | 5–9° | 223 | 2.9 | 2.5 |
| SW Indian | 5–9° | 283 | 1.8 | 1.0 |

- The equatorward excess is broad but uneven. It is large in most basins, small beside Australia and in the SW Indian Ocean. A uniform correction could therefore harm places that are right now.
- At 16–22°S and 155–180°E most of the earlier miss is upper wind, 8.3 m/s too far west. A low-level correction near the equator would not fix that.

### Next · owner approved, 28 December 2026

Antigravity checks the method first. See the [brief](3a-trades.md) and the [plan](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-trades). This replaces the earlier proposal to fade the wobble near the equator. Leave W1 alone. Test one correction inside the typhoon band that weakens the excess equatorward 850 hPa flow close to the equator, sized from the ERA5 comparison on even years and checked on odd years. Compare correcting only its north–south part with correcting both parts, since the trades are also too strong westward. Report every basin, with the SW Pacific split at 155°E, and reject a version that clearly worsens Australia or the SW Indian Ocean. It would still apply at every longitude, but it corrects a measured error. Do not alter the frozen wind or single out the two sites. Then repeat the crossing check on the worlds' own seed and at least 20 others, with separation, turn variety and Earth scores. Natural coverage, ocean effects, spacing and meetings remain open in 3A-2.
