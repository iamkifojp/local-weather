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

<a id="claude-review"></a>
## Claude Code review · 27 December 2026

**Keep the wobble. Do not adopt the moving systems it was paired with until their wind is limited.** Reviewed `9e2a4a0..c0dd654`, both rounds. Rerunning both registered commands gave identical tracks, scores and audits. A separate calculation from the saved endpoints matched the separations. The wobble matches its registration, and the controls match the first round. Reproduce the figures below with

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.review_wobble_3a2
```

These are diagnostics on saved data, made after the results were seen. No new tracks or tuning.

### 1. Moving systems throw a few storms

| Births, 425 each | Added wind above 10 m/s | Largest added | Storms above 20 m/s | Fastest |
|---|---:|---:|---:|---:|
| Band | 0 | 0 | 0 | 18.3 |
| Original wobble alone | 0 | 2.5 | 0 | 17.8 |
| Moving systems alone | 53 | 53.8 | 8 | 30.0 |
| Regional wobble + moving | 46 | 54.5 | 6 | 30.0 |

- The new wobble can add at most 2.8 m/s. The extremes come from the moving systems and were already in the first round.
- 30 m/s is the integrator's safety cap. In 11-dev, storm 2586067549248937058 is born at 13°S already at the cap, 0.97° per hour against 0.26 for the fastest 1.1 storm there. It moves 5.8° in six hours. The band alone gives it 5.4 m/s. It forms in year 1, so the year-zero maps do not show it.
- [The added wind](../../tools/atmosphere/forcing_3a2.py) has no limit of its own. In all eight cases checked with 19 m/s or more, the storm sat 0.2–0.5 of the way out from the centre of a deep moving low, near its strongest winds. Weak rotation near the equator amplifies it further. The worst case is at 5°S. A real pair of storms would circle or merge, which belongs with the open meetings work.
- The new wobble adds milder speeding of its own. Flagged births rise from 53 to 61 over the old combined variant, and births above 0.3° per hour from 13 to 17. Those above 0.5° stay at 8.
- The jump check passes because it only fails above the cap. The fast-track list caught these storms, but both write-ups report counts without the size.

### 2. The larger Earth error is mostly one unlucky draw

The Earth test folds 30 real years onto three synthetic ones, so the same three wobble years repeat and never average out. Even and odd years share them, so their agreement is not independent confirmation. Vector error in m/s, even / odd, with moving systems included:

| Case | Original and bend mean | NW Pacific ≥64 kt |
|---|---:|---:|
| Band | 2.088 / 2.104 | 0.801 / 0.870 |
| Trial, seed 0 | 2.196 / 2.299 | 1.011 / 1.091 |
| Mean of 40 seeds, three years | 2.121 / 2.150 | 0.897 / 0.942 |
| Mean of 40 seeds, thirty years | 2.067 / 2.128 | 0.826 / 0.902 |

Seed 0 was among the worst. With 30 separate wobble years the average change is −0.02 to +0.03 m/s. This is not a reason to weaken the wobble.

### 3. How far to trust 5.71°

- The three development worlds share a seed and therefore one wobble. Their agreement counts once.
- Summing the wobble along saved band paths estimates 5.11° for the wobble alone, and 4.19–5.39° across 40 other seeds. The target looks robust to the seed, and may not need the moving systems. This is an estimate, not a track run.
- Natural pairs spread nearly twice as far as 1.1 in three of four date groups: 7.99° against 4.22° (11 pairs), 7.49° against 3.82° (36) and 7.99° against 4.78° (53). The 2–5 day group gives 3.74° against 4.11° (14). The target only covered identical dates, so whether this is too much is for the owner to judge on the maps.
- The [plan](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2) describes a wobble that shifts the subtropical highs. This one is a set of broad waves unrelated to the highs. It was registered that way and does the job more simply.

### Next · owner approved, 27 December 2026

[Scope in the plan](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-limited). The owner later added wobble strengths of 1.5 and 2 times. The original proposal follows. One round at the same wobble strength: the wobble alone, and the wobble with moving systems whose added wind is limited by a rule registered beforehand. Prefer the wobble alone if it stays within 4–6° and the limited systems add little. Score Earth over 30 separate wobble years and several seeds. Ocean effects, spacing, meetings and the 20-storm natural comparison remain open in 3A-2.
