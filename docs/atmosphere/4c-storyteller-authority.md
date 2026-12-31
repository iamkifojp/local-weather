# 4C · Hybrid authority, vanilla protections and storyteller

Plan written 29 December 2026 by Antigravity (4C was assigned to Codex in §5; the rotation allows a substitute when started in an Antigravity session). **Approved by the owner (all three recommendations) and closed 29 December 2026.** A review the same day reopened it for two fixes. The [review section](#review-and-fixes--29-december-2026) replaces rule 5, the temperature range check in rule 6, and `TemperatureFallback`.

## Goal

Make the new live weather (4A/4B) live cleanly alongside RimWorld's storyteller, vanilla protections, DLC game conditions, multi-colony play, and external weather mods, and fix the T3 weather-transition artefacts assigned to 4C, before 4D draws cloud shadows and 5A builds the live HUD.

**Not in 4C:** cloud shadows and directional rain/wind visuals (4D), live HUD, tooltips and override badges (5A — 4C exposes per-map authority state for 4D/5A to read), typhoon alerts, eye, storm stages and narrower-storm floods (5C), turbine balance and gusts (4F), save tags, migration and API v2 (6A), planet calibration (6C).

## Phase gate · 29 December 2026

**Nothing is open.** 4A closing (`fc7e385..0a072b9`) and 4B (`0a072b9..bbfa1da`) were independently reviewed read-only on 29 December 2026 with zero blocking defects (`13,820` `Climate.Tests` passed, `52/52` `Parity -- local` matched, `1,440/1,440` `Parity -- game` matched, all manifest and revision hashes verified). Tree clean on `main`, no open local blockers.

Status only:

- **4B accepted by owner:** 4B-1 eastern mountain-edge speed miss (`0.72 → 0.73 m/s`), shelter strength as a design choice, 4B-2 one-time `7–8 ms` JIT warmup, and 4B-3 `106.5 MiB` memory reading.
- **Earlier accepted:** 4A-2 single-year temperature, 4A-4 shower timing, ~100 MiB memory, and Phase 1–3 accepted misses.
- **Deferred:** 4D, 4F, 5A, 5C (including narrower-storm floods), 6C (planet tuning), and post-mod cold cyclones, birthplaces and Japan autumn.
- **Watch:** one unexplained `674 ms` tick from 4A-5, not repeated.

## What was found

Checked against RimWorld 1.7 decompiled `WeatherDecider.cs`, `WeatherManager.cs`, `WindManager.cs`, `SkyManager.cs`, `GameCondition.cs`, `GameConditionManager.cs`, `GameCondition_Drought.cs`, and `FireWatcher.cs`, plus current `src/`:

| Fact | Effect on the plan |
|---|---|
| [AtmosphereTrial](../../src/Game/AtmosphereTrial.cs) stores `Held` and `Yielding` as single `static bool` fields shared across all maps | Multi-colony maps overwrite each other every tick and carry no reason code. Replace with per-map authority state for 4D/5A |
| [AtmospherePatches](../../src/Patches/AtmospherePatches.cs) `ShadeSky` and `NameOvercast` still tint the sky and rename `Clear` to `"Cloudy"` while `Yielding` | Contradicts forced weather (`Clear`, `Fog`, `BloodRain`, `DeathPall`, `UnnaturalDarkness`) and external weather mods. Skip both while `Yielding` |
| `AtmospherePatches.ChooseWeather` never checks `StormStagePatch.HasOtherOwner()` | Unlike 1.1, another mod patching `WeatherDeciderTick`, `StartNextWeather`, or `ChooseNextWeather` can fight our live weather |
| `AtmosphereTrial.Tick` yields unconditionally on `LargeFireDangerPresent` | Ignores `ProtectLargeFires` and yields even while live rain is already falling (`curWeather.rainRate > 0.1f`), letting vanilla quarter `curWeatherDuration` and potentially end rain early |
| `AtmosphereTrial.RainBanned` scans only map-local `ActiveConditions`, ignores `WeatherCommonalityFactor`, ignores `ProtectDroughts` / `GameCondition_Drought`, and checks `now.Falling == Rain` | Misses world-level `preventRain` conditions (`GetAllGameConditionsAffectingMap`), condition-zeroed weather, Odyssey drought protection, and `SnowHard` (which has `rainRate > 0.1f` in RimWorld) |
| [AtmosphereWeather](../../src/Climate/AtmosphereWeather.cs) chooses rain vs snow from `UsualC + ChangeC <= 1` without `GameCondition.TemperatureOffset()` | A Cold Snap can leave `Rain` falling below freezing, and a Heat Wave can leave `Snow` falling above freezing |
| Ending a `< 1.6 h` (`< 4,000`-tick) wet spell calls `TransitionTo(Clear)` with `curWeatherAge = 0` | Jumps `SnowRate`/`RainRate` upward (e.g. `0.50 → 0.80`) and stretches a 1 h dusting to `2.02 h` of perceived snow ([T3 finding #2](t3-readability.md)) |
| Normal `Rain → Clear` takes `4,000` ticks (`1.60 h`) to finish and `3,280` ticks (`1.31 h`) to flip `CurWeatherPerceived` | Leaves rain pouring well into the clearing hour ([T3 finding #1](t3-readability.md)) |
| `WeatherManager.TransitionLerpFactor` is a tiny getter that .NET 10 can inline before `AtmospherePatches.Install()` runs mid-session | Advancing `curWeatherAge` directly in `ChooseWeather` avoids Harmony/JIT-inlining bugs, with zero new patches and zero save fields |
| Non-blocking 4B review notes | [AtmosphereWorld](../../src/Climate/AtmosphereWorld.cs) passes pre-typhoon `sky.Cover[i]` instead of post-typhoon `cover` to `local.At(...)`; [PlanetsmithWorldTiles](../../src/Game/PlanetsmithWorldTiles.cs) `TryNearby` omits `Unset` (`999f`), null-tile, and finite-coordinate guards |

## Authority rules

Each map gets its own authority entry in `AtmosphereAuthority` (`ConditionalWeakTable<Map, AuthorityState>`), exposing:

- **`Mode`:** `Controlled`, `Held`, or `Yielding`
- **`Reason`:** `None`, `ExternalWeatherMod`, `MissingWeatherDef`, `Tutorial`, `ForcedWeather`, `AnomalyBrightness`, `LargeFire`, `RainBan`, `Drought`, `ConditionVeto`, or `TemperatureFallback`
- **Planned and applied `WeatherDef`s**

A reusable scratch `List<GameCondition>` avoids per-tick allocations.

### Precedence order

Evaluated top to bottom in `ChooseWeather` on every tick for a controlled map:

1. **External weather mod (`Yielding / ExternalWeatherMod`):** another mod patches `WeatherDeciderTick`, `StartNextWeather`, or `ChooseNextWeather` (excluding `iamkifojp.localweather`; warned once). Yield weather choice, `ShadeSky`, and `NameOvercast`.
2. **Tutorial (`Yielding / Tutorial`):** `TutorSystem.TutorialMode`. Yield weather choice, `ShadeSky`, and `NameOvercast`.
3. **Forced weather (`Yielding / ForcedWeather`):** `map.weatherDecider.ForcedWeather != null` (map-local or world-wide: quests, Mech Weather Controller, `BloodRain`, `DeathPall`, `UnnaturalDarkness`, `ForceWeather`, modded forced weather). Yield weather choice, `ShadeSky`, and `NameOvercast`. Keep `SetAnomaly` (temperature incidents add via `GameCondition.TemperatureOffset()`) and `SetWind` (`WindManagerTick` still applies `CurWindSpeedFactor`, `CurWindSpeedOffset`, and `GameCondition.MinWindSpeed()`).
4. **Anomaly brightness transition (`Yielding / AnomalyBrightness`):** `ModsConfig.AnomalyActive && map.gameConditionManager.BrightnessChanging`. Yield weather choice, `ShadeSky`, and `NameOvercast`.
5. **Large fire protection (`Yielding / LargeFire`):** when `ProtectLargeFires` is on, `map.fireWatcher.LargeFireDangerPresent` is true, and current map weather is not already raining (`curWeather.rainRate <= 0.1f`): yield weather choice, `ShadeSky`, and `NameOvercast`, leaving `curWeatherDuration` untouched so vanilla's `0.25×` duration quartering and `15×` rain odds bring fire-relief rain. If live rain is already falling (`curWeather.rainRate > 0.1f`), stay `Controlled` so rain keeps fighting the fire. Resume live weather once fire danger clears.
6. **Live temperature phase & rain/condition bans (`Held / Drought`, `Held / RainBan`, `Held / ConditionVeto`, `Held / TemperatureFallback`):**
   - Resolve live precipitation against `map.mapTemperature.OutdoorTemp` (`≤ 1 °C` → `SnowGentle` / `SnowHard`, `> 1 °C` → `Rain`) and check `planned.temperatureRange.Includes(OutdoorTemp)` (falling back to the compatible sibling or `Clear` if outside range).
   - Check `GenTicks.TicksGame < rainAllowedAgain` (`RainBan`, e.g. post-Flashstorm), `GetAllGameConditionsAffectingMap` for `def.preventRain` (`Drought` if `GameCondition_Drought`, else `RainBan`), `ProtectDroughts && map.gameConditionManager.GetActiveCondition<GameCondition_Drought>() != null` (`Drought`), and `condition.WeatherCommonalityFactor(planned, map) <= 0f` (`ConditionVeto`).
   - If blocked: downgrade `SnowHard` → `SnowGentle` when `SnowGentle` is permitted (only `rainRate > 0.1f` was blocked); otherwise hold to `Clear` with `Mode = Held` and the exact reason. Keep cloud shading (`ShadeSky`), `"Cloudy"` label (`NameOvercast`), wind, and temperature active while `Held` ("cloud and wind still pass over as usual").
7. **First 8 settled days (`GenDate.DaysPassedSinceSettle < 8`):** keep `Rain` and `SnowGentle` unchanged (preserving day-1 rain such as the Beijing twin), and downgrade `SnowHard` (`favorability < Neutral`) to `SnowGentle` unless a typhoon is active.
8. **Controlled (`Controlled / None`) & transition fixes:**
   - Keep `duration = manager.curWeatherAge + GenDate.TicksPerHour` while controlled so saving/loading or switching off hands back promptly.
   - **Reversal mirroring (T3 `< 1.6 h` spike fix):** when `planned == manager.lastWeather && manager.TransitionLerpFactor < 1f`, capture `prevLerp = manager.TransitionLerpFactor` before `TransitionTo(planned)` and set `manager.curWeatherAge = Mathf.RoundToInt((1f - prevLerp) * WeatherManager.TransitionTicks)` afterwards. Eliminates the upward jump in `RainRate`/`SnowRate`/sky/overlays/audio with zero new patches and zero save fields.
   - **2× wet→dry fade-out (T3 `1.31–1.60 h` lag fix):** while `Controlled` or `Held`, `manager.curWeather == WeatherDefOf.Clear`, `(manager.lastWeather.rainRate > 0f || manager.lastWeather.snowRate > 0f)`, and `manager.curWeatherAge < (int)WeatherManager.TransitionTicks`, advance `manager.curWeatherAge` by `+1` extra tick per tick in `ChooseWeather`. Smoothly halves fade-out to `2,000` ticks (`0.80 h`) and perceived rain-end lag to `~39` min (`~21` min after a 1 h spell), with zero jump, zero new patches, zero JIT-inlining risk, and zero save fields.

### Interaction with 1.1 settings and features

- **`NewWeather` off or `IsApiOnly`:** 1.1 stays 100% untouched.
- **`NewWeather` on:** 1.1 storms stay paused via `StormSwitches`. `TemperatureExtremes` incidents (`HeatWave`, `ColdSnap`, `VolcanicWinter`), `WildAnimalTemperaturePatch`, `RiverFloodPatch` (`FloodSeasons`), `ProtectLargeFires`, and `ProtectDroughts` all continue to work cleanly together.
- **`LocalWeatherAPI` v1:** contract unchanged.

## Steps

| Step | Work | Done when |
|---|---|---|
| **4C-1** Pure transition helpers, per-map authority & hooks | `src/Climate/WeatherTransitions.cs` + pure tests in `tests/Climate.Tests/`, `src/Game/AtmosphereAuthority.cs`, updates in [AtmospherePatches](../../src/Patches/AtmospherePatches.cs), [AtmosphereTrial](../../src/Game/AtmosphereTrial.cs), and [AtmosphereTrialHud](../../src/UI/AtmosphereTrialHud.cs); optional 4B cleanups in [AtmosphereWorld](../../src/Climate/AtmosphereWorld.cs) and [PlanetsmithWorldTiles](../../src/Game/PlanetsmithWorldTiles.cs) | Release builds have 0 warnings and `Climate.Tests` passes |
| **4C-2** Windowed in-game verification | `Mod/Pickle/Features/atmosphere-authority.feature` and `tests/Pickle.Steps/AtmosphereAuthoritySteps.cs` on `11-dev-earth30` (two colonies) | **One windowed launch** passes all marks below |

## Marks & checks

| Check | Pass mark |
|---|---|
| Multi-colony isolation | Forced weather on colony A yields A without affecting colony B or its sky |
| Forced weather & Anomaly brightness | `ForceWeather` (plus `BloodRain`, `DeathPall`, `UnnaturalDarkness` when Anomaly is active) triggers `Yielding`, skips `ShadeSky`/`NameOvercast`, and resumes cleanly on `End()` |
| Large fire protection | `ProtectLargeFires` on a dry hour yields without pinning `curWeatherDuration`; active live rain stays `Controlled`; `ProtectLargeFires` off stays `Controlled` |
| Rain bans & drought | `DisableRainFor`, `GameCondition_Drought` with `ProtectDroughts`, world-level `preventRain`, and `WeatherCommonalityFactor == 0` trigger `Held` with clouds and wind intact, resuming cleanly on end |
| Temperature incidents | `ColdSnap` turns live rain to snow; `HeatWave` turns live snow to rain |
| External weather mod | A temporary foreign patch on `WeatherDecider.ChooseNextWeather` triggers `Yielding / ExternalWeatherMod` with one warning and restores control when unpatched |
| Transition fixes | A 1 h wet→dry reversal has zero upward jump (`rateAfter <= rateBefore + 1e-4`); full `Rain → Clear` completes in `≤ 2,050` ticks and flips `CurWeatherPerceived` in `≤ 1,700` ticks, surviving save/reload mid-fade |
| Cost & hygiene | `0` logged errors, hook overhead `≤ 3 µs` / colony, `NewWeather` off leaves 1.1 untouched, zero new save fields. No full suite, matrix, or planet tuning |

## Owner decisions before 4C code

1. **Plan & 2× wet→dry fade (recommended):** approve this 4C plan and the `2×` wet→dry fade (`4,000 → 2,000` ticks = `0.80 h`) alongside reversal mirroring for `< 1.6 h` spells. *(Alternative: mirror `< 1.6 h` spells only and leave normal `Rain → Clear` at vanilla `4,000` ticks / `1.60 h` for 5A's HUD to describe.)*
2. **Drought & early-colony grace (recommended):** hold live rain during `GameCondition_Drought` when `ProtectDroughts` is on (so live rain does not cancel an Odyssey drought on tick 60), and downgrade `SnowHard → SnowGentle` during the first 8 settled days (`DaysPassedSinceSettle < 8`; `Rain` and `SnowGentle` unchanged).
3. **4B review cleanups (recommended):** fold the two small non-blocking 4B review fixes (`cover` instead of `sky.Cover[i]` in [AtmosphereWorld](../../src/Climate/AtmosphereWorld.cs) `Year`, and `Unset`/null/finite guards in [PlanetsmithWorldTiles](../../src/Game/PlanetsmithWorldTiles.cs) `TryNearby`) into 4C-1.

## Risks

- **Dynamic mod patching after `Start()`:** check `StormStagePatch.HasOtherOwner()` with care so newly attached weather mods are noticed without causing per-tick Harmony reflection overhead.
- **`curWeatherAge` cap:** stop the extra `+1` fade-out tick cleanly at `4,000` ticks (`(int)WeatherManager.TransitionTicks`) so fade acceleration never overshoots.
- **Test patch cleanup:** apply and remove the temporary foreign Harmony patch in 4C-2 inside a `try`/`finally` block so a failed assertion cannot leave it attached.
- **Core vs DLC drought def:** Core has no `Drought` `GameConditionDef`; the `4a` profile has all DLCs active, and tests should still handle missing defs gracefully if run elsewhere.

## 4C-1 and 4C-2 results · 29 December 2026

**All 4C marks were recorded as passed. The review below corrects this.** Implementation committed at `afd65c8` (4C-1) and verified in [atmosphere-authority.feature](../../Mod/Pickle/Features/atmosphere-authority.feature) (`pickle-ryjkgjrm`: **1/1 passed**, `20.6 s`, exit `0`, `0` logged errors).

### 4C-1 · Pure helpers, per-map authority & 4B cleanups
- Added [WeatherTransitions](../../src/Climate/WeatherTransitions.cs) and [WeatherTransitionsChecks](../../tests/Climate.Tests/WeatherTransitionsChecks.cs), [AtmosphereAuthority](../../src/Game/AtmosphereAuthority.cs), and wired [AtmospherePatches](../../src/Patches/AtmospherePatches.cs), [AtmosphereTrial](../../src/Game/AtmosphereTrial.cs), [LiveAtmosphere](../../src/Game/LiveAtmosphere.cs), and [AtmosphereTrialHud](../../src/UI/AtmosphereTrialHud.cs).
- Folded both approved 4B review cleanups: post-typhoon `cover` passed to `local.At(...)` (plus `InTyphoon` on `WeatherMoment`) in [AtmosphereWorld](../../src/Climate/AtmosphereWorld.cs), `Steps` clamping in [AtmosphereLocalWind](../../src/Climate/AtmosphereLocalWind.cs), and `Unset`/null/finite guards in [PlanetsmithWorldTiles](../../src/Game/PlanetsmithWorldTiles.cs) `TryNearby`.
- All four projects built in `Release` with `0` warnings and `0` errors. `Climate.Tests`: `13,820 passed, 0 failed`. `Parity -- local`: `52/52` places match (only the accepted `7.78 ms` one-time JIT warmup spike on `11-dev`).

### 4C-2 · Windowed in-game verification (`pickle-ryjkgjrm`)

| Check | Result | Mark |
|---|---|---|
| Multi-colony isolation & forced weather | Twin yielded to `ForceWeather`, `BloodRain`, `DeathPall`, `UnnaturalDarkness`, and `BrightnessChanging`; `ShadeSky` and `NameOvercast` skipped; Coast stayed `Controlled`; resumed cleanly | Pass |
| Large fire protection | Dry fire yielded (`Yielding/LargeFire`) without changing `curWeatherDuration`; `ProtectLargeFires = false` stayed `Controlled`; active live rain stayed `Controlled` | Pass |
| Rain bans, drought & condition vetoes | `DisableRainFor`, `GameCondition_Drought` (with `ProtectDroughts`, stayed alive past tick 60), world-level `preventRain`, and `WeatherCommonalityFactor == 0` all held to `Clear` (`Held`) and resumed cleanly | Pass |
| Temperature incidents | `ColdSnap` switched live `Rain → SnowGentle` at `-8.0 °C`; `HeatWave` switched live `Snow → Rain` at `7.1 °C`; both resumed after end | Pass |
| External weather mod | Temporary foreign postfix (`test.localweather.external`) on `ChooseNextWeather` yielded (`Yielding/ExternalWeatherMod`) with one warning and recovered when removed | Pass |
| 1 h wet→dry reversal | `RainRate 0.6248 → 0.6250`, mirrored `age 1500`. The rise of about 0.0002 is over the 0.0001 mark. See the review section | Missed, harmless |
| Full `Rain → Clear` fade across reload | Reloaded mid-fade at `0.800`; perceived `Clear` at `1,640` ticks (`≤ 1,700`), `RainRate 0` at `1,998` ticks (`≤ 2,050`) | Pass |
| Hook cost & 1.1 restore | `0.0979 ms` with vs `0.0963 ms` without (`+0.95 µs` / colony, limit `≤ 3 µs`); clearing `NewWeather` removed hooks and restored 1.1 storms; `0` logged errors | Pass |

Earlier test-script runs: `pickle-dcen2wmj` (ColdSnap check read 2.7 °C and still rain, left out of this list at first), `pickle-hzed8fmz` (negative `TicksGame` jump before hour 388), `pickle-gfk65noh` (non-existent `ForceWeather` def name), `pickle-opdftupp` (`FireWatcher` 426-tick reset cleared synthetic `fireDanger`), and `pickle-kvuco060` (backward jump left `TileTemperaturesComp` cache stale until `ClearCaches()` was added in `JumpToHour`). The `101.4 MiB` memory reading from `LiveAtmosphereSteps.TickBox` is already accepted in 4A/4B.

**Not tested:** real Core-only profile without DLCs, full multi-day human play during overlapping conditions, `WeatherTrial` tutorial mode in a live tutorial scenario, and `NewWeather` off regression suite (unchanged path; hooks are not installed).

```bash
python3 docs/rimworld-mod-workflow/scripts/run_pickle.py \
  --game "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld" \
  --profile .local/atmosphere/4a/profile \
  --reports .local/atmosphere/4c/reports \
  --filter atmosphere-authority.feature \
  --scenario-seconds 360 --minutes 8 --seed 5122
```

**Interface for 4D / 5A:** read per-map authority via `AtmosphereAuthority.Read(map)` (`Mode`: `Controlled` / `Held` / `Yielding`, `Reason`, `Planned`, `Applied`). `AtmosphereAuthority.IsYielding(map)` and `IsHeld(map)` are zero-allocation convenience helpers.

## Review and fixes · 29 December 2026

Claude Code reviewed 4C before 4D and found two bugs. The owner asked for both to be fixed first.

| Bug | Fix |
|---|---|
| In a large fire, rain chosen by the game in a dry hour was stopped on the next tick. Planned rain could not start on a dry map | The game now decides every dry hour of a large fire, whatever is falling. Planned rain or snow always falls. This follows 1.1 |
| RimWorld's snow has a temperature range ending at -0.5 °C. Checking it turned planned snow into clear sky from -0.5 to 0 °C, and into rain from 0 to 1 °C. An offline estimate over ten places and three years: 60 and 122 of 1,279 snow hours | The range check is gone. Snow falls at 1 °C and below, rain above, as in 4A-4. `TemperatureFallback` is removed |

**Evidence:** Release builds of the mod and its steps have 0 warnings, and `Climate.Tests` gives 13,820 passed, 0 failed. One windowed run, `pickle-ywfkusdp`, passed 1/1 in 19.9 s:

- Rain the game chose for a fire was still falling after 600 ticks. Planned rain started during a fire.
- Gentle snow fell at -0.31 °C and 0.49 °C.
- Cloud shading and live wind stayed while rain was held. The second colony kept its cloud shading while the first was forced. The warning about another weather mod appeared once.
- The hooks add 1.13 µs a tick for each colony (limit 3).

**Rain fade mark:** the registered limit was 0.0001 and the first test allowed 0.001. The rise is one ordinary tick of growing rain (1/4000) before the change, and the mirroring adds nothing. The test now checks exactly that.

**Launches:** 4C took six launches before the review, not one. The review's first launch, `pickle-0c2fgph1`, ran no scenario because the development link in `RimWorld.app/Mods` was missing and the game loaded the Workshop copy. The link was added for the second launch and removed afterwards.

**Not tested:** a real fire burning out under relief rain, the "Cloudy" label while rain is held, and `ProtectDroughts` off. A drought still holds rain with that setting off, as in 1.1 and the game itself.
