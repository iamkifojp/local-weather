# 3A-1 · Steering before tracks

Registered 27 December 2026 against 6a75029. One offline round. The two exploratory looks in [§5](../../IMPLEMENTATION_PLAN.md#typhoon-band) were already known. No motion scores seen. No track integration or refitting.

## Inputs and run

From the root, with the 1C decoder and the normal atmosphere Python environment

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tools/atmosphere/reference_3a -c Release
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.run_3a
```

SHA-256 under .local, in order of use. The full TSVs share seed −1401110502, 590492 tiles each and full coverage. No independent world holdout. [Earth and ERA5 credits](1c-earth-comparison.md#credits) and [NOAA IBTrACS v04r01](../../IMPLEMENTATION_PLAN.md#best-track-decision).

[Input digests](3a-inputs.txt). Use the 1U-2 WorldInput readers and SC+M2+I with FZ on all grids. Full export fields are id, lon, physical lat, belt, kind (L/O/W), winter and summer °C, inland fraction (negative missing), moisture, east flag, biome and elevation in metres, plus average tile size and both displacement arrays. Only O can supply heat, only L makes shores. Require complete IDs. Inland affects local passage only. Earth uses the 1B geography and 1C climate, no source belts, inland loss or simulated births.

## Calendar control

Link unchanged Climate sources. Port TileTyphoons.Calendar including saved half temperatures, rounded depth, open water, local noon seven days earlier (signed cosine, half precision), rate, separation and adjacent-year meetings. No colony grace. Radius 100. Use exported belt at tiles and eight SurfacePosition iterations for centres. Flag round-trip residual over one average tile. These rounded records cannot establish live parity. No Python calendar. Cold reverse-year rebuild must match exactly, including tails. Check ±180° and wrapped differences to 1e−6. Absolute ticks, 2500/hour, 60 days/year. Include prior year survivors and complete tails. Count births in years 0–2. For complete six-hour steps starting in those years report great-circle degrees/hour by absolute starting latitude and median in [10,25). Report birth cohort westward excursion and physical latitude at westernmost sampled point (10/50/90 percentiles).

## Separate scorecards

1. For all six 1E boxes in all four northern seasons, use 1U-2 sea (land ≤ half), cosine area and six fixed upper fractions 0, 1/8, 1/4, 3/8, 5/12, 1/2. Compare component blends with same ERA5 blend and separately with observed 600 hPa. Report vector and scalar speed errors, signed speed bias, both calm shares below 1 m/s, heading MAE and fractions within 45° and over 90° on jointly noncalm area. Rising bands interpolate these weights.
2. IBTrACS main tropical (TS nature), synoptic six-hour pairs, both endpoints 1990–2019, starting centre offshore in a box. Use USA_WIND (one-minute knots, no agency splicing) at start. Proxy strength rises linearly from 0.18 at 34 kt to 0.55 at 64 kt, clipped. Each rising mix goes from 1/8 to one of the four higher fractions. Bilinear seasonal vectors at observed starts plus a common 1 m/s drift (west 0.6, poleward 0.8, multiplied by tanh of absolute latitude / 5°). Compare to great-circle initial displacement / 21600 s at radius 6371 km. No game speed multiplier.
3. Repeat motion with matched ERA5 blends and direct 600 hPa, same drift. Decode level 2 of chunk 2 as in 1C. Diagnostic only.

Group by starting calendar year parity (even choose, odd check), basin, season, absolute latitude below/above 15° and intensity below 34, 34–63, ≥64 kt. Average vectors within groups before errors. Keep sparse rows visible. Rank on mean vector error within each basin weighted by pair count, then equal basins, using groups with ≥10 pairs from ≥3 storms. Prefer fixed unless rising cuts even error ≥10% and improves ≥4 basins. Carry the best two of the chosen family plus fixed 5/12 if distinct. Flag basin-seasons above 2 m/s vector error or 45° mean heading error (both mean speeds ≥1). Descriptive misses guide the next decision. No pass threshold on wind fidelity. Seasonal averages cannot measure individual turns or variety.

Save under .local/atmosphere/3a/ the calendar rows (world, storm, ticks, position, strength, inversion error), pairs and sampled winds, all group means and counts, wind and motion summaries in CSV, seasonal vector maps, input audit, timings and hashes in JSON. Commit aggregate scorecards and maps. Stop for owner review.

## Decision · 27 December 2026

**Take fixed 3/8, 1/4 and 5/12 to owner review.** At 3/8 the model gets the best overall motion on each split, narrowly ahead of 1/4. Keep 1/4 for speed and mature storms. Keep 5/12 as the original 600 hPa starting point. Rising to 3/8 loses 0.27 m/s on selection years, so it fails the improvement rule. Stop here. A lead this small does not establish that 3/8 will give better tracks.

### Motion decides

[Full scores](3a/scores.csv) · [Basin and season](3a/basins.csv) · [Latitude and intensity groups](3a/groups.csv). F means fixed, R rises to the listed fraction. Vector errors below are m/s. Speed bias is predicted minus observed magnitude of the group mean. Angle is in degrees.

| Band | Even | Odd | Odd speed bias | Odd angle |
|---|---:|---:|---:|---:|
| F0 | 3.46 | 3.64 | +1.65 | 46.5 |
| F1/8 | 2.64 | 2.80 | +0.63 | 42.5 |
| F1/4 | 2.16 | 2.33 | −0.34 | 36.6 |
| **F3/8** | **2.15** | **2.27** | −1.13 | 34.6 |
| F5/12 | 2.24 | 2.34 | −1.30 | 36.6 |
| F1/2 | 2.53 | 2.56 | −1.45 | 40.9 |
| R1/4 | 2.45 | 2.62 | +0.18 | 40.0 |
| R3/8 | 2.43 | 2.60 | −0.20 | 40.4 |
| R5/12 | 2.45 | 2.62 | −0.28 | 41.8 |
| R1/2 | 2.55 | 2.69 | −0.38 | 42.0 |

40,745 pairs from 2,311 storms. Eligible groups retained 21,003 of 21,129 even and 19,432 of 19,616 odd pairs. Calendar splitting places 28 cross-year storms in both samples. Both use the same climatology. Errors describe average motion within the boxes only. The strength proxy is an experimental convention.

On the odd years, equal-basin vector errors for 1/4 versus 3/8 were 2.15 versus 2.00 below 34 kt, 2.31 versus 2.21 at 34–63 kt and **2.57 versus 2.66 at ≥64 kt** (5,786 strong pairs). The rising band unnecessarily reduces upper influence on weak storms.

![Odd-year motion errors by season](3a/motion.png)

### Where 3/8 misses and what ERA5 explains

Odd-year ERA5 motion error with the same blend and drift was 1.65 m/s. Direct 600 hPa gave 1.39. A miss common to both wind sources can also reflect seasonal averaging or sampling, so these comparisons cannot isolate a unique cause.

| Region | Flagged northern seasons | Evidence and next question |
|---|---|---|
| NW Pacific | MAM, JJA, SON | SON heading error 53° versus 24° with matched ERA5. Look for missing regional steering around the subtropical high. |
| NE Pacific | JJA | Speed bias −2.18 m/s. Matched ERA5 cuts vector error from 2.38 to 1.48. |
| N Atlantic | JJA, SON, DJF | JJA and SON are slow by 2.98 and 2.70 m/s. Even matched ERA5 misses SON by 2.93. DJF has just 14 eligible pairs. |
| N Indian | MAM, JJA, DJF | JJA headings miss by 100° and 105° with matched ERA5 (40 pairs). MAM also fails both. DJF improves from 3.57 to 1.53 m/s with matched winds. |
| Australia / SW Pacific | DJF, MAM, SON | DJF heading misses by 65° versus 37° with matched ERA5. SON remains above 70° with either source. |
| SW Indian | None eligible above threshold | DJF is close at 1.997 m/s. JJA lacks eligible groups. |

N Atlantic MAM and NE Pacific DJF also lack eligible groups. Australia JJA has only 12 eligible pairs. Apply thresholds before rounding. Any future correction must be shared across planets and regions.

### Wind fidelity alone

[Area scores](3a/wind.csv) use fractions for calm, joint and direction shares. Across the 24 equally weighted box-seasons at 3/8, matched-blend vector error averaged 2.55 m/s, scalar speed error 1.77 and heading error 39.3°. Calm share averaged 22.5% versus 15.1% in ERA5. Against direct 600 hPa the vector error was 2.51. This comparison does not select the band.

[Earth](3a/Earth.png) · [11-dev](3a/11-dev.png) · [earth30](3a/11-dev-earth30.png) · [earth40](3a/11-dev-earth40.png). These maps contrast 1/8 and 5/12 with drift. Earth includes direct 600 hPa with drift. The motion map above shows the leading weight.

### 1.1 reference

[Speed by latitude](3a/speed.csv) · [Spread](3a/spread.csv). All 425 births retained for spread, including storms dying before their nominal bend. The sampled westernmost point need not be a completed turn.

| World | Sources | Rate scale | Births | Median °/h at 10–25° | Westward ° p10 / p50 / p90 |
|---|---:|---:|---:|---:|---|
| 11-dev | 78 | .704 | 132 | .145 | 2.9 / 8.3 / 16.8 |
| earth30 | 137 | .354 | 146 | .142 | 2.8 / 9.0 / 17.9 |
| earth40 | 125 | .402 | 147 | .139 | 2.6 / 9.0 / 17.9 |

Cold reverse rebuild and seam checks passed. Sixteen prior survivors and sixteen following tails. Maximum belt residual 0.037°, no flags. The .NET 10 Release build was clean. The first interpolation call passed both vector components to a scalar reader and stopped before motion scoring. Resumed with per-component sampling, keeping completed control and wind rows. Control took about 1.7 s by file timestamps. Resumed scoring and seasonal maps took 5.53 s. The motion map was drawn from saved aggregates. No retuning, runtime build, game runs, regression scenarios or future-stage checks.

<a id="claude-review"></a>
## Claude Code review · 27 December 2026

**Agree with conditions: carry fixed 3/8, 1/4 and 5/12, but do not treat 3/8 as the leader.** Reviewed `6a75029..3b0b1d1`. No code defect found. The owner accepted all three conditions on 27 December 2026. They are now in the [3A-2 plan](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-conditions).

**Confirmed.** All CSVs and maps reproduced byte for byte in a temporary folder. Separate code rebuilt the 40,745 storm pairs from IBTrACS and recomputed the fixed-band scores from the saved sampled winds. It did not check the wind sampling itself. The calendar port matches the game code, its belt formula matches the exported belts on all 590,492 tiles of each world within 0.002° (export rounding), and its season formula matches RimWorld's. The registered rules do give these three weights.

Reproduce the tables below with the same Python environment:

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.review_3a
```

These are review diagnostics made after both year splits were seen, not registered evidence.

### 1. The near tie hides a large basin trade-off

Resampling whole storms, the overall gap between 1/4 and 3/8 could go either way (−0.05 to +0.08 m/s even, −0.02 to +0.12 odd). Within each basin the winner is clear in both splits. Vector error, m/s, even / odd:

| Basin | 1/4 | 3/8 | Better |
|---|---:|---:|---|
| NW Pacific | 1.52 / 1.68 | 2.36 / 2.50 | 1/4 |
| N Atlantic | 2.71 / 2.42 | 3.42 / 3.14 | 1/4 |
| NE Pacific | 2.36 / 2.25 | 2.21 / 2.11 | 3/8, slightly |
| N Indian | 2.09 / 2.69 | 1.73 / 2.26 | 3/8 |
| SW Indian | 2.12 / 2.37 | 1.68 / 1.82 | 3/8 |
| Australia / SW Pacific | 2.18 / 2.55 | 1.52 / 1.82 | 3/8 |

**The miss table above covers 3/8 only, so its NW Pacific summer and autumn misses are not general.** Error in m/s and heading, even / odd:

| NW Pacific | 1/4 | 3/8 |
|---|---:|---:|
| Summer | 1.03, 9° / 1.39, 11° | 2.00, 19° / 2.36, 22° |
| Autumn | 1.61, 10° / 1.62, 10° | 2.71, 50° / 2.76, 53° |

In autumn north of 15°, 3/8 already moves storms of 34 kt and over slowly east, while the observed averages still head west at 2.0–2.5 m/s. With ERA5 winds the NW Pacific slightly prefers 3/8, so the fault is our 250 hPa wind entering through the weight. In exchange, 1/4 flags more seasons overall (12 / 15 against 11 / 13), mostly in the Indian Ocean and Australia.

**For 3A-2:** list the misses for each carried weight, and judge every correction by basin at both 1/4 and 3/8. A correction that repairs the upper wind in the NW Pacific would remove most of this trade-off.

### 2. Weight and drift must be tested together

Equal-basin error in m/s, even / odd:

| Common drift | 1/4 | 3/8 | 5/12 |
|---|---:|---:|---:|
| None | 2.86 / 2.99 | 2.96 / 3.03 | 3.06 / 3.12 |
| 1 m/s, registered | 2.16 / 2.33 | 2.15 / 2.27 | 2.24 / 2.34 |
| 2 m/s | 1.76 / 1.90 | 1.59 / 1.74 | 1.66 / 1.79 |

At 2 m/s, 3/8 leads clearly and its flagged seasons fall from 11 / 13 to 4 / 7. Much of the reported slowness is therefore the size of the drift. The plan tests each correction alone first. **For 3A-2:** cross the three weights with drifts of 0, 1 and 2 m/s before adding other corrections.

### 3. The bend was not scored

The storm boxes stop at 20–25° latitude, but 1.1 storms turn near 29° and the owner's question is about the turn. The [plan](../../IMPLEMENTATION_PLAN.md#atmosphere-3a) Claude Code wrote chose those boxes, so this is not an execution fault. **For 3A-2:** register a check of average storm motion at 20–35° before relying on any weight there. It needs no download.

### Minor

- Registration and results share one commit, so Git cannot show that the rules came first. Commit the 3A-2 registration separately before scoring.
- The generated-world maps show 1/8 and 5/12, not 1/4 or 3/8. At 5/12 much of the area poleward of about 20–30° exceeds 12 m/s. Map the carried weights in 3A-2 and watch for storms racing away.
