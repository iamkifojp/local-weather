# Planetsmith Local Weather — Compatibility & Save Safety

## Supported Game Version & Dependencies

- **Supported RimWorld version:** **1.7 only** (`1.7.5028 rev893` / Waylith `.NET 10` runtime verified). **RimWorld 1.6 is unsupported**; Planetsmith freezes at `1.3.0` on 1.6 and no 1.6 binary is built or claimed.
- **Required dependencies (load order):**
  1. `brrainz.harmony` — Harmony (`3.0.5.0` tested)
  2. `ludeon.rimworld` — Core (and official DLCs)
  3. `aspctt.planetsmith` — Planetsmith (`2.0.1` at `63a723e`, `2.2.0` at `1ca627b`)
  4. `iamkifojp.planetsmithlocalweather` — Planetsmith Local Weather (`1.0.0`)

Load any optional consumer mods after `iamkifojp.planetsmithlocalweather` if they bind at static initialization time.

The [Task 10 regression gate (10g)](TEST_RESULTS.md#task-10-regional-wind-regression-gate-10g--17-december-2026) ran the whole matrix again on RimWorld `1.7.5041 rev1065` and Planetsmith `2.3.1` with regional wind on.

The original compatibility runs used Planetsmith 2.0.1. The [2.2.0 rerun](TEST_RESULTS.md#planetsmith-220-rerun--14-december-2026) records the updated profiles and coverage. On 2.2.0, Local Weather accepts raw monsoon strengths above 1 on wet planets and keeps the derived rainfall share within 0–1.

## Tested DLCs

| Expansion | Tested Result | Behavior |
|---|---|---|
| **Core** | Compatible | Full seasonal rain, coastal fog, day–night temperature swing, regional wind, landing preview, live HUD tooltip, presets. |
| **Odyssey** | Compatible | Real `Drought` bypasses coastal fog (rain already zeroed by Odyssey). Real `AncientHatch` pocket maps and `Orbit` asteroid maps keep unpatched vanilla temperatures and neutral modifiers across save/reload and removal. On 2.2.0, Sandstorm, Blizzard and TorrentialRain kept exact game odds with natural zero and controlled positive weights across reload. On 2.3.1, orbit and pocket maps keep the game's wind, with no regional factor and no missing-inputs warning. |
| **Anomaly** | Compatible | All 7 Anomaly `WeatherDef`s (`UnnaturalDarkness_Stage1`, `UnnaturalDarkness_Stage2`, `BloodRain`, `Undercave`, `MetalHell`, `UnnaturalFog`, `GrayPall`) remain untouched (`WeatherFactor = 1.0`, `WeatherNotAdjusted`, exact vanilla odds). |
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
| **Predictable Weather** | `Mlie.PredictableWeather` (`3854587272`) | 1.7 Workshop, 12 December 2026 | Compatible, with a delay. It prefixes `ChooseNextWeather`, `StartInitialWeather` and `StartNextWeather` and patches none of Local Weather's hooks. Its forecast is rolled through the game's own chooser, so every queued weather carries Local Weather's odds, matched exactly against the game in the warmest and coldest months. Each weather is rolled when it joins the queue and plays about 7.5–7.9 days later at the default 7-day forecast, so local seasonal rain arrives about 45° of the season late. A new map's first queue is rolled while the map is built, where Local Weather keeps the game's odds, so local effects start about a week after settling. Rain numbers and season letters stay on. **Known limitation, by owner decision on 16 December 2026:** Local Weather does not compensate for the delay, so with Predictable Weather the wet and dry seasons in play run about a week behind the season letters and the Weather tab. See the [weather mods survey](WEATHER_MODS_SURVEY.md). |
| **Dynamic Atmosphere** | `astryl.DynamicAtmosphere` (`3808191148`) | 1.6/1.7 Workshop, 18 October 2026 | Compatible. It patches weather drawing, lightning event placement, condition drawing, roofs and UI controls, and none of Local Weather's hooks. Live weather odds, caravan arrival, storms and the season letter passed with it loaded. Its own jet streams are not Planetsmith's: at one test colony its wind vector pointed east while Planetsmith's prevailing wind comes from the east, so its clouds may drift against the Terrain and Weather tab label (its vector convention is assumed, not confirmed). |

> **Using other temperature mods:** Local Weather modifies `GenTemperature.OffsetFromSunCycle` with a single multiplicative factor (`0.85`–`1.15` in `Balanced`, `0.65`–`1.45` in `Realistic`, `0.55`–`1.60` in `Extreme`). If you use another mod that replaces or reshapes daily temperature curves (such as `Tilt the Planet!`), disable **Local day and night temperatures** in Local Weather's Mod Options.

## Incompatible Mods

| Mod | Package ID / Workshop | Decision | Notes |
|---|---|---|---|
| **Atmosphere Overhaul** | `acutus.AtmosphereOverhaul.release` (`3830470974`) | Incompatible, declared 16 December 2026 | Runs its own wind and rain. With its defaults it powers wind turbines from its own wind field and skips the game's weather selection whenever its global simulation supplies rain, so Local Weather's rain odds, Weather tab forecast and season notices do not match its weather. A 10% base wind change did not reach its wind. Listed in `incompatibleWith`, and a notice opens at the main menu once per launch while both are active. See the [10b-2 audit](../IMPLEMENTATION_PLAN.md#10b-2--atmosphere-overhaul-audit--16-december-2026--claude). |
| **Seasonal Weather (Continued)** | `Mlie.SeasonalWeather` (`2045114229`) | Incompatible, declared 16 December 2026 | Replaces each biome's weather list with one of four calendar-season lists, using the season at one home map for every map of that biome, and transpiles `CurrentWeatherCommonality`. Local Weather's seasonal rain would multiply on top of its season table. Local Weather already treats its transpiler as an unsupported odds owner, so rain numbers and season notices switch off. Listed in `incompatibleWith`, with the launch notice. See the [weather mods survey](WEATHER_MODS_SURVEY.md). |
| **Nature's Pretty Sweet: Weather Effects** | `Hali.NPSWeatherEffects` (`3838152996`) | Incompatible, declared 16 December 2026 | Its seasonal weather option rewrites the shared biome weather list by season without patching the game's weather method, so Local Weather cannot detect it. The Weather tab forecast would describe whichever season list it last installed, and live seasonal rain would stack on top. Listed in `incompatibleWith`, with the launch notice. See the [weather mods survey](WEATHER_MODS_SURVEY.md). |

> **Mods that change wind:** regional wind multiplies the game's base wind speed by a small factor (±10% at Balanced). Turbines, weather and minimum-wind rules then use the result as normal. A mod that replaces the game's wind with its own field, such as Atmosphere Overhaul, is not supported. Turn **Regional wind** off in Local Weather's Mod Options if another mod already shapes wind speed.

## Save Safety & Lifecycle

- **Zero save state:** Local Weather registers no `WorldComponent`, `MapComponent`, `GameComponent`, or custom `Def`s. Regional wind is worked out from the tile and tick, so it saves nothing either. Inspecting a saved `.rws` file shows `iamkifojp.planetsmithlocalweather` only in `<modIds>` / `<modNames>`.
- **Safe to add mid-save:** Dropping Local Weather into an existing Planetsmith save loaded cleanly in testing, and climate, condition and modifier queries worked at once on all existing surface maps. On 2.2.0 the three-map Balanced test also detected active seasonal rain, fog and temperature effects before and after reload, and on 2.3.1 regional wind as well.
- **Safe to remove mid-save:** Core, Location Matters and Odyssey colonies (including orbital and pocket maps) loaded, ran and saved again without Local Weather, with no new errors.
- **Older non-Planetsmith saves:** Loading a Core-only save created without Planetsmith logs zero unhandled exceptions; `TryGetTileClimate` returns `false` and gameplay hooks stay neutral (`ClimateUnavailable`). With regional wind on, the game's own wind applies and the log gets one warning per tile saying regional wind has no inputs.

## Known Limitations

- **Off-main-thread map generation:** Caravan-settled or camp maps generated off the main thread use vanilla opening weather and daily swings until the next main-thread refresh (within 60 ticks for temperature, next roll for weather).
- **Terrain `usually 14°C` comparison:** The `Day–night difference` row compares against vanilla's 14 °C peak-to-trough swing and turns off when **Local day and night temperatures** is disabled.
- **Preset bounds in v1.0:** `Balanced` is the default, while `API only`, `Gentle`, `Realistic`, `Extreme`, and `Custom` are all available in Mod Options (wider-swing hourly data in [TEST_RESULTS.md](TEST_RESULTS.md)).
- **Regional wind settings:** new installations start with regional wind on. Installations that already had Local Weather settings keep it off until the player turns it on, and presets never change that choice.
- **Platform tested:** All automated and live tests ran on **macOS arm64** (`1.7.5028 rev893`, and `1.7.5041 rev1065` for Task 10); on Windows, the owner reported a 5-day colony with more than 390 mods and no issues (15 December 2026). No automated tests have run there, and the log has not been reviewed.
