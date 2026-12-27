# 3A-2 · Latitude-dependent steering

Registered 27 December 2026 on 2cc727f. Owner approved one comparison after [the steering revision](3a-steering-revision.md). Two persistent crossings, the three fixed controls, their split errors and the 79 shared outer fixes were already known. This is exploratory. The crossing stop remains open.

## Protocol

Use the [revision hashes, seed, calendar and masks](3a-steering-revision.md#inputs-and-command), [original controls](3a-tracks.md) and [observational conventions](3a-steering.md). From root run

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.latitude_3a2
```

- At each centre use physical latitude. Set x = clamp((abs(lat) − 10)/10, 0, 1), w = 0.375 + 0.125 cos(πx). Blend the local 850 and 250 hPa vectors with upper fraction w before adding the same 2 m/s drift. No other corrections, changes to intensity, exclusions or equator cutoff. Verify symmetry, endpoints and midpoint to 1e−12.
- Use both previous speeds and all 425 births plus 16 prior tails. Continue six-hour centres through 336 h independently of the same lifetime marker. Compare candidate against saved paired controls 1/4, 3/8 and 5/12. Repeat cold reverse order, seam and year checks (1e−8), compare 12 h separation on matched fixes. Require all original safety checks, zero crossings including unrestricted paths, and original pooled variety per world (≥15% both turn and never turn, ≥6° belt spread, under 20 inconclusive). Report both persistent IDs, fast tracks, loops, stalls and survival.
- Compare to 1990–2019 IBTrACS offshore six-hour motions with the original group rules (≥10 pairs from ≥3 storms, count weighted within each basin then equal basins, even and odd separately). Report original boxes, 5–<10°, 10–<20°, 20–35° bend, deduplicated 25–35° and separately NW Pacific typhoons starting at ≥64 kt USA_WIND in the original boxes. Report sample sizes, vector and speed error, heading, basin and season flags. Keep subsets separate. Compare model weights and repeat with ERA5 blends and direct ERA5 600 hPa, all with identical drift. No real-weather fields enter generated-world integration. Retain the combined original/bend score. Flag deterioration against fixed 1/4 on either split and report basin trade-offs. No score can waive a safety failure.
- Save under .local/atmosphere/3a/latitude. CSVs for groups, basin-season scores, coverage, world/hemisphere variety, ID audits and timestamped paths with sampled winds, weights and lifetime markers. JSON manifest with hashes and timings. Stop for owner decision on a required miss before further tuning. No 3B coupling.

## Result · 27 December 2026 · no crossings, stopped on variety

All 425 births and 16 prior tails stayed in their original hemispheres at both speeds, including unrestricted continuations. Neither persistent case on 11-dev-earth30 came closer to the equator than its starting latitude. At birth, 10224091327188379236 now moved south at 0.657 m/s from 6.35°S and 9765327931802044758 moved north at 0.375 m/s from 7.78°N. Both turned east later. No latitude cutoff, exclusions or early termination were needed to prevent crossings.

[Track audit](3a2/latitude/audit.csv) · [birth winds](3a2/latitude/births.csv) · [hemisphere and world summaries](3a2/latitude/summary.csv). Read IDs as strings. Turn counts below use storms alive at least five days. Spread is the 90th minus 10th percentile of absolute belt latitude at the first west-to-east turn.

| World | Physical turns | Spread | Matched turns | Spread |
|---|---:|---:|---:|---:|
| 11-dev | 7/100 | 5.96° | 7/91 | 6.82° |
| 11-dev-earth30 | 38/128 | 7.66° | 36/125 | 7.77° |
| 11-dev-earth40 | 27/122 | 8.35° | 21/107 | 11.39° |

11-dev failed the 15% minimum at both speeds and the 6° spread at physical speed. At physical speed 94/100 already moved east at birth, including all 71 in the south. On the same 100 birth samples, the new weight shifted 28 from westward under 1/4 to eastward. The southern median eastward upper wind was 10.89 m/s against a westward lower wind of 1.70 m/s. Excess eastward motion at birth leaves few opportunities for a west-to-east turn.

## Observed motion

[Coverage](3a2/latitude/coverage.csv) · [wind and heading errors](3a2/latitude/scores.csv) · [basin-season flags](3a2/latitude/basins.csv). Values are grouped vector errors in m/s, even / odd years. Lower is better. Compare seasonal steering plus the same drift with observed mean displacement. These are overlapping subsets of six-hour observations, not individual track forecasts. The NW Pacific subset covers 5,408 pairs starting at ≥64 kt in the original box. The 5–10° sample has five eligible basins in even years and six in odd years.

| IBTrACS sample | Fixed 1/4 | Fixed 5/12 | Latitude | ERA5 600 hPa |
|---|---:|---:|---:|---:|
| Original boxes | 1.76 / 1.90 | 1.66 / 1.79 | 1.51 / 1.58 | 1.16 / 1.33 |
| 5–<10° | 3.11 / 3.22 | 2.47 / 2.44 | 2.38 / 2.24 | 1.83 / 1.70 |
| 10–<20° | 1.62 / 1.77 | 1.48 / 1.59 | 1.48 / 1.53 | 1.20 / 1.32 |
| 20–35° | 2.51 / 2.41 | 3.03 / 3.08 | 2.51 / 2.41 | 2.07 / 2.01 |
| NW Pacific typhoons | 0.91 / 0.98 | 2.47 / 2.70 | 1.24 / 1.43 | 0.68 / 0.74 |

The combined original/bend score improved from 2.135 / 2.155 to 2.011 / 1.994. At 20° and higher the trial reproduces 1/4 by design. In odd years in the original boxes, NE Pacific, both Indian basins and Australia / SW Pacific improved, while NW Pacific and N Atlantic worsened. For NW Pacific typhoons the observed odd-year mean was 2.92 m/s westward. Fixed 1/4 gave 2.50, the latitude blend 1.79 and direct ERA5 600 hPa plus drift 2.95. The trial improved the northward component from 1.91 to 2.07 against observed 2.43, while losing westward motion.

## Verification and handoff

The registered command took 4.37 s. Hashes matched, fixed-control scores reproduced, and symmetry, seam, year wrap and cold reverse replay passed. No invalid paths, land gains, jumps or oscillations. Maximum six-hour versus twelve-hour simultaneous separation on turning, stalling and coastal cases was respectively 1.08°, 0.97°, 1.08° at physical speed and 1.76°, 1.43°, 1.76° at matched speed. Physical / matched counts were 186 / 132 reaching the limit, 229 / 112 flagged stalls, 0 / 0 loops and 35 / 103 fast paths. See local groups.csv, tracks.csv.gz and manifest.json in the registered directory. Stopped before manual motion review, owner pages, ocean, interactions and 3B. No game or runtime checks.

**Owner direction reaffirmed.** Create a single dedicated [typhoon steering band](../../IMPLEMENTATION_PLAN.md#typhoon-band) near 600 hPa. Initialize it from our 850/250 winds, tune its own vector field exclusively for typhoon motion and use it for every storm from formation through the last calculated step. The field is shared by world, location and time. No storm-specific route and no changes to winds used by other weather. In this experiment the band is evaluated on demand at birth and every six hours. The nominal 5/12 mix is a control. Direct ERA5 600 hPa is diagnostic only. The shipped 1.1 schedule still uses prescribed paths.

**Proposed next decision.** Give the shared band an explicit sampler returning one east/north vector. Test one component adjustment inside it. Keep the latitude-dependent north/south blend and use 1/4 upper wind for east/west motion throughout. Keep drift and velocity relaxation downstream. This targets the measured westward deficit. A different longitude changes subsequent north/south winds, so repeat unrestricted crossings, variety and IBTrACS checks, including the NW Pacific subset. No such trial has run.
