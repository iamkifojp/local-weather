# Floodwater and river floods · 11f · 19 December 2026

RimWorld `1.7.5041 rev1065`, macOS arm64, windowed, all DLC, Planetsmith `2.3.1`, Settlements Addon `1.0.1`, development world `local-weather-11-dev`, Balanced. Both trial switches in [RiverFlood.cs](../src/Game/RiverFlood.cs) default to off, so ordinary play is unchanged. Core has no flooding.

- Model: [StormFlood.cs](../src/Climate/StormFlood.cs) · [StormFloodChecks.cs](../tests/Climate.Tests/StormFloodChecks.cs)
- Hook: [RiverFloodPatch.cs](../src/Patches/RiverFloodPatch.cs), called after the storm calendar in [StormStagePatch.cs](../src/Patches/StormStagePatch.cs)
- Live test: [river-flood.feature](../Mod/Pickle/Features/river-flood.feature) · [RiverFloodSteps.cs](../tests/Pickle.Steps/RiverFloodSteps.cs)

## Storms that flood rivers

- Monsoon and Marine episodes may start the game's own `SeasonalFlood`. Other families never do. The [chance](#flood-chance-from-moisture-and-season) depends on the storm, the tile's moisture and the season. The draw comes from the episode ID. Nothing is saved and no game random number decides it.
- Each episode has one flood tick, in the middle of its heaviest band. If liquid rain from that storm is not running on the map then, the flood never comes.
- Required: Odyssey, player home, river, at least −7 °C, an open river bank, no river flood already active, no condition that blocks incidents, and a scenario that allows river floods. The bank check matters because the game sends its letter even when the flood has nowhere to go.
- No cooldown. The flood is spawned directly, so it does not start the storyteller's 40 days. Odyssey's incident sets no other limit beyond player homes, which the trial checks itself. A limit added by another mod would not apply to storm floods. The start runs on its own random seed and leaves the game's random state unchanged.

### Flood chance from moisture and season

Set at [Gate D](archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-d-storms): the owner asked for the chance to follow moisture and vary by season. It replaces the first trial's flat 35% and 10%.

**Chance = storm family × moisture × season × strength**, capped at 100%.

| Part | Value |
|---|---|
| Storm family | Monsoon 0.25, Marine 0.05, others 0 |
| Moisture | Planetsmith's rainfall over evaporation, capped by Planetsmith at 3. One yearly figure per tile |
| Season | 0.2 to 1, following that family's own chance against its yearly peak. Always 1 during snowmelt, and where the tile has no seasons |
| Strength | 0.5 to 1.5, averaging 1 |

Moisture does not change through the year, so it sets how flood-prone a place is and the season part supplies the variation. Every colony under a storm shares one draw, but a wetter colony can flood where a drier one does not.

### Estimated floods per year

Thirty-year offline replay with climate inputs from the development sites and a synthetic season. It treats every site as if it had a river, and a flood as lasting nine days. Sites 2 and 7 have rivers. Live vetoes and torrential water (below) would lower these figures. At cold sites 4a and 4b some winter Marine storms counted here would fall as snow and flood nothing.

The seasonal columns give the chance that a storm of average strength floods. A dash means no such storm came in that season.

| Site | Moisture | Summer | Autumn | Winter | Spring | Floods a year | Time flooded |
|---|---:|---:|---:|---:|---:|---:|---:|
| 2 | 1.60 | 39% | 10% | 3% | 30% | 1.13 | 17% |
| 3 | 3.00 | 6% | 13% | 6% | 6% | 0.67 | 10% |
| 4a | 3.00 | 6% | 11% | — | 14% | 0.37 | 6% |
| 4b | 3.00 | — | 14% | — | — | 0.03 | 0% |
| 7, before typhoons | 1.36 | 33% | 24% | — | 22% | 0.33 | 5% |
| 1, 5, 6, 8 | 0.10–2.04 | — | — | — | — | 0 | 0% |

