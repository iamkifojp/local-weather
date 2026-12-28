# 3D-2: do impacts and cost hold up?

Registered 28 December 2026, before scoring. Claude Code, substituting for Codex. Offline only: no frozen model, `src/` or `Mod/` file changes.

This registers **part 1 (passage)** and **part 3 (cost)**, which use Earth only. Part 2 (rain and floods) waited for the owner to choose sites and is [registered separately below](#part-2).

## Inputs

The accepted 3D-1 tracks and `extrapolate_systems` issues for years 0–19, seed −1401110502, and the 12 colonies of 3D-1. Hashes are in [inputs.sha256](3d2/inputs.sha256).

## Part 1: passage

- **Between fixes** the centre follows the frozen six-hour step. Size, wind, front phase, land share and moisture change evenly between fixes. No frozen rule covers this, so it is an assumption registered here.
- **Zones** come from the 3B footprint: rain, winds, core (50 kt winds) and eye. A boundary is the first tick inside or outside.
- **Passage** runs from first rain to last rain plus 1.1's 3 h recovery. 1.1 always takes 18 h and always warns 12 h ahead.
- **Stages.** Rain is outer before the first core, or before the closest approach when there is no core. After the last core it is rear.
- **Warning lead** is measured from the first issue whose track reaches the colony to the first wind. It is reported, not marked.

Required marks:

1. 6,000 random ticks agree exactly with the frozen scalar functions, computed separately from the array code.
2. Boundaries of 400 random events are right to within one tick.
3. No warning before formation.
4. No eye below typhoon strength.
5. One event per storm and colony.
6. Reverse order with a cold rebuild gives identical events.
7. At least one event crosses a year boundary.

Reported without a pass level: share of direct hits lasting 12–28 h, eyes of at least 4,000 ticks, formation and death on site, overlaps, and five made-up storms (compact intense, broad moderate, typical, stalled, fast). Geometry will not be stretched to improve any of these.

## Part 3: cost

- **Port.** Movement, size, wind, trails, births, spacing, meetings and the chosen forecast are in C#.
- **Read from files, so not in the timings:** wind, sea and pressure fields, the passing lows, all birth draws, and each storm's random traits and wobble. These use numpy and BLAKE2b random numbers that the port does not reproduce. Making them in C# belongs to 4A, and **that cost is unknown**.
- **1.1** runs its own unchanged source on the same Earth tiles, seed and 20 years. It makes its random draws while timed, which the new model does not.

The port must match first, over 20 years:

| Measure | Required |
|---|---|
| Storms and meetings | same set, no mismatch |
| Track length | same for at least 99.5% |
| Track position | 99.9% within 1e-6°, worst within 0.05° |
| Forecast issues | same count, same length for at least 99.5% |
| Forecast position | 99.9% within 1e-6°, worst within 0.05° |

Timing then runs alone on the machine, in Release: five cold starts, and 30 warm repeats after five discarded. It reports the median, p95, allocations and retained memory for fields, the 20-year outlook, movement, structure, place lookup and the twelve-hour refresh at usual and highest storm counts. It also checks the cache limit, that a new world empties it, and that a year rebuilt from a checkpoint matches. The 50 ms track-only target is provisional, so a miss is explained with a bounded remedy and does not stop the stage.

## Seen before registering

- Year 0 was used to develop the port. It exposed two port bugs: storms that met during warm-up were not treated as dead, and forecasts read the lows of the wrong hour. Both are fixed, and year 0 then agreed to about 1e-12. The position limit was tightened from 0.001° to 1e-6° because of that.
- A debugging run printed one cold 20-year time of about 0.9 s. The 50 ms target is therefore expected to be missed.
- Passage code has run on made-up tracks only.

## Commands

```bash
python3 -B -m tools.atmosphere.passage_3d2 test
python3 -B -m tools.atmosphere.passage_3d2 run
python3 -B -m tools.atmosphere.cost_3d2 export
python3 -B -m tools.atmosphere.cost_3d2 match
python3 -B -m tools.atmosphere.cost_3d2 time
```

<a id="results"></a>
## Results · 28 December 2026

Parts 1 and 3 were each scored once. **All required marks passed. The provisional 50 ms target was missed.** Part 2 has not been run.

### Passage: storms last far longer than 1.1's 18 hours

[Marks](3d2/passage-marks.csv) · [durations](3d2/passages.csv) · [by colony](3d2/passages-by-colony.csv) · [made-up storms](3d2/passage-cases.csv) · [summary](3d2/passage-summary.json)

All seven marks passed: 6,000 of 6,000 sampled ticks agreed, all 1,477 boundaries were within a tick, and 13 events crossed a year boundary. Those three could have failed. The other four (warning before formation, false eyes, duplicates and reverse order) hold by the way the code is built, so they say little.

| 20 years, 12 colonies | Events | Middle passage | 10th–90th percentile | Lasting 12–28 h |
|---|---|---|---|---|
| Every storm with rain | 564 | 45 h | 17–88 h | 16% |
| Direct hits (50 kt core) | 129 | 63 h | 41–94 h | **none** |
| Passing storms | 435 | 39 h | 14–80 h | 21% |

- **Direct hits.** The shortest lasted 33 h. The core alone stays for about 19 h, close to 1.1's whole storm. Leaving out storms that formed or died on site shortens this only to 57 h.
- **Why.** Storms are several degrees wide and usually move at about 5 m/s. A typical made-up storm takes 73 h to pass overhead and a fast one 32 h. Broad moderate storms last much longer than compact intense ones (129 h against 45 h). A nearly stalled one rains for its whole two weeks.
- **Eyes are rare.** Nine in 240 colony-years, seven of them long enough for the 4,000-tick sky fade.
- **Rain time.** Storm rain covers 3–12% of the year, most at Cairns and Luzon. This is time inside the rain zone, not an amount.
- **Warning.** The middle lead is 51 h, and 81% get at least 12 h. In 48 of 508 wind events (9%) the first alert came with the wind already there, and the longest such delay was 3.5 h. A further 247 alerts brought no wind.
- **Overlaps** are uncommon: six pairs in 20 years. In eight events the rain stopped and returned, which counts as one event.

### Cost: the port is exact, but slower than hoped

[Match](3d2/port-match.json) · [timings](3d2/cost.json)

All 1,346 storms and 18,103 forecasts match Python in length and meetings, with positions within 3e-12°.

| Apple M5, one thread, Release | New model | 1.1 |
|---|---|---|
| 20 years, warm, median (p95) | **749 ms** (757) | 114 ms (115) |
| 20 years, cold start, median | 873 ms | 310 ms |
| One year from a checkpoint | 32 ms (32) | not measured |
| Forecast refresh, 8 storms / 15 storms | 1.4 / 1.8 ms | none |
| New place / cached place | 0.29 ms / under 0.001 ms | 0.05 ms / not measured |
| Memory allocated for 20 years | 29 MiB | 7 MiB |
| Memory kept: fields / tracks | 35 / 15 MiB | 1.5 / 7 MiB |

- **50 ms target.** The new model takes about 15 times that, and 6.5 times as long as 1.1. 1.1 misses it too, at 114 ms.
- **Where it goes.** Births, spacing and meetings take 65%, and structure with sea and air conditions 34%. Movement takes 1%.
- **Not comparable in every way.** The new model reads its random draws from a file and 1.1 makes its own, so the real gap is wider. The new run also includes a 40-day warm-up. Cold loading differs in kind (binary fields against a text tile list), so it is left out of the table.
- **Checks passed.** The place cache stayed at its limit of 64, and a new world emptied it. A year rebuilt from a checkpoint matched, leaving out storms whose meeting came too late for the rebuild to see.

**What the 750 ms means.** It is paid once per world. After that, each further place costs 0.3 ms.

**Proposed remedy for 4A, in two parts:**

1. **Spread it.** Work out one year at a time from saved checkpoints, in the background or over several frames. The one year measured took 32 ms. This does not cut the total: 20 such years still come to about 640 ms, and a distant year needs all those before it.
2. **Cut it.** A later profile of a scratch copy, not registered, split the largest part. Checking old storm trails at every possible birthplace takes 56% of the whole run (about 415 of 740 ms, over 4,100 possible births). The search for meetings takes 7% and spacing under 1%. Skipping trails that are out of range is the first thing to try, but it is untested.

### Still open

- Part 2, rain and floods: [now scored](#results-2).
- Asked for in the plan but not run: cache behaviour across a year change, and a forecast refresh with cache eviction.
- Earth is the only world tested. Running 1.1 on Earth tiles was set up here for timing only, so its storms there are not a fair test of how often or where they occur. [Gate C](gate-c.md) compares path shapes only.
- The cost of building wind fields and random draws in C#, unknown until 4A.
- Timings come from one fast machine under .NET 10, outside the game. RimWorld 1.7 also runs on .NET 10, so an earlier note here about Mono was wrong. Timing inside the game was not tested.

<a id="part-2"></a>
## Part 2: rain and floods, registered 28 December 2026 before scoring

**Sites, chosen by the owner:** the 24 real cities that already have accepted `fronts_v2` weather. The 81 generated-world site-years are rebuilt without storms as the control. Their storm test moves to 6C.

### Method

- **Storm rain** is the frozen 3B rate in mm/h at each hour. The saved ordinary rain is also in mm/h, so nothing new is tuned.
- **One owner per hour:** the heaviest of ordinary rain and every storm there. Overlaps are never added together.
- The accepted allocator then scales each year back to its own seeded total (±18%), with the same hourly limit. Storms move rain within a year and never add to it.
- **Years.** Each city has three saved years of ordinary weather. Storm years 0–19 reuse them in turn, giving 480 city-years. Years 0–2 are the 72 matched ones.
- **Known gap:** the cities' ordinary fronts and the storms' passing lows come from separate runs, so they do not line up in time.

### Floods

- Both models ask 1.1's own `StormFlood` source: one chance and one roll per storm and city.
- 1.1 storms are its real tracks on the Earth tiles over the same 20 years. New storms use 1.1's formula for the strength felt on the ground, with wind divided by 50 m/s as in 3A-2 and the storm's own size as its reach. That mapping is an assumption.
- City moisture has no Earth record, so it is the accepted stand-in from similar generated tiles. The chance assumes a river on the map. Air below −7 °C gives none.
- The duration proxy is the hours with at least half the storm's peak rain, against 1.1's heaviest stage. Flooded tiles and damage stay runtime questions.

### Required marks

These can fail:

1. Wettest day's share of the year, in years 0–2 and again over all 20. The Gate B limits apply: a middle of 35% and no year above 55%, or 60% and 92% in deserts (moisture under 0.2: Phoenix, Alice Springs, Riyadh, Karachi). The 20-year version is stricter than Gate B, which had three years.
2. Mumbai and Darwin get over half their rain in the warm half of every year.
3. Every desert city has fewer wet days than Singapore in every year.
4. Hourly limit kept: 100 mm or a tenth of the year's rain, whichever is less.
5. The storm-free ledgers rebuild exactly, 81 planet site-years and 72 city-years, and the planet ones still pass Gate B.

These hold by the way the code is built, and only guard against mistakes: totals within 1%, zero stays zero, no rain in dry hours, storm-free years unchanged, one flood chance per storm and city.

Reported without a pass level: heaviest hour and 24 hours, dry spells, rain moved, and floods per year by city, with every increase over 1.1 flagged. The 40 most extreme years are listed. Four made-up places (coast, inland, deep inland, and deep inland without decay) share one storm and one ordinary year.

On a required miss, work stops for the owner. Storm rain will not be retuned.

**Seen before registering:** the four made-up places, and the cities' storm-free figures, which all meet the wettest-day limits (*wrong: Yakutsk misses, see the results*). No real storm had been run over a city.

```bash
python3 -B -m tools.atmosphere.rain_3d2 test
python3 -B -m tools.atmosphere.rain_3d2 control 0   # also 1, 2 and earth
python3 -B -m tools.atmosphere.rain_3d2 run
```

<a id="results-2"></a>
## Part 2 results · 28 December 2026

Scored once. **One required mark missed, and storms did not cause it.** The rest passed. Two larger findings go to Gate C: typhoon rain rarely beats ordinary rain, and too many storms reach Mumbai and Karachi.

[Marks](3d2/rain-marks.csv) · [cities](3d2/rain-cities.csv) · [floods](3d2/floods.csv) · [made-up places](3d2/rain-cases.csv) · [extreme years](3d2/rain-extremes.csv) · controls [0](3d2/rain-control-0.csv), [1](3d2/rain-control-1.csv), [2](3d2/rain-control-2.csv), [Earth](3d2/rain-control-earth.csv)

### The miss

**The owner skipped this as minor on 28 December 2026.** Yakutsk's middle wettest day holds 35.5% of the year's rain against a limit of 35%, both in years 0–2 and over 20. No storm rain reached it, and its rain is identical with and without storms. This belongs to the accepted ordinary weather. Gate B set the limit for its 27 generated sites and never applied it to cities. My note before scoring that every city met it was wrong: I read a rounded 0.35.

### The other marks

- Mumbai and Darwin kept at least 70% of their rain in the warm half of every year.
- Every desert city had fewer wet days than Singapore. The closest reached 83% of Singapore's count.
- No hour passed 61% of its limit.
- All 81 planet site-years and 72 city-years rebuilt exactly, and the planet ones still pass Gate B.

### Rain

| City | Storms a year | Rain from storms | Wettest 24 h, without → with | Longest dry spell |
|---|---|---|---|---|
| Karachi | 2.5 | **44%** | 32 → **78 mm** | 8 → 10 days |
| Mumbai | 2.6 | 11% | 406 → 396 mm | 14 days |
| Darwin | 1.0 | 7% | 318 mm | 6 days |
| Sapporo | 0.9 | 4% | 133 → 139 mm | 4 days |
| Numazu | 1.7 | 3.5% | 387 mm | 8 days |
| Halifax | 0.75 | 2% | 395 mm | 21 days |

One figure means no change. The other 18 cities got under 1%, and 16 of them saw at most two storms in 20 years.

**Typhoon rain is too tame.** This conflicts with the aim that events should exceed ordinary extremes. The heaviest hour over 20 years never rose in any city. Leaving out Karachi, there were 99 city-years in which a storm brought the heaviest rain for at least an hour. A storm set the year's wettest hour in 3 of them, and brought most of the wettest day's rain in another 3. Even the made-up direct landfall leaves that year's wettest 24 hours lower than without it, 305 against 358 mm.

- **Likely reason: two different clocks.** Ordinary rain packs a whole year into 60 days, so it falls about six times as hard as in reality. Storm rain keeps its real hourly rate. The middle peak at a city was 3 mm/h, against 18 mm/h for the year's ordinary peak. Scaling to the yearly total then shrinks both. This was worked out after scoring and has not been tested.
- It also depends on reading the 3B rain rate as true mm/h. 3B calls it a proxy.
- **Karachi's worst years.** Its yearly rain is only about 170 mm. In year 7, 259 hours of storm rain cut every ordinary shower to a sixth of its size. Its wettest day still stayed under the desert limit.
- **Weaker winds inland bring less rain.** In the made-up case, whose decay was written by hand, peak storm rain falls from 21 to 12 mm/h five degrees inland, and the flood chance from 57% to 34%.

### Floods

Per river colony, over 20 years and all 24 cities:

| | 1.1 | New |
|---|---|---|
| Storms that could flood | 91 | 140 |
| Expected floods | 30 | 41 |
| Floods rolled | 38 | 46 |

**Nearly all of the increase is Mumbai**, from 2 expected floods in 20 years to 13. Sapporo rises from 2 to 5 and Darwin from 2 to 4. Karachi rises too, but stays under one. Numazu, New York, Halifax and Vladivostok fall slightly. Heavy rain lasts longer: 13–28 hours in the middle case, against 10.

### Why Mumbai and Karachi

The Earth calibration [already recorded](3e-earth.md) too many northern Indian Ocean births, 14.9% of the total against 4.2% in reality, and the owner accepted those rules with weaknesses listed. In these 20 years the share is 14.6%, with 5.8 births a year on the Arabian side alone.

The flood figures point the same way. Mumbai's storms that could flood rose from 0.4 to 2.15 a year, while the average chance per storm across all cities fell from 0.33 to 0.29, and four cities' expected floods fell. So the rise comes from more storms, not harsher flood rules.

### Notes

- The first control attempt stopped on import, before scoring anything, because `rain_2c` reads the command line. The import was fixed after registration, and later the city control's Gate B column was blanked because nothing checks it. The scored city run was not repeated.
- The registered list of 40 extreme years is mostly storm-free, because it ranks by wettest-day share. The Karachi figures come from a look at the saved run afterwards.
- `rain_3d2.py` therefore no longer matches its registered hash. The scored calculation did not change.
- The flood comparison is not perfectly even. Only 1.1 discounts places far inland, only the new model applies the −7 °C limit, and only 1.1 counts storms born the year before. Mumbai's inland value is 0.05, so the discount is under 2% there. At Karachi (0.9) it is about 30%, which lowers 1.1's figure.
- City moisture is a stand-in, so compare flood figures between models and not with real floods.
- Not tested: storms on generated worlds (6C), flooded tiles and damage, and storms lined up with the cities' own fronts.
