# 5C · Typhoons and storm damage

Approved by the owner on 30 December 2026. Keep the 1.2 track physics and the existing 1.1 path when the new weather is off. Damage settings never weaken the simulated storm.

## Entry review

Reviewed `735aba8^..ebf23b4`. The 5B fixes, saved 1/1 report and owner approval of both clips close 5B. No open PRs or unresolved earlier gates. The Learning Helper overlap was accepted. Prior calibration misses, memory and isolated tick watches stand. Long-play 4E and real mouse checks remain deferred. World clouds and forecast presentation stay in 5D, translations in 6B and planet tuning in 6C.

## 5C-1 · Deferred by owner

Return to dedicated front integration and testing with extratropical cyclones. Preserve existing fronts and squalls.

## 5C-2a · Codex · Complete

Use the existing track, intensification, decay and local wind direction. Carry the storm identity through the approach, first eyewall, calm eye, returning winds and departure. Apply the [3D-2 eye rule](3d2-impacts.md) to the current narrower wind profile. A glancing hit must not give a false all-clear. Keep the typhoon warning during calm. Respect weather overrides. Scope covers the climate passage and weather source, live sky and storm consumers and one focused climate check. Exit after Release builds and a direct passage check including a miss. In-game evidence belongs to 5C-5.

### Evidence · 30 December 2026

[TyphoonPassage](../../src/Climate/TyphoonPassage.cs) uses the existing track and current wind radius. The storm must reach 33 m/s, with transition below 0.55 and land fraction below 0.5. Inside 55% of the radius of maximum wind, precipitation stops and the sky and wind ease towards calm by 35%. The latter is a new presentation choice. The HUD retains the typhoon warning. The hourly rain budget is unchanged, so rain suppressed in the eye is not redistributed.

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` built runtime and steps with zero warnings and errors.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release --no-restore -p:UseSharedCompilation=false -- typhoon-passage` passed. [Synthetic track](../../tests/Climate.Tests/TyphoonPassageChecks.cs) crosses between hours, with two near-50 m/s eyewalls, calm centre, reversed wind, persistent warning and four negative cases.
- No game launch, visual review, performance run or full suite. Check the actual fade in 5C-5. For 5C-4, the passage's hourly peak can miss a compact eyewall. 5C-4 now samples the changing wind between hours. Translate the three eye lines in 6B.

### 5C-2a review follow-up · 30 December 2026

