# 3A-2 · Natural storms and ocean exposure

## Registration · 28 December 2026

Base 8c58244. Use the [Path A](3a-trades.md) 15 SHA-256 inputs verified by revision_3a2.inputs, three full exports, seed −1401110502, UV only, 1× wobble, physical speed, original [integration](3a-tracks.md) and fixed steering. Earth wind comparisons stand unchanged. No intensity feedback until 3B. No changes to the game.

- Compare the existing seasonal control and 2C on identical six-hour positions, first with the 1.1 calendar. Use trace_2b.prepare water states (one anomaly, wet-neighbour trim), containing geographic grid cell, raised cosine over days 5/20/35/50 at absolute time. Keep fine land fractions. Require wet support on both grids for heat. Report equatorial west/east pools, isolated trims, short land crossings (island proxy, ≤12 h), land loss, water re-entry and mixed coasts at 36–44° absolute latitude. Check wrap and knots within 1e−8 °C.
- Then start from raw 1.1 rolls. Use the 1.1 distance rules in belt coordinates, spherical interpolation of geographic position followed by belt conversion and linear strength. Space at birth below 13.5° against kept storms and all prior-year rolls. Resolve encounters below 9° at whole hours in time and start/ID order, weaker ends, larger ID loses ties. Settle each year with adjacent spaced years as in 1.1. Include rolls −2 through 3 for buffers. Report formation years 0–2, follow tails to expiry and retain prior survivors. Compare IDs with actual 1.1 spacing and meeting outcomes.
- Apply [exit marks](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2) to both water versions on fixed and settled births. Report unclipped crossings through 336 h separately, no cap contact, pooled turns 15–85%, spread ≥6°, flag groups below 20. Use existing latitude bins and 1.1 speed maxima. Inspect all 24 h displacements below 2.5° and returns within 10% via speed, opposing vectors and path length. Cold reverse replay, seam tolerance 1e−8, exact deterministic decisions. Stop for owner on misses, no refit.
- Maps only, outside development and 3C years. From 1.1 years 20–59 choose most frequent source per world (lowest tile breaks ties), first 20 natural accepted births chronologically, same IDs for fixed UV with 2C. Pair with complete year 0 birth tracks after interactions. No selection on survival or shape.

