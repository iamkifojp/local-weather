# 5A · Live Sky HUD and Tooltips

**5A-1 complete on 29 December 2026 by Antigravity.** Codex is skipped for this round due to quota. **Claude Code owns 5A-2** (all graphics, textures, HUD visual layout, and the `LearningReadout` shift), followed by **Antigravity on 5A-3** (targeted windowed verification and screenshot review).

## Owner decisions · 29 December 2026

- **Default position:** **Top-right corner** (avoiding left resource list, top-center colonist bar, bottom-center Architect/gizmos, and bottom-right modded toggles/clock/alerts). When docked in the top-right corner, **shift RimWorld's Learning Helper directly below our Sky HUD**; when dragged away or when 1.2 is off, Learning Helper stays at its vanilla position (`y = 8f`).
- **Persisted position:** Save the dragged HUD position in `LocalWeatherSettings` (`skyHudX`, `skyHudY`). Right-clicking the widget or clicking **Reset Display** restores the default top-right dock.
- **No text on the widget face:** All headlines, wind descriptions, cloud names, and guidance live in the hover tooltip. Keep the widget compact and styled to match vanilla RimWorld.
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

1. **Create custom visual assets** under `Mod/Textures/PlanetsmithLocalWeather/Hud/` and build `src/UI/LiveSkyHud.cs` (replacing the dormant T2 trial panel on live 1.2 maps; keep `AtmosphereTrialHud` only for the dev trial or route both cleanly).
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
