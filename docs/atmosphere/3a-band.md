# 3A-2 · Independent components in the typhoon band

Registered on 8d56d7e, 27 December 2026. The owner authorized one experiment with the 11-dev variety miss still open. Prior fixed and latitude results, including the NW Pacific westward deficit, informed the choice. This is exploratory. No refitting.

## Protocol

Inherit [latitude trial](3a-latitude.md#protocol), [hashes and seed](3a-steering-revision.md#inputs-and-command), [observational conventions](3a-steering.md) and all §5 safeguards. Run from the root

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.band_3a2
```

- One shared world/time/position sampler for every storm, including formation and every six-hour step through day 14. The synthetic 600 hPa band uses 25% upper wind for east–west motion. For north–south use 37.5% + 12.5% cos(π clamp((|geographic latitude|−10)/10, 0, 1)). The remainder comes from 850 hPa. Apply drift and relaxation once downstream. Keep all other inputs fixed, including the two speeds, 425 births, 16 prior tails and independent lifetime marker. No geographic exclusions, equator cutoff or intensity coupling.
- Verify the component identities and symmetry to 1e−12, seam and year to 1e−8, cold reverse replay, six versus twelve hours, persistent IDs and unrestricted crossings. Require zero crossings, invalid paths, seam jumps, all-land gains and oscillations. Require ≥15% west-to-east and ≥15% never turning among five-day survivors per world at both speeds, 10th–90th belt latitude spread ≥6°, groups under 20 inconclusive. Count eastward starts, stalls, loops, fast paths and survivors. No tuning on a miss.
- Score the same six IBTrACS samples and parity splits with identical group eligibility and drift. Compare to fixed 1/4, 3/8, nominal 5/12, the previous latitude blend and direct ERA5 600 hPa. Repeat the component rule on ERA5 lower and upper winds. Report basin, season, vector and heading errors and average east/north components for NW Pacific typhoons ≥64 kt. Flag regressions against 1/4 and latitude separately on original/bend mean and NW Pacific. These are observed mean motions, not track forecasts.
- Save hashes, timing, coverage, grouped and basin scores, track audit, summary and timestamped paths with band velocities and weight in .local/atmosphere/3a/band. Keep controls unchanged. Stop for owner decision on a required miss or before another trial. No game changes.

## Result · 27 December 2026 · movement and pooled variety passed

[11-dev](3a2/band/11-dev.svg) · [11-dev-earth30](3a2/band/11-dev-earth30.svg) · [11-dev-earth40](3a2/band/11-dev-earth40.svg). Each chart compares one source over three years and every year-zero birth with 1.1. Colours pair the same births. The busiest sources yielded only 6, 6 and 4 storms. **The requested 20 per birthplace remains open.** Several paths from source 572444 on earth30 almost coincide. World-level variety does not establish local variety.

The [shared sampler](../../tools/atmosphere/band_3a2.py) reads only time, location and the world's frozen winds. Both components enter the same vector before drift and relaxation. No direct ERA5 input to generated worlds. The label 600 hPa describes the purpose of this synthetic band. The two weights do not imply a single physical pressure.

### Tracks

Zero geographic crossings through 336 hours in both runs, including unrestricted tails and 16 prior births. No invalid paths, jumps, oscillations or land gains. On earth30, storms 10224091327188379236 and 9765327931802044758 never came closer to the equator than their birth latitudes of 6.35°S and 7.78°N. Their initial poleward velocities were 0.657 and 0.375 m/s.

[Audit](3a2/band/audit.csv) · [world and hemisphere summaries](3a2/band/summary.csv). Read storm IDs as strings. The denominator is storms living at least five days. Spread measures the 10th–90th percentile range of absolute belt latitude at first west-to-east turn.

| World | Physical turns | Spread | Matched turns | Spread |
|---|---:|---:|---:|---:|
| 11-dev | 35/105 | 8.25° | 34/95 | 8.25° |
| 11-dev-earth30 | 77/128 | 7.92° | 76/125 | 7.84° |
| 11-dev-earth40 | 63/116 | 8.29° | 62/108 | 8.21° |

11-dev physical improved from 7% to 33% turns. All six pooled world/speed groups cleared both thresholds. In the hemisphere breakdown, matched 11-dev south had only 5.81° spread. The 14-day limit affected 188 physical and 124 matched births. Maximum simultaneous 6 h versus 12 h separation on turning, coastal and slow cases was 1.26°, 1.26°, 1.26° physical and 2.29°, 2.29°, 1.35° matched.

### Observed motion

[Coverage](3a2/band/coverage.csv) · [all scores](3a2/band/scores.csv) · [components](3a2/band/comparison.csv) · [basin-season flags](3a2/band/basins.csv). The original sample covers 40,745 IBTrACS pairs. The NW Pacific subset includes 5,408 pairs at ≥64 kt. The combined score averages equal-basin errors in the original and 20–35° samples, which overlap. Each entry below shows even / odd years. Both splits informed earlier development. The observations measure grouped motion, not individual track forecast accuracy.

| Steering with common drift | Combined vector error m/s | NW typhoon error m/s | NW heading error |
|---|---:|---:|---:|
| Fixed 1/4 | 2.135 / 2.155 | 0.91 / 0.98 | 7.9° / 8.6° |
| Previous latitude | 2.011 / 1.994 | 1.24 / 1.43 | 10.3° / 12.0° |
| Independent components | 2.088 / 2.104 | 0.80 / 0.87 | 6.5° / 7.3° |
| Direct ERA5 600 hPa diagnostic | 1.612 / 1.672 | 0.68 / 0.74 | 5.3° / 6.6° |

On odd years NW typhoons moved 2.92 m/s west and 2.43 north. The band gives 2.50 west and 2.07 north, recovering westward motion from 1.79 with the previous latitude blend. In the original boxes, odd-year error improved over 1/4 in all six basins. Relative to latitude, NW Pacific and N Atlantic improved while NE Pacific, both Indian basins and Australia / SW Pacific worsened. Australia / SW Pacific rose from 2.12 to 2.71 m/s. At 5–10° the overall odd error rose from 2.24 to 2.71. At ≥20° the rule matches both earlier controls by construction.

### Motion review and remaining work

The registered command took 4.74 s. Input hashes, component identities, seam/year checks, cold reverse replay and every previous observational vector score passed. Raw rows and hashes are under .local/atmosphere/3a/band. For the charts and motion review run `PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.band_evidence_3a2` on those rows. It reads saved paths without running the model.

- Physical / matched had 255 / 111 slow storms and zero loops. Across the 5,063 / 1,580 windows under 2.5° net displacement, 4,691 / 1,418 also had under 2.5° of travel implied by the steering target plus drift. Another 354 / 154 stayed under 2.5° after relaxation. The remaining 18 / 8 travelled at least 2.5° while changing direction. Only five / three storms lacked any weak-target window, each with one borderline displacement of 2.43–2.50°. See local slow.csv.
- [Fast tracks](3a2/band/fast.csv) records the largest excess for each ID relative to its world's fastest 1.1 step in the corresponding absolute latitude bin. 41 physical and 122 matched storms exceeded that reference. The largest excess came at birth on earth40 for 1350537103258431171 at 7.35° latitude, 0.238 / 0.346° per hour against 0.129. These are gameplay flags, not real-world speed limits.
- Recommend physical speed as the next control. It has fewer fast flags and clears the hemisphere spread check, at the cost of more slow storms. Keep the previous latitude comparison visible for its better combined score. The observed errors and the small same-source sample preclude a final freeze. Owner review needed before further experiments. Ocean, spacing, meetings, intensity coupling, game and runtime checks remain outside this trial.

## Owner decision and southwest Pacific diagnosis · 27 December 2026

The owner chose to keep the independent-component band. Same-source coverage and the remaining 3A-2 work stay open. No regional overrides or further tuning approved.

Exploratory decomposition of saved 3a/pairs.csv. Split the original 110–180°E, 8–22°S box at 155°E. Reapply eligibility within each sector by parity, season, original latitude bin and intensity (≥10 fixes, ≥3 IDs). Average eligible pairs directly, positive east. These sectors are diagnostic only. They omit western Australia west of 110°E and the Pacific beyond the date line. Seasonal steering at observed starts is not instantaneous storm motion.

| 155–180°E | Pairs | Observed eastward motion | Model with drift | 850 contribution to model minus ERA5 | 250 contribution |
|---|---:|---:|---:|---:|---:|
| 8–<12°S | 380 | −0.06 | −5.25 | −3.00 | −0.26 |
| 12–<16°S | 962 | −0.29 | −4.85 | −2.80 | −0.84 |
| 16–<20°S | 773 | +1.12 | −3.74 | −1.66 | −1.78 |
| 20–22°S | 312 | +2.20 | −2.63 | −0.73 | −2.76 |

Units are m/s. Last columns use 0.75 × (model850_u − era850_u) and 0.25 × (model250_u − era250_u). Both blends have identical drift. Across 2,427 pairs, the observed mean was +0.51, the model −4.28, the ERA5 blend −0.78 and direct ERA5 600 hPa plus drift +0.07. Of the observations 1,383 moved east, compared with 10 eastward seasonal model targets. This difference illustrates the limits of a seasonal field. The mean bias persists in both DJF and MAM. In odd years the previously reported 5.05 m/s discrepancy is east–west only. The grouped vector error was 5.18 m/s.

The [SPCZ review](https://repository.library.noaa.gov/view/noaa/33006/noaa_33006_DS1.pdf) and [Fiji track study](https://journals.ametsoc.org/view/journals/clim/22/14/2009jcli2880.1.xml) support investigating diagonal convergence and changing large-scale flow. The data do not identify a specific high, ENSO phase, friction coefficient or ridge shift as the cause. [Surface drag](../../tools/atmosphere/fix_1t6d.py) is separate from [level damping](../../tools/atmosphere/model.py). The [FZ overturning term](../../tools/atmosphere/upper_1u.py) uses zonal warmth. Prioritize a longitude-by-latitude comparison of both levels at matched seasons before considering changes to the band.
