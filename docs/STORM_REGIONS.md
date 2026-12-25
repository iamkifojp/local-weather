# Regional climate trial · 11b

**Current 11d trial** · See the [seasonal retune and later-year checks](STORM_SCHEDULE.md#season-retune) for changes to the earlier rules and results below.

**Gate B recommendation · 18 December 2026.** Keep the local rules for the first scheduling trial. Keep spatial gradients diagnostic. The nine [development sites](STORM_FIXTURES.md) each select their intended family on the all-DLC profile. Core omits dust and the blizzard stage. These sites were selected for those qualities, so this checks consistency only. Frequency, duration, losses and forecast accuracy need later trials.

[Season matrix, gradients and temperature bands](STORM_REGION_TABLES.md) · [Rules](../src/Climate/StormClimate.cs) · [Trial query](../tests/Climate.Tests/StormTrial.cs) · [Checks](../tests/Climate.Tests/StormChecks.cs) · [Survey](../tests/Pickle.Steps/StormClimateSteps.cs) · [Table generator](../tests/ReleaseChecks/storm_regions.py)

**Updated in 11c · 18 December 2026.** The rules moved to [StormClimate](../src/Climate/StormClimate.cs), so tests and the game share one copy. The [Gate B decisions](archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-b-approved) are applied below and the season matrix is regenerated. Only sites 2, 3 and 4a changed. See the [schedule trial](STORM_SCHEDULE.md).

## Landing preview drafts

These are candidate lines for supported climates once the corresponding episodes exist. Each needs its listed live check before display. The temperature table uses player units and separate ordinary and conditional columns. Keep the algebra off the screen.

| Site | Draft | Local evidence and next check |
|---|---|---|
| 1 | Hot, humid afternoons can bring thunderstorms throughout the year. | Even winter reaches 31.9 °C on the seasonal curve. Check start hours and clearing. |
| 2 | The wet season brings rain to this southern coast in summer. | Monsoon share 90%. Check sustained rain and river conditions separately. |
| 3 | Winds from the sea bring rain. The coldest spells can bring snow instead. | Upwind Ocean, seasonal minimum −1.5 °C. Check transitions before claiming winter gales. |
| 4a | Snow showers can reach this coast when winds blow in from the sea. | Upwind Ocean, winter −20 °C. No evidence of open water or a sea-effect mechanism. |
| 4b | Heavy snow is possible through the colder months. Summer can bring lines of thunderstorms. | Inland, winter −36.8 °C and summer 12.2 °C. With Odyssey add “Blizzards are possible.” Verify summer squalls and accumulation. |
| 5 | Summer lightning can start fires before rain reaches this dry region. | Strong rain shadow and little moisture. Verify ignition and fire relief. |
| 6 | Winds from the desert can bring dust storms. | Dry upwind terrain and Sandstorm weight. Odyssey only. Leave the storm line blank on Core. |
| 7 | Summer winds off warm seas can bring typhoons to this coast. | Easterly ocean access and summer air over water near 33 °C. Check source, timing and inland weakening. |
| 8 | The rain shadow favours clear spells inland. | Equatorial interior with little moisture. Check clear runs before claiming long lulls or turbine effects. |

## Decision rules

Local summer uses the saved summer maximum, winter the winter minimum, and both shoulders the midpoint. These four representative temperatures screen candidates. Only the live game can decide whether a stage is eligible at a particular hour. Use local seasons, swapping summer and winter across hemispheres. Near the equator these labels still describe the local thermal cycle. Preserve the game's actual temperature curve for prediction.

The absolute belt latitude follows the saved track, including the straight fallback. Moisture is Planetsmith rainfall divided by evaporation, capped at 3. Higher means wetter. Shore distance uses saved continentality. Use the tuned monsoon share only as a selector, with no second rain multiplier. Upwind uses the best aligned neighbour and the lower tile ID for ties. Ocean excludes SeaIce. The proxy over water is seasonal air temperature. Thresholds are hypotheses for comparison.

| Flag and explanation | Candidate test | Required local weather support |
|---|---|---|
| 1 Thunder | Belt below 30°, moisture ≥1, temperature ≥25 °C | RainyThunderstorm |
| 2 Monsoon | Summer, wet share ≥35%, temperature ≥15 °C | Rain |
| 4 Marine | Belt 30–60°, moisture ≥1, temperature ≥−5 °C. Outside autumn also a positive belt wind score. Chance falls inland | Rain |
| 8 CoastSnow | Belt 30–60°, upwind ocean, moisture ≥1, temperature ≤4.5 °C | SnowGentle and SnowHard |
| 16 InlandSnow | Continentality ≥0.7, moisture ≥1, temperature ≤−0.5 °C | Both snow types |
| 32 Dry | Moisture below 0.5, temperature ≥20 °C, shadow ≥0.5 | DryThunderstorm |
| 64 Dust | Moisture below 0.5, temperature ≥10 °C, upwind desert | Sandstorm |
| 128 Cyclone | Summer, belt 5 to under 30°, ocean to the east with summer air ≥26 °C, and the upwind neighbour is ocean, local ≥20 °C | Rain as the base stage |
| 256 Settled | Belt below 10° or 25–30°, continentality ≥0.7, moisture below 1, shadow ≥0.5 | Ordinary clear weather |
| 512 Squall | Inland moisture test, summer ≥10 °C, seasonal span ≥30 °C | RainyThunderstorm |
| 1024 Blizzard | Inland snow candidate | Blizzard |

**Rain or snow near freezing.** The season is only a cue, so a windward coast keeps both families within 5 °C of the rain and snow limits. Live temperature then decides. The game allows rain from 0 °C and snow up to −0.5 °C, so neither can start between those values. A stage that meets that gap leaves the weather to the game until the temperature moves out of it.

**Cyclone inputs.** The sea temperature comes from the warmest ocean neighbour to the east (30–150°), never from an upwind ocean on another side. An ocean to the east and wind from the sea are separate requirements. A tile known to lack either is a known no, not a missing estimate.

**Saved precision.** The monsoon share uses the half-precision monsoon strength and whole-millimetre rainfall that the save keeps.

Compare with the [expected matrix](STORM_FIXTURES.md#9--9-expected-outcomes-matrix-by-season-and-dlc). Site 2 sits in a calm belt and gets a marine flag in autumn only, accepted at [Gate C](archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-c-approved). Site 3 keeps rain and snow in winter. Site 4a has a vanilla Blizzard weight but misses the inland rule. Site 6 lacks the strong shadow for enhanced dry lightning. The settled rule misses possible clear spells at 2, 5 and 6. 11d calibrates the new subtropical belt. These are useful controls for 11c. No omitted candidate excludes ordinary vanilla occurrences. The cyclone screen covers only direct coastal exposure. Later work must test path, attenuation, late-summer timing and additional stages.

## Gradients and boundaries

Each probe takes up to eight tangent directions, choosing the best forward neighbour above 0.5 alignment at each step. Use the spherical centers to avoid wrapping longitude manually and change the tangent basis near the poles. Stop at a missing direction or beyond 48 hops per ray. Use Planetsmith TilesToCover for 1, 3, 6 and 12 normal widths. Maximum 33 records including the center. Deduplicate endpoints at each radius before averaging absolute differences from the center. Group the outer two distances into four 90° sectors and report the largest difference between opposite means. Incomplete sector pairs make the sector measure unavailable. Sectors are relative to each probe. Directional samples can overlap.

On this default world the elevation correction adds back 0.006 °C per metre above 250 m up to 45 °C, with cooling tuning 1. The survey rounds elevations to save precision and uses half-precision seasonal and moisture fields. Both profiles and both save stages matched on all 372 samples. The land sites each supplied 33 readings, the ocean 21, polar 29 and partial edge 25. The seam and straight-track checks cover both poles and ±45° as well as the equator. Alternate widths 0.5 and 2 were tested through the scale API only.

A larger search changes the apparent signal. Site 4b goes from 0.26 °C winter contrast at one width to 3.50 °C at twelve. Site 3 rises from 1.37 to 5.11 °C. Moisture differences vanish at both snowy sites and at the ocean and polar probes. Ocean sectors are incomplete. The observed differences do not establish extra predictive value, so the query needs no neighbourhood scan beyond the local exposure inputs. Flat fields produce zero gradients. No scheduling seed, weather history, pressure proxy or random draw enters the query.

## Proposed additive v1 contract

> **Built in 11i-1 · 19 December 2026.** [API.md](API.md#trygetstormclimateplanettile-tile-out-stormclimatesample-sample) describes what shipped. The proposal below is kept for reference.

Reserve the next free capability bit (currently 1 << 9) for StormClimate after rechecking at integration. Keep the current v1 surface and existing modifier meanings. A filter first checks for the mod, v1 and the capability, then binds the new method optionally. An older runtime or absent mod yields unavailable. No reference to a new type is needed on the older binding path.

```csharp
bool TryGetStormClimate(PlanetTile tile, out StormClimateSample sample)
```

The proposed value sample holds four local seasonal records and signed full-strength temperature offsets in °C. Each record carries Available, Climate, Supported and Active masks with the stable bits above. Each set climate bit also serves as the explanation code in the table. Intersect Climate with Supported to show a candidate and with Active for enabled mechanics. Missing wind, ocean, shadow or monsoon evidence clears dependent availability. Invalid surface or world, missing core fields, bad seasonal sentinel and unsafe thread return false with default output. Temperature offsets can be computed separately with only valid belt and continentality. Distinguish an unavailable estimate from zero. No strings, world references, map requirement, dated episode, probability, strike or flood promise. Reserve a separate query for scheduled windows.

The [test implementation](../tests/Climate.Tests/StormTrial.cs) takes a value snapshot for one local season. All active flags are zero during this trial. API-only must retain climate observations and neutral gameplay modifiers. Do not advertise the new capability yet. Existing v1 bindings passed with and without the mod. Actual new consumer binding, live world invalidation, thread checks, integration cost and disabled effects still require tests when the adapter exists.

## Temperature evidence

Use [the Gate A model](TEMPERATURE_VARIATION.md#round-3) with the original nine sites' own 20-year histories. Remove only the random residual, then reapply it once with the approved multiplier. For each eligible hourly start of a complete 84-hour event, apply the 4.8-hour ramps and assign each affected hour to its own quadrum, including tails from earlier quadrums. Heat requires seasonal temperature ≥20 °C at start, cold strictly between 0 and 15 °C. The volcanic column applies the unrestricted full cooling to the ordinary low. It is a conditional plateau estimate. No stacking, quests, storyteller frequencies or calendar predictions. Never display these sample extremes as hard limits. The console checks signed offsets, both hemispheres, missing inputs, order and reload. Live settings, landing and loaded-map parity remain later work.
