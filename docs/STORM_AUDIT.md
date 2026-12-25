# Scheduled storm feasibility · 11a-1 · 18 December 2026

RimWorld 1.7.5041 rev1065, Planetsmith 2.3.1 and Settlements Addon 1.0.1. Evidence comes from the installed Assembly-CSharp.dll, Core and expansion Defs, Planetsmith source and [windowed game probes](../Mod/Pickle/Features/storm-audit.feature). These are candidate hooks and constraints for 11c onward. No runtime patch is installed.

## Selecting weather

**Use the map's WeatherDeciderTick at a stage boundary.** The first StartInitialWeather on tile 33113 ran off the main thread and set Clear at age 0 with duration 10,000. The two subsequent settlements ran on the main thread, with nonzero ages and their own previous weather. Leave both paths alone. Respect opening protection. On an eligible loaded map join only the remaining time. Key the decision to the decider's map and the absolute regional clock, independent of camera selection. The probes use relative game ticks within one save.

Map ticks conditions, WeatherManager (including age increment and workers), then WeatherDecider. Normally age > effective duration calls StartNextWeather → ChooseNextWeather → TransitionTo → random duration. Tutorial Clear precedes forced weather in the chooser. At a valid onset call TransitionTo once and store remaining ticks minus one. Let the original decider run on that tick too. Age zero cannot exceed a nonnegative duration. For the same weather keep the age and add it to that duration. A second TransitionTo would end the current worker without restarting it, including torrential flooding. Never force a second draw, edit shared Defs or call patched odds recursively. The timing probe measured zero selection error at both boundaries, ticks 8 and 128, against a 10,000-tick Clear. Workers observe the change next tick.

Keep vanilla expiry, including its quarter-duration rule for large fires, unsuitable temperature or Anomaly brightness changes. Yield to tutorial, protected conditions, disabled settings, unknown selection owners, missing inputs, orbit and pocket maps. Recheck local vetoes even during a continuation. Disabling must stop new interventions without truncating current weather. A test-only reverse patch supplies the vanilla eligibility control. For shipping, validate signatures, owners and inputs before mutation. Fall back to ordinary selection on a failed check. Validate continuation separately because the chooser rejects a repeated non-repeatable Def. Never use its zero alone to infer the reason.

ForcedWeather scans all affecting conditions and takes the last non-null result. Immediately suppress storm effects on that map while leaving the transition to RimWorld. A differing forced weather uses an age threshold of 4,000 or the Anomaly override (600 for Gray Pall). Gray Pall's condition transition of 180 is separate. Its End calls StartNextWeather. A permanent condition must not stop the regional clock. Game saves retain current and last weather, age, duration, lockout and the condition. Recompute the window after load. Predictable Weather takes over initial, chooser and next calls and persists its own queue. The owner declared it incompatible after a forced interruption left the seven queued entries unchanged through reload.

## Early expiry and rejoining (11a-1 A)

Check for a join at a stage boundary, on a new map’s first safe tick, or once when the last blocking restriction clears. Keep observing local protection while the regional clock advances. A change in current weather or a mismatch with the plan is never a join trigger. If vanilla ends a stage early, leave its replacement alone until a genuine clearance or the next boundary. On clearance, evaluate the stage current **now** and join only the remaining ticks if eligible. A second independent interruption may have its own clearance. No cooldown or replay.

For 11c, track the previous blocked state per loaded map in memory. After loading, rebuild it from current conditions and retain the serialized weather and duration. Loading an existing colony does not count as landing or clearing a veto. Observe a continuing veto so its eventual clearance still works. Check all protections together, including brightness changes, fire danger and the **planned** weather’s temperature range. Never infer clearance from the replacement weather becoming suitable.

The [timing probe](../tests/Pickle.Steps/StormTimingSteps.cs) on tile 33113 started Rain at tick 6 with duration 119. During an Anomaly brightness change RimWorld cut the stage at tick 36 (age 30 > floor(119 / 4)). The replacement aged uninterrupted for ten ticks. The test completed the brightness interpolation directly for deterministic timing. The next decider call at 47 joined the remaining 79 ticks once and expired at the original end, 126. Both continuation and fresh entry were vetoed while changing. This exercises a real decider with a staged brightness change. Fire, temperature and overlapping veto transitions still need live coverage in 11c.

## Wet sequence selection (11a-1 B)

