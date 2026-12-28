# 4B · Local winds

Plan written 29 December 2026 by Claude Code. **Awaiting the owner's approval. No code written and nothing scored.** The stage was assigned to Antigravity. The owner asked for it in a Claude Code session, and the rotation allows a substitute.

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
