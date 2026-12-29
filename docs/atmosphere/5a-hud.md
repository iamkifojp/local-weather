# 5A · Live Sky HUD and Tooltips

**5A-1 complete on 29 December 2026 by Antigravity.** Codex is skipped for this round due to quota. **Claude Code owns 5A-2** (all graphics, textures, HUD visual layout, and the `LearningReadout` shift), followed by **Antigravity on 5A-3** (targeted windowed verification and screenshot review).

## Owner decisions · 29 December 2026

- **Default position:** **Top-right corner** (avoiding left resource list, top-center colonist bar, bottom-center Architect/gizmos, and bottom-right modded toggles/clock/alerts). When docked in the top-right corner, **shift RimWorld's Learning Helper directly below our Sky HUD**; when dragged away or when 1.2 is off, Learning Helper stays at its vanilla position (`y = 8f`).
- **Persisted position:** Save the dragged HUD position in `LocalWeatherSettings` (`skyHudX`, `skyHudY`). Right-clicking the widget or clicking **Reset Display** restores the default top-right dock.
- **No text on the widget face:** All headlines, wind descriptions, cloud names, and guidance live in the hover tooltip. Keep the widget compact and styled to match vanilla RimWorld.
- **3-icon `200 × 72 px` HUD box:** Single row flush with Learning Helper's `200 px` width, containing **three large `56 × 56 px` text-free icons** (`8 px` margins and gaps) for the three things invisible on the map:
  1. **Clouds** — sky/cloud silhouette + day/dusk/night tint + rain/snow streaks (plus upper cloud layer when present).
  2. **Current Condition** — priority order: severe weather (`typhoon`, `blizzard`, `storm` / dry lightning, `dust`, `monsoon`) → active RimWorld map conditions (`HeatWave`, `ColdSnap`, `Drought`) → ordinary precipitation (`rain`, `snow`) → settled (`breeze`, `sun`, `moon`).
  3. **Wind** — `N`–`NW` origin or `Calm`, with `WindShifted` modifier visible day and night.
- **Biotech-inspired 3-layer icon system (HUD + Weather Tab):**
  - **Layer 1 (Background shape = family — 5 distinct silhouettes, unmistakable at `40–56 px`):**
    1. **Clouds / Sky** — rounded sky-window frame (tinted for day / dusk / night; the 10 clouds + clear day/night + upper cloud layer + rain/snow streaks).
    2. **Wind** — circular compass disc (`N`–`NW`, calm, seasonal winds).
    3. **Moisture / Precipitation** — shield / droplet-arch frame (rain, snow, fog/mist, wet/dry seasons, annual rain).
    4. **Temperature / Sun** — hexagon or rounded square (hot, cold, frost, cool nights, sun, moon, clear spells).
    5. **Events / Hazards** — **rounded red warning triangle** (crimson/red RimWorld-toned border with dark interior so the foreground glyph stays crisp in the wider lower-center area: typhoon, monsoon, blizzard/whiteout, thunderstorm, squall, dry lightning, dust/sandstorm, Heat Wave, Cold Snap, Drought).
    *(Reserve **Pressure** for the future **Weather Tech** add-on.)*
  - **Layer 2 (Foreground glyph):** Bold flat-vector weather/cloud/wind symbol.
  - **Layer 3 (Colored corner modifier):** Optional small pip/arrow for intensity or state (up/down arrows for light/heavy or strong/gale, turn arrow for `WindShifted`, dry/bolt cue for `Dry Lightning`, lock/pause for `Held`, yield cue for `Yielding`).