Decision 4 needs no paired live odds hook. The episode fixes a sequence of weather IDs before the map tries to join. At a change, check the planned Def alone against local protections and positive vanilla eligibility. If vetoed, leave the map to RimWorld. Never roll a replacement from the other wet Def. Continuing the same weather requires independent checks because repeat suppression makes ordinary chooser odds ambiguous.

On Core and all DLCs the opening rejected planned RainyThunderstorm without substituting Rain. After advancing to day ten, the test supplied Rain then RainyThunderstorm. Each transition read only its own vanilla weight through the reverse patch. No call to the patched odds method is required by the probe. Between episodes the normal chooser still evaluates all candidates with 10g modifiers.

The 11d comparison still needs **both** weights in matched replay data to calculate the proposed ratio. Leave missing or zero choices alone, keep FoggyRain separate and measure wet hours independently of the combined weight. This probe establishes the selection mechanism only. It does not calibrate a sequence or validate a forecast.

## Loaded eligibility

Positive biome entries in the all-DLC run are grouped below. For Core alone remove expansion biomes and all mutators in this table. These are candidate sets before local checks. Resolve the loaded data again for other mods.

- **Common** includes BorealForest, Tundra, ColdBog, TemperateForest, TemperateSwamp, TropicalRainforest, TropicalSwamp, AridShrubland, Glowforest, Grasslands, LavaField and Scarlands. The last four are expansion biomes.
- **Dry** includes Desert and ExtremeDesert. **Ice** includes IceSheet, SeaIce and GlacialPlain (expansion). **Wide** combines Common, Dry and Ice.
- **Wet checks** apply where rainRate > 0.1, including hard snow and Blizzard. These are eligibility checks, separate from counting liquid rain.
- All entries except GrayPall have minimum monolith level zero. All temperatures are inclusive °C. An open end represents the Def limit of ±999.

| WeatherDef | Source | Base biomes | °C | Repeat | Days 0–7 | Wet checks | Frequency mutator |
|---|---|---|---|---|---|---|---|
| Clear | Core | Wide + Labyrinth (expansion) | any | yes | yes | no | SunnyMutator |
| Fog | Core | Common | any | no | yes | no | FoggyMutator |
| Rain | Core | Common + Dry | 0–100 | no | yes | yes | WetClimate |
| FoggyRain | Core | Common | ≥0 | no | yes | yes | WetClimate |
| RainyThunderstorm | Core | Common + Dry | ≥0 | no | no | yes | WetClimate |
| DryThunderstorm | Core | Wide | ≥0 | no | no | no | — |
| SnowGentle | Core | Wide | ≤−0.5 | no | yes | no | WetClimate |
| SnowHard | Core | Wide | ≤−0.5 | no | yes | yes | WetClimate |
| Overcast | Odyssey | Common except Glowforest and Grasslands, plus Ice | any | no | yes | no | — |
| Windy | Odyssey | Tundra, Ice, Grasslands, LavaField | any | yes | yes | no | WindyMutator |
| Sandstorm | Odyssey | Dry | ≥10 | no | yes | no | — |
| Blizzard | Odyssey | BorealForest, Tundra, Ice | ≤−0.5 | no | yes | yes | WetClimate |
| TorrentialRain | Odyssey | BorealForest, ColdBog, TemperateSwamp, TropicalRainforest, TropicalSwamp, Glowforest | 0–100 | no | yes | yes | — |
| GrayPall (control) | Anomaly | Wide | any | no | no | no | — |

