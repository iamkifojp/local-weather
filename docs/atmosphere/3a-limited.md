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

### Proposed next, not authorized

One small fix at 1×: fade the wobble's north–south part out farther from the equator, with the fade registered first. Leave its east–west part and strength alone. Require zero crossings on the worlds' own seed and at least 20 others, and at least 4° separation. Report separation for births below 10° on its own, since they lose some variety. Natural coverage, ocean effects, spacing and meetings remain open in 3A-2.
