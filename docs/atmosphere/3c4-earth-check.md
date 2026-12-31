# 3C-4 · Final Earth check

## Registration · 28 December 2026

Owner accepted the [corrected 4c reference](3e-earth.md#corrected-4c-comparison--28-december-2026). Keep the corrected code at `e426f2b`, seed, corrected all-Earth climate, edge rules, trails, cancellations and 200/82 attempts. Score once on years 40–59. Use a continuous 20-year run per calendar with 40 days of prior history to include interactions across every internal boundary. The earlier four-year blocks are retained for reproducing corrected 4c. These are new draws on the same climate and against the same observations.

Use 4c's 1990–2019 IBTrACS subset starting at 8° ≤ |latitude| < 20°, through the last 20 kt fix or 336 h. Use 4c month bins and unrounded values. All percentage differences below are absolute percentage points unless relative.

### 36 marks

For each calendar apply the following 17 marks.

- Annual births within 10% relative to observed, except game lower bound 63.70 per year. No crossing of the equator and no birth within 13.5° of a living storm, checked again from finished paths.
- Median and 90th percentile peak wind each within 20% relative. Share reaching 30° within 5 points. Births below 10° within 8 points and in small sea pockets within 6 points.
- Quiet months at most 5% per hemisphere (north Jan–Mar, south Jul–Sep). Southern Jan–Mar within 15 points game and 10 real. Northern Aug–Oct within the exact absolute gap in the accepted tracks on each calendar (about 18.319 and 10.348 points).
- From step 2b, at most 100 m/s maximum, at most 1.5% peaking above 80 m/s, share reaching 55° within 2 points, greater than zero and at most 2.5% reaching 60°, median nonzero wind inside 5° at most 20 m/s. Use both hemispheres. An empty near-equator sample cannot pass.

Also require an identical game repeat and real cancellations at most 15% of raw tries. Any miss stops for owner review. No retuning.

### Review checks

- Rebuild the climate, tile table and birth chances in an empty directory. Reproduce all saved corrected 4c paths and compare both complete new runs with independent runs from the existing cache, including logs. Compare text representations to handle missing sea temperatures.
- Compare year 44 against starts in year 40 and at 0, 1, 5, 10, 20, 30, 38, 40 and 60 days before year 44, same end at year 60 or at least one year of following history. Count missing, added or changed storm IDs and full paths. Report the shortest tested stable warm-up per calendar. This is empirical, not a guarantee for all seeds.
- Check wrapped date-line interpolation, year transitions, tick ages including hour 120, finite wind over missing sea cells, and self versus foreign trail response. Report landfall, geographic and seasonal biases, track roughness and peaks against 4c for context. No new ERA5 run.
- Blind verdict before scores. Randomize four identical maps for year 40 on each calendar and 1990 observed and 1.1 tracks. Show all tracks and birthplace dots. The saved 3C Earth adapter runs 1.1 from observed starts, so it only compares movement. Record the verdict before opening the key. Freeze requires owner acceptance.

## Results · 28 December 2026

**32 of 36 passed. Hold the freeze for owner review.** Registered in `4027a8f` before scoring. The game calendar passed 15/18 and the real calendar 17/18. The three corrected 4c exceptions all met their registered limits. No tuning or rescoring.

[All marks and bounds](3c4/marks.csv) · [Calendar comparisons](3c4/results.json) · [Repeat and restart evidence](3c4/checks.json) · [Runner](../../tools/atmosphere/check_3c4.py)

| Unmet mark | Observed | Corrected 4c | Years 40–59 | Requirement |
|---|---:|---:|---:|---|
| Game births at 8–10° | 13.68% | 20.64% | 24.21% | Within 8 points of observed |
| Game storms reaching 60° | 0.47% | 0.24% | 0 of 1,293 | Above zero through 2.5% |
| Game wind inside 5° | 12.86 m/s | No samples | No samples | Median ≤20 m/s |
| Real-calendar wind inside 5° | 12.86 m/s | No samples | No samples | Median ≤20 m/s |

The strongest evidence against freezing is the concentration near the lower birth boundary. The gap grew to 10.53 points. The high-latitude result concerns a rare event. Three real-calendar storms reached 60°. The two empty wind samples give no estimate of speed. Only 12 observed fixes with wind lie inside 5° in this restricted cohort. The earlier 2b result used a broader set of observed starts. Zero crossings still holds for all 2,702 simulated storms.

| Measure | Observed | Game 4c → new | Real calendar 4c → new |
|---|---:|---:|---:|
| Annual births | 71.17 | 63.70 → 64.65 | 69.10 → 70.45 |
| North Aug–Oct share | 58.94% | 40.62 → 43.85% | 48.59 → 49.67% |
| Peak northern month | Sep | Jul → Jul | Jul → Aug |
| Reaching 30° | 24.73% | 21.04 → 21.42% | 28.15 → 29.52% |
| Median peak, m/s | 33.44 | 30.38 → 30.49 | 32.65 → 33.71 |
| 90th percentile peak, m/s | 66.88 | 56.22 → 57.75 | 60.41 → 62.50 |
| Landfall | 37.71% | 50.39 → 49.50% | 53.26 → 52.09% |
| Northern Indian Ocean | 4.22% | 14.99 → 14.00% | 10.64 → 12.49% |
| Combined northern Pacific | 47.63% | 19.54 → 20.11% | 26.19 → 25.20% |
| South Atlantic births, 65°W to 20°E | 0 | 43 → 43 | 24 → 27 |
| Typical six-hour turn | 8.14° | 1.50 → 1.40° | 1.63 → 1.54° |

Real-calendar reach at 30° passed by 0.21 points. Its northern Indian Ocean excess and Pacific shortfall both grew. Both calendars turned even less than 4c. Turn is the median absolute change between adjacent nonstationary six-hour headings in local longitude and latitude coordinates. Landfall counts storms with a transition to at least half land. The prior ERA5 five-day survival exception stands. No new ERA5 test was run.

### Blind maps

[Verdict recorded before reading scores or key](3c4/verdict.md). From top to bottom, the panels show 1990 observations, real calendar, 1.1 with observed starts, then game calendar. Dark dots mark births. Both new panels improve on the repeated high-latitude paths of 1.1. The real calendar looked closer to observations. Neither recovered the Pacific concentration or irregular turns.

![Four anonymous years of tracks and birthplaces](3c4/blind.png)

### Restart and boundary checks

The cold rebuild reproduced all 1,274 game and 1,382 real-calendar 4c paths. Independent runs with the existing cache reproduced every path and log on both calendars for years 40–59. Finished tracks showed zero spacing violations. Repeating from identical inputs is reliable. Changing the history can change which storms are born.

Year 44 contained 73 game and 63 real-calendar storms in the continuous reference. Entries count missing / added / changed tracks compared with starting in year 40. Changed means a shared ID with any different saved row. Each restart continued through year 45.

| Prior days | Game | Real calendar |
|---:|---:|---:|
| 0 | 3 / 7 / 6 | 0 / 0 / 1 |
| 1 | 5 / 8 / 4 | 0 / 0 / 1 |
| 5 | 0 / 1 / 9 | 0 / 0 / 1 |
| 10 | 2 / 1 / 6 | 0 / 0 / 1 |
| 20 | 0 / 0 / 4 | 0 / 0 / 0 |
| 30, 38, 40, 60 each | 0 / 0 / 0 | 0 / 0 / 0 |

For 3D and 4A, preserve storm and trail history across reloads. The shortest tested warm-ups that matched through all longer tested windows were 30 game days and 20 real days. A 40-day replay worked here but one year cannot establish a universal bound.

- Interpolation matched the great-circle path across 166 / 209 date-line steps and 156 / 27 year transitions (game / real). All ages matched elapsed ticks, including 838 / 946 fixes at 120 hours.
- Wind, position and motion remained finite at 1,486 / 1,857 fixes missing sea temperature, including 64 / 107 with land fraction below one. The growth rule requires finite sea temperature.
- Across the date line, the same storm received zero cooling and drying from its own trail. Another storm received 5.32°C cooling and 0.255 drying six hours later.

### Run record

Run from the repository root with fresh output paths. Local raw tracks, logs, empty-cache rebuild and anonymous key live under `.local/atmosphere/3c4/`. The cold stage prepared inputs only. Scoring used the saved runs once. No generated planets, runtime edits, launch or regression suite.

```sh
export PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages
python3 -B -m tools.atmosphere.check_3c4 cold
python3 -B -m tools.atmosphere.check_3c4 run
# Record docs/atmosphere/3c4/verdict.md before reading key.json or scoring.
python3 -B -m tools.atmosphere.check_3c4 score
```

## Antigravity review · 28 December 2026

**Clear to proceed to 3D-1 — no blocking code or scoring defects found.**

Audited `0615a9d..56d0985` (3C-4, 3C-5, 3C-6) against the registrations, saved pickles, hashes, maps, and unit tests:

- **Reproduced with `0.00e+00` max diff:** all 36 3C-4 marks (`32/36`), cold rebuild matching corrected 4c (`saved_delta = [0, 0, 0]`), byte-for-byte repeat parity, restart deltas, audit checks (`0` errors, `0` spacing violations), blind map key (`["1990", "real", "1.1", "game"]`), both 3C-5 `20°` controls matching 3C-4 byte-for-byte, all 123 3C-6 arm marks (`39/41` on `taper`), `3c6/inputs.sha256` (`11/11`), `3c6/manifest.sha256` (`12/12`), and unit tests (`test_3e`, `test_births_3e`, `test_3c1b`: `12/12`).
- **Key non-blocking finding for 3D-1 and 4A (restart warm-up on 3C-6 `taper`):** 3C-4 tested restart stability only on the old `20°` regional-only run (`30` game / `20` real days). Running the same year-44 restart check on frozen 3C-6 `taper` (`8–25°`) leaks chained wakes at `warm=30/40` (`18/78` game, `1/62` real; max `dlon=0.00006°`, `dlat=0.00005°`, `dv=0.03850 m/s`, `dsea=0.02745 °C`) and `warm=60` (`5/78` game, `1/62` real), reaching `[0, 0, 0]` at `warm=120`. Therefore 3D-1 and 4A reload/eviction determinism must use a derived checkpoint (active storms + wake ledger) rather than assuming a 30–40 day stateless warm-up.
- **Inherited `births_3e.season` merger behavior:** merged tracks truncate at the last six-hour fix `<= when` with `reason == ""` (`54/14` in 3C-4; `83/22` in 3C-6 `taper`, `0` unsettled contacts). Forecasts must keep wake ledgers strictly causal (`seg_tick <= issue_tick`) and handle `reason == ""` merged endings explicitly.
- **Minor hygiene notes (no action needed):** `check_3c4.py` was committed with scoring (`328a7e2`) rather than registration (`4027a8f`), though the registered prose matches the 36 marks; `births_3e.prepare()` omits `formation_3c1b.py` from its cache key and defaults to `20°` (bypassed by `trial_3c6.py`); and all 6 `real-taper` near-equator wind fixes come from one weakening storm (`18282188332050773084`).
