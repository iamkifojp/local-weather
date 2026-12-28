# 4B · Local winds

Plan written 29 December 2026 by Claude Code. **Approved by the owner the same day, with the wind speed download (option A).** The stage was assigned to Antigravity. The owner asked for it in a Claude Code session, and the rotation allows a substitute.

## Goal

Two colonies in the same region should have different wind because of the ground around them. Mountain and hill edges come first, because most colonies are there. Then coasts and valleys.

| What a player notices | Test place |
|---|---|
| A mountain shelters the colony from wind on that side, and not from the other side | Foot of a range, both sides |
| A pass or gap is windier, and its wind blows along it | Mountain pass |
| On sunny days the wind blows up the slope. After dark it turns and runs down | Foot of a range, clear and overcast days |
| A closed valley is often calm | Sheltered valley |
| A sea breeze rises on sunny afternoons and fades at night | Exposed coast |
| A small island gets the sea's wind nearly unchanged | Small island |
| Open plains feel no change | Flat inland tile |

**Not in 4B:** rain, snow, temperature, cloud, typhoon wind and typhoon tracks, which stay exactly as they are. Also turbine balance (4F), gusts (4F), drifting dust and rain (4D), HUD (5A) and tuning on generated worlds (6C).

## Phase gate · 29 December 2026

**Nothing is open.** 4A closed on 28 December, the tree is clean and there are no open pull requests. Status only:

- **Accepted:** the 4A-2 single-year temperature, 4A-4 shower timing, about 100 MiB of memory, and the 1T-4 selection misses.
- **Deferred:** narrower-storm floods (5C), planet tuning (6C), cold cyclones (after the mod).
- **Watch:** one unexplained 674 ms tick, not repeated.
- **Not reviewed by another tool:** `5fe7373..33cad37`, the 4A closing fix and records. For the next incoming agent.

## What was found

| Fact | Effect on the plan |
|---|---|
| No local wind rule has ever been accepted. The [1T-3 rule](1t3-mountain-edges.md) helped inland and lee sides, but made the windward side 3° worse in both halves of Earth | 4B chooses a rule on Earth first, then writes the C# |
| Slope winds improved direction most in 1T-3, and both halves agreed on their size | Keep slope winds. Drop its slowing terms, which partly copy ERA5's own drag |
| The model's wind has no daily rhythm. Its middle value is 1–2.5 m/s at most of the 52 test places | Breezes of 1–3 m/s will be easy to notice |
| The saved ERA5 sample holds four times of day | Day and night breezes can be checked with no download |
| That sample holds average wind *vectors*. Opposite winds cancel, so it cannot show how strong an ordinary day is | See the owner decision below |
| The trial HUD drifts its clouds with the colony's wind | Keep the regional wind for clouds and add the local wind beside it |
| Real Earth has no impassable tiles. Planetsmith worlds do | A barrier is mountainous **or** impassable ground, on either world |
| Frozen land already has its own downhill wind from [1T-5](1t5-ice-sheets.md) | No slope wind there, so it is not counted twice |

## The rule

The regional wind and the terrain around the colony go in. The colony's own wind comes out, hour by hour. It is applied after rain and sky are made, so neither can change.

1. **Shelter.** Look at the ground up to three tiles away on the side the wind comes from. Higher ground there slows the wind. Ground standing above its surroundings gets a little more.
2. **Turning.** Wind meeting a barrier bends to run along it. With barriers on both sides and an open way through, it follows the gap and speeds up.
3. **Slope wind.** Uphill on sunny days, downhill on clear nights. Cloud weakens it and a strong regional wind hides it.
4. **Sea breeze.** Onshore when the sun makes land warmer than the sea, and a weaker breeze offshore at night. It fades in the same way.

Height differences come from tile elevation plus an allowance for each hilliness class. Odyssey's landforms are not used, because the DLC is optional and Earth cannot check them.

## Steps

One commit or more each, in order. Stop and report if a required mark is missed.

| Step | Work | Done when |
|---|---|---|
| **4B-1** Choose the rule on Earth | Offline Python. Register the exact numbers, then score **nine** versions once: six for terrain (three shelter strengths, with and without turning), then three breeze strengths on the best of those | Earth marks pass. The owner sees wind charts for the test places and approves the rule |
| **4B-2** C# version | One new file in `src/Climate`, behind a switch | Matches Python. With the switch off, every 4A comparison is unchanged |
| **4B-3** In the game | Read the terrain around each colony, keep both winds, use the local one for map wind | One windowed scenario passes |