Owner approved correcting the compass. [LiveSkyHud](../../src/UI/LiveSkyHud.cs) now takes local speed and incoming bearing from `source.At(tick)`, matching the wind used by falling precipitation. Keep the resolved hourly sky, precipitation and eye alert. Wind damage should use that same live input. The existing track already reverses circulation between hemispheres.

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with zero warnings and errors.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release --no-restore -p:UseSharedCompilation=false -- sky-readout` passed. This covers the compass rules. Observe the live arrow during reversal in 5C-5.

## 5C-2b · Codex · Wind damage complete · 30 December 2026

Use local wind speed and direction to damage exposed walls, doors, outdoor equipment, crops and trees. Re-evaluate cover as wind turns or walls fail. Rock and solid walls shelter downwind cells, mature trees give partial shelter. Ignore young trees and fences as windbreaks. Protect enclosed interiors. No direct pawn damage. Skip wild grass, flowers and bushes.

| Setting | Effect |
|---|---|
| Realistic | Full exposure damage, including independent loss of constructed roofs. Never strip overhead mountain. |
| Balanced (default) | Reduced damage and stronger structural resistance. Severe winds can breach walls. Roofs fall through normal loss of support. |
| No damage | No direct wind damage. Tornadoes and storm flooding remain independent options. |

Spread work over ticks only during damaging winds. Start with 25 scattered cells per tick on a 250 × 250 map, one pass per game hour. Bound destruction work and use existing hit points without new per-plant save data. Exit when reversed winds change exposed faces and the settings govern damage independently.

### Fixed pattern with variable coverage · owner decision

Each cell has a fixed score derived from storm ID, world tile and map coordinates. The same storm keeps those scores through gusts, repairs, the eye, wind reversal, year boundaries and reloads. Nothing is saved per cell. Weaker winds reach fewer cells. The cutoff grows linearly from 5% at 33 m/s or less to 20% at 70 m/s or more, about 12% at 50 m/s. Both modes use the same cutoff. Returning to a previous speed restores exactly the same selection.

**Option B.** Exposed wall ends, corners and windward constructed roof edges qualify independently of the scattered pattern. Recheck neighbours and shelter at each visit. A breach can expose the next edge. Equipment and vegetation behind it still need a qualifying score. Repairs restore HP without changing the score. A new windbreak can protect a target at its next visit.

### Hourly damage

[TyphoonWindDamage](../../src/Game/TyphoonWindDamage.cs) runs on player home maps during controlled 1.2 passages outside the eye. Regional storms and typhoons must be on. The scattered pass visits each location at its own tick in the hour, so a brief eyewall can pass between visits. Each visit uses live local speed and bearing. Multi-cell equipment uses its origin. The workload is bounded by the cell batch, up to 25 cells on a 250 × 250 map. No separate destruction queue.

[Initial tuning](../../src/Climate/WindDamage.cs) chosen for implementation, subject to live review.

- Trace upwind up to eight cells. Solid walls, closed doors and rock block damage. Each mature tree transmits 60%. Check enclosed rooms beyond the short ray. No direct pawn hits.
- Realistic starts at 25 m/s for trees and sown plants, 33 for equipment and 43 for structures. Balanced starts at 33 for vegetation and 43 for buildings. Once eligible, Balanced applies 40% of the Realistic curve at every speed. Realistic scales with speed squared up to 50 m/s, then interpolates linearly through 50, 90, 150, 240 and 350 HP at 50, 60, 70, 80 and 90 m/s. Above 90 m/s the last slope continues. Apply shelter and the wall end (1.5×) or corner (2×) multiplier before rounding. The game handles the resulting crush damage.
- Constructed roofs have no HP. Realistic uses a fixed lift threshold of 43–63 m/s at the upwind edge or 59–79 m/s for selected inner cells, depending on the cell score. Shelter reduces effective speed. Rock roofs are untouched. Balanced leaves collapse to the game.
- The settings menu under Typhoons saves the mode. Both storm reset and full reset restore Balanced. Translate the five new English keys in 6B.

### 5C-2b evidence

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` built runtime and steps with zero warnings or errors. English LocalWeather.xml parsed successfully with ElementTree.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release --no-restore -p:UseSharedCompilation=false -- wind-damage` passed after qualifying a conflicting test helper name. [Calculation check](../../tests/Climate.Tests/WindDamageChecks.cs) covers visit order, score stability, coverage, edges, direction, shelter multipliers, modes and roof rules.
- No launch, wider tests or performance measurement. Actual damage, reversals, shelter, settings and tick cost remain for 5C-5.

## 5C-3 · Codex · Flood trigger complete · 30 December 2026

The owner chose a rolling six-hour rainfall threshold for live typhoons. The [rain window](../../src/Climate/TyphoonRain.cs) sums the current and five preceding game hours for one storm at one colony. At three units the colony gets its one flood opportunity. A failed roll or blocked flood consumes the opportunity.

| Local rain in mm/h | Units |
|---|---:|
| Below 6 | 0 |
| 6 to below 12 | 0.5 |
| 12 to below 24 | 1 |
| 24 or more | 1.5 |

[RiverFlood](../../src/Game/RiverFlood.cs) samples the last tick of each game hour. Count the local total after the annual and hourly limits when the typhoon raised it above ordinary precipitation. Require modeled rain and a controlled rainy weather def. Snow, the eye, held and overridden weather at the sample contribute zero. Partial hours are sampled, not prorated. Only active Odyssey river colonies need a window.

Keep the existing chance, ID-based roll, riverbank, temperature, incident and active flood checks. Use [3D-2](3d2-impacts.md#floods) strength at closest approach with the current wind footprint as reach and the existing 0.15 minimum. The regional storm, typhoon and storm flood switches must be on. Wind damage and tornado settings are independent. The 1.1 peak trigger and random seasonal floods are unchanged.

The window uses absolute hours. On reload, reconstruct earlier samples from the generated weather, including the previous year for a crossing track. No new save fields. **Owner deferred historical override recovery to 6A.** A past override or temperature change that altered precipitation cannot be reconstructed from that history. After a reload this can change eligibility compared with uninterrupted play.

### 5C-3 evidence

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` built runtime and steps with zero warnings or errors.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release --no-restore -p:UseSharedCompilation=false -- typhoon-flood` passed. [Focused calculation check](../../tests/Climate.Tests/TyphoonFloodChecks.cs) covers all four bands, expiry, duplicate prevention, a simulated reload across New Year, the eye, snow, ordinary rain and the existing probability at reference strength.
- No launch, full suite or recalibration. Demonstrate one actual Odyssey flood without duplication in 5C-5.

### 5C-3 review correction · 30 December 2026

Overlapping typhoons can supply different wind and rain maxima. Keep a separate rain passage for the live flood window, its reconstruction and the previous-year lookup. The original wind passage continues to drive wind damage. Both Release projects built cleanly and the same `typhoon-flood` command above passed with an overlap and reconstructed history case. Owner deferred recovery of historical overrides to 6A.

## 5C-4 · Codex · Tornadoes · Complete

Preserve how often 1.1 supercells come. Any rainy thunderstorm outside a typhoon can bring one ([owner-approved correction](#5c-4-supercell-correction--30-december-2026)). For typhoons sample current local wind every 25 ticks, including between hours, interpolate between the following knots and clamp above 70 m/s. Each second chance is conditional on the first tornado forming.

| m/s | First | Second given first |
|---:|---:|---:|
| Below 33 | 0% | 0% |
| 33 | 2% | 0% |
| 43 | 5% | 5% |
| 50 | 10% | 10% |
| 59 | 20% | 20% |
| 70 | 30% | 30% |

At most two per tile per typhoon, outside the eye. Use two fixed draws per tile and track. Each gets one opportunity when the wind reaches its threshold, including across reloads and year boundaries. The second can form from the next sample onward. Exit when both tornado types respect the switch and cap.

### 5C-4 evidence

30 December 2026 · Reviewed 5C-3 through `87279c1`. No open PRs. Overlap corrected first. The owner deferred pre-load flood overrides to 6A.

- [Formation](../../src/Climate/TornadoThresholds.cs) uses world, tile and track identity. At 70 m/s the two draws give a 9% chance of two if both placements are possible and the storm stays strong for another sample. No retries after a failed placement or suppressed opportunity. The first formation sends the warning. On reload or New Year, reconstruct past crossings from modelled winds. If the first warning cannot be matched by colony, label and tick in the archive, suppress the second. No new save fields.
- [Live tornadoes](../../src/Game/TyphoonTornado.cs) follow the downwind heading and fade in the eye or on loss of weather control. Normalize speed at formation by 80 m/s for the unchanged four tiers (steps at 44, 56 and 68 m/s). Both types require regional storms and tornadoes, with typhoons also required for spin-ups. Direct wind damage remains independent.
- A continuous run of squall hours has one opportunity one hour after onset while rain is applied. Reuse the 1.1 terrain and climate potential, 22% base chance scaled by potential and strength, tier blend, movement and damage.
- Runtime and Pickle steps Release build passed with zero warnings and errors. [Focused check](../../tests/Climate.Tests/LiveTornadoChecks.cs) `live-tornado` passed for knots, interpolation, eye, repeat crossings, failed placement logic, conditional second, New Year reconstruction and squall timing. No full suite or game launch. Verify actual spawning, warning, switches, steering and fade in 5C-5.

### 5C-1 to 5C-4 review fixes · 30 December 2026

Reviewed `ebf23b4..e243fd9` before 5C-5 and fixed all six findings:

1. **Roof lift shelter (`TyphoonWindDamage.cs`):** Roof lift (`target == null`) is no longer blocked by artificial walls or closed doors; only natural/smoothed rock, overhead mountain (`isThickRoof`), and mature trees shelter roofs.
2. **Flood window expiry (`TyphoonPassage.cs`, `RiverFlood.cs`):** Added `SampleEndTick = HourAfter(end) * Hour` so live `TyphoonRain` windows are not evicted and rebuilt on the final sampled hour of non-hour-aligned storms.
3. **1.2 supercell gates (`StormSwitches.cs`, `ScheduledWeather.cs`, `TyphoonTornado.cs`):** Added `LiveStorms` (`NewWeather && RegionalStorms`) and required `StormWeather.RainyThunderstorm`, restoring first-8-day protection and fading active 1.2 supercells when `RegionalStorms` is turned off.
4. **Land/transition eyewall wind (`TyphoonPassage.cs`):** Only `EyeClear` is gated on `Northern < 0.55 && Land < 0.5`; inner eyewall wind speed and 180° reversal now resolve whenever `wind >= 33`.
5. **Wind damage edge cases (`TyphoonWindDamage.cs`):** Routed `Tick` through `ScheduledWeather.LiveTyphoons`; stopped `wall && !structural` cells from falling through to conduits/wall lamps; excluded floor-level conduits from equipment hits; treated natural/smoothed rock and impassable full-fill buildings (coolers/vents) as solid barriers for both `Connected` and ground-level `Exposure`.
6. **Live tornado heading & opportunity tracking (`TyphoonTornado.cs`):** Guarded `heading` against non-finite `LocalFrom` and keyed `opportunities` by `(Map, track.Id)` expiring at `SampleEndTick`, registering passages before 33 m/s so uninterrupted play and New Year avoid redundant `Restore` replays.

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with 0 warnings and 0 errors.
- `tests/Climate.Tests` focused checks (`typhoon-passage`, `wind-damage`, `typhoon-flood`, `live-tornado`, `sky-readout`) all passed, including new assertions for land eyewall wind/reversal and non-hour-aligned `SampleEndTick`. No game launch or full suite.

### 5C-4 supercell correction · 30 December 2026

Claude Code's review before 5D found that live supercells had almost disappeared. They needed a squall, a thunderstorm with at least 5 m/s of regional wind, but the median in live thunderstorms is 1.1 m/s. The owner approved fixing this before 5D.

- Any rainy thunderstorm outside a typhoon now counts. An unbroken storm has one opportunity, an hour in, and its tornado stays until the thunderstorm ends even if the wind drops.
- The live base chance is 0.7. 1.1 keeps 0.22 and its squalls. Terrain, climate, strength, tiers, movement and damage rules are unchanged.
- An offline replay of 300 suitable sites on the saved 4F world gives 0.112 tornadoes a year, about one in nine years. Before the fix it was 0.0013. 1.1 measured 0.111 on its [50 suitable tiles](../archive/IMPLEMENTATION_PLAN_1.0.0.md). The older figure of one in 5–6 years was an upper limit that treated all land as flat.
- **Differences left for 6C:** the worst site has 0.88 a year against 0.45 in 1.1, and 3% are peak tier against 14%. The chance is provisional because it comes from one world, with storm belts approximated by latitude.
- Runtime and Pickle steps Release builds passed with zero warnings and errors. `live-tornado` passed with new cases for weak wind, a squall easing to thunder and back, light showers, dry storms and typhoons. English XML parsed.
- **Not tested in the game:** the wider trigger and longer stay. `07-supercell-tornado.png` from 5C-5 shows no funnel, probably because it was taken about three ticks after spawning. Look at one in 5E. Reloading during a typhoon has only been checked offline.
- The Japanese and Chinese tornado tooltips still say squall lines. Update them in 6B.

## 5C-5 · Antigravity · One combined windowed check · Complete

Show a direct passage and wind reversal, the same scattered pattern at equal wind speed and newly vulnerable edges after a breach, exposed and sheltered structures and vegetation, roof rules, disabled damage, flooding and both tornado paths at least once. Use controlled triggers for rare outcomes. Measure tick cost during the same run. No separate performance study, statistical survey or full suite. Record evidence and review with the owner before 5D.

### 5C-5 results · 30 December 2026

[typhoon-5c5.feature](../../Mod/Pickle/Features/typhoon-5c5.feature) and [Typhoon5C5Steps.cs](../../tests/Pickle.Steps/Typhoon5C5Steps.cs) ran windowed on `.local/atmosphere/4a/profile` (1600×900, Odyssey active, `local-weather-11-dev`, Beijing twin + 250×250 flat river-plains colony `tile 391,0` at `37.85°N, 54.33°E`, `supercellPotential=0.507`, `floodChance=1.000`).

- **Command:** `python3 docs/rimworld-mod-workflow/scripts/run_pickle.py --game "$HOME/Library/Application Support/Steam/steamapps/common/RimWorld/RimWorld.app/Contents/MacOS/RimWorld" --profile .local/atmosphere/4a/profile --reports .local/test-runs --filter typhoon-5c5.feature` (with temporary `LocalWeatherT1` symlink removed on exit).
- **Passed:** **`pickle-u8e9gppr`** — **1/1 passed, 0 failed, 0 skipped, 0 flaky, game exit 0** (`31 s`). `[Local Weather] Initialized.` logged once, `Read the world in 12 ms, worked out the weather in 2107 ms`, zero mod errors.
- **Earlier harness-only attempts (no `src/` changes):** `pickle-ph01xw6j` (`stormDmg` had 2 fixes spanning 42 h instead of 6 h steps), `pickle-tjskpwba` (non-soil cells took fertility damage on test plants), `pickle-507xpimx` (`LaneClear` did not check `used` across full padded rects, destroying 3 earlier crops), `pickle-bwsdxsqy` (1-tick `JumpToTick` offset in `LiveTornadoes` skipped `hTorn * 2500`).
- **5C-2a direct passage & eye:** First eyewall `55.0 m/s` from `70.0°` (`RainyThunderstorm`, `"Very strong wind from the east"`), calm eye `EyeClear=1.00`, `LocalMs=0.00`, `Clear` (`lerp=1.00`, `"Eye of the typhoon"`, `"Strong winds can return from the other direction."`), rear eyewall `55.0 m/s` from `250.0°` (`delta=180.0°`, `RainyThunderstorm`, `"Very strong wind from the west"`).
- **5C-2b directional wind damage:**
  - Nested/fixed scattered corn pattern (`Balanced`): `low1=5` (`45 m/s`), `high=10` (`65 m/s`), `low2=5` (`45 m/s`, exact same set).
  - Breach: continuous Steel wall `300/300` HP untouched at `55 m/s` Realistic; after breaching adjacent wall, lost `105` HP (`expectedEnd=105`).
  - Shelter (`48 m/s` W, Realistic): exposed `46`, wall-sheltered `0`, cooler-sheltered `0`, enclosed `0`, behind fence `46`, behind young oak `46`, behind mature oak `28`, exposed oak `46`, wall-sheltered oak `0`, wild grass `0`, power conduit `0`. Reversal: W wind `revW=46, revE=0`; E wind `revW=0, revE=46`.
  - Modes & roofs (6×6 Granite room, 35 constructed roofs + 1 `RoofRockThick`): `None` at `75 m/s` did 0 damage and removed 0 roofs (`WindSpeed >= 1.9`); `Balanced` at `65 m/s` damaged walls and left `35/35` constructed roofs; `Realistic` at `70 m/s` reduced roofs `35 → 24 → 18` (`interiorRemoved=True`, `thickIntact=True`).
- **5C-3 Odyssey river flood:** Non-hour-aligned `storm2` (`id=6000`, `strength=0.99`) produced 0 floods at 1.5 units, 1 `SeasonalFlood` + `Seasonal flooding` letter at 3.0 units, and 0 duplicate floods after clearing through final sampled hour `663`.
- **5C-4 live tornadoes:** Typhoon `id=8127` spawned 2 `TornadoKind.Typhoon` tornadoes (`heading0=91.4°`, `lettersDelta=1`, capped at 2, faded in calm eye, blocked when `Tornadoes=false`). Squall supercell (`hSq=688`, `pot=0.507`) blocked during first 8 days, spawned 1 `TornadoKind.Supercell` after day 8 (`lettersDelta=1`), no duplicate in same run, and faded when `RegionalStorms=false`.
- **Settings round-trip & timing:** `TyphoonDamage` (`None`, `Realistic`, `Balanced`) round-tripped via `Scribe`; `ResetStorms()` and `ResetAll()` restored `Balanced`. Tick times: baseline `0.319 ms` med / `13.865 ms` max (250 ticks), wind damage `0.166 ms` med / `31.227 ms` max (2,500 ticks), active tornado `0.099 ms` med / `3.467 ms` max (50 ticks). Full GC heap `1236.0 → 1263.0 MiB` (includes world + 2 maps).
- **Screenshots inspected:** `.local/atmosphere/5c/verify/01-eyewall-first.png` through `07-supercell-tornado.png` — heavy slanted rain, clear calm eye, reversed eyewall, Granite room roof stripping, Odyssey flood letter, typhoon tornado funnel, and Sky HUD warning icons all rendered cleanly (0.8 s crossfade mid-transition on jumps in 01–03; Learning Helper overlap on tall alert list already accepted in 5B-3).
- **Stop for owner review before 5D.** No further code changes or launches.