- **Unified icon replacement:** Replace the Weather Tab icons under `Mod/Textures/PlanetsmithLocalWeather/Panel/` using the same 3-layer icon system as `Mod/Textures/PlanetsmithLocalWeather/Hud/` so the mod has one unique, cohesive visual identity (this also eliminates the stray cyan right-edge crop pixels currently in `Panel/SW.png` and `Panel/dust.png`).
- **Plain everyday cloud names (Neolithic / Medieval):** Use no "mid" label, reserve grey/dark words for rain-foreshadowing/raining clouds, and map **`Altocumulus` → `Mackerel sky`** and **`Cirrocumulus` → `Rippled high clouds`** (confirmed against [clouds-online.com](https://www.clouds-online.com/glossary/altocumulus)). Industrial+ (or `Undefined`) uses the ten official NOAA names.
- **Field Guide deferred:** Do not build a cloud encyclopedia dialog in 5A. It belongs in the future **Weather Tech** add-on.
- **Graphics ownership:** **Claude Code** creates all textures, icons, and visual elements in 5A-2.

## 5A-1 contract (ready for Claude Code)

| File | What it provides |
|---|---|
| [src/Climate/SkyReadout.cs](../../src/Climate/SkyReadout.cs) | Zero-allocation pure state evaluator (`SkyReadout.Evaluate(in WeatherMoment, in StormLook, SkyControl, SkyControlReason, SkyCloudStyle, float mapRainRate = 0f, float mapSnowRate = 0f)`) backed by shared `CloudTypes` and `StormLooks`. Exposes `LeadingCloud`, `UpperCloud` (hidden at night), `CloudNameKey`, `UpperCloudNameKey`, `HeadlineKey`, `WatchKey`, `ChangeKey`, `WindStrengthKey`, `WindOctant` (`-1` calm), `WindShifted` (day and night), `UpperOctant`, `Badge` (`None`/`Held`/`Yielding`), `OverrideReasonKey`, `Precip` (including `TaperingRain`/`TaperingSnow` when `mapRainRate`/`mapSnowRate > 0.05f`), `IsNight`, and `Sunshower`. |
| [src/Settings/LocalWeatherSettings.cs](../../src/Settings/LocalWeatherSettings.cs) | `SkyHudX`, `SkyHudY` (defaults `float.NaN` = docked top-right), `HasCustomSkyHudPosition`, and `ResetSkyHudPosition()`, persisted via `ExposeData()` as optional strings (`skyHudX`, `skyHudY`) and cleared in `ResetDisplay()` and `ResetAll()`. |
| [Mod/Languages/English/Keyed/SkyHud.xml](../../Mod/Languages/English/Keyed/SkyHud.xml) | All 101 English translation keys referenced by `SkyReadout.cs`, plus `LocalWeather_SkyHudHint` (`Drag to move · Right-click to reset`). Validated with `0` duplicates and `0` missing keys. |
| [tests/Climate.Tests/SkyReadoutChecks.cs](../../tests/Climate.Tests/SkyReadoutChecks.cs) | Pure checks for all 10 official/everyday cloud names, day/night rules, `TaperingRain`/`TaperingSnow`, `HeavySnowMm = 3f`, storm looks, `Held`/`Yielding`, calm/wrap wind, and zero heap allocations across 10,000 calls. |

### Everyday cloud names (approved)

| Level | Official (Industrial+) | Everyday (Neolithic / Medieval) |
|---|---|---|
| High | Cirrus | Wispy clouds |
| High | Cirrocumulus | Rippled high clouds |
| High | Cirrostratus | Milky veil |
| Middle | Altocumulus | Mackerel sky |
| Middle | Altostratus | Hazy grey veil |
| Middle | Nimbostratus | Dark rain clouds |
| Low | Cumulus | Puffy clouds |
| Low | Stratocumulus | Rolling clouds |
| Low | Stratus | Low cloud sheet |
| Low | Cumulonimbus | Storm cloud |

## 5A-2 handoff for Claude Code (fresh session)

1. **Create the unified Biotech-inspired 3-layer icon set** across both `Mod/Textures/PlanetsmithLocalWeather/Hud/` and `Mod/Textures/PlanetsmithLocalWeather/Panel/` (5-family background silhouettes: `Clouds/Sky`, `Wind`, `Moisture/Precip`, `Temperature/Sun`, and `Events/Hazards` as a rounded red warning triangle + bold flat-vector foreground glyph + colored corner modifier pips/arrows; note that `Panel/SW.png` and `Panel/dust.png` currently have stray cyan right-edge crop artifacts and will be superseded by the new unified set). Build `src/UI/LiveSkyHud.cs` as a **`200 × 72 px` single-row panel** with **three large `56 × 56 px` text-free icons** (`8 px` margins and gaps): **Clouds · Current Condition · Wind** (checking active `map.gameConditionManager` conditions for `HeatWave`/`ColdSnap`/`Drought` in Slot 2 alongside `SkyReadout`). Replace the dormant T2 trial panel on live 1.2 maps (keep `AtmosphereTrialHud` only for the dev trial or route both cleanly).
   - **Work systematically, layer by layer and family by family** so style, line weights, and silhouette balance stay locked across the whole set:
     1. **Base family frames first:** design and lock all 5 background silhouettes together (`Clouds/Sky`, `Wind`, `Moisture/Precip`, `Temperature/Sun`, and the rounded red warning triangle for `Events/Hazards`) and check that they read cleanly side by side at both `40 px` (Weather Tab) and `56 px` (Sky HUD).
     2. **Corner modifier badges next:** create the shared Layer 3 modifier pips/arrows (`▲`/`▼` intensity, `WindShifted`, dry/fire bolt, `Held`, `Yielding`) so their placement and contrast work across all 5 frames.
     3. **Foreground glyphs one family at a time:** finish every icon in one family before moving to the next (`Wind` → `Temperature/Sun` → `Moisture/Precip` → `Events/Hazards` → `Clouds/Sky`), keeping stroke weight, padding, and shading uniform within and across families.
     4. **Wire UI last:** integrate the finalized `Hud/` and `Panel/` sets into `src/UI/LiveSkyHud.cs` (and verify `WeatherPanel.cs` picks up the refreshed `Panel/` set cleanly).
2. **Match RimWorld's top-right edge:** `LearningReadout.LearningReadoutOnGUI()` in RimWorld 1.7.5041 rev1065 places its window at:
   ```csharp
   windowRect = new Rect((float)UI.screenWidth - 8f - 200f, 8f, 200f, Mathf.Min(a, b));
   ```
   A small transpiler or prefix/postfix on `LearningReadoutOnGUI` can shift `y` to `8f + hudHeight + 6f` (and clamp max height cleanly) **only while** `LiveSkyHud` is visible and docked in the top-right (`!settings.HasCustomSkyHudPosition`).
3. **Wire T3 visual fixes into the sky picture:**
   - Distinct silhouettes for `Cumulus` (separate puffy mounds + blue sky), `Stratocumulus` (soft rolled clumps with gaps), `Stratus` (flat sheet), `Nimbostratus` (dark rain overcast), and `Cumulonimbus` (towering storm cloud).
   - Higher-contrast slanted daytime rain/snow streaks matching `LocalFrom`/`LocalMs`, plus tapering streaks while `SkyReadout.Precip` is `TaperingRain`/`TaperingSnow`.
   - Warm dusk horizon band beneath darker cloud silhouettes.
   - Subtle wind-direction / `WindShifted` cue (visible at night too) and clear `Held` / `Yielding` corner badges.
4. **Input & visibility rules:** Left-drag saves `settings.SkyHudX`/`SkyHudY` (and writes settings on mouse-up); right-click calls `settings.ResetSkyHudPosition()`. Show only when `LiveAtmosphere.Active`, `ShowWeatherPreview`, `!IsApiOnly`, `!screenshotMode.FiltersCurrentEvent`, and `WeatherInformation.Ask(map.Tile, WeatherSection.Summary) != Hidden` (if `Locked`, show locked tooltip).
5. **Respect `AtmospherePatches.Install()` / `Remove()`** so clearing `NewWeather` cleanly removes both `LiveSkyHud` and the `LearningReadout` shift.

## 5A-1 verification

- Release builds of `LocalWeather`, `LocalWeather.Climate.Tests`, and `LocalWeather.Steps`: **`0` warnings, `0` errors**.
- `Climate.Tests`: **`13,820 passed, 0 failed`** (includes `SkyReadoutChecks` and zero-allocation check).
- English XML parity check: **`473` unique keys, `101/101` `SkyReadout` references resolved, `0` missing**.
- No game launch in 5A-1 (visual HUD check happens in 5A-3 after Claude Code builds 5A-2).