4B-1 and 4B-2 change nothing a player can see. No local wind reaches a map until 4B-3, and only with the new weather checkbox on.

## Marks

Registered here before any code. Exact rule numbers are committed before scoring and not changed afterwards.

**Earth, 4B-1.** Chosen on the western half and tested on the eastern, then the other way round. Both must pass. The observed regional wind is used, so errors in our own wide-scale wind cannot hide or imitate terrain. Compared with having no local layer:

| Check | Mark |
|---|---|
| Direction at all mountain edges, and on the lee side | Error falls |
| Direction on the windward side | No more than 1° worse |
| Direction at edges below 1,500 m, open since 1T-4 | No worse. Reported separately |
| Day-to-night wind change at coasts and at mountain edges, where ERA5 changes by at least 0.5 m/s | Typical direction error under 60°. Guessing gives 90° |
| Average speed at mountain edges, if the download is approved | Error falls |

**Contrast.** A rule that only calms every colony fails.

- Averaged over all mountain edges and wind directions, wind stays between 85% and 105% of the regional wind.
- At half of mountain edges or more, the windiest direction is at least 1.5 times as strong as the most sheltered.
- At least one edge tile in ten is windier than its region.

**Test places, with the regional wind held fixed**

- At 8 m/s, the sheltered foot gets 70% or less, and the pass 110% or more along its axis. Reversing the wind swaps the two sides of the range.
- On a clear, still day the slope wind reaches 1–3 m/s and turns twice. Overcast at least halves it.
- A flat inland tile does not change at all.

**Nothing else moves.** Rain, snow, temperature, sky, typhoon wind and typhoon tracks are identical in every hour at the 52 places. With the checkbox off, 1.1 is unchanged.

**C# and game**

| What | Target |
|---|---|
| Match with Python | speed within 0.01 m/s, direction within 0.1° |
| Added for each colony's year | under 5 ms, never on one frame |
| Added to each tick for one colony | still within 4A's 3 µs |
| Added memory | under 0.5 MiB for each colony. No tables for the whole world |
| After a save and reload | same wind |

## Checks

- **4B-1:** one scoring run on Earth.
- **4B-2:** build and one console comparison.
- **4B-3:** build and **one windowed scenario** on `11-dev-earth30`: a colony at a mountain edge and one on a coast match the console, a save and reload keeps the wind, and clearing the checkbox restores 1.1.
- No full suite, no matrix and no planet tuning.

## Owner decision · how strong is ordinary wind?

1T-4 left wind strength for 4B, and the saved data cannot answer it.

- **A. Download average wind speed (recommended).** Same source and days as the 1T-3 sample. About **0.75 GB**, half of that download, kept in the ignored `.local` folder. It lets Earth judge how much mountains shelter, and gives 4F a real scale for turbines. The coarse copy of this archive lists the field. The fine copy is expected to, and I would confirm that before downloading.
- **B. No download.** 4B settles only the difference between places. Shelter strength then rests on judgement and the test places, and 4F sets the overall level without this evidence.

## Risks

- **ERA5 smooths mountains.** It can judge terrain effects over about 100 km, not wind inside one valley. Passes, valleys and slope wind strength are judged mainly by the test places.
- **The wide-scale wind is still imperfect.** At mountain edges its direction is typically about 31° off. 4B cannot repair that, and the leftover error is reported separately.
- **Both halves of Earth have been studied before.** A pass is good evidence, not an untouched test.
- **Generated worlds** are checked for working and repeating only, as in 4A.
- **Typhoons** ignore shelter for now. Their wind is far above the map's limit of 2, so a player would rarely see the difference. Revisit in 5C.
- If no version passes, stop and bring the owner a choice. Do not add versions.

## 4B-1 numbers, registered before scoring · 29 December 2026

Code: [rule](../../tools/atmosphere/local_4b.py), [idealized places](../../tools/atmosphere/places_4b.py), [scorer](../../tools/atmosphere/run_4b.py). The shape was tuned on terrain and the idealized places only. No observed wind was read for it. The scorer was tested on made-up winds.

**Fixed for every version**

