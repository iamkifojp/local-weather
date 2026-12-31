# 3A-2 · How far do repeated storms diverge?

## Registration · 27 December 2026

One owner-approved offline round on 9e2a4a0. Inherit [band inputs and rules](3a-band.md#protocol) at physical speed only. Keep the 425 births and 16 prior tails, six-hour steps, drift, inertia, weights and lifetime marker. No refit.

- Compare retained band, moving, wobble and both. Add [2A core winds](../../tools/atmosphere/forcing_3a2.py) with the same component weights as background. Add only the high field's offset channels times its original seeded 11-day sine. No static high. At any fixed seasonal date the sine sums to zero over 11 game years because 60 and 11 are coprime. It repeats in year 11. Use the revision's Earth season snapshots and synthetic weather ticks, seed zero. Repeat all six IBTrACS samples, basin and parity splits including NW typhoons. Flag increases versus band. These dates measure sensitivity only.
- Require **≥2.5° median great-circle separation at 120 h in each** of the review's two closest same-source bins (circular date gap ≤2 and >2 through 5 days) and the pooled fixed-date sample. One atmospheric grid cell is a meaningful displacement, about 60% of the two 1.1 medians. Report counts and medians on common day-five survivors across all arms, including 1.1 for natural pairs. Also report each arm on its own survivors with 1.1 to reproduce the review. Show wider gaps for context.
- Repeat every actual birth location and exact tick modulo year in years 0, 1 and 2. Compare all three year pairs per template. Require all three years to survive to day five across all arms for the common sample. These correlated repeats cannot close the 20-storm natural coverage gap.
- Audit all original paths through 336 h for crossings and inherited path safeguards. Check seam and reverse replay. Report pooled turn gates by world, hemisphere detail, stalls, loops and fast tracks through the lifetime marker. Save paired maps, audits, scores and pair data. Stop for owner review regardless of outcome.

Run from the repository root

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.variety_3a2
```

## Result · 27 December 2026

**No variant met all three requirements.** Only the combined variant cleared both natural bins. Keep the retained band as the control pending owner review. No second round.

| Day-five separation | Common pairs | 1.1 | Band | Moving | Wobble | Both |
|---|---:|---:|---:|---:|---:|---:|
| 0–2 days | 11 | 4.22° | 0.10° | 0.65° | 2.99° | 3.30° |
| >2–5 days | 14 | 4.11° | 1.05° | 1.79° | 2.37° | 2.60° |
| Identical date | 996 | — | 0° | 0° | 0.81° | 1.09° |

[Pair data](3a2/variety/pairs.csv) · [Medians and counts including wider gaps](3a2/variety/separation.csv). The natural groups reproduce the review and retain the same counts with each variant. Only 11 and 14 pairs qualify, and the second combined median clears the threshold by 0.10°. The busiest sources still have 6, 6 and 4 births. The requested 20-storm natural comparison remains open.

Of 425 templates, 332 survived across all variants and years. Each contributed three comparisons. Moving systems alone left 775 of 996 day-five positions identical. With both effects, 294 of 996 separations reached 2.5°. The combined median was 1.71° for years 0–1, 1.81° for 1–2 and just 0.43° for 0–2. Two years span 120 days, one day short of eleven wobble cycles. The wobble nearly repeats then and repeats exactly after 11 years. Even the adjacent-year medians missed. In the pair file, fixed rows identify the birth template and year pair. Read storm IDs as strings.

### Movement and paired charts

Each link compares the retained band on the left with the indicated change on the right. Colours match births. The top row uses the busiest source and the bottom row shows year 0. The [earlier charts](3a-band.md) compare the band to 1.1.

| World | Moving systems | Wobble | Both |
|---|---|---|---|
| 11-dev | [Moving](3a2/variety/moving/11-dev.svg) | [Wobble](3a2/variety/wobble/11-dev.svg) | [Both](3a2/variety/both/11-dev.svg) |
| 11-dev-earth30 | [Moving](3a2/variety/moving/11-dev-earth30.svg) | [Wobble](3a2/variety/wobble/11-dev-earth30.svg) | [Both](3a2/variety/both/11-dev-earth30.svg) |
| 11-dev-earth40 | [Moving](3a2/variety/moving/11-dev-earth40.svg) | [Wobble](3a2/variety/wobble/11-dev-earth40.svg) | [Both](3a2/variety/both/11-dev-earth40.svg) |

[Audit](3a2/variety/audit.csv) · [World and hemisphere breakdown](3a2/variety/summary.csv) · [Fast tracks](3a2/variety/fast.csv). All 1,764 original paths including prior tails matched reverse replay with fresh background winds and shared systems. Seam and wobble checks passed. Zero crossings through 336 hours, loops, invalid paths, jumps, oscillations or all-land gains. All 12 world and variant groups passed pooled variety. Turn shares ranged from 33% to 64% and spreads from 7.92° to 9.46°.

| Variant | Turns / five-day survivors | Stalls | Fast | Day 14 |
|---|---:|---:|---:|---:|
| Band | 175 / 349 | 255 | 41 | 188 |
| Moving | 183 / 344 | 259 | 52 | 188 |
| Wobble | 180 / 346 | 248 | 41 | 186 |
| Both | 188 / 341 | 253 | 53 | 186 |

Counts above exclude tails. Including tails, 19,647 of 21,246 overlapping slow windows had weak net steering, 1,489 showed velocity lag and 110 changed direction. Both effects together added 12 fast tracks relative to the band.

### Earth sensitivity

[Coverage](3a2/variety/coverage.csv) · [Six samples](3a2/variety/scores.csv) · [Basin and season flags](3a2/variety/basins.csv). Even / odd grouped vector errors in m/s. Combined averages original and bend. Synthetic system dates cannot reconstruct historical weather.

| Variant | Combined | NW Pacific ≥64 kt | NW heading error |
|---|---:|---:|---:|
| Band | 2.088 / 2.104 | 0.801 / 0.870 | 6.51° / 7.31° |
| Moving | 2.057 / 2.089 | 0.810 / 0.870 | 6.33° / 7.31° |
| Wobble | 2.075 / 2.106 | 0.798 / 0.859 | 6.51° / 7.28° |
| Both | 2.045 / 2.090 | 0.806 / 0.859 | 6.22° / 7.28° |

With both effects, the bend improved on both splits. Original odd-year error rose from 1.801 to 1.809, worsening in every basin except NW Pacific. NW typhoon error increased slightly on even years and decreased on odd years.

### Evidence

The registered command verified input hashes and finished in 29.6 seconds. The following command reads saved output only. The first export encountered empty scores for ineligible groups. The exporter now leaves those comparisons blank. The simulation ran once.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.variety_evidence_3a2
cp .local/atmosphere/3a/variety/{audit,summary,coverage}.csv docs/atmosphere/3a2/variety/
```

The local variety directory retains the manifest, timestamped tracks, fixed-year endpoints, slow windows and detailed groups. Offline only. No game build, regression suite, map simulation or changes to frozen winds.