Years differ. Site 2 had 4 years without a storm flood, 18 with one and 8 with two. These figures include [rainy-season length following strength](STORM_SCHEDULE.md#monsoon-length). Site 1 is wet but has no Monsoon or Marine storms, so it gets no storm floods.

## Season of random river floods

The game reads spring on whichever world tile is selected, counts from the start of the game instead of the calendar, and reuses one answer for every map asked about on the same tick. The trial reads the target map and asks each time. The 40-day rule and every earlier check still apply, and no random flood starts on top of an active one.

| Season | When |
|---|---|
| Snowmelt | Winter minimum −5 °C or colder, warming, seasonal temperature −1 to 10 °C |
| Rainy season, fronts | That family's chance is at least half of its yearly peak, where the peak is at least 0.02 |
| Unexplained | No such window in the climate. The game's spring or permanent summer stands, read on the target tile |

Survey of all 5,993 river tiles at 12 dates a year: open at 8.3 dates on average, against 8.4 with the game's season on the target tile. No tile loses its floods. 3,570 are open all year and 4,565 are unchanged at all 12 dates. Boreal river tiles fall from 3.0 to 2.5 dates and tundra from 3.0 to 1.9. Site 2 moves from spring (days 32–42 of those sampled) to its rainy season and fronts (days 42–57 and 2–7). Site 7 has too weak a monsoon for its own window and stays open all year, as in the game.

## Measured floodwater

Two 250 × 250 river maps. Hours are in-game and sampled every four. Percentages are of cells that are not normally water.

| Case | Site 2 peak | Site 7 peak | Dry again, sites 2 / 7 |
|---|---:|---:|---:|
| Ordinary rain, 24 h | 0 | 0 | — |
| Torrential rain, 24 h | 6,223 (11.3%) at 24 h | 5,600 (10.2%) at 24 h | 52 h / 48 h |
| River flood | 9,871 (18.0%) at 72 h | 4,875 (8.8%) at 80 h | 204 h / 220 h |
| Torrential rain, 36 h, river flood tried at 24 h | 9,555 (17.4%) at 36 h | 8,600 (15.6%) at 36 h | 76 h / 72 h |

- Stepping onto floodwater cost a colonist 45% more time at site 2 and 60% more at site 7, averaged over 200 cells each. The sample was all `ShallowFloodwater` at site 2 and all `MarshFlood` at site 7. This is the game's movement cost, not a timed walk.
- **Torrential water blocks the river flood.** After 24 hours it had covered every open bank on both maps, so no river flood could start. A storm that follows torrential rain can therefore lose its flood. This matters for typhoon stages in 11g.
- A scheduled storm ends torrential rain, and the water starts receding. Seen live at site 7 when a thunderstorm arrived.
- Reload: 1,112 river-flood cells became 1,113 over nine ticks and 1,605 torrential cells were unchanged. The same river flood kept rising to 2,224 and did not start again.
- Saltwater is not a source ([11a audit](STORM_AUDIT.md#flooding)). Do not promise a storm surge.

## Evidence

- After the Gate D change: `-- storm-flood .local/11a/fixtures` passed, and the trigger, season and reload scenario passed 1/1 (`pickle-756gvtn4`), with a 43% chance read live at site 2. The floodwater measurements were not repeated, since the flood itself is the same.
- Before it: `Climate.Tests` passed in full. `-- storm-flood .local/11a/fixtures` prints the yearly replay.
- `zsh .local/11a/run.sh 'all-dlcs|river-flood.feature|0'` passed 2/2, exit 0 (`pickle-dgts3rz3`). Data in `.local/11f/season.json` and `.local/11f/floods.json`.
- Four earlier launches failed on the test itself: a staged storm skipped by an already planned calendar (`pickle-jjfd8nis`), a count of all letters (`pickle-vbqcdwem`), an exact water count across a reload (`pickle-iny0ofg0`), and torrential rain assumed to outlast a scheduled storm (`pickle-kzce4nfi`).

**Not tested.** Core-only launch with the new hook, Windows, existing storm features after the calendar gained its flood tick, natural storm floods over a full year of play (one natural storm is [tested](STORM_SCHEDULE.md#monsoon-length)), a live Marine flood, one storm flooding two colonies, a live snowmelt incident, torrential rain arriving during a river flood, freezing during a flood, losses to buildings or crops, and the Workshop scene. Site 7 repeats after typhoons in 11g.

## Typhoons and sea storms · 11g-2 · 19 December 2026

Torrential rain can now trigger a storm flood, and [typhoons](TYPHOON_OUTLOOK.md#typhoons-on-loaded-maps--11g-2-trial--19-december-2026) flood with a weight of 0.25 in any season. A sea storm (Marine) was staged on a loaded river map for the first time: the one that drew a flood started exactly one, the one that did not started none (`pickle-3l59dq0d`).
