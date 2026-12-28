# 3E · Calibrate typhoons on Earth

**Owner decision · 28 December 2026.** Calibrate every typhoon rule with Earth typhoons as the benchmark. Then test the finished model on a default Planetsmith world. Use the value checker last, to adjust that outcome. Later the same day the owner moved the Planetsmith test to [the end of the whole project](../../IMPLEMENTATION_PLAN.md#planet-calibration-last), so recommendations below to run it next are superseded.

**Closed · 28 December 2026.** The owner accepted step 4c with its three misses. The rules go to a [final Earth check by Antigravity](../../IMPLEMENTATION_PLAN.md#atmosphere-3c-4) before they are frozen. This replaces easing world values now, and Earth scores are no longer "information only" for typhoons.

One thing is tuned at a time.

| Step | Tune | Hold fixed |
|---|---|---|
| 1 | Storm strength, on observed tracks with real conditions | Path, birth |
| 2 | Steering, on observed births with real winds | Strength |
| 3 | Our Earth model's own sea temperature and winds in the tropics | Storm rules |
| 4 | Birth places, birth rate, cancelled crowded births | Everything above |

**Benchmark.** 2,779 IBTrACS storms, 1990–2019, to the last fix of 20 kt or more. "Past 30°" for observed storms is 31% overall, 57% in the N Atlantic, 38% in the NW Pacific and 5% in the NE Pacific. The target is this pattern by ocean, not a majority everywhere.

## Why real conditions

Median conditions at the observed storm positions over sea:

| Latitude | Sea, °C: our Earth model / ERA5 | Shear, m/s: our Earth model / ERA5 |
|---|---:|---:|
| 5–10° | 24.1 / 28.7 | 7.1 / 4.9 |
| 10–15° | 26.0 / 28.6 | 8.1 / 4.5 |
| 15–20° | 25.8 / 28.3 | 10.6 / 6.1 |
| 20–25° | 26.4 / 27.9 | 13.1 / 7.8 |
| 25–30° | 27.1 / 27.6 | 16.8 / 7.6 |
| 30–35° | 27.4 / 26.3 | 18.6 / 8.1 |

Our Earth model is too cold where typhoons are born and too windy aloft. Rules fitted to it would hide those errors, so step 1 uses the ERA5 monthly climate already saved for 1C and 1D. Moisture stays modelled, rescaled for the real sea temperature.

## Step 1 · Strength, registered before the held-back years

Nine global numbers are fitted on even years (1,402 storms). Odd years are scored once. The search and its even-year results were seen first, and the choice was made on them.

`warm 20.76, cool 22.19, width 13.12, grow 114.7, cold .0019, tear .0194, settle .0127, top 125.8, spread 3.839`

- `top` is the wind supported at 32 °C, `warm` at 26 °C, reaching zero at `cool`. `grow` is hours to close most of the gap. `settle` is loss of wind above what the sea supports. `spread` widens the difference between storms. The others keep their 3C-2 meaning.

**Marks on odd years, real conditions, observed tracks:** past 30° within 5 points overall and 10 points in each ocean with 50 or more storms; alive at 48, 120 and 240 h within 5 points; median and 90th percentile peak wind within 15%; mean error in 24 h wind change at most 2.5 m/s and below the 3C-2 rules; the land cutoffs still hold. A miss stops step 1 for the owner.

**Known limits.** Observed tracks stop when the real storm ends, so past 30° and survival can only fall short here. Storms that stay too strong show up in the end wind instead, which was 23 against 15 m/s on even years. Monthly climate has no daily weather, which ends some real storms.

**Then, for information,** the chosen rules run on free-moving storms from all observed births, with both our Earth model and ERA5 conditions. This shows what steps 2 and 3 must fix.

```sh
export PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages
python3 -B -m tools.atmosphere.bench_3e
python3 -B -m tools.atmosphere.calibrate_3e fit
python3 -B -m tools.atmosphere.calibrate_3e test
python3 -B -m tools.atmosphere.run_3e
```

## Step 1 results · 28 December 2026

**All 15 marks pass on the held-back years.** Registered at `1f93a59`. One unit test failed at that commit because it applied the 60 m/s land cutoff to a 75 m/s storm. The test was corrected before scoring and no rule changed. [Marks](3e/strength-marks.csv), [maps](3e/earth.png).

| Odd years, observed tracks, real conditions | Observed | 3C-2 rules | New rules |
|---|---:|---:|---:|
| Alive past 30° | 30.1% | 29.1% | 28.0% |
| Alive at 120 h | 63.9% | 61.4% | 60.4% |
| Median peak wind, m/s | 33.4 | 36.6 | 32.8 |
| Strongest tenth, m/s | 64.3 | 47.3 | 64.3 |
| Mean error in 24 h wind change, m/s | | 3.3 | 1.8 |

Past 30° was already right with the 3C-2 rules. What the fit improved is how strong storms get and how fast they change.

### Free-moving storms, all years, for information

These choose their own paths from the observed births, with trails. [Rows](3e/free.csv).

| | Observed | Real conditions | Our Earth model |
|---|---:|---:|---:|
| Alive past 30°, all | 30.5% | 31.2% | 28.7% |
| NW Pacific | 38% | 37% | 36% |
| N Atlantic | 57% | 74% | 60% |
| NE Pacific | 4% | 5% | 6% |
| SW Indian | 30% | 36% | 18% |
| SW Pacific | 28% | 8% | 17% |
| Australia | 8% | 0% | 3% |
| Median peak wind, m/s | 33 | 31 | **17** |
| Strongest tenth, m/s | 64 | 61 | **33** |
| Median life, h | 150 | 192 | 162 |
| Reach the 336 h limit | 5% | 19% | 25% |
| Make landfall | 38% | 47% | 38% |
| Cross the equator | 0 | 2 | 23 |

- **With real conditions the storms behave much like real ones.** Zonal speed is within about 0.6 m/s of observed at every latitude band. Poleward speed is 0.7 m/s too slow past 20°.
- **Our Earth model is now the largest error.** Its cold tropical sea and strong shear halve typhoon strength. It also causes most equator crossings: 23, against 2 with real conditions.
- **Still wrong:** the SW Pacific and Australia fall well short, storms live too long, and N Atlantic reach is too high. Real storms past 30° also travel further poleward than ours.
- **Weak storms still grow too fast,** 7.6 against 3.6 m/s a day at 8–20°, and storms end too strong, 23 against 15 m/s. Monthly climate has no daily weather to stop them.

### Recommendation

Accept the new strength rules. Do step 3 before step 2, because our Earth model's tropics cause a larger error than steering. That means correcting its tropical sea temperature and shear, which would reopen frozen parts for typhoons only and needs the owner's approval. Generated worlds use the same climate code, so they may share these errors. That has not been tested.

## Steps 1b and 3 · Registered 28 December 2026

**Owner decision.** Step 1 is accepted. Correct the tropical sea and wind shear against real data for typhoons, then report how much the wind model changes. The owner also saw that our storms stop near 45° while a few real ones pass 60°. The mod's Earth data matters less, since every planet will later pass through a value checker.

**What was found first.**

- The mod's Earth gives open sea at 25–40° a median of about 9 °C in winter and 28 °C in summer. Its tropical sea is 22.7 °C against 27.1 °C real.
- **Two faults are ours.** The ocean layer cools the whole tropical belt by about 1.4 °C, where it should only move heat along it. With real temperatures the unchanged wind model has *more* shear at low-latitude storm positions, 11.4 m/s against 4.4 real (7.6 with the mod's temperatures). The mod's cold tropics had hidden this.
- **The 45° cutoff is ours.** Past 40° our storms lose 14 m/s a day against 4 observed. The change into a mid-latitude storm almost never starts.

**Changes, for typhoons only.** Everyday sea temperature and wind stay as frozen.

| Change | Rule | Fitted on |
|---|---|---|
| Real temperatures | ERA5 sea and air replace the mod's Earth input | none |
| Level sea | Remove the belt average from the ocean layer | none |
| Upper wind | Over sea from 25 to 30 °C, push the 250 hPa wind west by up to 5 m/s and remove up to 30% of shear | Northern ocean cells |
| Mid-latitude change | `turn 3` per day over cool sea poleward of 25°, keeping up to `north 30` m/s | Even years |

The nine accepted strength numbers do not change. Southern cells were seen while choosing the upper wind form, so they are only a partial check: their error falls slightly.

**Marks on odd years, observed tracks:** past 40, 45 and 50° within 2 points; 24 h wind change at 40–60° within 3 m/s in each class with 30 or more cases; past 30°, survival and peaks keep their step 1 limits; land cutoffs hold. Free-moving storms are reported with each change added in turn. A miss stops for the owner.

```sh
python3 -B -m tools.atmosphere.winds_3e
python3 -B -m tools.atmosphere.calibrate_3e north
python3 -B -m tools.atmosphere.run_3e second
```

## Steps 1b and 3 results · 28 December 2026

**All 11 marks pass on the held-back years, but equator crossings got worse.** Registered at `fb9c722`. The upper wind numbers were corrected at `326ce96` before scoring, because the first set had been fitted on a version with only the tropical sea replaced. [Marks](3e/north-marks.csv), [maps](3e/earth-second.png), [free storms](3e/free-second.csv).

### How much real temperatures change the wind model

Average error against ERA5 over open sea, m/s. The wind model itself is unchanged. [All rows](3e/winds.csv).

| | Surface | 850 hPa | 250 hPa | Sea, °C |
|---|---:|---:|---:|---:|
| Tropics 5–20°, mod temperatures | 2.8 | 3.1 | 5.6 | 4.4 |
| Tropics, real temperatures | 2.7 | 3.1 | 6.1 | 1.7 |
| 20–35°, mod | 2.6 | 2.4 | 7.7 | 4.7 |
| 20–35°, real | 2.7 | 2.5 | 7.6 | 2.4 |
| 35–60°, mod | 2.1 | 3.7 | 7.0 | 7.4 |
| 35–60°, real | 2.2 | 3.7 | 6.3 | 1.9 |

Everyday surface and 850 hPa winds barely move. Only the 250 hPa wind responds, slightly worse in the tropics and better in mid-latitudes. The sea column is before the level-sea correction, which brings the tropical average from 25.4 to 26.9 °C against 27.1 real.

### Free-moving storms, each change added in turn

| | Observed | Mod temperatures | Real temperatures, level sea | Plus upper wind | ERA5 sea and wind |
|---|---:|---:|---:|---:|---:|
| Median peak wind, m/s | 33 | 18 | 28 | **32** | 31 |
| Strongest tenth, m/s | 64 | 33 | 60 | 71 | 61 |
| Past 30° | 30.5% | 29.0% | 40.7% | **33.3%** | 35.0% |
| Past 45° | 5.3% | 9.5% | 8.6% | 8.0% | 8.0% |
| Past 50° | 2.4% | 6.2% | 4.1% | 4.1% | 3.7% |
| NW Pacific past 30° | 38% | 36% | 67% | 46% | 39% |
| N Atlantic past 30° | 57% | 60% | 63% | 57% | 74% |
| SW Pacific past 30° | 28% | 17% | 69% | 31% | 30% |
| Reach the 336 h limit | 5% | 32% | 34% | 29% | 34% |
| Make landfall | 38% | 41% | 39% | 52% | 53% |
| **Cross the equator** | 0 | 23 | 47 | **83** | 2 |

All four model columns include the mid-latitude change.

- **The 45° cutoff is gone.** The furthest storm reaches 71°, as in the observed record. Slightly too many now pass 45 and 50°.
- **Crossings most likely come from our low-level wind near the equator.** This is not yet tested by replacing that wind alone. Most start in the western Pacific at 3–7°N. Along those tracks our 850 hPa wind blows 3.2 m/s toward the equator where ERA5 has none. Both corrections remove eastward or poleward upper flow that had been hiding this. ERA5 winds give 2 crossings under the same storm rules.
- **Storms last too long.** About 30% reach the 14-day limit against 5% observed, even with ERA5 conditions, so this belongs to the storm rules. The mid-latitude change made it worse: under ERA5 conditions the share was 19% before it and 34% after, and median life rose from 192 to 222 h against 150 observed.
- **Landfall is too high,** 52% against 38%, and the strongest storms are about 10% too strong.

**Limits of the test.** The odd years had already been scored once in step 1, and the first look at the 45° cutoff used all years. The numbers were fitted on even years only, but this is weaker than a fresh test. The marks use observed tracks, so they do not cover crossings, landfall or the age limit of free-moving storms.

### Recommendation

Accept the mid-latitude change and the typhoon-only sea and upper wind corrections as the working Earth setup. They are not ready for generated worlds until crossings are fixed. Step 2 should start with the 850 hPa wind near the equator, for typhoons only, and then storm lifetime.

## Step 2 · Equator wind, poleward motion and lifetime, registered 28 December 2026

**Owner decision.** Steps 1b and 3 are accepted, with crossings, long lives and landfall left open for this step.

**The cause of the crossings is confirmed.** On the 569 storms born below 10°, one part of our wind was replaced with ERA5 at low latitudes.

| Replaced below about 20° | Crossings |
|---|---:|
| Nothing | 85 |
| Low-level east–west | 104 |
| High-level, both parts | 36 |
| Low-level, both parts | 13 |
| **Low-level north–south** | **8** |
| Everything | 2 |

**Two more faults.**

- At observed positions with ERA5 winds, our steering is too slow poleward beyond 17°: 0.6 m/s at 20–25°, 1.3 at 25–35° and about 3 at 35–40°. Even and odd years agree. Below 15° it is 0.6–1.1 m/s too fast. That part is left alone, because slowing it could bring crossings back.
- Storms live too long. The earlier survival marks could not show this, because observed tracks stop when the real storm ends. This step scores our own free-moving tracks instead.

**Changes, for typhoons only.** The nine accepted strength numbers do not change.

| Change | Rule | Fitted on |
|---|---|---|
| Equator wind | Keep 10% of the north–south 850 hPa wind at the equator, rising to all of it at 12° | Northern sea cells. Error 1.86 to 0.93 m/s, and 1.77 to 1.26 on Southern cells |
| Poleward motion | Add 0.14 m/s per degree beyond 17°, up to 3 m/s | All observed positions, so not held back |
| Passing weather | `gust 13.5` adds slow seeded shear changes, since monthly climate has no daily weather | Even years |
| Ageing | Support halves at about 370 h, varying by storm (`span 370, vary .6, wane .05`) | Even years |
| Mid-latitude storms | `turn 1.5`, was 3. Support then fades over `spent 16` h | Even years |

Even-year result on long-lived ERA5 paths: alive at 120, 192, 240 and 288 h is 66, 35, 21 and 11%, the same as observed. Peaks come out 12–17% low. Refitting all strength numbers corrects the peaks but makes weak storms grow 10.5 m/s a day against 3.9 observed, so that was rejected.

**Marks on odd years, free-moving storms.** With ERA5 conditions: alive at 120 and 240 h, reaching 336 h and past 30° within 5 points, past 45° within 3, median and 90th percentile peak within 20%. With our corrected Earth the same, with 7 points in place of 5, and at most 10 crossings over all years. Landfall is reported only. The odd years have been scored in earlier rounds, so this is a check on new rules, not a fresh test. A miss stops for the owner.

```sh
python3 -B -m tools.atmosphere.run_3e paths
python3 -B -m tools.atmosphere.run_3e third
```

## Step 2 results · 28 December 2026

**13 of 15 marks pass. Two miss, so step 2 stops for the owner.** Registered at `032d41c`, scored once, nothing retuned. A reporting bug crashed the marks table after the storms were saved. It was fixed and the saved storms rescored. [Marks](3e/life-marks.csv), [maps](3e/earth-third.png), [rows](3e/free-third.csv).

- **Miss: equator crossings.** 17 of 2,921 against a limit of 10, down from 85 before this step (83 among the 2,779 storms with a usable observed end).
- **Miss: alive at 120 h with ERA5 conditions.** 7.3 points too many against a limit of 5. With our corrected Earth it is 3.3 too few, which passes.

| Free-moving storms, all years | Observed | Before | Our Earth now | ERA5 conditions now |
|---|---:|---:|---:|---:|
| Median life, h | 150 | 180 | 138 | 162 |
| Alive at 240 h | 19.6% | | 19.2% | 22.2% |
| Reach the 336 h limit | 5.2% | 28.6% | 6.0% | 7.2% |
| Past 30° | 30.5% | 33.3% | 33.6% | 34.6% |
| Past 45° | 5.3% | 8.0% | 7.4% | 7.9% |
| Past 50° | 2.4% | 4.1% | 1.5% | 1.1% |
| Median peak, m/s | 33 | 32 | 29 | 29 |
| Strongest tenth, m/s | 64 | 71 | 63 | 55 |
| Make landfall | 38% | 52% | 47% | 46% |
| Cross the equator | 0 | 83 | 17 | 1 |

### What is left

- **Storms are far too strong near the equator.** Within 5° our median wind is 34 m/s against 13 observed, and the strongest hundredth is 91 against 33. The rules ignore latitude, but a storm needs the Earth's rotation to organise, and that vanishes at the equator. 16 of the 17 crossings were born within about 5° of it, and many cross at 50 m/s or more.
- **The very strongest storms are too strong.** The record is 118 m/s against 95 observed, and 3.2% exceed 80 m/s against 0.45%.
- **A northern cutoff is back, now near 55°.** The furthest storm reaches 54.8°, against 71° before this step and in the full observed record. The likely cause is the 16 h fade of mid-latitude storms (`spent`). No mark covered this, which was a gap in the registration.
- Landfall is still high, also with ERA5 conditions. NW Pacific storms pass 30° too often (49% against 38%), and Australian ones never do.
- On generated worlds no accepted birth lies below 5.5°, so crossings should be rarer there. This has not been tested.

### Recommendation

Keep these rules and add one: storm support fades to nothing between about 8° and the equator, with a ceiling near the observed record. Let a few mid-latitude storms last longer, with a mark for storms past 55 and 60°. Then score crossings, peaks and reach once more. After that, step 4: cancel crowded births and raise the birth rate.

## Step 2b · Equator, ceiling and far north, registered 28 December 2026

**Owner decision.** Step 2 is kept, with its two misses recorded. Run one short round on what it left. The accepted strength numbers and the step 2 wind rules do not change.

| Change | Rule |
|---|---|
| Equator | Support fades below 6° latitude and reaches nothing at the equator (`spin 6, curl 2.8`) |
| Ceiling | Support bends over from 78 m/s and never passes 108 (`peak 108`). Real storms rarely reach their support, so the strongest comes out near 90 |
| Far north | Storms that live longer also last longer after the mid-latitude change (`carry 1.5, turn .9, spent 13`) |

Fitted on even years along the long-lived ERA5 paths. Past 55 and 60° is 1.5 and 0.6% against 1.6 and 0.7% observed. The strongest storm is 90 m/s against 88. Typical wind within 5° of the equator is 14 m/s against 13. Lifetimes barely move. The strongest tenth is 52 m/s against 64, slightly lower than before.

**Marks on odd years, free-moving storms.** All 15 from step 2 again, unchanged. Alive at 120 h with ERA5 conditions missed last time and nothing here aims at it, so it may miss again. New, for ERA5 conditions and our corrected Earth: past 55° within 2 points; some storms past 60° but at most 2.5%; strongest at most 100 m/s; at most 1.5% above 80 m/s; typical wind within 5° of the equator at most 20 m/s. Landfall is reported only. A miss stops for the owner.

```sh
python3 -B -m tools.atmosphere.run_3e fourth
```

## Step 2b results · 28 December 2026

**24 of 25 marks pass, and no storm crosses the equator.** Registered at `17c7745`, scored once, nothing retuned. [Marks](3e/edge-marks.csv), [maps](3e/earth-fourth.png), [rows](3e/free-fourth.csv).

- **Miss: alive at 120 h with ERA5 conditions,** 7.1 points too many against a limit of 5. Step 2 missed the same mark by a similar amount. With our corrected Earth it is 4.2 too few, which passes.

| Free-moving storms, all years | Observed | Step 2 | Our Earth now | ERA5 conditions now |
|---|---:|---:|---:|---:|
| Cross the equator | 0 | 17 | 0 | 0 |
| Typical wind within 5° of the equator, m/s | 13 | | 15 | 14 |
| Strongest storm, m/s | 95 | 118 | 86 | 89 |
| Above 80 m/s | 0.4% | | 0.5% | 0.1% |
| Past 50° | 2.4% | 1.5% | 3.6% | 3.6% |
| Past 55° | 1.3% | 0 | 1.6% | 1.8% |
| Past 60° | 0.6% | 0 | 1.0% | 1.0% |
| Past 30° | 30.5% | 33.6% | 33.2% | 34.6% |
| Median life, h | 150 | 138 | 138 | 162 |
| Median peak, m/s | 33 | 29 | 29 | 28 |
| Strongest tenth, m/s | 64 | 63 | 57 | 53 |
| Make landfall | 38% | 47% | 47% | 46% |

### What is left

Landfall by ocean, share of storms:

| | Observed | Our Earth | ERA5 conditions |
|---|---:|---:|---:|
| SW Pacific | 23% | 76% | 32% |
| N Indian | 72% | 94% | 93% |
| SW Indian | 20% | 39% | 31% |
| N Atlantic | 32% | 50% | 44% |
| NW Pacific | 62% | 75% | 69% |
| Australia | 57% | 65% | 73% |
| NE Pacific | 15% | 10% | 29% |

- The largest gap is the SW Pacific. ERA5 winds bring it close, so our winds there are the likely cause. The other oceans stay high with ERA5 too, which points to our steering.
- On the maps our tracks are smoother and more alike than real ones, which wander, stall and loop.
- Storms peak 10–15% too weak. Australian storms never pass 30° (8% observed) and NW Pacific ones do so too often (48% against 38%).

### Recommendation

Accept this as the Earth typhoon rules. Landfall and track variety are weaknesses, not blockers: the owner has said missing coasts is fine. Move to step 4: cancel births too close to a living storm and raise the birth rate to cover them. Then test on a default Planetsmith planet, and the value checker last.

## Step 4 · Births, registered 28 December 2026

**Owner decision.** Step 2b is accepted as the Earth typhoon rules. Now cancel births too close to a living storm and raise the rate to cover them.

**What was found first.**

- The spacing rule already cancels a birth within 13.5° of a living storm, but nothing replaced it. The accepted 3C-1b worlds lose 25–35% of births that way and keep 39–45 a year. The rule is realistic: 7% of real storms form that close to a living one.
- The softened contrast from 3C-1b spreads births too evenly over oceans and seasons. Its pattern score by region and month is 0.44, where the other half of the real record scores 0.95.
- Our storms start only at 8–20° latitude. The real Earth has 71 births a year there and 97 in all.

| Change | Rule | Fitted on |
|---|---|---|
| Where and when | Chance rises with sea temperature above 26 °C, moisture and low-level spin, and falls with shear (`WARM .57, SHEAR .92, SPIN .58, MOIST .97`) | Real births by region and month, even years. Score 0.62, and 0.61 on odd years |
| Cancel | Births run in time order. One within 13.5° of a storm alive at that moment is cancelled. A storm that has merged blocks nothing | none |
| Rate | 150 births tried a year on Earth in the game's 60-day year, 80 on a real calendar | Years 1–5, to leave about 71 |

Air pressure and passing lows no longer affect the chance, because the fit gave pressure no weight.

**Why two calendars.** The game year is 60 days, so storms are about six times as crowded as on Earth. The real calendar tests the rules against nature. The game calendar shows what players get. Going further, to 97 births in a game year, needs about 280 tries, and trails then cut the typical peak from about 31 to 27 m/s.

**Marks, years 6–25, not looked at before.** On both calendars: births within 10% of 71 a year; no birth within 13.5° of a living storm, rechecked from the finished tracks; no equator crossings; median and 90th percentile peak within 20%. Real calendar: past 30° within 5 points of the 24.7% of real storms born at 8–20°, and at most 15% of tries cancelled. Game calendar: at least 15% past 30°, since sizing gave 16–21%, and an identical repeat run. Births by ocean and hemisphere are reported only. A miss stops for the owner.

```sh
python3 -B -m tools.atmosphere.births_3e
```

## Step 4 results · 28 December 2026

**All 14 marks pass, after one scoring error was fixed.** Registered at `760ed4b`, scored once on years 6–25, no rule changed. The identical-repeat mark first read as a miss, because sea temperature over land is blank and a blank never equals itself. A full rerun compared 2,821 storms and 83,955 rows and found no other difference. The comparison was corrected and the table regenerated with the same storm results. [Marks](3e/births-marks.csv), [maps](3e/births.png), [rows](3e/births.csv).

| Storms born at 8–20° | Real | Ours, real calendar | Ours, game calendar |
|---|---:|---:|---:|
| Tried a year | | 81.8 | 149.3 |
| Cancelled, too close to a living storm | | 7.8 | 59.5 |
| Stopped by an earlier storm's trail | | 2.1 | 20.5 |
| **Born a year** | 71.2 | 71.8 | 69.2 |
| Born too close to a living storm | 7%* | 0 | 0 |
| Median life, h | 156 | 162 | 156 |
| Past 30° | 24.7% | 22.4% | 18.0% |
| Median peak, m/s | 33 | 33 | 30 |
| Strongest tenth, m/s | 67 | 60 | 58 |
| Cross the equator | 0 | 0 | 0 |

\* Of all real births, at any latitude.

The accepted 3C-1b worlds had 39–45 births a year.

### What is left

| Share of births | Real | Real calendar | Game calendar |
|---|---:|---:|---:|
| At 8–10° latitude | 14% | 35% | 41% |
| In small sea pockets, 4.5% of the eligible sea | 15% | 23% | 24% |
| South Atlantic | 0% | 2% | 4% |
| Northern Hemisphere | 72% | 53% | 54% |
| NW Pacific | 26% | 15% | 12% |
| NE Pacific | 22% | 9% | 8% |

- **Births hug the edge nearest the equator.** The chance ignores latitude, so the warmest water wins. Real births peak at 12–16°, where the Earth's rotation helps more. Starting this low also leaves less time to pass 30°.
- **Small pockets get too many.** Each 10° region has a rate that ignores how much open sea it holds, so a small bay counts as much as open ocean. This rule dates from 3C-1.
- The hemisphere and ocean shares partly come from our Earth climate. No single factor corrected them in the fit.
- On the game calendar, trails from more frequent storms explain about half of the drop past 30°.

### Recommendation

Keep the cancelling, the rate and the new chances. Run one short round, 4b: let the chance grow with latitude from 8° to about 14°, and weigh each region by its open sea. Both rules use no Earth coordinates, so they carry over to generated worlds. Then test on a default Planetsmith planet.

## Step 4b · Birthplaces, registered 28 December 2026

**Owner decision.** Step 4 is kept. Run one short round on where storms start. Cancelling, the four fitted chances and the rates (150 tries on the game calendar, 80 on the real one) do not change.

| Change | Rule |
|---|---|
| Latitude | The chance grows from almost nothing at 8° to full at 17° (`LOW 8, HIGH 17, RISE .7`). It uses real latitude, not climate belt, because the planet's rotation sets it |
| Open sea | A region counts by its share of open sea to the power 0.41, so a small bay no longer matches open ocean (`OPEN .41`) |

Fitted on even years by region, 1.5° of latitude and month. The pattern score rises from 0.30 to 0.47, and from 0.24 to 0.39 on odd years. The other half of the real record scores 0.65. Refitting all eight numbers adds only 0.02, so the first four stay. Neither rule uses Earth coordinates.

**Marks, years 6–25.** Sizing used years 1–5 only. Years 6–25 were scored in step 4 under other birth rules, so they are not new, but these births are. All step 4 marks again, with the game calendar's past 30° tightened to within 5 points of real. New, on both calendars: births at 8–10° within 8 points of real, and births in small sea pockets within 6 points. Births by ocean and hemisphere are reported only. A miss stops for the owner.

## Step 4b results · 28 December 2026

**All 18 marks pass.** Registered at `c5fe8c0`, scored once, nothing retuned. [Marks](3e/births-4b-marks.csv), [maps](3e/births-4b.png), [rows](3e/births-4b.csv).

| Storms born at 8–20° | Real | Real calendar, step 4 | Real calendar, now | Game calendar, step 4 | Game calendar, now |
|---|---:|---:|---:|---:|---:|
| Born at 8–10° | 13.7% | 35.1% | 16.5% | 40.7% | 20.1% |
| Born in small sea pockets | 13.4% | 22.6% | 13.3% | 24.2% | 15.8% |
| Born a year | 71.2 | 71.8 | 70.5 | 69.2 | 66.3 |
| Cancelled a year | | 7.8 | 8.3 | 59.5 | 61.1 |
| Past 30° | 24.7% | 22.4% | 28.1% | 18.0% | 21.3% |
| Median peak, m/s | 33 | 33 | 32 | 30 | 30 |
| Strongest tenth, m/s | 67 | 60 | 59 | 58 | 56 |
| Cross the equator | 0 | 0 | 0 | 0 | 0 |

The step 4 pocket shares were measured slightly differently for real storms (15.2%, which also counted births outside our regions).

The two new marks use the same real births the rules were fitted to, and years 6–25 are fresh random draws, not new observations. The independent evidence is the odd-year pattern score, 0.24 to 0.39.

### Checked after scoring: seasons and clusters

No mark covered birth timing. The saved births show a flattened season, worst on the game calendar. Share of each hemisphere's births:

| | Real | Real calendar | Game calendar |
|---|---:|---:|---:|
| North, busiest three months | 60% | 49% | 42% |
| North, quietest three months | 1% | 5% | 10% |
| South, busiest three months | 69% | 56% | 44% |
| South, quietest three months | 1% | 5% | 12% |

The chances are already too flat on the real calendar. The game calendar flattens them further. The likely reason is that cancelling and trails remove most births when storms are most frequent, which has not been tested on its own.

| Share of births | Real | Real calendar | Game calendar |
|---|---:|---:|---:|
| North Indian Ocean | 4.2% | 10.2% | 12.8% |
| of which Arabian Sea | 1.8% | 6.1% | 7.3% |
| Outside the seven named basins | 19.8% | 30.6% | 36.7% |
| South Atlantic | 0% | 1.6% | 2.9% |

Clusters remain on the maps in the Arabian Sea and Bay of Bengal. The open-sea rule fixed the total for small pockets, not these.

### Known weaknesses

- Off-season births are too common, as above.
- The Northern Hemisphere gets 53–54% of births against 72%. The NE Pacific gets 7–8% against 22% and the NW Pacific 14–18% against 26%. Our Earth climate probably contributes. That is not tested.
- Peaks are 5–16% weak, tracks are smoother than real ones and landfall is high.

### Recommendation

Keep these birthplace rules, then run one more short round, 4c, to sharpen the season, with a mark for off-season births on both calendars. After that, close Earth calibration and run the finished rules on a default Planetsmith planet. Its base rate should be the Earth value per area of open sea, so warmer or wetter planets get more storms and cold ones fewer. The yearly cap is still to be chosen from that result.

The saved `11-dev` world is the candidate. Its [50% version](../STORM_FIXTURES.md) is recorded with normal sliders and default Planetsmith settings. Confirm that the full-planet export used the same settings before relying on it.

`births_3e.py` now runs step 4b. Step 4 reproduces at `269c76e`.

## Step 4c · Season, registered 28 December 2026

**Owner decision.** Step 4b is kept. Run one round on the season.

**Cause.** The chances peak about a month before real births and keep a small tail in quiet months. On the game calendar, crowding then removes most of the peak season and few of the quiet months, which flattens the year.

| Change | Rule |
|---|---|
| Delay | Births follow the sea and air of 2 game days earlier, about 12 real days (`LATE 2`) |
| Season | Each patch's chance is multiplied by its share of its own best day of the year, to a power (`SHARP`): 0.5 on the real calendar, 1.0 on the game calendar to offset crowding |
| Rate | 200 tries on the game calendar, 82 on the real one, to keep the number of births |

A patch with no season is unchanged, so worlds without seasons are not given one. The delay and the 0.5 are the best on even years by region and month: 0.66 to 0.73, and 0.62 to 0.68 on odd years. The game value and the rates were sized on years 1–5 and 30–39.

**Marks, years 6–25.** All step 4b marks again. New: births in Earth's quiet months (January–March north, July–September south) at most 5% on both calendars. Births in the busy months (August–October north, January–March south) within 10 points of real on the real calendar and 15 on the game calendar, where sizing showed crowding still trims the peak.

**Known risk.** Sizing gave 31% past 30° on the real calendar, above the existing limit of 29.7%. The mark is not loosened. Years 6–25 were scored before under other birth rules. A miss stops for the owner.

## Step 4c results · 28 December 2026

**23 of 26 marks pass. Quiet months are now quiet, but three marks missed.** Registered at `107d861`, scored once, nothing retuned. [Marks](3e/births-4c-marks.csv), [maps](3e/births-4c.png), [rows](3e/births-4c.csv).

| Share of each hemisphere's births | Real | Real calendar, 4b | Real calendar, now | Game calendar, 4b | Game calendar, now |
|---|---:|---:|---:|---:|---:|
| North, January–March | 1.3% | 7% | 2.7% | 10% | 1.8% |
| South, July–September | 1.0% | 5% | 2.7% | 13% | 3.9% |
| North, August–October | 58.9% | 40% | 48.5% | 33% | 41.1% |
| South, January–March | 68.8% | 52% | 63.1% | 40% | 57.1% |

The 4b columns add rounded months, so they are good to about one point.

| Missed mark | Result | Limit |
|---|---:|---:|
| Game calendar, births a year against real | 63.4, 11% low | 10% |
| Game calendar, northern busy months | 17.8 points low | 15 |
| Real calendar, northern busy months | 10.4 points low | 10 |

- **The northern peak is still about a month early.** Ours peaks in July–August, real storms in August–September. Our births in July–September are 54% on the game calendar and 57% on the real one, against 60%.
- **The busy-month limits were set on a different measure.** Sizing used the busiest three months whenever they fell, and the mark used fixed months, so the sizing did not show this miss.
- **Births a year** missed by under one storm. Sizing gave 65 with sampling noise.
- The flagged risk did not happen: 28.2% pass 30° on the real calendar against a limit of 29.7%. The game calendar gives 20.4%.
- Off-season births fell without weakening storms: the median peak is 30 m/s on the game calendar and 33 on the real one.

The North Indian Ocean rose to 14.9% of game-calendar births (4.2% real). Other weaknesses from 4b are unchanged.

### Recommendation

Accept 4c with the three misses recorded and close Earth calibration. The remaining delay is specific to Earth's northern oceans, and a longer delay fitted worse overall. The birth rate has to be set again for generated worlds in any case.

Step 4b reproduces at `bcb6535`.

## Corrected 4c comparison · 28 December 2026

The owner approved both review fixes and a comparison on the original years 6–25. The [corrected rows](3e/births-4c-corrected.csv) and [26 marks](3e/births-4c-corrected-marks.csv) sit beside the original evidence. The map above still shows the original run. Same years, five four-year blocks per calendar, 40 days of warm-up per block, same seeds, rates, rules and limits. **23 of 26 passed again. No mark changed verdict.**

| Measure | Original | Corrected | Registered limit |
|---|---:|---:|---:|
| Births per game year | 63.35 | 63.70 | 64.05–78.28 |
| Northern August–October shortfall, game calendar | 17.804 points | 18.319 points | ≤15 |
| Northern August–October shortfall, real calendar | 10.418 points | 10.348 points | ≤10 |
| Births per real year | 69.05 | 69.10 | 64.05–78.28 |
| Game births past 30° | 20.442% | 21.036% | 19.731–29.731% |
| Real-calendar births past 30° | 28.168% | 28.148% | 19.731–29.731% |
| Crossings and spacing violations, both calendars | 0 | 0 | 0 |

**Calendar.** Floating-point truncation selected the previous climate day for 598 of 1,267 original game births and 2 of 1,381 real-calendar births. Integer division now indexes the same day before and after cooling. Matching by block and opportunity ID, the game run lost 134 births and gained 141. Of 1,133 shared births, 23 moved birthplace and 697 had identical complete tracks. The real calendar retained all 1,381 tracks unchanged and gained one. The registered repeat of the first game block matched.

**Weather.** The index now covers the 40-day warm-up through year 59 and the last storm's 336-hour tail. The runner rejects requests beyond coverage. The original and rebuilt low-pressure records matched for all 30,097 hours from 7,680 through 37,776. Sea, wind, vorticity, convergence, smoothed land and all 100 regions' birth inputs matched. Extending the index had no effect on 4c. Low-pressure systems are present in every year from 40 through 59. No storm outcomes were scored for those years.

The chance cache now depends on the climate and birth source files. The corrected run writes separate files. Local comparison details are in `.local/atmosphere/3e/compare_4c.out`. The original tracks and both CSV checksums were unchanged.

```sh
export PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages
python3 -B -m unittest tools.atmosphere.test_births_3e.Births.test_calendar_boundaries
python3 -B -u -m tools.atmosphere.births_3e
```

Recommend using the corrected values for the three 3C-4 comparisons, subject to owner acceptance. The game-calendar northern shortfall worsened by 0.515 points. No tuning.