Run from root

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tools/atmosphere/reference_3a -c Release
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.calendar_3a2
```

Save raw rolls, steps (world, variant, ID, tick, centre, winds, velocity, drift, strength, land, water, end), decisions, hashes, timing and SVGs in .local/atmosphere/3a/calendar/. Publish maps, source IDs, exposure, movement and turn tables in 3a2/calendar/.

### Input supplement before scoring

Generate the raw schedule between build and Python with the new offline export mode. Use the same joined calibration as 2C. Hashes include the unscored schedule.
```sh
mkdir -p .local/atmosphere/3a/calendar
/opt/homebrew/opt/dotnet@10/bin/dotnet tools/atmosphere/reference_3a/bin/Release/net10.0/Reference.dll --calendar .local/11g-typhoon/full-local-weather-11-dev{,-earth30,-earth40}.tsv > .local/atmosphere/3a/calendar/rolls.csv
```
```text
ac06bc4015063b880cfe8c3cd07f6fdbe43acbd58d07e5e392a37b178e868b81  .local/atmosphere/2b/11-dev-earth30.tsv
1e6cea36cdeedaed1d1b960c2633a33045b203be97f87ac19630cc2a9f058aa1  .local/atmosphere/2b/11-dev-earth40.tsv
3c3cf88a6b1f047ba208ed7d2b51f5ab3641ad19c552fd4e405df83182c01ad1  .local/atmosphere/2b/11-dev.tsv
d16c06138c7f6a7b7016dc79051dfed587bb135ac364a6f5230ddac7cd1d4a60  .local/atmosphere/3a/calendar/rolls.csv
```

## Results · 28 December 2026

**The registered development checks passed. The owner’s map review is next.** With UV steering and 2C water, 378 storms formed from 573 rolls. Of the 281 that lasted five days, 142 turned east. All three worlds cleared 15% in each direction and 6° of turning latitude spread. [All groups and hemispheres](3a2/calendar/turns.csv) cleared the 20-storm minimum and the variety marks in both calendar and both water comparisons.

| Review page | 1.1 births | UV + 2C births | Ended in meetings | Five days | Turned | Belt spread | Reached 14 days |
|---|---:|---:|---:|---:|---:|---:|---:|
| [11-dev](3a2/calendar/11-dev.svg) | 132 | 114 | 7 | 76 | 31 (41%) | 10.11° | 21 |
| [Earth30](3a2/calendar/11-dev-earth30.svg) | 146 | 129 | 9 | 108 | 61 (56%) | 10.84° | 49 |
| [Earth40](3a2/calendar/11-dev-earth40.svg) | 147 | 135 | 6 | 97 | 50 (52%) | 10.93° | 41 |

Each top pair uses the [same 20 natural starts](3a2/calendar/sources.csv), including short-lived storms. Hover over a line for its ID. Both Earth variants selected tile 353504, so those examples overlap. The bottom pair shows all year 0 formations with their tails. The top panels use the same zoom in all three worlds. The additional years were used only for the top panels.

### What changed

- **Spacing matters more than water for formation counts.** [Of 425 original births](3a2/calendar/outcomes.csv), UV + 2C excluded 79 and admitted 32 previously blocked rolls. UV with seasonal water kept 376, with 23 meeting deaths. The 1.1 calendar had one meeting death. Meetings shorten a path after spacing and cannot restore a blocked birth. Both UV calendars carried 32 earlier storms across tick zero. Meeting counts here follow formation cohort.
- **Water affects survival.** On the [425 fixed births](3a2/calendar/exposure.csv), 2C reduced five-day survivors from 345 to 329 and 14-day survivors from 183 to 139. Average lifetime fell by 13.7, 21.4 and 15.9 hours in table order. The 50 paired mixed coastal samples at 36–44° were sparse. Earth40 averaged 20.84°C with seasonal water and 12.40°C with 2C there. Keep both controls for intensity work. The water comparison cannot change position at a given age until 3B.
- **Land and sea.** All 2,474 common fully land steps avoided strength gain. The first step back over majority water averaged positive strength change in every world (212 returns, 85 after short crossings). A separate [island check](3a2/calendar/islands.csv) found losses on all 27 sampled steps in each version, over 18 storms. It uses four-connected patches of at most four majority-land belt cells, an approximation at one-degree resolution. [Equatorial west minus east](3a2/calendar/pools.csv) ranged from −0.51 to +4.19°C. The [neighbour rule](3a2/calendar/noise.csv) trimmed 30 mostly wet cell-seasons by at most 0.31°C. [Sea knots and wrap](3a2/calendar/continuity.csv) reproduced exactly.
- **Motion.** No crossings even through hour 336 after expiry, invalid paths, seam jumps, oscillations, loops, cap hits or all-land gains in the scored cohorts. Peak active speed across audits including prior tails was 18.91 m/s. [Flagged IDs](3a2/calendar/movement.csv) include 49 settled 2C storms faster than the 1.1 maximum in a comparable latitude bin, by up to 4.28 m/s. Of 190 slow storms, the 3,707 flagged windows included 3,689 travelling less than 2.5° total. The other 18 curved enough to finish within 2.5°, travelling at most 2.54°. Mean steering plus drift magnitude never exceeded 3.69 m/s in a slow window. Keep these weak-motion cases. No track was filtered.

### Evidence and limits

[Reference exporter](../../tools/atmosphere/reference_3a/Program.cs) built with .NET 10, zero warnings or errors. [Runner](../../tools/atmosphere/calendar_3a2.py) used the commands above, registrations 123c1bd and fc477ee. One scoring run took 19.11 seconds. All 19 hashes matched. Cold winds in reverse birth order reproduced both sets of steps and calendar decisions exactly, reusing surface and ocean fields. The original [bend fixtures, stationary decay and timestep checks](3a-tracks.md) stand. No game, regression suite or new Earth run.

The local manifest and per-world compressed steps retain motion beyond expiry for diagnosis. Stop at the first reason or the earlier meeting tick in decisions.csv, omit blocked IDs, and use point() for an intermediate end. Audit rows and flags.csv include prior tails. The source close-ups, movement summary, island and outcome tables were produced from saved data after scoring with the same PYTHONPATH and `python3 -B -c 'from tools.atmosphere.calendar_3a2 import publish; publish()'`. The final runner applies the zoom at drawing time and publishes tables directly. All three SVGs parsed and all 120 source polylines fit their panels.

These are related worlds on one seed. The [seed 17 exception and seasonal errors](3a-trades.md#claude-review) stand. The equatorial correction needs smoothing before game use. No new wind fit, intensity feedback, size model or 3B work.

<a id="claude-review"></a>
## Claude Code review · 28 December 2026

**The work is correct and every registered check passes. Settle one thing before 3B: on the generated worlds most storms drift east, and almost half of the long-lived ones never move west at all.** Review of `8c58244..2af9782`. Tables below come from saved rows:

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.review_calendar_3a2
```

