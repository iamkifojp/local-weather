# Planetsmith Local Weather — Compatibility & Save Safety

## Supported Game Version & Dependencies

- **Supported RimWorld version:** **1.7 only** (`1.7.5028 rev893` / Waylith `.NET 10` runtime verified). **RimWorld 1.6 is unsupported**; Planetsmith freezes at `1.3.0` on 1.6 and no 1.6 binary is built or claimed.
- **Required dependencies (load order):**
  1. `brrainz.harmony` — Harmony (`3.0.5.0` tested)
  2. `ludeon.rimworld` — Core (and official DLCs)
  3. `aspctt.planetsmith` — Planetsmith (`2.0.1` at `63a723e`, `2.2.0` at `1ca627b`)
  4. `iamkifojp.planetsmithlocalweather` — Planetsmith Local Weather (`1.0.0`)

Load any optional consumer mods after `iamkifojp.planetsmithlocalweather` if they bind at static initialization time.

The compatibility runs below used Planetsmith 2.0.1 unless a 2.2.0 rerun is listed in [TEST_RESULTS.md](TEST_RESULTS.md). On 2.2.0, Local Weather accepts raw monsoon strengths above 1 on wet planets and keeps the derived rainfall share within 0–1.

## Tested DLCs

| Expansion | Tested Result | Behavior |
|---|---|---|
| **Core** | Compatible | Full seasonal rain, coastal fog, day–night temperature swing, landing preview, live HUD tooltip, presets. |
| **Odyssey** | Compatible | Real `Drought` bypasses coastal fog (rain already zeroed by Odyssey). Real `AncientHatch` pocket maps and `Orbit` asteroid maps keep unpatched vanilla temperatures and neutral modifiers across save/reload and removal. |
| **Anomaly** | Compatible | All 7 Anomaly `WeatherDef`s (`UnnaturalDarkness_Stage1`, `UnnaturalDarkness_Stage2`, `BloodRain`, `Undercave`, `MetalHell`, `UnnaturalFog`, `GrayPall`) remain untouched (`WeatherFactor = 1.0`, `WeatherNotAdjusted`, exact vanilla odds). |
| Royalty / Ideology / Biotech | **Not tested** | Not active in any test profile. Local Weather has no code specific to them, and no conflict is expected. |

## Tested Third-Party Mods

| Mod | Package ID / Workshop | Tested Version | Notes |
|---|---|---|---|
| **Location Matters** | `BlackPhoenix.locationmatters` (`3840582600`) | 1.7 Workshop | Bit-for-bit identical NPC settlement placement, `Desirability` scores, and custom zeroed biome weights (`TemperateForest = 0`) in both `API only` and `Balanced`. Terrain tab `Local weather` and `Day–night difference` rows render cleanly at `100%` and `125%` UI scale alongside the `Desirability` gizmo. |
| **Dubs Bad Hygiene** | `Dubwise.DubsBadHygiene` (`836308268`) | `3.2.3260` | Ran without errors with `RainIrrigation` `off` and `on`, and alongside Location Matters (startup, landing and temperature checks only). Local Weather applies zero patches to DBH. Water collected and irrigation output have not been measured yet. |
| **Alpha Biomes** | `sarg.alphabiomes` (`1841354677`) + `OskarPotocki.VanillaFactionsExpanded.Core` (`2023507013`) | 1.7 Workshop | Reading 20 custom-biome tiles caused no exceptions. Custom `WeatherDef`s keep their normal odds (`WeatherFactor = 1.0`). |
| **Weather Reimagined** | `EvilEyeGuy.WeatherReimagined` (`3838111458`) | 1.7 Workshop | Ran alongside Alpha Biomes. The 11 custom weather definitions found across both mods kept their exact odds; they were not checked per mod. |
| **Tilt the Planet! - Realism Overhaul** | `sjaandi.realtiltmod` (`3520836521`) | 1.7 Workshop | Tested with Local Weather's `Local day and night temperatures` toggle turned **off**. Daily offsets still differed from vanilla, and the toggle stayed off after a reload. The values have not been compared with a Tilt-only game. |

> **Using other temperature mods:** Local Weather modifies `GenTemperature.OffsetFromSunCycle` with a single multiplicative factor (`0.85`–`1.15` in `Balanced`, `0.65`–`1.45` in `Realistic`, `0.55`–`1.60` in `Extreme`). If you use another mod that replaces or reshapes daily temperature curves (such as `Tilt the Planet!`), disable **Local day and night temperatures** in Local Weather's Mod Options.

## Save Safety & Lifecycle

- **Zero save state:** Local Weather registers no `WorldComponent`, `MapComponent`, `GameComponent`, or custom `Def`s. Inspecting a saved `.rws` file shows `iamkifojp.planetsmithlocalweather` only in `<modIds>` / `<modNames>`.
- **Safe to add mid-save:** Dropping Local Weather into an existing Planetsmith save loaded cleanly in testing, and climate, condition and modifier queries worked at once on all existing surface maps. The test did not separately confirm that the gameplay changes were active.
- **Safe to remove mid-save:** Core, Location Matters and Odyssey colonies (including orbital and pocket maps) loaded, ran and saved again without Local Weather, with no new errors.
- **Older non-Planetsmith saves:** Loading a Core-only save created without Planetsmith logs zero unhandled exceptions; `TryGetTileClimate` returns `false` and gameplay hooks stay neutral (`ClimateUnavailable`).

## Known Limitations

- **Off-main-thread map generation:** Caravan-settled or camp maps generated off the main thread use vanilla opening weather and daily swings until the next main-thread refresh (within 60 ticks for temperature, next roll for weather).
- **Terrain `usually 14°C` comparison:** The `Day–night difference` row compares against vanilla's 14 °C peak-to-trough swing and turns off when **Local day and night temperatures** is disabled.
- **Preset bounds in v1.0:** `Balanced` is the default, while `API only`, `Gentle`, `Realistic`, `Extreme`, and `Custom` are all available in Mod Options (wider-swing hourly data in [TEST_RESULTS.md](TEST_RESULTS.md)).
- **Platform tested:** All automated and live tests ran on **macOS arm64** (`1.7.5028 rev893`); Windows x64 runtime has not been executed locally.
