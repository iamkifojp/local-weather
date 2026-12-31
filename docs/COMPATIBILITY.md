# Local Weather — Compatibility & Save Safety

## Supported Game Version & Dependencies

- **Supported RimWorld version:** **1.7 only** (`1.7.5028 rev893` and `1.7.5041 rev1065` / Waylith `.NET 10` runtime verified). **RimWorld 1.6 is unsupported**; Planetsmith freezes at `1.3.0` on 1.6 and no 1.6 binary is built or claimed.
- **Required dependencies (load order):**
  1. `brrainz.harmony` — Harmony (`3.0.5.0` tested)
  2. `ludeon.rimworld` — Core (and official DLCs)
  3. `aspctt.planetsmith` — Planetsmith (`2.0.1` at `63a723e`, `2.2.0` at `1ca627b`, `2.3.1` verified across Task 10g and Task 11a–11i-2)
  4. `iamkifojp.localweather` — Local Weather

Load any optional consumer mods after `iamkifojp.localweather` if they bind at static initialization time.

The [Task 10 regression gate (10g)](TEST_RESULTS.md#task-10-regional-wind-regression-gate-10g--17-december-2026) ran the whole matrix again on RimWorld `1.7.5041 rev1065` and Planetsmith `2.3.1` with regional wind on.

The original compatibility runs used Planetsmith 2.0.1. The [2.2.0 rerun](TEST_RESULTS.md#planetsmith-220-rerun--14-december-2026) records the updated profiles and coverage. On 2.2.0, Local Weather accepts raw monsoon strengths above 1 on wet planets and keeps the derived rainfall share within 0–1.

## 1.2 weather

[6D measurements and test profiles](atmosphere/6d-performance.md) cover the new weather on RimWorld 1.7.5041 with Planetsmith 2.3.1. Earlier results below apply to the versions indicated. At the same colony, a 1.2 save took about 1.8 seconds longer to open, rising to 2.1 seconds with three settlements. Peak managed memory during loading rose by about 316–353 MiB. Warm tick times were close to 1.1.

- **Location Matters** preserved NPC settlement placement and sampled desirability across three seeds in API only and 1.2 Balanced. This held with default biome weights and with Temperate Forest excluded.
- **Odyssey** left local weather off on a crewed gravship in orbit. Surface weather resumed for the same crew on return to an anchored colony. The test used actual flight and landings with launch prerequisites supplied.
- **Rim Embark and Landing Tile Filter** agreed on Snow, Windy, Calm and Typhoons across 177,916 possible sites. Both refreshed after the typhoon sliders changed. Heavy Snow and Blizzard are unavailable in the 1.2 filters.
- **Realistic Rain, Weather Reimagined and Weathering** each ran separately through a dry-to-rain transition and a loaded typhoon. Ground precipitation and the sky panel agreed in all three runs.
- **Predictable Weather** remains incompatible. Local Weather displayed its notice and yielded weather selection and typhoon warnings before and after reload.

## Tested DLCs

| Expansion | Tested Result | Behavior |
|---|---|---|
| **Core** | Compatible | Full seasonal rain, coastal fog, day–night temperature swing, regional wind, regional storms, typhoons, tornadoes, storm wind/sky/dimming, local day-to-day temperature variation and incident scaling, wild animal outdoor temperature filter, Weather tab (climograph, comparison, local outlook), typhoon alerts, landing traits, live HUD tooltip, presets. |
| **Odyssey** | Compatible | Real `Drought` bypasses coastal fog (rain already zeroed by Odyssey) and holds back scheduled rain storms. Real `AncientHatch` pocket maps and `Orbit` asteroid maps keep unpatched vanilla temperatures, vanilla temperature incidents and neutral modifiers across save/reload and removal. On 2.2.0, `Sandstorm`, `Blizzard` and `TorrentialRain` kept exact game odds with natural zero and controlled positive weights across reload. On 2.3.1, orbit and pocket maps keep the game's wind, with no regional factor and no missing-inputs warning. In Task 11, `TorrentialRain` spreads floodwater from river and lake cells (skipping saltwater), scheduled `Monsoon`, `Marine` and `Typhoon` storms can trigger `SeasonalFlood` on player-home river maps (and storyteller random floods follow local flood seasons), `Sandstorm` and `Blizzard` participate in regional storms where eligible, and `DeepFreeze` is strictly excluded from incident scaling by def check. |
| **Anomaly** | Compatible | All 7 Anomaly `WeatherDef`s (`UnnaturalDarkness_Stage1`, `UnnaturalDarkness_Stage2`, `BloodRain`, `Undercave`, `MetalHell`, `UnnaturalFog`, `GrayPall`) remain untouched (`WeatherFactor = 1.0`, `WeatherNotAdjusted`, exact vanilla odds). In Task 11, forced-weather conditions (`BloodRain`, `DeathPall`, `UnnaturalDarkness`) and `GrayPall` cleanly hold back or yield scheduled storms and rejoin afterward; `UnnaturalDarkness`, `DeathPall`, `BrightnessChanging` (and `Eclipse`) suppress typhoon sky signs and the red sunset tint; `VoidAwakening` blocks storm-triggered river floods. |
| **Royalty** | 2.2.0 and 2.3.1 Core regressions passed | Startup, live weather odds and daily temperature passed with Royalty as the only DLC. |
| **Ideology** | 2.2.0 and 2.3.1 Core regressions passed | The same three checks passed with Ideology as the only DLC. |
| **Biotech** | 2.2.0 and 2.3.1 Core regressions passed | The same three checks passed with Biotech as the only DLC. |

## Tested Third-Party Mods

| Mod | Package ID / Workshop | Tested Version | Notes |
|---|---|---|---|
| **Location Matters** | `BlackPhoenix.locationmatters` (`3840582600`) | 1.7 Workshop | Bit-for-bit identical NPC settlement placement, `Desirability` scores, and custom zeroed biome weights (`TemperateForest = 0`) in both `API only` and `Balanced` on Planetsmith 2.2.0. The Terrain weather line renders alongside the `Desirability` gizmo at `100%`, `125%`, and `150%` before landing and during play on Planetsmith 2.2.1. |
| **Dubs Bad Hygiene** | `Dubwise.DubsBadHygiene` (`836308268`) | `3.2.3260` | On 2.2.0, DBH stored one unit per collector interval at rain rate 1, with zero collection in clear weather. Irrigation rose on eligible soil only with `RainIrrigation` on. Both outputs matched with Local Weather seasonal odds on and off, before and after reload, with and without Location Matters. With regional wind on (10e and 10g), DBH water delivery followed the adjusted base wind, checked on one world. |
| **Alpha Biomes** | `sarg.alphabiomes` (`1841354677`) + `OskarPotocki.VanillaFactionsExpanded.Core` (`2023507013`) | 1.7 Workshop | Reading 20 custom-biome tiles caused no exceptions. Custom `WeatherDef`s keep their normal odds (`WeatherFactor = 1.0`). |
| **Weather Reimagined** | `EvilEyeGuy.WeatherReimagined` (`3838111458`) | 1.7 Workshop | On 2.2.0, Weather Reimagined supplied the Rain overlay while Local Weather identified the original Rain definition. Alpha Biomes supplied the 11 custom weather definitions, whose odds and neutral modifiers were checked separately before and after reload. |
| **Tilt the Planet! - Realism Overhaul** | `sjaandi.realtiltmod` (`3520836521`) | 1.7 Workshop | On 2.2.0, all 24 hourly solar offsets matched a Tilt-only load of the same save bit for bit with Local Weather daily temperatures disabled, before and after reload. Not rerun on 2.3.1 because it is not installed on the test Mac. Regional wind does not touch the solar offset it patches. |
| **Planetsmith - Settlements Addon** | `3856908241` | 1.0.1 | Faction settlement placement was identical bit for bit with Local Weather absent and present (Balanced, regional wind on) on Planetsmith 2.3.1. |
| **Vanilla Furniture Expanded - Power** | `VanillaExpanded.VFEPower` (`2062943477`) | 1.7 Workshop (its 1.6 assembly loaded) | Its wind turbines followed the adjusted base wind in 10e, on one world. |
| **Earth-like planet** | `mrk.earthlikeplanet` (`3760877232`) | 1.7 Workshop | It reshapes terrain before Planetsmith works out the climate, and only at 100% coverage. On four full planets with Planetsmith 2.3.1 Local Weather read the result without errors. On one, rain, wind and storm data were available and 100 typhoon calendars survived a reload. No long play test. |
| **Real Earth (Worldbuilder)** | `primor.realearth` with `ferny.worldbuilder` | 1.7 Workshop | Runs 1.2 weather through its [own loader](atmosphere/6h-real-earth-loader.md), with ERA5 sea temperatures and Planetsmith installed. 1.1 weather does not run there. Checked near Numazu for two days, with saving and loading. |

> **Using other temperature mods:** Local Weather modifies `GenTemperature.OffsetFromSunCycle` with a single multiplicative factor (`0.85`–`1.15` in `Balanced`, `0.65`–`1.45` in `Realistic`, `0.55`–`1.60` in `Extreme`). If you use another mod that replaces or reshapes daily temperature curves (such as `Tilt the Planet!`), disable **Local day and night temperatures** in Local Weather's Mod Options. Task 11 also postfixes `TileTemperaturesComp.CachedTileTemperatureData.OffsetFromDailyRandomVariation` (**Local temperature changes from day to day**), `GameCondition_{HeatWave,ColdSnap,VolcanicWinter}.TemperatureOffset` (**Local heat waves and cold snaps**), and `WildAnimalSpawner.CommonalityOfAnimalNow` (**Check outdoor temperature for wild animals**). Each has its own independent toggle and is bypassed in `API only`.

## Site filter mods

**Rim Embark** (1.5.0) and **Landing Tile Filter** (1.7 build) get an optional “Local weather” group. Checked together in game on 20 December 2026 with Core and Odyssey. See the [plan](archive/IMPLEMENTATION_PLAN_1.0.0.md#filters-built).

- Load order does not matter. If an update changes what the adapter needs, only that mod's weather group disappears, with one warning in the log.
- Choices are saved in the filter mod's own settings, never in a save. Without Local Weather they are ignored.
- The group is hidden when the weather preview is off or on API only.
- Landing Tile Filter treats weather as a strict yes or no, even when showing the closest matches.

## Incompatible Mods

| Mod | Package ID / Workshop | Decision | Notes |
|---|---|---|---|
| **Dynamic Atmosphere** | `astryl.DynamicAtmosphere` (`3808191148`) | Incompatible, decided 18 December 2026 | It simulates its own atmosphere and moving hurricanes. Earlier tests covered ordinary weather before scheduled storms. Listed in `incompatibleWith`, with the launch notice (11a-2). |
| **Predictable Weather** | `Mlie.PredictableWeather` (`3854587272`) | Incompatible, decided 18 December 2026 | It chooses weather and duration about a week ahead. The test storm interrupted ordinary weather but left its saved forecast unchanged, even after reload. The original queue resumed at the next change. Avoid combining the mods. Listed in `incompatibleWith`, with the launch notice (11a-2). |
| **Atmosphere Overhaul** | `acutus.AtmosphereOverhaul.release` (`3830470974`) | Incompatible, declared 16 December 2026 | Runs its own wind and rain. With its defaults it powers wind turbines from its own wind field and skips the game's weather selection whenever its global simulation supplies rain, so Local Weather's rain odds, Weather tab forecast and season notices do not match its weather. A 10% base wind change did not reach its wind. Listed in `incompatibleWith`, and a notice opens at the main menu once per launch while both are active. See the [10b-2 audit](archive/IMPLEMENTATION_PLAN_1.0.0.md#10b-2--atmosphere-overhaul-audit--16-december-2026--claude). |
| **Seasonal Weather (Continued)** | `Mlie.SeasonalWeather` (`2045114229`) | Incompatible, declared 16 December 2026 | Replaces each biome's weather list with one of four calendar-season lists, using the season at one home map for every map of that biome, and transpiles `CurrentWeatherCommonality`. Local Weather's seasonal rain would multiply on top of its season table. Local Weather already treats its transpiler as an unsupported odds owner, so rain numbers and season notices switch off. Listed in `incompatibleWith`, with the launch notice. See the [weather mods survey](WEATHER_MODS_SURVEY.md). |
| **Nature's Pretty Sweet: Weather Effects** | `Hali.NPSWeatherEffects` (`3838152996`) | Incompatible, declared 16 December 2026 | Its seasonal weather option rewrites the shared biome weather list by season without patching the game's weather method, so Local Weather cannot detect it. The Weather tab forecast would describe whichever season list it last installed, and live seasonal rain would stack on top. Listed in `incompatibleWith`, with the launch notice. See the [weather mods survey](WEATHER_MODS_SURVEY.md). |

> **Mods that change wind:** regional wind multiplies the game's base wind speed by a small factor (±10% at Balanced). Turbines, weather and minimum-wind rules then use the result as normal. A mod that replaces the game's wind with its own field, such as Atmosphere Overhaul, is not supported. Turn **Local wind for turbines** off in Local Weather's Mod Options if another mod already shapes wind speed. Task 11's **Storm wind** has its own independent switch under Regional storms. In addition, `StormStagePatch.HasOtherOwner()` automatically yields scheduled storms, the local outlook, typhoon alerts and world-map stripes whenever another mod patches `WeatherDecider.WeatherDeciderTick`, `StartNextWeather` or `ChooseNextWeather`. The storm cards, the storm share of the rain bars and the API's active flags do not check for this, so they can still describe storms that the other mod stops. The owner accepted this limit on 20 December 2026.

## Save Safety & Lifecycle

- **Weather choice.** Each save records one model for all colonies in `localWeatherModel`. New games start with 1.2 by default. Untagged saves keep 1.1, including a save that adds Local Weather later. The new-game setting also controls the landing preview. To switch an existing game, open Local Weather settings in that game, click the other version at the top, choose to use it in this colony, confirm and save. API only and a temporary fallback leave the choice intact.
- **Flood history.** Each river map keeps `localWeatherTyphoonRain` for active tracks. Entries hold the storm ID, expiry tick, last sample hour, whether its flood chance was spent and six hourly rain bands. A rain ban counts as dry. Tracks expire at their last sampled hour. The forecast itself is rebuilt, so model updates may change weather in existing 1.2 saves.
- **Removal.** The two fields contain plain values. No custom components or objects need resolving. Saving without the mod drops the fields, so reinstalling after that starts the colony on 1.1 and loses its flood history. Keep a backup to retain both.
- **Safe to add mid-save:** Dropping Local Weather into an existing Planetsmith save loaded cleanly in testing, and climate, condition and modifier queries worked at once on all existing surface maps. On 2.2.0 the three-map Balanced test also detected active seasonal rain, fog and temperature effects before and after reload, and on 2.3.1 regional wind as well.
- **Safe to remove mid-save:** In 6A an all-DLC save with both fields loaded without the mod, ran 12,000 ticks and saved and reloaded cleanly (`pickle-18e29imv`). In earlier tests Core, Location Matters and Odyssey colonies (including orbital and pocket maps) loaded, ran and saved again without Local Weather, with no new errors. In Task 11i-1, an all-DLC save made mid-storm with active tornadoes (`pickle-90wuvytq` → `pickle-t_whzudv`) loaded without Local Weather, ran 12,000 ticks, and saved again with zero errors. Players are still advised in `About.xml` to wait until active storms or tornadoes finish before removing the mod.
- **Older non-Planetsmith saves:** Loading a Core-only save created without Planetsmith logs zero unhandled exceptions; `TryGetTileClimate` returns `false` and gameplay hooks stay neutral (`ClimateUnavailable`). With regional wind on, the game's own wind applies and the log gets one warning per tile saying regional wind has no inputs.

## Known Limitations

- **Off-main-thread map generation:** Caravan-settled or camp maps generated off the main thread use vanilla opening weather and daily swings until the next main-thread refresh (within 60 ticks for temperature, next roll for weather).
- **Terrain `usually 14°C` comparison:** The `Day–night difference` row compares against vanilla's 14 °C peak-to-trough swing and turns off when **Local day and night temperatures** is disabled.
- **Preset bounds in v1.0:** `Balanced` is the default, while `API only`, `Gentle`, `Realistic`, `Extreme`, and `Custom` are all available in Mod Options (wider-swing hourly data in [TEST_RESULTS.md](TEST_RESULTS.md)).
- **Default settings on update:** storms, typhoons, tornadoes, local temperature extremes and wild animal temperature screening default on (including on existing installations). Regional wind stays opt-in for existing installations and starts on for new installations; presets never change that choice.
- **Optional visual mods:** `About.xml` mentions `Realistic Rain`, `Weather Reimagined` and `Weathering`. All three passed `typhoon-coast` alongside Local Weather on Planetsmith 2.3.1 (20 December 2026) and remain optional visual-only mods.
- **Platform tested:** All automated and live tests ran on **macOS arm64** (`1.7.5028 rev893`, and `1.7.5041 rev1065` for Tasks 10 and 11); on Windows, the owner reported a 5-day colony with more than 390 mods and no issues (15 December 2026). Automated Windows verification is deferred until after Task 13.