### Most storms go east from the start

The variety mark asks that at least 15% of five-day storms turn from west to east and at least 15% never turn. A storm that heads east from birth counts as "never turns", so the mark passes without showing what those storms do. UV + 2C, after spacing and meetings:

| World | Five days | West, then east | Always east | Always west | East, then west |
|---|---:|---:|---:|---:|---:|
| 11-dev | 76 | 31 | 43 | 0 | 2 |
| Earth30 | 108 | 61 | 45 | 2 | 0 |
| Earth40 | 97 | 50 | 45 | 2 | 0 |

Net movement from birth, in degrees of longitude, east positive:

| | West of birth at 48 h | Median | West of birth at 120 h | Median |
|---|---:|---:|---:|---:|
| 1.1 | 100% | −3.6 | 100% | −11.2 |
| UV + 2C | 40% | +1.2 | 25% | +5.5 |
| Real storms first recorded at 5–20° | 81% | −4.6 | 81% | −11.4 |

- **Not caused by this round.** On the same fixed births, W1 and UV are alike at 48 h, 41% and 40% west. The [latitude trial](3a-latitude.md) saw eastward births in 11-dev. The [band trial](3a-band.md) registered a count of eastward starts, but its report does not give one, and the earlier Claude reviews did not raise it.
- **The worlds' winds cause it.** The same band and drift send 95–98% of real storm positions west when fed the Earth input. At the generated birthplaces the westward lower wind is much weaker and the eastward upper wind much stronger:

| Latitude | Worlds, lower / upper | Moving east at birth | Earth input, lower / upper | Moving east | Real storms moving east |
|---|---:|---:|---:|---:|---:|
| 5–10° | −1.6 / +3.4 m/s | 30% | −5.0 / +0.5 m/s | 2% | 16% |
| 10–15° | −1.0 / +9.7 | 55% | −4.3 / +1.9 | 4% | 18% |
| 15–20° | −1.2 / +13.3 | 73% | −3.9 / +4.8 | 5% | 23% |

- **It is the wind field, not where 1.1 starts storms.** Averaged over all ocean at 5–20° by world, hemisphere and season, the lower wind runs from −3.8 to +2.1 m/s and the upper from +2.0 to +16.8. Birthplaces in the well-sampled seasons look much the same. The northern lower wind even averages eastward around day 20, when many northern storms form.
- **What this means.** The Earth scores cannot show this error. Generated worlds are not Earth and need not match its shares. Real basins also differ, from 46% west at 48 h in the South Pacific to 96% in the NE Pacific. Still, the plan's first bend fixture expects a storm born in the trades to move west first. Dividing the upper wind by 1.36 would still leave 42% moving east at birth, by arithmetic on the saved winds. The weak lower wind matters as well.
- **Suggested next step.** One read-only look at why tropical winds on generated worlds differ this much from the Earth input, starting with the lower wind at 10–20° and the seasons when storms form. Then the owner chooses a correction. No refit was tried here. **Done, 28 December 2026:** [the cause is Planetsmith's steeper tropical temperature](3a-tropics.md).

### Smaller points

- **2C water is colder from birth.** It averages 1.7–1.9°C below the seasonal water at the birth position, about half of it from the 2C sea anomaly. That puts 70 of 425 births below the 26°C that 1.1 needs to form a storm. The seasonal water puts 5 there. The gap averages 4.8–5.9°C by day 13. The shorter lives reported above therefore come partly from a difference between the two water sources. 3B should choose one for both formation and growth.
- **Short crossings.** Strength change after them averaged slightly negative on Earth40 (−0.013 seasonal, −0.001 2C). "Positive in every world" holds for all returns to water together, not for the 85 short ones.
- **Same-source maps.** The chosen birthplaces sit close to land. Only 0, 4 and 1 of the 20 storms last five days, so the top panels show the first few days well and later variety hardly at all. The selection followed the registration.

### Confirmed

The first three checks used scratch copies, so the command above does not repeat them.

- A fresh run into a scratch folder matched all 12 published files and the saved decisions, audit and flags byte for byte. The raw schedule regenerated to its pinned hash. No registered text changed after scoring.
- The Python spacing and meeting rules, given 1.1's own tracks, matched the 1.1 code on all 778 rolls from years −1 to 2.
- The four bend fixtures also pass with UV steering, at six and twelve hours. The report relied on the older fixtures. On real births the two time steps differ by 0.17° in the median and 1.38° at most.
- Counts, lifetimes, slow and fast flags, islands and peak speed were recomputed and agree.
