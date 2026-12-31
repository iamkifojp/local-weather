# Phase 6 · Compatibility and release

**Direction approved by the owner on 30 December 2026.** The owner approved this plan as written, including API version 1 with one new flag, the 6C steps and cities, and the two order changes. The settings layout still needs a mockup. Each stage still needs its own phase check before work begins. [6A complete on 30 December](#6a-results).

At the end of this phase, a 1.1 player can update without losing anything, turn on the new weather knowing what it does, and get sensible weather on any Planetsmith planet, in English, Japanese and Simplified Chinese.

## Owner decisions · 30 December 2026

1. **Each save remembers whether it uses 1.1 or 1.2 weather**, and the player can see clearly which one.
2. **Recent typhoon rain is saved too**, because it decides floods.
3. **Redo the wind model against ERA5.** Take the planet from the Real Earth mod, replace its climate with ERA5, and calibrate with cities spread over every continent.
4. **Then the value checker,** first for the Real Earth mod's own values, then for default Planetsmith worlds. Stop there. Vanilla planets wait for the standalone release.
5. **Work left waiting for the wind model comes back in** once it is settled.
6. **Include winter (extratropical) cyclones in 1.2** as a separate feature from ordinary wind recalibration.
7. **Organise the settings** more logically and make them look better.

## Entry gate

Reviewed 5E, `44a1aca..c985fc8`, including the 5D fixes in `923a47d`, against the code, raw timings, logs and pictures. No mod defect found and no fallback to 1.1. No pull requests or remote check runs exist.

**Closed · the Sky HUD clears after a typhoon.** The first `clearing.png` was taken on the opening frame of the HUD's fade. The [test](../../tests/Pickle.Steps/Coherence5ESteps.cs) now waits for it. Release build clean, windowed `coherence-5e.feature` passed 1/1 (`pickle-25um9edg`, 70.4 s, exit 0). The new picture shows calm wind, scattered cloud and the temperature icon, with no typhoon (`.local/atmosphere/5e/20261230-113841/clearing.png`). Test code only.

**Closed · 5C-5 pictures.** The owner looked at them on 30 December 2026 and finds them fine. It was a light look, because recalibration will change much of what they show. Look again after 6C.

**Status only**

- **Tick cost.** Three 5E runs gave 1.1 a median of 0.19–0.21 ms and the new weather 0.05, 0.18 and 0.05 ms. The new weather was never slower, but its own figure changes between runs for an unknown reason, and 1.1 always ran first. 6D takes this up.
- The hourly cloud fade was judged from stills. `forecast-5d5.feature` was not rerun after 5E reorganised its steps.
- Approved deferrals stand: 4E comfort review and HUD mouse checks. Memory (up to 112.6 MiB) and the single 674 ms tick stay on watch.

## Order of work

| Stage | Turn | Work | Done when |
|---|---|---|---|
| 6A complete | Codex | Saves, flood history, fallback, API | A 1.1 colony updates unchanged, and every save keeps its own weather |
| 6B-1 complete | Claude Code | Settings layout and upgrade notice, in English | A player finds an option without hunting and knows which weather a save uses |
| [6C-1 complete](6c1-earth-era5.md) | Antigravity | Earth with ERA5 climate, and the city records | The same input feeds the wind model and its checks |
| [6C-2 complete](6c2-wind-diagnosis.md) | Codex | Diagnose weak wind and evaluate cold cyclones | Owner chose more frequent, slower ordinary systems and separate winter cyclones |
| [6C-3 complete](6c3-recalibration.md) | Claude Code | Recalibrate ordinary winds separately from winter cyclones | **Stop.** The owner accepts the new freeze |
| [6C-4 complete](6c4b-births.md) | Antigravity | Typhoons and the other work waiting on wind | Tracks and warnings still pass on the new winds |
| [6C-5 complete](6c5-checker.md) | Codex, Claude Code | Value checker: Real Earth, then default Planetsmith | Closed by the owner. Default Planetsmith worlds pass. Real Earth was tested offline only and moves to the standalone release |
| [6C-6 complete](6c6-final-values.md) | Antigravity (owner's choice) | Final turbine, snow and tornado values, site filters | Owner approved final values (`WhiteoutMs = 8.0`) and fast orbital-scan 1.2 site filters (`493 ms` full planet) |
| [W1 complete](w1-winter-cyclones.md) | Claude Code | Winter cyclones: which lows deepen, where and when | Accepted by the owner with its recorded misses, 31 December 2026 |
| [W2 complete](w2-local-weather.md) | Codex | Winter cyclones: fronts, squall, rain and snow at a colony | Accepted by the owner on 31 December 2026 with two recorded misses (`4f Harbin +15.3%` wet hours; `11-dev` `|lat| < 15°` indirect `lowWind` diffs) |
| [W3 built](w3-in-the-game.md) | Claude Code | Winter cyclones in the game: name, warning, map, HUD, Weather tab, damage | One windowed storm at a test colony, with reload and clearing |
| [W4 complete](w4-recheck.md) | Codex | Rechecked snow, whiteouts and site filters. Verified natural cirrus and a blizzard. | Owner approved 3 mm/h, 8 m/s and the existing 1.2 filters on 31 December 2026 |
| 6B-2 · complete | Claude Code | [Typhoon settings](6b2-storm-settings.md), in English | Two sliders and a yearly number, no track map (owner). Changes reach future storms only |
| [6D complete](6d-performance.md) | Codex | Performance and compatibility | Seven checks passed, [compatibility](../COMPATIBILITY.md) updated |
| 6E | Claude Code | Workshop text and art | The owner approves raw clips, then finished media |
| 6B-3 | Claude Code | Japanese and Chinese, once the English text is final | No missing text, and the layout fits in all three languages |
| 6F | Antigravity | Final visual review | **Deferred by the owner, 31 December 2026.** [Brief](6f-visual-review.md) kept for later |
| [6G](6g-staging.md) | Antigravity (was Codex) | Package and handoff | **Complete, 31 December 2026.** `v1.2.0` (`3a13048`) published & verified on Steam (`3855699905`, manifest `3213009992505104630`) |

Turns are defaults and can swap on quota limits. The owner approved W1–W4 and their [defaults](w1-winter-cyclones.md#approved-plan) on 31 December 2026.

**Two changes from the owner's first order, approved.** The cold cyclone decision moves from after the checker to the end of 6C-2, because deeper lows may supply part of the missing wind. Typhoons are rescored before the checker, because the checker is judged partly on their paths.

## 6A · Codex · Saves, fallback and API

1. **Which weather a save uses.** Save the model version with the game. Saves without one stay on 1.1. New games follow the setting. Show "This colony uses 1.2 weather" at the top of the settings, separate from the choice for new games. Switching an existing colony asks first and says what will change.
2. **Typhoon rain.** Save each active typhoon's last six hours of rain and whether its flood chance is used. Drop both when the storm leaves.
3. **Fallback.** If the new weather cannot run, show the player one short message. Today only the log says so.
4. **API.** Keep version 1 and add one flag.
   - **Added since 1.1.0:** one item, `CloudSightKm`. It sets how far a colony sees clouds on the world map. Nothing was removed.
   - **Behaves differently with the new weather on:** `TryGetStormClimate` returns false, because 1.1's storm belts no longer apply. The `RegionalStorms` and `Typhoons` flags describe the new storms.
   - **Wrong today:** with the new weather on, `TryGetWind` still reports the 1.1 regional factor and `TryGetModifiers` the 1.1 rain and fog factors, although neither drives the weather. Return neutral values. Check the daily temperature flag too.
   - **Add** one flag that says the new weather is running. Older mods keep working, so version 2 is unnecessary.
5. **Documents.** The mod has promised that it saves nothing. Rewrite [save safety](../COMPATIBILITY.md#save-safety--lifecycle) and test removal again.

The record holds the choice and the recent rain, never the weather itself. A later change to the calculation will still change the weather in old 1.2 saves.

**Checks.** Release build, one offline check of the record and the existing API consumer test. One windowed scenario covers an untouched 1.1 save, a switched save, two saves with different weather, a reload in a typhoon after suppressed rain, and loading without the mod. No full suite.

### 6A results

30 December 2026 · Codex. Checked the 5E diff and later HUD correction against the accepted gates. No outstanding findings or open PRs. Earlier accepted deferrals and watch items stand. See [save safety](../COMPATIBILITY.md#save-safety--lifecycle) and [API v1](../API.md).

RimWorld 1.7.5041 rev1065, local developer assembly, Balanced, Pickle seed 42. Isolated windowed profiles in `.local/atmosphere/6a`. Migration used Harmony, Core, all expansions through Odyssey, Planetsmith, Settlements, RimLogging, Pickle and Local Weather. Consumer added ConsumerSmoke. Removal used ConsumerSmoke without Local Weather. Exact versions and order are in profile Config and the save headers. All three runs passed 1/1 on the first attempt, exit 0, no errors, skips or flakes.

- Independent v1 binding `pickle-x5xa677o` (2.64 s). Offline `save-6a` passed for rain bands, year crossing, expiry, duplicate hours, used chance and malformed input.
- [Migration](../../Mod/Pickle/Features/save-6a.feature) `pickle-a9jg9q5x` (13.94 s). Copied the untouched 11i-1 storm removal save from `.local/11a/profiles/all-dlcs/Saves` to `migration/Saves/legacy.rws`. World `local-weather-11-dev` stayed on 1.1 with 1.2 selected for new games. Switched, checked neutral API factors and flags, reloaded both saves under opposite defaults. Confirmed tags 11 and 12 in the files. Controlled typhoon 6201 on river tile 176 at hour 993 recorded six zero bands under a rain ban. After reload two more 24 mm hours consumed exactly one chance. This used a supplied track and the game's weather authority, not a naturally occurring typhoon.
- Copied the switched `local-weather-storm-removal.rws` to `absent/Saves`. [Removal](../../tests/ConsumerSmoke/Mod/Pickle/Features/storm-removal.feature) `pickle-18e29imv` (14.33 s) loaded, ran 12,000 ticks and round-tripped without the mod. Legacy fixture warnings about funeral precepts and a missing pawn relation did not block loading.
- Release builds clean. After the runs, continued updating the bands after a spent chance, clarified fallback and API-only labels and restored the world-cloud test's default on cleanup. Build and XML check only for those edits. No full suite, visual check, forced fallback, fresh colony run or earlier scenario reruns. Settings mockup goes to the owner in 6B-1.

Commands from the repository root, with local runner links removed on exit. Reports under `.local/test-runs`.

```sh
D=/opt/homebrew/opt/dotnet@10/bin/dotnet
"$D" build tests/ConsumerSmoke -c Release --no-restore -p:UseSharedCompilation=false
"$D" build tests/Pickle.Steps -c Release --no-restore -p:UseSharedCompilation=false
"$D" run --project tests/Climate.Tests -c Release --no-restore -p:UseSharedCompilation=false -- save-6a
sh .local/atmosphere/6a/run.sh consumer 'consumer-smoke.feature::Bind the v1 API and read a tile without a map'
sh .local/atmosphere/6a/run.sh migration save-6a.feature
sh .local/atmosphere/6a/run.sh absent storm-removal.feature
xmllint --noout Mod/About/About.xml Mod/Languages/English/Keyed/LocalWeather.xml
```

## 6B-1 · Claude Code · Settings and upgrade

Today 1.1's rain, fog, wind and storm switches sit in one long list with the new ones. Proposed groups:

| Group | Holds |
|---|---|
| **Weather** | What this colony uses, the choice for new games, and presets where they apply |
| **Storms** | Storms, typhoons, wind damage, tornadoes, floods and storm looks |
| **Wind and temperature** | Turbines, regional wind, daily temperatures, heat waves and wild animals |
| **Display** | Weather tab, Sky HUD and its size, cloud shadows and notices |
| **Advanced** | Strength sliders, protections and diagnostics |

Show only what affects the chosen weather. Send the owner a mockup before building it. Tell existing players once that 1.2 exists, without turning it on.

**Owner decision at release:** whether new games start on 1.2, and when "in testing" goes.

**Checks.** Build, XML syntax and one look at the settings window.

### 6B-1 results

30 December 2026 · Claude Code. Reviewed 6A (`d193104`) first and found no defects. Release build clean, offline `save-6a` passed on the final code. Still not tested in the game from 6A: the fallback message and a fresh 1.2 colony. For 6D: the 4A-5 load-timing step now loads and then switches, so it no longer times 1.2 on the loading screen.

The owner approved the mockup with three changes, all built:

- **1.2 options show grayed out in 1.1,** marked 1.2, with a short list of what 1.2 brings and a write-up at the bottom. Options only 1.1 has are hidden in 1.2.
- **Two buttons, 1.1 and 1.2, at the top.** In a game they only choose which options to look at. "Use 1.2 in this colony" then asks before changing the save. In the main menu they set the choice for new games.
- **Cloud opacity** on the world map, from solid to hidden. It multiplies the existing thinning with zoom. Hidden clouds also keep the game's own orbit clouds away.

Also: API only moved from the presets to Advanced, and grays out the other options while on. Reset storms no longer touches temperatures, and Reset display no longer touches diagnostics. One letter tells existing players about 1.2 in the first 1.1 game they open. New players and API only do not get it.

[Look](../../Mod/Pickle/Features/settings-6b1.feature) `pickle-zojicwe3` passed 1/1, windowed, all expansions, from the untouched 1.1 save. Pictures in `.local/atmosphere/6b/look`. It checked the menu choice, one letter over two loads, no change from only looking, the confirmed switch and the saved cloud value. The first attempt (`pickle-g7uq89cr`) failed on a wrong button name in the test. Afterwards one line of text and a heading gap changed, build only. `settings.feature` was updated for the new layout but not run.

**Owner feedback, same day.** The layout looks good, but gray headings read like grayed-out options. Headings are now gold with a line below, and the tag says "1.2 only". The same look passed again 1/1 (`pickle-vqr1vr05`). The slider titles under Advanced got the gold color afterwards, build only.

**Renamed.** The owner found "Regional wind" unclear, so the 1.1 option is now "Local wind for turbines". Its default and saved key are unchanged. The Japanese and Chinese names still say regional wind and change in 6B-3.

**Full planet advice.** At the owner's request, the tooltips for choosing 1.2 for new games, in play and in the main menu, now say that the wind model needs 100% of the planet. On smaller planets the missing part copies the nearest known tiles.

Japanese and Chinese show English for the new text until 6B-3.

**Review fix (30 December 2026, Antigravity).** `ResetDisplay()` now returns early under `API only` so it cannot silently exit `API only` by re-enabling the preview and calling `MarkCustom()`, and both `Reset storms` and `Reset display` gray out under `API only` (while `Reset all to Balanced` remains active). Owner accepted 6B-1 and cleared 6C-1. Release builds (`LocalWeather`, `LocalWeather.Steps`) and XML syntax checks passed; no game launch rerun.

## 6C · Wind model and calibration

### What we already know

- **The owner's suspicion about the data is right.** The Real Earth mod's seasons are too strong, because its land figures run from winter nights to summer afternoons. Its sea temperature is a simple formula. Its tropical sea is 22.7 °C against 27.1 °C in reality, and it has no warm pool in the west Pacific.
- **Its monsoon result was partly luck.** Some versions reversed the Arabian Sea wind only because the mod's land was too hot. With ERA5 land temperatures they failed.
- **Changing the temperatures alone will not fix wind speed.** We have tried it on the finished model. Across five cities ERA5 averages 3.88 m/s. We give 2.48 with the mod's temperatures and 2.47 with ERA5's.
- **The steady wind is not too weak.** At 24 cities the seasonal average, with directions cancelling out, is already a little stronger than ERA5's. What is missing is day-to-day change. The passing lows are a likely cause, at most 4 m/s of added wind, but this is untested.

So the rules must be chosen again with the better climate, and the changing part of the wind needs as much attention as the steady part.

### 6C-1 · Earth with ERA5 climate

- Keep the mod's coastlines, elevation and tiles. Replace air and sea temperature, seasons and rainfall with ERA5. Seasonal averages must match what Planetsmith means by winter and summer, without the daily swing.
- Prepare ten years of hourly ERA5 wind for the cities below. Three of the check cities and two of the calibration cities are already saved. The other 13 need a small download each. The finer climate fields also need one. List sources and sizes and get the owner's approval first.

**Cities used for calibration**

| Place | Why |
|---|---|
| Numazu, Japan | Owner's reference. Monsoon coast beside mountains, with rain records already here |
| Mumbai, India | Summer monsoon and its reversal |
| Ulaanbaatar, Mongolia | Far inland. Beijing is only about 150 km from the sea |
| Sydney, Australia | East coast, southern mid-latitudes |
| Cape Town, South Africa | Strong coastal wind and cold current. Our largest known shortfall, 3.0 against 5.3 m/s |
| Buenos Aires, Argentina | Open plains and the South Atlantic |
| Seattle, USA | West coast with ocean westerlies |
| Miami, USA | Gulf Stream and trade winds |
| Hamburg, Germany | Flat land near the North Sea. Italy's mountains would confuse the result |
| Tromsø, Norway | Inside the Arctic Circle |
| Casey Station, Antarctica | Edge of the ice sheet |

**Cities kept only for checking:** London, New York, Beijing, Anchorage, Darwin, Singapore and Antofagasta on Chile's dry west coast. No number is chosen from them.

**Why cities are not enough.** Eleven points cannot shape winds for a whole planet, and a model tuned to them could be wrong everywhere between. Choose the broad wind pattern on the global ERA5 map, by season. Use the cities for what the map cannot show: hourly speed, strong spells, calm spells and direction. Report mountain and hill edges first, using the saved finer ERA5 sample, because most colonies sit there.

### 6C-2 · Diagnosis and cold cyclone study

1. Run the finished model unchanged on the new Earth. Separate steady wind, passing lows, surface drag, terrain and breezes.
2. Say which Phase 1 choices depended on the mod's climate. Choose only those again.
3. Register the target for each measure before tuning. An exact match with ERA5 is not possible in a model this simple. Propose what counts as close enough for speed, strong wind, calm share and direction.
4. Complete the [cold cyclone study](#cold-cyclones).

**Stop** with a recommendation.

**30 December 2026 · Owner decision and follow-up.** [Diagnosis, proposed targets and cold-cyclone study](6c2-wind-diagnosis.md). The replay supersedes the original 4 m/s estimate. Low-only gains exceed 4 m/s in 1.49% of calibration hours. The core depth draw is 10–16 hPa. The owner chose winter cyclones for 1.2, separately from 6C-3. See the [ordinary pressure investigation](6c2-ordinary-pressure.md). The [formation and duration experiments](6c2-formations.md) support investigating more frequent formations with slower movement. The owner chose this direction. The trial ranges and targets below remain proposals.

### 6C-3 · Recalibration

**30 December 2026 · Complete. The owner accepted the new freeze with its recorded misses.** [Results, misses and limits](6c3-recalibration.md). The brief below is what it was built from. The owner prioritised more frequent, slower-moving ordinary highs and lows. Winter cyclones are a separate 1.2 feature. Keep the current freeze as the control. No coefficients have been adopted.

Start a fresh session on main. Check the phase gate and read the [formation study](6c2-formations.md), reviewed on 30 December, with its [scores](../../tools/atmosphere/score_6c2.py), the [pressure trace](6c2-ordinary-pressure.md) and the [layer check](6c2-layers.md). Use the [corrected ERA5 Earth](6c1-earth-era5.md) and the saved 6C-2 inputs. [Offline replay](../../tools/atmosphere/formation_6c2/Program.cs) isolates ordinary weather. The earlier all-weather baseline includes typhoons, so report the two separately.

| Question | Recommended first comparison |
|---|---|
| How often do systems form? | Investigate 2–4× the current formation probability. Treat 4× as an upper comparison. It already produced roughly daily midlatitude crossings and still left many tropical sites quiet. |
| How long does a town feel the wind? | Try 65–85% of current steering speed before the cap. Start with the saved 2× formation and two-thirds speed case. Typical runs of a ≥1 m/s regional speed change increased from 11.3 to 15.8 hours. |
| Should systems deepen or live longer? | Keep the current pressure range and 72–192 h lifetime initially. Consider modest pressure changes only if warranted. Twice the formations plus 50% more depth raised P99 to 11.44 m/s against ERA5’s 9.73 while typical daily changes remained small. |
| Where are the remaining gaps? | Check whether the 47° belt preference leaves other latitudes too quiet. If needed, compare broader outer gradients separately, tracking peak strength and terrain effects. Avoid city or region multipliers. |

<a id="moving-background"></a>
**Added by the owner · 30 December 2026 · Constant moving background.** The [layer check](6c2-layers.md) found our city surface wind within 0.5 m/s of its seasonal average 77% of the time, against 3% in ERA5. More systems alone leave most of those quiet hours. Test the chosen systems with and without this background. All values are starting points, not adopted coefficients.

1. **Background.** Add weak, moving pressure changes everywhere, felt at the surface and 850 hPa together. Aim for changes that keep about half their pattern after a day and fade within about 17° of longitude. Like the highs and lows, they must depend only on the world's seed and the date, so forecasts and reloads agree. Highs, lows and fronts stay the events players notice. Hold rain fixed at first.
2. **Strength by latitude.** Set it from ERA5, counting what the highs and lows already supply. The total distance from the seasonal wind is about 2.1 m/s within 20° of the equator and 5.5 m/s at 35–60°. No city or region multipliers.
3. **Layer ratios.** ERA5 moves in the ratio 1 : 1.5 : 3.6 at the surface, 850 and 250 hPa. Start the pressure slopes at 80–95% for 850 hPa and 55–65% for 250 hPa, against 75% and 35% now. Test them on existing highs and lows separately, since clouds read these winds. Do not multiply existing changes by the gap to ERA5. [That failed](6c2-layers.md#can-the-measured-ratios-be-applied).
4. **250 hPa partly on its own.** The surrounding upper pattern accounts for about 46% of surface change at 35–60° and 5% in the tropics. Steering keeps its fixed seasonal winds in this trial. Letting it vary would move storm paths, so ask the owner first.
5. **Mountain shelter in the same step.** Mountainous tiles are already 0.48 m/s too windy against a proposed limit of 0.5, and mountain edges 0.11. Terrain removes only about 5% of the wind on mountainous tiles. Report both groups first for every candidate, and adjust shelter by a general terrain rule if they overshoot.

**Targets approved by the owner · 30 December 2026.**

- **Day-to-day change.** Take each city's median absolute change in final wind speed from the same hour a day earlier, then average the cities equally. It must reach at least 0.6 m/s. With Casey left out, ERA5 gives 1.14 and the current model 0.15.
- **Casey Station.** Report it separately. Every calibration city limit applies to the other ten. One ice-edge tile (P95 of 16.6 against 3.7 m/s) would otherwise pull the settings too high elsewhere.

The other limits in the 6C-2 table are still proposals. Register them before tuning.

**Evidence and stopping point**

- Register the [proposed measures and tolerances](6c2-wind-diagnosis.md#proposed-targets-before-tuning--30-december-2026) before tuning. Use the seasonal global ERA5 fields, the five matched terrain groups with mountain and hill edges first, and the ten calibration cities, with Casey reported separately. Check the climate-dependent Phase 1 choices identified in the diagnosis only where the errors warrant it.
- Compare same-hour changes 24 hours apart, wind spell lengths, quiet intervals, passage counts including empty years, upper-tail speeds and the timing of precipitation. Keep the annual rain budget. Report wet hours and dry spells since a fixed total can hide redistribution. The 2A three-to-five-day target pooled ordinary midlatitude crossings and did not count major storms.
- Choose the smallest justified rule change, lock one candidate, then score the seven held-out cities once. Align the game code with the offline model. Record checks, misses and remaining limits under the repository verification policy.
- **Stop for owner acceptance of the new freeze.** Leave typhoon rescoring to 6C-4 and winter cyclone development to its own work.

### 6C-4 · What was waiting for the wind

**30 December 2026 · Closed after [cache fixes and replay](6c4b-births.md#cache-fix-and-replay--30-december-2026).** All 718 arrivals passed.


Baseline rescore and diagnostics in [6c4-baseline.md](6c4-baseline.md); pre-registered birth/autumn trial and applied Option 1 verification in [6c4b-births.md](6c4b-births.md). Owner approved **Option 1** (`B5_wake_spin` + Option B `AtmosphereWinds.SeaC` levelling), waiving the `−0.66 pt` `Alive 120 h` miss (`57.06%` vs `57.72%`). `WindRules.Frozen` keeps pre-6C-3/pre-6C-4 parity; `WindRules.Current` runs Option 1. Option D (wide-ocean trades) skipped. 24-city and 18-city rain and monsoon marks hold; downstream shifts for turbines, heavy snow/whiteouts, and supercell squalls are recorded for 6C-6.

- **Typhoons.** Their steering reads these winds, so the 3C-6 freeze must be scored again. Then return to Japan's weak autumn, too few storms in the north Pacific, too many in the north Indian Ocean, and storm birthplaces.
- **Warnings and forecasts,** if tracks change.
- **Sea and trades.** Our ocean layer cools the tropics by about 1.4 °C, which was corrected for typhoons only. The trade winds over wide oceans are also waiting.
- **Rain and the monsoon.** Yearly totals and wet and dry seasons must hold.
- **Turbines, heavy snow, whiteouts and tornadoes.** Report the effect only. Final values wait for 6C-6.

### 6C-5 · Value checker

**30 December 2026 · [Narrower warming and split inputs](6c5-checker.md#narrower-band-results--30-december-2026).** All Real Earth climate fields are adjustable on the private copy. The 27–37° fade reduced poleward reach with a small survival cost. Separate everyday inputs had little effect on high coastal winds. The owner retained the shared 27–37° fade. [Exposure diagnosis](6c5-checker.md#storm-exposure-at-three-cities--30-december-2026) attributes high winds primarily to typhoons at Numazu, both sources at Miami and ordinary seasonal winds at Darwin. No runtime adoption.

**31 December 2026 · [Wind duration and seasonal diagnosis](6c5-checker.md#wind-radius-results--31-december-2026).** Fixed-track comparisons found long outer wind exposure at Numazu. Miami’s typical gale footprint passed more quickly than the small historical sample. Darwin’s dry-season vector trial improved the mean but overproduced light winds. No changes adopted.

**31 December 2026 · [Gradual outer winds](6c5-checker.md#gradual-outer-winds-and-northern-australia--31-december-2026).** The 250–1,000 km fade preserved inner winds and improved coastal P95 error. Northern Australia’s excessive seasonal northward flow persisted with alternate land temperatures. Offline only.

**31 December 2026 · [Separate-year validation](6c5-checker.md#separate-year-validation-and-pressure-trace--31-december-2026).** The 250–1,000 km fade passed both decades and preserved all 646 gale hours. The northern Australia trace identified pressure-belt and levelling contributions. Storm evolution, ocean and runtime remain unchanged.

**31 December 2026 · [Independent tropical trials](6c5-checker.md#separate-tropical-wind-trials--31-december-2026).** Six adjustments improved Darwin while preserving December–May winds. Coastal regressions ruled out all six. Retain the validated taper and shared ocean offline.

**31 December 2026 · [Northward trials](6c5-checker.md#95-belt-strength-and-northward-only-trials--31-december-2026).** The direct 95% belt, its northward part alone and a 25% cut to northward flow above 3 m/s kept all 72 coastal cells within 0.25 m/s of their earlier error. The last two leave westward flow unchanged. The owner chose the northward part of the 95% belt as the offline candidate. Darwin remains too windy in the dry season. Offline only.

**31 December 2026 · [Default Planetsmith worlds](6c5-checker.md#default-planetsmith-worlds--31-december-2026).** Both saved default worlds passed with Earth’s settings and their own oceans. Births per area of tropical ocean match Earth within 8%. The birth rate stays the same. The owner set a yearly cap of 120, above the 110 from the registered rule, to clear a warmed variant. Local terrain leaves most sites beside mountains calm.

1. **Real Earth mod, unchanged at source.** Start with its own values. Assess winds, precipitation, temperature and storm behaviour against observations and the ERA5 climate run. Exact agreement with ERA5 input values is unnecessary.
2. **Default Planetsmith worlds.** Use the same settings on several worlds. No equator crossings or runaway speeds, typhoon paths that differ, and both calm and volatile places. Set the birth rate and yearly cap here.
3. Report how many values each world has eased. If ordinary worlds are eased often, the range is too narrow. Eased values must leave no visible edge.

One set of settings may not suit both. If so, stop and show the owner the trade-off. Never tune Earth again to rescue Planetsmith.

**31 December 2026 · [Checker ranges](6c5-checker.md#draft-checker-ranges--31-december-2026), main rows approved by the owner.** Earth and both default Planetsmith worlds stay untouched. The main edges are a tropical sea above 30 °C, a very flat tropical sea and seasons beyond 1.5 times normal. Warm, ocean-heavy worlds can still pass 120 storms a year, so the average count eases from 90 toward 105. Typhoon birth and strength read the eased sea too. Land height, land temperature and rain rows remain placeholders.

**31 December 2026 · [Offline easing](6c5-checker.md#offline-easing--31-december-2026).** Normal worlds are identical and extreme ones become safe with typhoon inputs alone. The Earth-only ocean correction must come after the checker, because it flattens the tropics past the approved range.

**31 December 2026 · [Height, temperature and rain](6c5-checker.md#land-height-land-temperature-and-rain--31-december-2026), approved by the owner.** Land height, land temperature and rain need no range. On very cold planets the timing of rain reads a milder planet, because some places otherwise get none.

**31 December 2026 · [In the game](6c5-checker.md#the-check-in-the-game--31-december-2026).** The check runs on every 1.2 planet and matches the offline version. The owner added a settings page that shows what was adjusted, with a report for support. The look at map edges in the game is deferred by the owner. The 27–37° ocean [cannot run in the game yet](6c5-checker.md#real-earth-cannot-run-12-weather-yet--31-december-2026), because 1.2 weather does not run on Real Earth planets. The owner moved it and Real Earth support to the [standalone release](#not-in-this-release) and closed 6C-5.

**31 December 2026 · [Belt change and outer fade in the game](6c5-checker.md#northward-belt-change-and-outer-wind-fade-in-the-game--31-december-2026).** The owner added both. The game repeats the scored trials with tracks, rain and gales unchanged. Some weak typhoons are noticed later.

### 6C-6 · Final values and site filters

**31 December 2026 · Complete.** [Measurements, decisions, and verification](6c6-final-values.md). Owner kept Balanced/Realistic turbines, `HeavySnowMm = 3.0 mm/h`, and `LiveSupercellChance = 0.7`, raised `StormLooks.WhiteoutMs` from `6.0` to **`8.0 m/s`** (re-check both after winter cyclones), and adopted the fast orbital-scan 1.2 site filter (`OrbitalFilter`, `51.3 ms` build + `1.15 µs/tile` → `493 ms` single-threaded for `384,184` land tiles). Live **Rim Embark** / **Landing Tile Filter** testing carries into 6D.

**Starting points, 31 December 2026.** The [6C-4 gameplay figures](6c4-baseline.md#5-downstream-gameplay-effects-report-only--final-values-wait-for-6c-6) came before three changes to the winds, so measure again before choosing numbers: gentler northward wind at 0–20°S in June–November, faint typhoon wind fading from 250 to 1,000 km, and rain timing on very cold planets. Places in the mountains’ shelter are very calm (80% of low sites beside mountains on `11-dev`), which matters for turbines.

**Checks for all of 6C.** Offline work on saved data where possible. One read-only game probe per task under the repository rules.

<a id="cold-cyclones"></a>
## Cold cyclones · evaluation

[Owner’s bomb cyclone writeup](winter-cyclone-reference.md) covers intensification, decay, fronts, possible marine hazards and the sequence at tiles on either side of the track or under the centre. Keep it with this separate feature.

**Yearly rain is not short today.** We set aside only the typhoon rain our own storms bring. Over twenty years all 24 cities average within 5% of normal. The 8–15% gaps in Sapporo, Numazu, Halifax and New York came from a version we did not adopt, which set aside the *real* typhoon share.

**Owner decision · 30 December 2026.** Include winter cyclones in 1.2 separately from wind recalibration. Keep their precipitation within the existing annual budget. Assess event rain, snow, wind peaks, warning and impact behaviour independently. The [study](6c2-wind-diagnosis.md#cold-cyclone-decision) found 189 cold-season low-pressure passages. In the follow-up, their 25-hour windows accounted for 2.6–20.3% of October–March precipitation across five cities. These are associations with local pressure minima, not confirmed bomb cyclones. Matching those hours to ordinary monthly wind changed annual means by only 0.006–0.060 m/s. These figures cover only the selected windows. [Three New York examples](6c2-formations.md#why-local-pressure-alone-undercounts-storm-impacts) show why a local 990 hPa cutoff misses substantial precipitation. Track the centre and assess local impacts separately.

| Part | State |
|---|---|
| Moving lows and fronts | Exist |
| Typhoons changing into mid-latitude storms | Exist |
| Sky HUD icon for a deep low | Drawn, unused |
| Letting some lows deepen, travel and fade | New |
| Their wind, rain and snow at a colony | New, can reuse typhoon code |
| Moving rain over from ordinary lows | New |
| World map, warnings, damage and Weather tab | Extend what typhoons use |
| Fronts and squalls postponed from 5C-1 | Return with this work |

The [scope estimate](6c2-wind-diagnosis.md#cold-cyclone-decision) covers the model, game integration, presentation and a focused windowed check. The approved stages are W1–W4 in the table above.

## 6B-2 · Claude Code · Storm settings

**Translation moved (owner, 31 December 2026).** Japanese and Chinese wait until 6D and 6E have finished changing the English text. They are now 6B-3, just before 6F.

**Status.** [Complete, 31 December 2026](6b2-storm-settings.md#as-built--31-december-2026).

- Typhoon number and strength, with the yearly quantity in words. Changes affect future storms only. The owner dropped the map of tracks and classic paths on 31 December 2026.
- One plain line when the checker has adjusted a planet. Done in 6C-5 as the top of the Your planet page, English only.

**6B-3 · Translation.** Japanese and Simplified Chinese. 184 of 533 text keys are missing in each today, and later stages will add more. "Cloudy" is written directly in [the code](../../src/Patches/AtmospherePatches.cs), so it needs a key first. The old tornado tooltips still say squall lines. Use the game's own terms. The owner reviews the Chinese.

**Status, 31 December 2026 · Claude Code.** **Complete.** The owner accepted the Chinese.

- 322 of 667 entries were missing in each language, and six more were out of date. All 668 now exist in both, in the same files as English. "Cloudy" has its own entry.
- Realistic is now 写实 everywhere in Chinese. The turbine options said 拟真.
- RimWorld names the quadrums 第一 to 第四 in Japanese and 翠象 to 素象 in Chinese. Text that names one follows that.
- The Workshop pages are a little shorter than English, because the limit was measured in bytes: 7,852 in Japanese and 7,153 in Chinese with links.
- The compass letters on the wind icon stay as N, NE and so on. They are part of the art.
- One windowed run in each language passed. All settings pages, the switch dialog, the Sky Panel and two Weather tabs showed no cut or overlapping text. The season name, storm count and quadrum label wording was corrected afterwards and not seen in the game.
- Not seen in the game: tooltips as drawn, storm alerts and letters, the landing screen, and the filter mods.

**Checks for 6B-3.** Compare keys across languages, XML syntax, and one windowed look at the Weather tab, HUD and settings in each language.

## 6D · Codex · Performance and compatibility

- **Tick cost.** Alternate which model runs first and repeat each. Cover a calm hour, a typhoon hour and late in the year, when the next year is prepared. Explain the 0.05 and 0.18 ms results and report any repeat of the 674 ms tick.
- **Memory and loading.** One and three colonies, and the open world map with clouds.
- **Mods.** Supported visual mods, both filter mods, Location Matters and another mod that controls weather. Update the [compatibility page](../COMPATIBILITY.md).
- **Real gravship flight.** 5E placed the ship directly in orbit.

**31 December 2026 · Complete.** The owner approved [all seven checks](6d-performance.md). Warm ticks settled near 0.05 ms in both models. The 674 ms tick did not recur. Direct 1.2 loads took 1.8–2.1 seconds longer and peak managed memory rose by 316–353 MiB. Both filters, three visual mods, Location Matters, Predictable Weather safeguards and a crewed Odyssey round trip passed. No full suite. The review added [winter storm ticks and early filter searches](6d-performance.md#follow-up-from-the-6d-review), both passed. Next is 6E.

## 6E to 6G

- **6E · Claude Code.** Lead with what a player sees when choosing a site and living through a storm. State that Local Weather moderates planets outside its normal range. Send raw clips before making any GIF. Capture on `showcase-capture`. The Japanese page follows the final English.
- **6F · Antigravity. Deferred by the owner.** [Brief](6f-visual-review.md). Ordinary play at normal speed: cloud motion, moving shadows, squalls, dusk and sandstorms. This is also the time for the owner's 4E comfort review and HUD mouse checks.
- **6G · Antigravity.** [Brief](6g-staging.md). Version number, changelog, NumPy licence notice (missing from [NOTICE.txt](../../Mod/NOTICE.txt)), package without test files, and one clean load of that package.

## Not in this release

Standalone and vanilla planets, the day–night temperature cycle, Weather Tech and modded turbines.

**Real Earth support (owner, 31 December 2026).** Goes with the standalone release. A basic loader with measured sea temperatures joined 1.2 on 31 December 2026, as [6H](6h-real-earth-loader.md). Planetsmith stores no climate for that preset, so neither 1.1 nor 1.2 weather runs there. It needs seasons, rain, dampness, distance inland, monsoon strength and a storm track from the preset’s own data, a way to recognise the planet, and a small ERA5 sea table with attribution. Then add the 27–37° ocean correction, after the planet check. [What was found](6c5-checker.md#real-earth-cannot-run-12-weather-yet--31-december-2026).

**Land model review (owner, 31 December 2026).** Doubling every mountain left the average colony wind unchanged, which surprised the owner. Review how land shapes wind in a later release. The 6C-3 winds stay frozen for this one. Starting points from the code:

- Regional winds see land averaged over 2.5° cells, about 275 km, so single ranges are blurred. Drag from height stops growing at 3,000 m and from roughness at 800 m.
- Shelter around a colony levels off as the surrounding ground rises. Hills count by RimWorld’s hilliness class, each with a fixed height, on top of the tile’s elevation.
- Low ground beside mountains was calm at 80% of sites and volatile at none on `11-dev`. Compare mountain edges, valleys, passes and summits with real stations, by terrain type and not as one average.
- Land much hotter or colder than its own sea strengthens winds and can starve sites of rain.

## Main risks

- **6C reopens frozen work.** New winds affect rain, clouds, fronts, typhoons, damage, turbines and text. The stops keep each change small, and the present model stays available for comparison.
- **It may not reach ERA5.** If two targeted corrections fail to close a gap, stop and show the owner what remains.
- **A saved record is new for this mod.** Test removal before anything else depends on it.
- **Worlds may shift during development.** Any 6C change alters the weather in existing 1.2 test colonies.

## Evidence

ERA5 against the mod: [temperatures and monsoon](1c-earth-comparison.md), [pressure diagnosis](1r4-diagnosis.md), [typhoon seas](3e-earth.md#how-much-real-temperatures-change-the-wind-model), [city speeds](4f-gameplay.md#provisional-turbine-settings-and-6c-review). Rain: [the adopted split](c3-rain-split.md), [gaps in the other version](c2-storm-width.md#which-places-would-be-too-dry-and-can-cold-cyclones-help), [existing lows](c1-storm-rain.md#splitting-the-years-rain-between-ordinary-weather-and-storms).