- **Ground:** three rings of tiles weighted 1, 0.7 and 0.4. Hill classes add 100, 250, 600 and 1,000 m, from small hills to impassable. A colony stands on its tile's elevation plus half its own class.
- **Barrier:** average rise within about 37° of a direction, as rise/(rise + 400 m). A broken skyline counts for less.
- **Strength:** 1, minus shelter × barrier behind, minus 0.3 × shelter × barrier ahead, plus a gain in gaps and along walls, plus up to half for ground above its surroundings.
- **Breezes:** strongest at 15:00 and 03:00. Night slope wind is 0.7 of the day's. The sea breeze needs land warmer than the sea, and its night part is 0.4. Full cloud removes 80%. A regional wind of 8 m/s hides both. No slope wind where summers stay below freezing.

**The nine versions:** shelter 0.55, 0.62 or 0.70, each with turning 0 or 0.6. Then breezes of 2.5, 3.5 or 4.5 m/s on the best.

**Choosing, on one half of Earth.** Terrain: the lowest sum of direction error and speed error at mountain edges, each against no local layer, among versions that meet the contrast marks and the windward limit. Breeze: the lowest error in the day-to-night change at edges and coasts. The version used is the one chosen on both halves together, and it must pass on each half alone.

**How Earth is read.** 0.25° ERA5, 1990–2019, 60 days, four times of day. The regional wind is the daily average over 2.5° cells, with no daily rhythm, as in the game. Cloud cover is set to 0.5. Direction counts where the real wind is at least 1 m/s and both predictions at least 0.3.

## 4B-1 results · 29 December 2026

**No version passed every mark, so 4B-1 stops for the owner's decision.** Registered at `b5f8cd7`, scored once, no number changed afterwards. Breezes and direction work. The average speed at mountain edges does not.

| Chosen on | Version | Tested on | Missed |
|---|---|---|---|
| West | shelter 0.70, turning, breeze 3.5 | East | lee direction, speed |
| East | shelter 0.62, turning, breeze 2.5 | West | none |
| Both halves, the registered choice | shelter 0.70, turning, breeze 3.5 | East | lee direction (13.31° → 13.54°), speed (0.72 → 0.75 m/s) |
| | | West | none |

**The closest is shelter 0.62 with breeze 2.5.** It misses one mark on one half. Preferring it is a choice made after seeing the scores.

| No local layer → shelter 0.62, breeze 2.5 | West | East |
|---|---|---|
| Direction error, all mountain edges | 16.57° → 15.58° | 16.48° → 16.10° |
| Lee side | 13.63° → 13.08° | 13.38° → 13.25° |
| Windward side | 16.44° → 15.49° | 19.42° → 18.60° |
| Edges below 1,500 m | 18.13° → 17.11° | 17.80° → 16.98° |
| Day-to-night change, mountain edges | 20° | 21° |
| Day-to-night change, coasts | 16° | 17° |
| Average speed error, mountain edges | 0.78 → 0.78 m/s, just lower | **0.72 → 0.74 m/s, missed** |

It also meets every contrast mark and every idealized-place mark: 64% of the regional wind behind a mountain, 125% along a pass, 88% averaged over all mountain edges.

**What Earth supports**

