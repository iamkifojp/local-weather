# 3A-2 · Stronger regional wobble

## Registration · 27 December 2026

Owner approved one more round after [the fixed-date miss](3a-variety.md). Use the identical inputs, three 60-day years, absolute birth ticks modulo year, positions, physical speed, six-hour steps, shared band, 2A systems, inertia, drift and lifetime rules. Compare the band, the previous combined variant and one candidate. No change to the frozen winds. No refit or second attempt.

- Replace the 11-day oscillation with two independent longitude waves per component. Four waves around the world with new phases every ten days and seven with new phases every six days. Cosine-interpolate the wind values between knots. Key phases by world seed, hemisphere, component, wave and absolute knot index. Uniform phases give zero expected anomaly, without a calendar reset. No storm-specific inputs.
- Sum the two sines with coefficients 1.15 m/s east and 0.80 m/s north per wave. A persistent 1 m/s difference moves a storm 3.89° in five days. Smoothly taper the anomaly from zero at the equator to full at 8° geographic latitude, then from full at 30° to zero at 45°. No static highs or track constraints.
- Aim for **4–6° median great-circle separation at 120 hours** across the three year pairs of each template surviving in every year and variant. Report counts, quartiles, each year pairing, and each variant's own survivors. Compare on the same templates. Natural date bins are secondary. Preserve [movement and pooled variety safeguards](3a-band.md#protocol) and report stalls, fast paths, basin and NW typhoon sensitivity with synthetic dates. Include paired maps and stop for owner review.
- Run from the root, saving raw output in .local/atmosphere/3a/regional and evidence in docs/atmosphere/3a2/regional.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.regional_3a2
```

## Result · 27 December 2026

**The new wobble met the pooled 4–6° target at 5.71°.** It also raised fast-track counts and grouped historical motion error. Keep this as a candidate for owner review.

![Day-five separation by year pair](3a2/regional/separation.svg)

Of 425 birth templates, 318 survived five days in all three years under all three variants. They supplied 954 correlated comparisons. On this matched set the unperturbed band gave 0°, the old combined variant 1.13° and the new one 5.71° (middle half 3.58–8.06°). The previous 1.09° used 996 comparisons. On its own 969 comparisons the new variant also gives 5.71°. The years 0–2 median rose from 0.44° to 5.38°. Years 1–2 reached 6.41°, above the pooled target range.

[Year and world breakdown](3a2/regional/years.csv) · [Cohorts](3a2/regional/separation.csv) · [Pairs](3a2/regional/pairs.csv). Natural gaps of 0–2 and >2–5 days yielded 7.99° and 3.74° respectively (11 and 14 pairs). Both clear the original 2.5° minimum. The first is nearly twice the 1.1 median. These samples remain small. The 20-storm natural comparison remains open.

### Paired maps and safeguards

Each map pairs the retained band with the indicated wobble plus moving systems. These show actual births at the busiest source and across year 0. The chart above isolates identical dates.

| World | Fixed median | Old maps | New maps | Turns / survivors | Turn spread |
|---|---:|---|---|---:|---:|
| 11-dev | 5.78° | [Old](3a2/regional/both/11-dev.svg) | [New](3a2/regional/regional/11-dev.svg) | 45/101 | 11.52° |
| 11-dev-earth30 | 5.68° | [Old](3a2/regional/both/11-dev-earth30.svg) | [New](3a2/regional/regional/11-dev-earth30.svg) | 71/129 | 11.09° |
| 11-dev-earth40 | 5.68° | [Old](3a2/regional/both/11-dev-earth40.svg) | [New](3a2/regional/regional/11-dev-earth40.svg) | 63/116 | 11.72° |

[Audit](3a2/regional/audit.csv) · [Summary](3a2/regional/summary.csv) · [Fast tracks](3a2/regional/fast.csv). Hash, seam and reverse replay checks passed. Control audits and scores matched the previous export exactly. No crossings through 336 hours, jumps, invalid paths, oscillations, loops or land gains across the 425 births and 16 tails per variant. All three candidate worlds and their hemispheres passed turn variety. Among births, stalls fell from 253 to 238, fast tracks rose from 53 to 61 and 184 reached day 14. Including tails, 4,604 slow windows had weak net steering, 376 showed lag and 17 changed direction.

### Earth sensitivity

[Scores](3a2/regional/scores.csv) · [Basin flags relative to the band](3a2/regional/basins.csv) · [Coverage](3a2/regional/coverage.csv). Even / odd vector error in m/s. Synthetic dates measure sensitivity only.

| Variant | Original and bend mean | NW Pacific ≥64 kt | NW heading error |
|---|---:|---:|---:|
| Band | 2.088 / 2.104 | 0.801 / 0.870 | 6.51° / 7.31° |
| Original wobble + moving | 2.045 / 2.090 | 0.806 / 0.859 | 6.22° / 7.28° |
| Regional wobble + moving | 2.196 / 2.299 | 1.011 / 1.091 | 9.56° / 10.13° |

In the original sample, errors rose relative to the band in five of six basins on both splits. Only the North Atlantic improved. One three-year sample cannot establish long-term bias.

Ran the registered command once. Validated seven SVGs as XML. Raw paths, repeated endpoints, slow windows, hashes and detailed scores remain in the local output directory. Offline only. No gameplay, full suite or further tuning.