WeatherDecider.CurrentWeatherCommonality rejects repeats, invalid temperature, low favorability before day eight, active rain locks, preventRain and unmet Anomaly levels before biome weighting. GrayPall needs level 1 or Ambient Horror for ordinary draws. Forced conditions bypass ordinary odds. Both Odyssey drought stages prevent rain. A large fire multiplies the wet base by 15. See the [approved fire trial](#large-fires-and-temperature-incidents). Apply rainfall curves and condition factors, then tile workers in order. Each listed frequency mutator adds 10 and multiplies by 1, so it can create weight even when the biome has none. It cannot reverse an earlier hard veto. Rain, rainy thunder, foggy rain, fog, both snows, Blizzard and TorrentialRain have zero rainfall factor at 0 mm. Inspect actual positive weight on the tile. Never infer eligibility from a storm label alone.

**Site consequences.** Check the river sites for TorrentialRain specifically. Windy is absent from ordinary temperate forest and Blizzard from many cold interiors. Use ordinary rain or snow when necessary and omit unsupported labels. Avoid promising Dust on Core. BlindFog and ToxRain stay outside the planned stages.

## Source climate and distance

On the 30% local-weather-parity-beta surface, Core and all DLCs agreed. WaterCovered means elevation ≤0 and includes three distinct biomes.

| Biome | Tiles | Tile mean °C range | Winter minimum range | Summer maximum range |
|---|---:|---:|---:|---:|
| Ocean | 57,025 | −36.71 to 33.51 | −58.65 to 30.31 | −14.78 to 37.61 |
| Lake | 609 | −21.33 to 33.18 | −40.52 to 28.78 | −2.14 to 37.89 |
| SeaIce | 3,034 | −33.98 to −21.50 | −55.32 to −39.16 | −12.64 to −2.23 |

SeasonalityPass applies the seasonal swing to all tiles. Ocean and SeaIce coastal anomaly and monsoon strength were zero throughout. Lake values varied. Sample upwind Ocean by biome, use the source's seasonal air temperature only as a proxy and exclude SeaIce. No verified observation of surface water temperature or seasonal ice cover. Withhold open-water and sea-effect claims until independently supported. Use land exposure, prevailing wind and saved StormTrack for direction, land moisture and seasonal contrast for rain. A track is a belt, not a moving storm.

PlanetsmithClimateCache serializes the eight climate arrays and both track arrays as half floats. Quantize before decisions even on a fresh world, reject the 999 seasonal sentinel, and preserve missing-input fallback. TileScale.Width is saved separately and was 1 here. Use TileScale.DistanceTo(n) = (n − 0.5) × Width + 0.5 for shore-relative distance and TilesAt for its inverse. TilesToCover rounds distance / Width up to at least one step. TileScale.Of snaps the average tile width/radius relative to 0.004957625 to powers of √3. Do not assume kilometre distances. Alternate sizes, seams, incomplete layers and reload classification are 11b checks.

## Sky, travel and damage

- WeatherManager blends rain, snow, wind, movement and accuracy over 4,000 ticks. Max range uses the current Def. SkyManager.CurrentSkyTarget blends previous and current WeatherWorker targets, then darkens with conditions, applies live events and finally sky-affecting things. Overlays blend separately. Trial colour before conditions and flashes, preserve glow and later effects, and measure functional dimming separately. Both weather workers can still fire events during a fade.
- Core thunder Defs each roll flashes and strikes independently with probability strength / 1,200 per tick. Lightning chooses an unroofed standable cell when untargeted and creates a radius 1.9 flame explosion when unfogged. Dry lightning does not guarantee ignition.
- Sandstorm, BlindFog and Blizzard block spawned shuttle launches through CompShuttle.CanLaunch using perceived weather. Perception changes at 18%, 50% or 82% of the transition according to priority. Active conditions can veto separately. An assembly-wide field reference scan found only this getter reading WeatherDef.preventsShuttleLaunch. No basis to claim the same grounding for gravships. Actual flights remain for the travel trial.
- Tornado starts in a random direction for 2,700–10,080 ticks, moves 0.02833 cells/tick with noise steering, and fades over 120 ticks. Close damage reaches 4.2 cells every 15 ticks, distant damage reaches 10 with mean interval 15 ticks, roofs are checked every 20. Base damage is 30 TornadoScratch with distance and target modifiers. Thick roof, natural rock and unowned wall checks protect damage cells. Movement itself has no mountain veto. **Do not use an unconstrained vanilla tornado.** Require spawn and swept movement guards before damage, verify reload and termination at core exit, or omit it.

## Flooding

**No storm surge from TorrentialRain.** WeatherWorker_TorrentialRain spawns a flood at start and destroys it at end. GetInitialCells excludes saltwater and fully roofed bodies, then takes water cells adjoining land. The isolated single-source probe used the real water-body classifier, worker and first spread call. WaterOceanShallow produced no flood and zero wet neighbours. WaterMovingShallow and WaterShallow each produced one wet neighbour. This bypassed the 4,000-tick delay for the spread check. Foundations and edifices block spread. The worker uses source flood terrain, queues removal after 2,000 ticks plus stagger, and persists flooded cells. Test natural shorelines, travel, overlap and recession later. A coastal river can flood independently of seawater.

**River incident.** IncidentWorker_SeasonalFlooding.CanFireNowSub requires a surface river and outdoor temperature ≥−7 °C on the target, then reads spring or permanent summer using TicksGame and the selected world tile. Selecting tile 9 instead of river tile 45 reversed eligibility with the same target at 6.56 °C. The controlled boundary passed at −7, failed at −7.01 and rejected riverless 33113. These were direct subchecks. The outer CanFireNow also caches a result by tick and applies storyteller checks. Do not reuse that result across targets. Test target-local season and absolute date against the regional calendar before changing the storyteller path.

For 11f preserve vanilla player-home and 40-day refire rules for random incidents. For a scheduled serious rain stage, check the actual map's river links, usable river terrain, temperature, active flood and other protections explicitly. Decide once from the episode, never add a cooldown, never duplicate an active flood. The game spawns SeasonalFlood at map centre and seeds actual river banks. It can end early below −7 °C or without a source. Otherwise its 240,000-tick expansion budget precedes a further 240,000–360,000 ticks of holding time. Recession is staggered after roughly 8–10 days. Do not promise a fixed duration.

## Large fires and temperature incidents

In 1.7.5041 FireWatcher sums 0.5 plus size per fire and flags totals above 90. It refreshes every 426 ticks. The flag is map-wide and independent of biome, fuel and roofs. WeatherDecider shortens the effective current duration to a quarter and multiplies eligible biome weights with rainRate > 0.1 by 15. This improves the chance of relief without guaranteeing a rain event. Ordinary seasonal odds already default to neutral during large fires.

Fire takes extinguishing damage when blended RainRate exceeds 0.01 and the fire is vulnerable to rain. Thick roofs prevent this. Rain, FoggyRain and RainyThunderstorm each have rainRate 1, DryThunderstorm has 0. Lightning can cause flame damage even during rain. Some snow also has rainRate 1. Use explicit stage identities for this trial.

**Winter lightning · 11d.** In 1.7.5041 both Core thunder weathers require at least 0 °C at selection. There is no calendar ban. A warm winter day can qualify and an existing storm can continue briefly into a freeze. Core SnowGentle and SnowHard and Odyssey Blizzard have no strike event and each has rainRate 1. Separate Flashstorm incidents have no temperature test in their Def or IncidentWorker_Flashstorm. GameCondition_Flashstorm can call strikes independently. These rules do not identify the most common cause of fire in a colony.

**Approved for trial in 11c.** During a large fire allow eligible scheduled Rain, FoggyRain and RainyThunderstorm where they bring relief. Preserve existing relief without replacing or extending it. Yield on dry stages and leave additional hazards such as torrential flooding to their separate reviews. Keep the vanilla duration reduction, ordinary odds boost and other vetoes. Never trigger an extra storm because of fire or repeatedly force a stage back after early expiry. Compare time to first relief, time to containment, new ignitions and losses against storms off, including a built desert colony. Compare wet thunder separately with plain rain.

HeatWave and ColdSnap shift temperature by up to +17 and −20 °C respectively. Their ordinary incident workers check seasonal temperature (heat ≥20 °C, cold strictly between 0 and 15 °C) alongside other incident rules. TileTemperaturesComp adds condition offsets to live outdoor temperature separately from the seasonal value. Neither condition forces a particular weather. Actual temperature limits still apply. Scheduled stages are not paused during either incident ([owner decision](archive/IMPLEMENTATION_PLAN_1.0.0.md#temperature-incidents-scope)). The offset continues and the weather temperature limits decide eligibility.

## Gate A measurement proposal

For each site and DLC separately, compare unrounded annual shares for complete local years after the eight-day opening. Use the same settings, tile, eligibility and calendar windows for measurement and the Weather tab. Split intervals at boundaries. Count ticks by current Def, including ordinary and scheduled weather. Match TileRain's liquid definition (positive rain rate and no snow), report snow separately (positive snow rate), and count dry, cold and ineligible hours in the denominator. Use controlled years without imposed weather, fires, droughts, incidents or scripted lockouts for calibration. If interrupted, report separately and replace the controlled year. Keep an unfiltered play series with every tick and label exclusions and missing estimates. Report year-to-year spread, sample sizes, the paired change from storms off and the separate §8 absent balance result.

The owner accepts absolute long-run annual error ≤5 percentage points separately for rain at each site and frozen time on cold sites at Balanced. No individual-year clamp. Target zero ticks of slip for an eligible loaded stage at the decider and the first eligible tick for arrivals or clearance. Report blended onset separately. See [Gate A](archive/IMPLEMENTATION_PLAN_1.0.0.md#storm-gate-a) for visual, hazard and performance criteria.