- **Breezes, strongly.** The day-to-night change points the right way within about 20°, against a limit of 60° and 90° for guessing. The size is about two thirds of ERA5's.
- **Turning, modestly.** It helps on every side of a mountain, windward included, where earlier rules failed.
- **Shelter strength, not at all when averaged over wind directions.** [Corrected below](#shelter-by-wind-direction--29-december-2026). The rule expects the most sheltered fifth of inland edges to have 63% of the region's wind and the most exposed fifth 123%. ERA5 gives 86% and 87%. Its speeds hardly follow this rule from place to place (correlation −0.01 to 0.10).

That last result has two possible causes, and this data cannot separate them. ERA5 smooths mountains over tens of kilometres, so it may not contain shelter at this scale. Or the rule may be wrong. Shelter by wind direction would then rest on design, not on evidence.

**For 4F.** ERA5's average speed is 1.9 m/s at mountain edges, 3.1 at hill edges, 3.4 on open plains and 3.7 on coasts. These are 24-hour averages from a smoothed model.

The speed explanation was made after scoring and selects nothing.

```bash
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.readers.era5_4b
```

```bash
python3 -B -m tools.atmosphere.run_4b
```

```bash
python3 -B -m tools.atmosphere.review_4b
```

Outputs are in `.local/atmosphere/4b/`. The runner refuses to overwrite results. [ERA5 credits](1c-earth-comparison.md#credits) apply.

### Shelter by wind direction · 29 December 2026

The owner asked whether shelter follows the wind direction, and whether 850 hPa should set it. The rule already uses the direction, hour by hour, of the regional **surface** wind. The comparison above did not: it averaged all directions. This check was made after scoring and selects nothing. It uses inland mountain edges below 1,200 m, where 850 hPa clears the ground, and seasons with a steady wind (average vector at least 0.7 of average speed).

| Real wind, as a share of the region's | By surface direction | By 850 hPa direction | The rule |
|---|---|---|---|
| Mountain behind, wind comes over it | 0.79 | 0.80 | 0.72–0.73 |
| Mountain ahead, wind blows into it | 0.78 | 0.81 | **1.00** |
| Neither | 0.93 | 0.92 | 1.24–1.25 |

- **Shelter is real, and direction shows it.** The match between rule and ERA5 rises from about 0.1 to 0.4 where the wind is steady.
- **Mountains slow the wind on both sides.** The rule leaves out most of the slowing on the side the wind blows into.
- **850 hPa is no better than the surface wind.** The two differ by 17° in the middle case, within the rule's 37° cone. 850 hPa is also below ground at high colonies.
- **Limits.** Steady seasons cover only 21–39 separate areas for each row. With all seasons included, the same tile shows almost no difference between having the mountain behind and ahead. ERA5 still smooths mountains, so real shelter is probably stronger than 0.79.

```bash
python3 -B -m tools.atmosphere.review_4b_direction
```

## 4B-1 revision, registered before scoring · 29 December 2026

The owner approved one revised version and one more run. Same data, so a pass is weaker evidence than a fresh test.

- **Change:** a mountain the wind blows into slows it by 0.8 × shelter × barrier, up from 0.3. Everything else is the closest version: shelter 0.62, turning 0.6, breeze 2.5. Direction stays that of the regional surface wind.
- **Marks:** the same as before on each half of Earth and at the idealized places, with two changes. The average over all mountain edges may fall to **75%** of the regional wind, from 85%. Where a steady wind blows into a mountain, the rule must come closer to ERA5 than the version before it.
- No further versions. If it misses, the owner decides.

### Revision results · 29 December 2026

**One mark missed: average speed at eastern mountain edges.** Registered at `4dee61d`, scored once. **The owner accepted it the same day**, with the missed mark and shelter strength as a design choice.

| No local layer → before → revised | West | East |
|---|---|---|
| Average speed error, mountain edges | 0.78 → 0.78 → **0.74 m/s** | 0.72 → 0.74 → **0.73 m/s, missed** |
| Same, inland edges only (no mark) | 0.43 → 0.48 → 0.52 | 0.37 → 0.47 → 0.55 |

Every other Earth, contrast and idealized-place mark passed. Direction improves on all sides in both halves, and breezes are unchanged at 16–21° off. Direction samples differ slightly between versions.

| Steady wind at inland edges below 1,200 m | ERA5 | Before | Revised |
|---|---|---|---|
| Blows into a mountain | 0.78 | 1.00 | 0.82 |
| Comes over a mountain | 0.79 | 0.73 | 0.72 |
| Neither | 0.93 | 1.25 | 1.23 |

- **Better:** the side the wind blows into, which was the purpose. Mountain edges average 79% of the regional wind.
- **Worse:** inland edges move further from ERA5's average speeds. The gain over all western edges comes from coastal ones. The rule's contrast is stronger than ERA5's smoothed terrain shows, by design.
- **Closed valleys** fall from 53% to 34% of the regional wind.

## 4B-2 results · 29 December 2026

**The C# local wind matches Python, and nothing else changes.** One time mark is missed once, while .NET warms up. Not connected to the game yet.

| Compared at the 52 places of 4A, three years by the hour | Result | Mark |
|---|---|---|
| Local wind speed | within 1e-12 m/s | 0.01 |
| Local wind direction | within 1e-10° | 0.1° |
| Rain, snow, temperature, sky and regional wind with the local wind on | identical at 52 of 52 | identical |
| Local wind off | equals the regional wind at 52 of 52 | equal |
| Never below typhoon wind | 52 of 52 | – |
| One colony's year | 0.4 ms, **7–8 ms once in a new process** | 5 ms |
| 4A comparisons: winds, typhoons, everyday, corrections, saved game hours | unchanged, with only the accepted misses | unchanged |

- **The slow year** is .NET recompiling the code once while it runs. With that turned off, every year takes 0.4 ms. In the game this work belongs on the loading screen or a background thread, never in a frame. 4B-3 must keep it there.
- **Hills.** Earth cities use Real Earth's hills. The development exports have none, so theirs were drawn at random. That checks the arithmetic, impassable tiles included, and says nothing about realism there.
- **Two winds are kept.** `WindMs` stays the region's, so clouds follow it. `LocalMs` is the wind on the ground, for the map in 4B-3.
- Builds have no warnings and the climate tests pass (13,820). No game launch.

Code: [local wind](../../src/Climate/AtmosphereLocalWind.cs), joined in [AtmosphereWorld](../../src/Climate/AtmosphereWorld.cs). The switch is whether a colony's surroundings are passed in.

```bash
python3 -B -m tools.atmosphere.export_4b
```

```bash
/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/parity_4a/Parity.csproj -c Release -- local
```

## 4B-3 windowed run · registered 29 December 2026

**One windowed launch, approved by the owner.** It runs [atmosphere-local-wind.feature](../../Mod/Pickle/Features/atmosphere-local-wind.feature) on `11-dev-earth30`, with the Beijing twin, the stormy coast and the nearest open tile at the foot of mountains.

- Each colony's surroundings are read on the main thread, rounded as saves round them. If a nearby tile has a missing value, the whole world stays on 1.1, as for the colony's own tile.
- **Shape:** ground wind differs from the region's in more than half the hours. At the mountain edge, the region's wind keeps a share that differs by more than 10 points between sides.
- **Map wind:** within 1e-4 of the ground wind formula at 400 moments, and visibly apart from the region's.
- **Loading:** every hour identical. **Checkbox cleared:** no new hook is left and the 1.1 wind at the twin is as before.
- **Cost:** 3 microseconds a tick for each colony.
- **Console, afterwards:** it repeats every hour from the saved values, both winds included, and all else is as without the local wind.

**Known risk:** memory sits near its 100 MiB limit, accepted in 4A.

### 4B-3 results · 29 December 2026

**The local wind works in the game. The scenario still ended as failed, 0 of 1, on a faulty check of mine.** One windowed launch, 22 seconds of play.

| Check | Result | Mark |
|---|---|---|
| Stormy coast 72375 | region 4.00 m/s, ground 4.13, changed in 989 of 1,440 hours | over half |
| Mountain edge 34166 | region 2.26 m/s, ground 1.57, changed in 1,409 hours | over half |
| Mountain edge, share of the region's wind by side | 58% from the south to 73% from the west | over 10 points apart |
| Map wind | exactly the ground wind formula at both, up to 0.31 and 0.88 from the region's | 1e-4 |
| After a save and reload | every hour identical | identical |
| Checkbox cleared | hooks gone, 1.1 temperature and storms back at both older colonies | 1.1 back |
| Cost | none measurable (-2 microseconds a tick) | 3 |
| Memory / preparation | 93.5 MiB / 1.9 s | 100 / 15 |
| Console, from the saved values | 1,440 of 1,440 hours at both, and all else as without local wind | identical |

- **The failure:** 1.1 wind at the twin differed by up to 1.66 before and after. The reload lay between the two readings, and the game seeds each map's wind noise from the map object (`WindManager.BaseWindSpeedAt`, `Map` has no hash of its own), so the noise is new after every load, with or without this mod. The check now runs before the reload. **The corrected scenario is built but has not run.**
- **Not reached:** the last two steps, logged errors and collected limits. Read by hand, the log has no error except the failed step itself, and no number missed its limit.
- The mountain edge has mountains on three of six sides, so it is fairly calm all round. An edge with one mountain side should show more contrast.
- Wind power is not balanced yet. That is 4F.

### 4B-3 second launch · 29 December 2026

**The corrected 1.1 wind check passes, and so does every wind check. The scenario still ended as failed, only on memory: 106.5 MiB, limit 100.** One windowed launch, approved by the owner.

- 1.1 wind at the twin is exactly as before at 60 of 60 moments. No errors were logged. Wind and weather are identical after loading. The console repeats 1,440 of 1,440 hours at both colonies.
- Tick cost: 0.18 microseconds for each colony, limit 3.
- **Memory:** the first launch read 93.5 MiB with the same mod code. The local wind stores two numbers an hour and up to 36 nearby tiles, about 25 KiB for a colony with two years ready. In the console the same planet keeps 43.6 MiB, inside the 30 to 44 seen in 4A. Since the 4A memory fixes, game readings have run from 93.5 to 106.5. The reading counts the whole game's memory before and after, so it moves with whatever else the game does. That is the likely cause of the 13 MiB swing, not a proven one.

**Waiting for the owner:** accept this memory reading and close 4B. No further launch is planned.
