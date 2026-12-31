# Changelog

## 1.2.0 — [published on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3855699905) on 31 December 2026

Local Weather 1.2.0 is published on Steam Workshop. The whole planet now has moving weather: highs, lows, fronts and typhoons cross it, and each colony gets what passes over it.

- **Verified on Steam:** item `3855699905` is Public (`visibility: 0`), `time_updated: 1798700818` (`2026-12-31T16:06:58+09:00`), manifest `3213009992505104630`, `file_size: 3834960`, updated English description (`7,883` chars / `7,905` bytes with 8 Steam Artwork embeds) and preview image. Local subscribed copy synced `1.2.0`. `Mod/About/PublishedFileId.txt` confirmed (`3855699905`), `RimWorld.app/Mods/LocalWeather` unlinked back to clean state, and annotated tag `v1.2.0` points to release revision `3a13048`.

- Wind is calculated from your planet's own land, sea and mountains.
- Turbine output follows the local wind speed, and falls when a turbine faces across the wind. Both can be changed in the settings.
- Winter storms (bomb cyclones) bring heavy snow or blizzards, with early signs, a red L and fronts on the world map, and up to 12 hours of warning.
- Typhoons have their own size, strength and path. Strong storms damage exposed buildings, crops and trees.
- The Sky Panel, drifting cloud shadows, and clouds on the world map.
- Settings for how many typhoons form, how strong they get, storm wind damage and turbines, in English, Japanese and Simplified Chinese.
- Optional Real Earth (Worldbuilder) now runs 1.2 weather.
- Existing saves keep 1.1 weather until you switch them in the settings. 1.2 has no coastal fog, and site searches cannot look for blizzards, heavy snow or fog.
- For the best results, generate 100% of the planet.

## Unreleased · Developer trial

- 31 December 2026 · Fixed the ocean-current solver stalling on some 30%-coverage planets (caught on seed `gourd` during the 6G clean load, residual `1.4e-6` causing a fallback to 1.1 weather). If the first 600 BiCGSTAB steps do not reach `1e-8`, it now restarts from the current solution with the true residual (up to 3 restarts) and guards against zero `omega`, keeping already-converged planets bit-for-bit identical. Clean Release build, `planet-check` and `check_dll.py` passed.

- 31 December 2026 · New animated [preview image](docs/atmosphere/6e-presentation.md#new-preview-31-december-2026) with a typhoon and a bomb cyclone, approved by the owner. Under 1 MiB.

- 31 December 2026 · The fronts and the red L of a winter storm no longer have a pale outline on the world map, to match the typhoon symbols (owner's request). The fronts now begin just outside the L instead of underneath it. Clean Release build, seen in one windowed look.

- 31 December 2026 · The build no longer writes the local folder path into the published DLL. `tools/release/check_dll.py` checks for it. Clean Release build, no game launch.

- 31 December 2026 · Japanese and Simplified Chinese now cover all 1.2 text, and the "Cloudy" label can be translated. Entries, placeholders and build checked, one windowed look per language.

- 31 December 2026 · New games start with 1.2 weather, and it is no longer marked as in testing. Existing saves keep their weather. Build checked, no game launch.
- 31 December 2026 · [6E media and text](docs/atmosphere/6e-presentation.md#final-media-31-december-2026) finished. The mod description, README, Workshop draft and new-weather tip describe 1.2. XML and build checked, no game launch.

- 31 December 2026 · Fixed cloud shadows, storm mist and wind streaks being drawn twice a frame with Weather Reimagined, which made shadows too dark and streaks too fast. Found while filming for 6E.

- 31 December 2026 · [First 6E stills](docs/atmosphere/6e-presentation.md#first-stills-31-december-2026) for the 1.2 page, from the 1.1 colonies. Awaiting approval. No mod code changed.

- 31 December 2026 · [Real Earth H3 review](docs/atmosphere/6h-real-earth-loader.md#h3-review-fixes--31-december-2026--codex). Restored climate checks, measured landing work across callers and checked three Planetsmith sites at full precision. Both builds and three windowed scenarios passed. No gameplay changes.

- 31 December 2026 · Turbine wind speed now starts on Balanced in 1.2, so output follows the local wind. Saved choices are kept. The setting's note that speeds are still being calibrated is gone. Settings check passed in the game.
- 31 December 2026 · [6E fourth draft](docs/atmosphere/6e-presentation.md). The page names Planetsmith at the top, explains the Sky Panel, and plans two wind maps, one of Real Earth. Length and formatting checked. Text only, no game launch.
- 31 December 2026 · [6E third draft](docs/atmosphere/6e-presentation.md). The English 1.2 Workshop page reads as a climate report, explains that winds come from each planet's own land and sea, and has a list of six clips and a trial wind map. The live page is unchanged.

- 31 December 2026 · [6D follow-up](docs/atmosphere/6d-performance.md#follow-up-from-the-6d-review). Winter storms add no measurable tick cost. Site searches begun before the planet is ready start over in Rim Embark and are cleared in Landing Tile Filter, and 1.1-only choices in saved presets are ignored. Two windowed runs passed. No gameplay changes.

- 31 December 2026 · [6D performance and compatibility](docs/atmosphere/6d-performance.md). Seven checks passed, including 60,000 timed ticks, one and three settlements, the open world map, both site filters, three visual mods, Location Matters, Predictable Weather safeguards and a crewed gravship round trip. Warm ticks were close to 1.1. On this Mac, 1.2 added about two seconds to loading and raised peak managed memory. Release builds clean. No gameplay changes.

- 31 December 2026 · Invalid numeric typhoon settings now fall back to Realistic for both sliders. This prevents a broken Storms page when a save or settings file contains an unknown slider position. Release build and `typhoon-settings` passed.

- 31 December 2026 · [Typhoon settings](docs/atmosphere/6b2-storm-settings.md) for 1.2. Two sliders set how many typhoons form and how strong they are, with the planet's yearly number below. Each save keeps its own, and a change affects only typhoons that have not formed yet. How many: Half, Three quarters, Realistic or Unlimited. How strong: Weak, Balanced, Realistic or Unlimited. Unlimited lifts the limit of 120 typhoons a year. Release builds, targeted checks and two windowed runs with a reload passed.

- 31 December 2026 · The Weather tab no longer understates storms due just after a new colony's first eight days. A typhoon's map symbol now stays through its last affected hour. Release build and `typhoon-approach` passed. Not checked in the game.

- 31 December 2026 · [W4 complete](docs/atmosphere/w4-recheck.md). The owner approved keeping heavy snow at 3 mm/h and whiteouts at 8 m/s. The 1.2 site search keeps Snow, Windy and Calm. Heavy snow and Blizzard remain unavailable as filters. The revised two-storm check passed. Verified natural cirrus and a full-strength blizzard at the same colony. Waiting for the final PNG fixed the missing screenshot in the windowed check.

- 31 December 2026 · Winter storm warnings now account for the exact end of the first eight days. Map symbols stay through the last affected hour. Release build and `winter-approach` passed.

- 31 December 2026 · [Longer fronts](docs/atmosphere/w3-in-the-game.md#longer-fronts--31-december-2026). A winter storm's warm and cold fronts on the world map now reach as far as their weather, usually about 1,500 and 2,200 km. The storms themselves are unchanged. Release build, one targeted check and one windowed storm passed.

- 31 December 2026 · [Wind streaks](docs/atmosphere/w3-in-the-game.md#wind-streaks--31-december-2026). Small, thin lines now blow across the places where a typhoon or winter storm is doing wind damage. High cirrus before a winter storm shows only in the sky panel, no longer on the colony map. Release build, three targeted checks and one windowed storm passed. Not seen in a real typhoon.

- 31 December 2026 · [Winter storms in the game](docs/atmosphere/w3-in-the-game.md). They now have early signs in the sky, a warning 12 hours ahead, a simple weather map with fronts, a sky panel icon, a Weather tab card and wind damage. Two never come within 2,000 km, so there are slightly fewer. Fixed snow turning to rain for a moment after loading. Nine targeted checks and one windowed storm with a reload passed.

- 31 December 2026 · [W2 review fix](docs/atmosphere/w2-local-weather.md#correction-after-review--31-december-2026). Winter cyclones now add their upper wind in the right direction, so high cloud near them is placed correctly. Rain, surface wind and the recorded scores are unchanged. Build and `planet-clouds` passed.

- 31 December 2026 · [Winter cyclone local weather](docs/atmosphere/w2-local-weather.md). Added warm front, mild break, cold front squall, dry slot, and poleward wrap-around precipitation shields with offshore tracking and typhoon overlap suppression (`WeatherMoment.InWinter`). Yearly rain and 20-year typhoon tracks remain unchanged. `AtmosphereStorms` now skips unused winter deepening. Offline builds, targeted checks, and Round 2 scoring passed (8/10 marks met); accepted by the owner with two recorded misses. Not run in the game.

- 31 December 2026 · [Winter cyclone model](docs/atmosphere/w1-winter-cyclones.md). Some cold-season lows now deepen quickly near coasts and bring stronger, wider wind in 1.2. Typhoons, rain and snow are unchanged. Offline scores, build and one targeted check passed. Sapporo is windier than intended, accepted by the owner. Not run in the game.

- 31 December 2026 · [Site filter corrections](docs/atmosphere/6c6-final-values.md#5-site-filter-corrections-after-review--31-december-2026). 1.2 filters now check where the wind comes from and how nearby mountains shelter a site. Heavy snow and blizzard filters are held back in 1.2. Old presets and early searches work. Build and one targeted check passed; not run in the game.

- 31 December 2026 · [6C-6 final values and orbital site filters](docs/atmosphere/6c6-final-values.md). Kept Balanced and Realistic turbine modes, `HeavySnowMm = 3.0 mm/h`, and `LiveSupercellChance = 0.7`. Raised blizzard wind threshold (`WhiteoutMs`) from `6.0` to `8.0 m/s` (to be re-checked after winter cyclones). Added fast orbital-scan 1.2 site filters (`OrbitalFilter`, ~`0.5 s` for a full planet) wired into Rim Embark / Landing Tile Filter. Fixed two `Your planet` page/report bugs (`1214cc4`). Release builds and targeted `Climate.Tests` passed; no game launch.

- 31 December 2026 · [6C-5 winds in the game](docs/atmosphere/6c5-checker.md#northward-belt-change-and-outer-wind-fade-in-the-game--31-december-2026). June–November winds in the southern tropics are slightly calmer, and faint typhoon winds fade between 250 and 1,000 km. Both match the scored trials, with tracks, rain and gales unchanged. Some weak typhoons are now noticed later. The settings page says why typhoons cannot cross the equator. Four targeted checks and one windowed run passed.

- 31 December 2026 · [6C-5 planet check](docs/atmosphere/6c5-checker.md#the-check-in-the-game--31-december-2026) now runs in the game. Ordinary planets keep their weather exactly. Very hot planets get believable typhoons and very cold ones keep their rain and snow. A new Your planet page in the settings shows everyday wind, lows and typhoons beside Earth’s, says what was adjusted, and copies a report for support. Fixed an error on a test planet without tropical sea. All 50 offline cases match, one console check and one windowed scenario passed.

- 31 December 2026 · [6C-5 height, temperature and rain](docs/atmosphere/6c5-checker.md#land-height-land-temperature-and-rain--31-december-2026) stressed at 200 colony sites. Draft drops all three ranges and restores missing rain on very cold planets. Approved by the owner, not yet in the game. Offline Release checker clean. No runtime change.

- 31 December 2026 · [6C-5 offline easing](docs/atmosphere/6c5-checker.md#offline-easing--31-december-2026) kept ERA5 Earth, Real Earth and both default Planetsmith worlds identical over 80 years and removed equator crossings from 42 extreme cases. Three small misses recorded. Release checker clean. No runtime change.

- 31 December 2026 · [6C-5 checker ranges](docs/atmosphere/6c5-checker.md#draft-checker-ranges--31-december-2026) drafted from 80-year stress runs on six worlds. Earth and both default Planetsmith worlds stay untouched. The owner approved the three tropical sea ranges and easing average yearly storm counts from 90 toward 105. The offline Release checker built cleanly. No runtime change.

- 31 December 2026 · [6C-5 default Planetsmith worlds](docs/atmosphere/6c5-checker.md#default-planetsmith-worlds--31-december-2026) passed the storm safety, path variety and calm and volatile place checks with Earth’s settings over 80 years. The offline Release checker reproduced the earlier storms. Birth rate unchanged. The owner set a yearly cap of 120 storms, not yet in the game. No runtime change.

- 31 December 2026 · [6C-5 northward wind trials](docs/atmosphere/6c5-checker.md#95-belt-strength-and-northward-only-trials--31-december-2026) tested a 95% belt and separate northward cuts with all 72 coastal cells protected. Three of eight passed. No coastal cell lost more than 0.25 m/s in those three. The owner chose the northward part of the 95% belt as the offline candidate. The offline Release checker confirmed unchanged tracks and December–May winds. No runtime change.

- 31 December 2026 · [6C-5 tropical wind trials](docs/atmosphere/6c5-checker.md#separate-tropical-wind-trials--31-december-2026) compared levelling, belt strength and timing independently. The offline Release checker confirmed unchanged storm tracks and December–May Darwin winds. No candidate passed every coastal safeguard. No runtime change.

- 31 December 2026 · [6C-5 separate-year validation](docs/atmosphere/6c5-checker.md#separate-year-validation-and-pressure-trace--31-december-2026) confirmed lower high-wind error in two more decades with all 646 gale hours intact. The offline Release checker matched the archived tracks and traced excessive northern Australian winds to pressure belts and equatorial levelling. No runtime change.

- 31 December 2026 · [6C-5 outer wind trial](docs/atmosphere/6c5-checker.md#gradual-outer-winds-and-northern-australia--31-december-2026) reduced coastal high-wind error while preserving all 360 gale hours. The offline Release checker matched previous tracks and city summaries. A separate northern Australia comparison found excessive northward winds through November. No runtime change.

- 31 December 2026 · [6C-5 wind duration](docs/atmosphere/6c5-checker.md#wind-radius-results--31-december-2026) traced high winds at Numazu to distant storm winds and isolated Darwin’s dry-season bias. Miami also has high ordinary winds. The offline Release checker reproduced the saved tracks and city summaries. No runtime change.

- 30 December 2026 · [6C-5 storm exposure](docs/atmosphere/6c5-checker.md#storm-exposure-at-three-cities--30-december-2026) separated ordinary and typhoon winds at three cities. The offline Release replay reproduced all 43,200 hourly speeds. The shared 27–37° ocean and runtime rules are unchanged.

- 30 December 2026 · [6C-5 narrower warming trial](docs/atmosphere/6c5-checker.md#narrower-band-results--30-december-2026) compared shared and separate ocean inputs. In reserved years, 30.42% of storms reached 30° and 58.79% survived five days. Coastal high-wind error improved slightly with narrower warming. Release tool built cleanly. Offline only.

- 30 December 2026 · [6C-5 ocean and rainfall trial](docs/atmosphere/6c5-checker.md#results-and-next-decision) improved Real Earth five-day survival from 52.83% to 60.62% in a separate 20-year comparison. Coastal rainfall alone reduced 18-city annual rain error from 161 to 123 mm. Release tool built cleanly. The trial remains offline because of poleward tracks and strong coastal winds.

- 30 December 2026 · [6C-5 wind and climate trials](docs/atmosphere/6c5-checker.md#results-of-the-wind-and-climate-comparison) compared 20 years of storm tracks and ten years of hourly weather at 18 cities. Regional corrections improved storm growth and snow hours but reduced survival and increased rainfall error at the check cities. Both Release tools built cleanly. No runtime changes.

- 30 December 2026 · [6C-5 offline trial](docs/atmosphere/6c5-checker.md) compared Real Earth and two Planetsmith worlds with ERA5. Travel and peak speeds stayed within bounds. Surface wind error increased and births fell. The checker remains offline.

- 30 December 2026 · Typhoon alerts and the Weather tab now refresh when a nearby storm forms. Both Release builds passed and the offline replay missed no warning or forecast windows across 718 arrivals.

- 30 December 2026 · Corrected the offline 6C-4 audit to count local arrivals. Across 718 arrivals, forecast timing passed but UI refresh intervals can hide short warnings. Runtime unchanged.

- 30 December 2026 · [6C-4](docs/atmosphere/6c4b-births.md#applied--30-december-2026) applies owner-approved Option 1 to the new weather (`WindRules.Current`): levelled ocean temperatures now live in `AtmosphereWinds.SeaC` (removing the `−1.23 °C` tropical cooling while leaving base winds untouched), and typhoon births adopt `B5_wake_spin` (`Late = 5` days, wake `48/24/144 h`, `Apart = 10.0°`, `Rise = 1.0`, `Rate = 0.0678125`). The `−0.66 pt` `Alive 120 h` miss (`57.06%` vs `57.72%`) is waived; `WindRules.Frozen` keeps pre-6C-3/pre-6C-4 parity. Verified offline: Release builds (0 warnings/errors), `Climate.Tests` (`13,820 passed, 0 failed`), `Parity` (`default`, `storms`, `wind-preview` passed; `everyday` 0 non-edge misses), and post-apply `audit_6c4` (`6c1_current` byte-for-byte identical to `B5_wake_spin`, `winds.SeaC == storm.SeaC`, 24/18-city rain & monsoon hold). Not yet run in the game.

- 30 December 2026 · [6C-3](docs/atmosphere/6c3-recalibration.md) gives the new weather winds that change from day to day. Weak pressure patterns now drift everywhere, highs and lows are twice as common and slower, and rugged ground shelters more. The average over ten cities matches ERA5, with a typical error of 0.53 m/s at each. Calm share, strong-hour share and direction still miss their limits. Release build, planet clouds, repeatability and offline comparison passed. The owner accepted these winds with those misses. Not yet run in the game.

- 30 December 2026 · [6C-2 layer check](docs/atmosphere/6c2-layers.md) compared surface, 850 hPa and 250 hPa winds with one year of six-hourly ERA5 at 11 cities and 600 points. Offline only. No gameplay changes.

- 30 December 2026 · [6C-2 formation study](docs/atmosphere/6c2-formations.md) compared ordinary passage frequency, pressure differences, lifetime and travel speed offline. The control matched 158,400 saved regional wind hours. No gameplay changes.

- 30 December 2026 · [6C-2 pressure investigation](docs/atmosphere/6c2-ordinary-pressure.md) traced ordinary highs and lows over 158,400 city hours. The offline reconstruction matched regional wind speed within 0.00012 m/s. No gameplay changes.

- 30 December 2026 · [6C-2](docs/atmosphere/6c2-wind-diagnosis.md) compared unchanged winds at 320 terrain sites and 11 calibration cities, scored four seasonal maps and measured 189 low-pressure passages at five cities. Offline Release replay completed. No gameplay changes.

- 30 December 2026 · Corrected 6C-1 to count each Earth tile once. Matched Halifax wind and pressure over 87,648 hours. Offline checks passed 199/199.

- 30 December 2026 · [6C-1](docs/atmosphere/6c1-earth-era5.md) builds the canonical `590,492`-tile Earth input from Real Earth terrain and ERA5 `0.25°` daily-free seasonal air/sea temperatures and annual rainfall, plus `18` ten-year hourly ERA5 city records (`11` calibration, `7` check-only), `5` cold-cyclone `pressure_msl` series, and the `0.25°` terrain-edge wind baseline. Global precip matches full-year `128×64` (`-0.02%`); `test_6c1` passed `199/199`.

- 30 December 2026 · [6B-1](docs/atmosphere/6-release-plan.md#6b-1-results) sorts the settings into five groups. Buttons at the top show the options of 1.1 or 1.2, and 1.1 shows what 1.2 adds, grayed out. A new slider thins or hides the clouds on the world map. API only moved to Advanced, and `Reset display` / `Reset storms` now stay disabled while it is on. Existing players get one letter about 1.2. Release builds and XML clean, windowed `settings-6b1.feature` passed 1/1.

- 30 December 2026 · [6A](docs/atmosphere/6-release-plan.md#6a-results) keeps existing games on 1.1 until you confirm a switch. Saves remember their model and recent typhoon rain, including rain bans. A message explains fallback. API v1 exposes `NewWeather` and neutral 1.1 factors while 1.2 runs. Release builds, XML, offline flood record, independent API consumer, migration and removal checks passed.

- 30 December 2026 · Confirmed that the Sky HUD drops its typhoon icon after the storm passes. The earlier [5E picture](docs/atmosphere/5e-coherence.md#results--30-december-2026) was taken during the fade. Release build clean, windowed `coherence-5e.feature` passed 1/1. Test code only.

- 30 December 2026 · [5E gameplay and visual review](docs/atmosphere/5e-coherence.md#results--30-december-2026) verified a mid-typhoon reload, pinned forecasts, world clouds for two colonies and an orbital crew, and the supercell funnel through weaker wind and clearing. Matched saves showed no repeat of the apparent tick slowdown. Release build clean, combined windowed check and focused fade capture each passed 1/1. No gameplay changes.

- 30 December 2026 · Restoring cloud sight while paused now brings back the colony circle. Hourly cloud transitions use the current zoom opacity. Release build clean, windowed `world-clouds.feature` passed 1/1 with the paused visibility check. The fade in motion remains for 5E.

- 30 December 2026 · Completed the [5D-5 combined windowed check](docs/atmosphere/5d-presentation.md#5d-5-results-30-december-2026) (`pickle-ld47txy0`, **1/1 passed**, 0 errors). One typhoon was the same storm on the landing screen, in the colony's signs and 12-hour warning, on the world map and in the Weather tab, and 1.1 returned with the box off. Closed an empty strip in the Weather tab that hid its last cards in the new weather. World map clouds now thin out steadily as you zoom in, so the ground shows through up close.

- 30 December 2026 · The world map now shows the [new weather's clouds](docs/atmosphere/5d-presentation.md#5d-4-results-30-december-2026), including spiral typhoons with an eye and soft cloud edges. The starting ship and colonists in space see the whole planet, and a colony sees about 230 km around it. Other mods can widen this through `CloudSightKm`. All site filters are now hidden while the new weather is ticked, until the wind review in 6C. Release build, the focused `planet-clouds` check and the final windowed run passed.

- 30 December 2026 · The Weather tab, Terrain line, local outlook and season letters now describe the [new weather's own rain, temperatures and storms](docs/atmosphere/5d-presentation.md#5d-3-results-30-december-2026) at each site. Filters for storms, typhoons, fog and day-night swings are hidden while it is ticked. Release build and the focused `site-climate` check passed. In-game verification remains in 5D-5.

- 30 December 2026 · The world map and landing screen now show the [new weather's own typhoons](docs/atmosphere/5d-presentation.md#5d-2-results-30-december-2026) instead of 1.1's. The planet is worked out once in the background while you choose a site, and the game reuses it. Release build and the focused `typhoon-approach` check passed. In-game verification remains in 5D-5.

- 30 December 2026 · [Typhoon signs and warnings](docs/atmosphere/5d-presentation.md#results-30-december-2026) now work in the new weather, as in 1.1: swells and a red sunset up to 36 hours ahead, and a warning up to 12 hours ahead. Spiral cirrus now runs ahead of each typhoon and shows in the Sky HUD, including for storms that pass by. Release build and the focused `typhoon-approach` check passed. In-game verification remains in 5D-5.

- 30 December 2026 · Fixed [supercell tornadoes](docs/atmosphere/5c-typhoons.md#5c-4-supercell-correction--30-december-2026) almost never forming in the new weather. Any rainy inland thunderstorm on suitable land can now bring one, about as often as in 1.1, and it stays until the storm ends. Release builds, the focused tornado check and an offline replay passed. Not yet seen in the game.

- 30 December 2026 · Completed [5C-5 combined windowed verification](docs/atmosphere/5c-typhoons.md#5c-5-results--30-december-2026) (`pickle-u8e9gppr`, **1/1 passed**, 0 errors) covering direct typhoon eye passage & reversal, directional wind damage & roof rules, Odyssey river flood deduplication, live typhoon spin-ups & 1.2 squall supercells, `TyphoonDamage` settings round-trip, and tick cost (`0.166 ms` median during Realistic 70 m/s damage).

- 30 December 2026 · Fixed six [5C-1 to 5C-4 review findings](docs/atmosphere/5c-typhoons.md#5c-1-to-5c-4-review-fixes--30-december-2026) before 5C-5: roof lift shelter, flood window expiry on final sampled hours, 1.2 supercell first-8-day and `RegionalStorms` gates, land/transition eyewall wind resolution, wind-damage barrier/conduit/wall-fallthrough handling, and tornado heading/opportunity tracking. Release builds and focused checks passed.

- 30 December 2026 · [Live tornadoes](docs/atmosphere/5c-typhoons.md#5c-4-evidence) can form outside the eye from 33 m/s, with at most two per typhoon per tile. Squalls use 1.1 supercell rules. Damage tiers are unchanged. Release builds and the focused tornado check passed. In-game verification remains in 5C-5.

- 30 December 2026 · Overlapping typhoons now credit rain to the wettest storm even if another brings the strongest wind. Release builds and the focused flood check passed.

- 30 December 2026 · [Live typhoons](docs/atmosphere/5c-typhoons.md#5c-3-evidence) can now trigger an Odyssey river flood after three rainfall units in six hours. Each storm gets one chance per colony using the existing odds. Release builds and the focused rainfall check passed. In-game verification remains in 5C-5.

- 30 December 2026 · Increased Realistic wind damage above 50 m/s. At 80 m/s a fully exposed selected wall takes 240 HP per hour and an exposed corner takes 480. Balanced now uses 40% of the same curve, giving 96 HP and 192 HP respectively. Release build passed, Tier 0 tuning only.

- 30 December 2026 · Added [directional typhoon damage](docs/atmosphere/5c-typhoons.md#5c-2b-evidence) with Balanced, Realistic and No damage settings. Stronger winds reach more of the same scattered pattern. Exposed wall ends and corners can break, and Realistic winds can strip constructed roofs. Release builds, English XML parsing and the focused wind damage check passed. Live verification remains in 5C-5.

- 30 December 2026 · The Sky HUD compass and tooltip now follow the changing local wind between hourly readings. Release build and `sky-readout` passed. Live reversal remains in 5C-5.

- 30 December 2026 · [5C-2a](docs/atmosphere/5c-typhoons.md) gives direct typhoon hits a calm eye between the two eyewalls. The Sky HUD warns that winds can return from the other direction. Release builds were clean and the focused `typhoon-passage` check passed. In-game verification is scheduled for 5C-5.

- 30 December 2026 · Made the Sky HUD [easier to read](docs/atmosphere/5b-accessibility.md#5b-2-results--30-december-2026--claude-code). Rain and snow now fall from the cloud over the colony without a sun or moon beside it, unless the sun is really shining. Red arrows are brighter, cloud descriptions match their icons, and enlarging the interface no longer shrinks the panel. Added a "Cloud shadows" checkbox. Verified: Release builds (`0` warnings/errors), `Climate.Tests -- sky-readout` and one windowed run of `accessibility-5b3.feature`, which passed 1/1.

- 30 December 2026 · Reviewed 5A-3, [corrected its record](docs/atmosphere/5a-hud.md#5a-3-record-corrections--30-december-2026--claude-code) and fixed an outdated typhoon check in the live weather test. No change to the mod itself. Verified: Release builds (`0` warnings/errors) and `Climate.Tests -- sky-readout`. The corrected test has not been run in the game.

- 30 December 2026 · Fixed two 5A-2 Sky HUD bugs and closed 5A-3 verification ([details](docs/atmosphere/5a-hud.md#5a-3-review-fixes-and-verification--30-december-2026--antigravity)): `Box.Show` now resets animation timers on fresh reads even when the icon is unchanged, and `ClimateAdjustment` padlocks now name the condition in the Slot 3 tooltip. Verified: Release builds (`0` warnings/errors), full `Climate.Tests` (`13,820 passed, 0 failed`), and windowed `sky-hud-5a3.feature` (`pickle-x6gwdcvj`, **1/1 passed**, all 9 screenshots inspected: night, natural snow, `ClimateAdjustment` padlock tooltip, forced thunderstorm padlock, tornado + heat wave priority, coast typhoon with extreme `E` wind arrow, `Locked` access, `UIScale = 1.25`, two-site Weather tab comparison, plus `SkyHudSize` save/load/clamp/reset). Owner locked 1.2 Sky HUD tooltips at the middle level (high-level instrument readouts reserved for Weather Tech).

- 30 December 2026 · Added the [Sky HUD and a new weather icon set](docs/atmosphere/5a-hud.md#5a-2-results--30-december-2026--claude-code) for the new weather. Three icons show wind, sky, and the most important condition or warning, with details in tooltips. New icons fade in with a soft glow, and new warnings swell with a longer red glow. The Learning Helper moves down to make room. The panel starts smaller on small screens such as the Steam Deck, and a slider sets its size from 60% to 150%. The Weather tab uses the same icons, larger than before. Verified: Release builds (`0` warnings/errors), `Climate.Tests -- sky-readout`, and `sky-hud.feature` 1/1 in a windowed game.

- 29 December 2026 · Fixed three 5A-1 Sky HUD readout bugs ([details](docs/atmosphere/5a-hud.md#5a-1-review-fixes--29-december-2026--claude-code)): rain or snow now follows the colony's own temperature and early snow protection, precipitation keeps tapering when a ban begins, and upper cloud no longer claims a direction. Verified: Release build (`0` warnings/errors) and `Climate.Tests -- sky-readout`.

- 29 December 2026 · Added [5A-1 pure Sky HUD readout and persisted position](docs/atmosphere/5a-hud.md): `SkyReadout` (zero-allocation cloud/weather/wind/override state using shared `CloudTypes` and `StormLooks`, tapering rain/snow sync, official NOAA and plain everyday cloud names including `Altocumulus = Mackerel sky` and `Cirrocumulus = Rippled high clouds`), `LocalWeatherSettings` `skyHudX`/`skyHudY` persistence, `SkyHud.xml` English keys, and `SkyReadoutChecks`. Verified: Release builds (`0` warnings/errors), `Climate.Tests` (`13,820 passed, 0 failed`), English XML parity (`101/101` keys resolved). Ready for Claude Code on 5A-2 HUD graphics/textures.

- 29 December 2026 · **Gate D passed, Phase 4 closed** ([decision](docs/atmosphere/4f-gameplay.md#gate-d-decision--29-december-2026)). Raised `WeatherTransitions.HeavySnowMm` from `2.0` to `3.0 mm/h` (and aligned `StormLooks` whiteout intensity range) after a 6-city ERA5-adjusted 1.2 vs 2010–2019 ERA5 snow comparison; kept storm dimming and lightning rules as-is. Revisit `HeavySnowMm` and `WhiteoutMs` in 6C with wind calibration. Verified: Release builds of `LocalWeather` and `LocalWeather.Climate.Tests` (`0` warnings/errors) and `Climate.Tests` (`13,820 passed, 0 failed`).

- 29 December 2026 · Fixed three [4F review items](docs/atmosphere/4f-gameplay.md#4f-review-fixes-and-live-verification--29-december-2026): moved the turbine placement banner below the colonist bar and restored GUI text state, guarded the `TurbineWind` transpiler against silent zero-match, and added missing `LocalWeather_WindFrom` in Japanese and Simplified Chinese. Verified with Release builds, offline checks, and windowed `atmosphere-turbines.feature` (`pickle-nsvsjir0`, 1/1 passed: live turbine output, settings migration, placement banner, and Weather tab Wind card).

- 29 December 2026 · [4F-3 storm comparisons](docs/atmosphere/4f-gameplay.md#4f-3-results--29-december-2026) estimated lightning exposure, solar and crop light changes, and snow movement costs from five archived weather inputs. No new game runs or gameplay changes.

- 29 December 2026 · Wind now sits beside temperature in the Weather tab, including before landing and when comparing tiles. With 1.2 enabled, hover for seasonal winds and turbine placement estimates. The card describes wind strength. The vanilla turbine tooltip shows directional efficiency for Vanilla speed or average watts for Balanced and Realistic speeds. [Build, translation and saved colony checks passed](docs/atmosphere/4f-gameplay.md#weather-tab-wind-summary--29-december-2026). The revised wording passed a Release build and XML syntax checks. No live check of the revised card.

- 29 December 2026 · Added [wind turbine settings](docs/atmosphere/4f-gameplay.md) for the new weather model. Separate speed and direction sliders each offer Vanilla, Balanced and Realistic. Speed defaults to Vanilla. Direction keeps the previous choice or defaults to Balanced. Both directional penalties allow 45° either side of the axis. Local power curves are provisional until the 6C wind review. Placement shows prevailing and seasonal winds. Solar behavior is unchanged. Release build, turbine checks and translation XML checks passed. No new game runs.

- 29 December 2026 · [4F-1 coastal power baseline](docs/atmosphere/4f-gameplay.md#4f-1-measured-results--29-december-2026). All three 60-day repeats passed with enclosed batteries and hidden conduits. The 1.2 turbine produced less energy but spent fewer hours below 345 W. Solar output stayed close across profiles. The directional comparison used saved weather. No gameplay changes.

- 29 December 2026 · Fixed three greyed-out controls in 4D. Storm colors, darker storms and heavier thunderstorm rain can now be changed with New Weather on even when Regional Storms is off. Release build passed with 0 warnings and 0 errors. Tier 0 build only.

- 29 December 2026 · [Final check of clouds, shadows, rain and storms together (4D-4)](docs/atmosphere/4d-clouds-shadows.md#4d-4-results--29-december-2026). Two whole storms, a sunshower, a front, night, two raining colonies, forced weather and a reload in one windowed scenario, 0 logged errors. The owner approved the looks and closed 4D.

- 29 December 2026 · [1.1's storm looks in the new weather (4D-3b)](docs/atmosphere/4d-clouds-shadows.md#4d-3b-results--11s-storm-looks--29-december-2026). Thunderstorms, squalls, monsoon and coastal rain, typhoons, snow, whiteouts, dust storms and dry lightning now appear in matching weather. Heavy snow starts at 2 mm an hour, and snowflakes are easier to see. Rain colours are lighter than in 1.1, and coastal rain is only slightly green. Rain looks light, normal or heavy by how hard it falls, and dry lightning has drifting cloud shadows. Nine looks checked on real hours in one windowed scenario. `Climate.Tests` 13,820 passed.

- 29 December 2026 · [Rain and snow in the wind (4D-3)](docs/atmosphere/4d-clouds-shadows.md#4d-3-results--29-december-2026). With the new weather, rain and snow slant and speed up with the wind at the colony, up to 50 degrees in a typhoon. Measured from filmed frames in one windowed scenario. `Climate.Tests` 13,820 passed.

- 29 December 2026 · [Live clouds and shadows (4D-2)](docs/atmosphere/4d-clouds-shadows.md#4d-2-results--29-december-2026). The new weather names ten cloud types by the hour, and their shadows drift over the colony with the wind. Skies change smoothly and a storm arrives as a dark edge. Typhoons now have a wind direction. Rain, temperature and wind speed are unchanged. One windowed scenario passed after six failed launches, and `Climate.Tests` 13,820 passed.

- 29 December 2026 · [Cloud shadow looks (4D-1)](docs/atmosphere/4d-clouds-shadows.md#4d-1-results--29-december-2026). Six test skies, from clear to storm, with cloud shadows that drift with the wind and stay out of roofed rooms. The owner approved the looks.

- 29 December 2026 · [Storyteller authority, protections and smooth transitions (4C)](docs/atmosphere/4c-storyteller-authority.md). Live weather now tracks authority per colony (`Controlled`, `Held`, `Yielding` with reason code), yields cleanly to external weather mods, tutorials, forced weather, Anomaly brightness transitions and dry-hour large fires (leaving live rain fighting fires), honours drought and world-level rain bans, aligns rain/snow with live outdoor temperature during Cold Snaps and Heat Waves, softens `SnowHard` in a colony's first 8 days, removes the upward rate jump when short wet spells end, and halves wet-to-dry fade-out to 0.80 h. Verified in Release builds, `Climate.Tests` (`13,820 passed`), `Parity -- local` (`52/52`), and one windowed Pickle launch (`pickle-ryjkgjrm`, `1/1 passed`, `0` errors, `+0.95 µs`/colony). A review then fixed two bugs: rain the game sends to a large fire is no longer stopped, and snow near freezing no longer turns to clear sky or rain. One more windowed run passed (`pickle-ywfkusdp`). 4C is closed.

- 29 December 2026 · [Local winds, offline and in C# (4B-1 and 4B-2)](docs/atmosphere/4b-local-winds.md). Mountains slow and turn the wind by its direction, passes are windier, and slopes and coasts get day and night breezes. Breezes and direction are supported by Earth data. The strength of shelter is a design choice, and one speed mark was missed and accepted. The C# matches Python at 52 places and changes nothing else. In the game (4B-3), colony wind follows it while the new weather box is ticked. All wind checks pass in the game. One memory reading was over its limit and accepted. 4B is closed.

- 28 December 2026 · [New weather in the game (4A-5)](docs/atmosphere/4a-runtime.md#4a-5-results--28-december-2026). A checkbox, off by default, gives every colony live rain, snow, wind, temperature and clouds from moving weather systems and typhoons. It adds 1 to 2 s of loading. One windowed scenario checked two colonies, a typhoon, the rain ban, New Year, reload and switching off. A second run found no measurable slowdown. The owner accepted about 100 MiB of memory. A [closing run](docs/atmosphere/4a-runtime.md#closing-run-results--28-december-2026) after review checked quitting to the main menu, loading late in the year, and keeping the whole world on 1.1 when a colony's climate is incomplete.

- 28 December 2026 · [Typhoon rain and floods on Earth cities (3D-2, part 2)](docs/atmosphere/3d2-impacts.md#results-2). Storm rain fits inside each city's yearly total over 480 city-years, but rarely beats ordinary rain extremes. One mark missed without any storm (Yakutsk). Too many Arabian Sea storms give Karachi 44% of its rain and Mumbai about six times the expected floods of 1.1. The owner skipped the Yakutsk miss. [Gate C](docs/atmosphere/gate-c.md) accepted with conditions. [Storm rain trial C1](docs/atmosphere/c1-storm-rain.md) passed its marks and found storm winds two to three times too wide. [Trial C2a](docs/atmosphere/c2-storm-width.md) narrowed them to recorded widths, with two marks missed and accepted. [Trial C2b](docs/atmosphere/c2b-starting-strength.md) varied starting strengths and passed. [Trial C3](docs/atmosphere/c3-rain-split.md) lowered ordinary rain to make room for typhoons and passed. Offline only. [4A-1](docs/atmosphere/4a-runtime.md) added the new winds to the mod's code, matching the offline model. Not connected to the game yet. 4A-2 added everyday weather: highs, lows, fronts, rain, temperature and sky, also matching and not connected yet. 4A-3 added typhoons with their widths, rain and share of the year, matching all 1,354 storms over 20 Earth years. Not connected yet. 4A-4 stopped snow above 1 °C, varied when daytime showers start and let cloud build before them. One timing mark missed.

- 28 December 2026 · [Typhoon passage and cost (3D-2, parts 1 and 3)](docs/atmosphere/3d2-impacts.md#results). Direct hits last 63 h in the middle case, against a fixed 18 h in 1.1, and eyes are rare. A C# port matched all 1,346 storms and 18,103 forecasts. Twenty years take 749 ms, against 114 ms for 1.1 and a provisional 50 ms target. Rain and floods not yet run. Offline only.

- 28 December 2026 · [Five-day causal typhoon forecasts (3D-1)](docs/atmosphere/3d1-forecasts.md#results--28-december-2026). Evaluated four strictly causal forecast methods over 20 game years (`1,346` storms, `18,103` issues/method) on the frozen 3C-6 `taper` model with exact frozen parity and derived checkpoint reload determinism. Owner accepted **`extrapolate_systems`**, which beat constant velocity and persistence at every lead (`+12%` at `12 h` to `+47%` at `120 h`, colony `r_outer` CSI `0.664`, `0` pre-birth alerts, calibrated `R67`/`R90` cones). Offline only.

- 28 December 2026 · [8–25° tropical births and tapered wobble](docs/atmosphere/3c6-taper.md). The owner froze the offline model at 39 of 41 marks. All nine equator crossings disappeared while typical game turns stayed within a degree of observations. The owner accepted excess game births at 8–10° and the absence of game wind samples inside 5°.

- 28 December 2026 · [Wider typhoon births and storm-specific drift](docs/atmosphere/3c5-trial.md). Both controls matched on Earth. Extending births to 26° or 30° restored some far-poleward tracks. Persistent drift improved turns but reintroduced equator crossings. Compared overlap with future extratropical births from 25°. Offline only, no settings adopted.

- 28 December 2026 · [Final Earth typhoon check](docs/atmosphere/3c4-earth-check.md#results--28-december-2026). Years 40–59 passed 32 of 36 marks. Both calendars reproduced exactly with zero crossings or spacing violations. Game births clustered near 8°, no game storm reached 60°, and neither calendar sampled winds inside 5°. The later 3C-6 trial determined the freeze. Offline only.

- 28 December 2026 · [Corrected 4c Earth comparison](docs/atmosphere/3e-earth.md#corrected-4c-comparison--28-december-2026). Fixed day rounding and extended passing weather through year 59 and storm decay. The calendar boundary test passed. Years 6–25 passed the same 23 of 26 marks with zero crossings and spacing violations. Original evidence preserved. Offline only.

- 28 December 2026 · [Typhoon strength calibrated on Earth](docs/atmosphere/3e-earth.md#step-1-results--28-december-2026). New strength rules match real typhoons on years held back from the fit. Accepted by the owner. A second round lets storms continue past 45° and corrects tropical sea temperature and high-level wind for typhoons. A third round corrects low-level wind near the equator, poleward motion and storm lifetime. Lifetimes now match, and equator crossings fell from 83 to 17. A fourth round removed the remaining crossings, limited extreme winds and restored storms past 60°. Births too close to a living storm are now cancelled, with a higher rate to cover them, and start in more realistic places and seasons. Offline only.

- 28 December 2026 · [3C-2 storm growth, decay and recovery](docs/atmosphere/3c2-lifecycle.md#results--28-december-2026). Tested gradual sea cooling, shear with dry air, inland decay and post-tropical rules, and corrected the Earth clock. Storms live longer, but the round missed its lifetime mark on two worlds and temperate landfall on three. Awaiting owner decision. Offline only.

- 28 December 2026 · [Review of 3C-1 and 3C-1b](docs/atmosphere/3c1-formation.md#claude-code-review--28-december-2026). A from-scratch rebuild matched the accepted births on all three worlds. Corrected the 3C-2 handoff to include prior-year storms, and clarified the repeat, concentration, rate-cap, crossing and replay claims. No model or game changes.

- 28 December 2026 · [3C-1b full open-water birth spots and softened contrast](docs/atmosphere/3c1-formation.md#3c-1b-results--28-december-2026). Two-level selection over **all** warm, deep, open-water tiles (`24,537 / 62,974 / 54,225` tiles — `32–36×` more than 3C-1's 20-tile cap) with softened `f_pres / f_moist / f_dyn` contrast (`4/4` unit tests). `dynamic_rate_both` dropped repeat share to `2.6% / 0.0% / 1.5%` (`113/116`, `133/133`, `133/135` distinct coords), sparse regions to `2 / 0 / 5`, exact `0.0` rebuild diffs, `0` spacing violations in years `-1..2`, and `0` crossings/safeguards. Owner accepted `dynamic_rate_both` and handed its birth cohort to `3C-2 (Codex)`. Offline only.

- 28 December 2026 · [3C-1 dynamic birthplaces and formation frequency](docs/atmosphere/3c1-formation.md#results--28-december-2026). Separated opportunity chance from weighted open-water tile selection with zero wake double-counting (`6/6` unit tests). Distinct birth coordinates roughly doubled (`46→99`, `64→127`, `58→129`; repeat share `47–58% → 7–14%`), `34` cold-center births recovered, exact `3B-2`/cold/bounded-year-0 rebuilds (`0.0` diff), `0` spacing violations in years `-1..2`, and `0` crossings/safeguards across all 18 runs. Owner accepted `dynamic_rate_both` (keeping `PLANET_TARGET_RAW = 63` until after `3C-2`) and opened `3C-2` with Codex. Offline only.

- 28 December 2026 · [3C twenty-year comparison](docs/atmosphere/3c-results.md). Both variants passed pooled movement checks on three generated worlds. Each crossed the equator on eight live Earth tracks and missed temperate coasts frequently. Neither qualified for 3D. Verified reference rebuilds, matched starts and the corrected 3B-2 overlap. Offline only.

- 28 December 2026 · [Corrected 3B replay](docs/atmosphere/3b-review.md). Restored the 3A-2 baseline and jump check, independently verified both parity claims and excluded blocked and post-meeting wakes. Coupled suppression fell from 24 to 17 rolls. Both offline runners passed the affected checks with the four accepted seed flags unchanged.

- 28 December 2026 · [3B-2 storm trail trial](docs/atmosphere/3b-trail.md#results--28-december-2026). Compared `none`, `sea_only`, `moisture_only`, and `both` with bounded `24-day` look-back (`4.7×` faster than unbounded, `0.0` year-boundary diff). Across `349` matched settled storms, `both` prevented `3` births, weakened `106` wake crossers by `−0.82 m/s` mean (max `−8.09 m/s`), preserved close pairs (`1.70–3.15 d`), and passed `3/3` coupled-steering checks (`0` crossings, `0` safeguards). **3B complete.** No game changes.

- 28 December 2026 · [3B-1 offline storm structure, ablations, and coupled steering](docs/atmosphere/3b-structure.md#results--28-december-2026). Unified `2C` water source (`483` warm births/seed), independent intensity and outer circulation size (`corr = 0.391` vs `0.999` control), tapered Holland + gradient-wind `ΔP` profile, pure exposure sampler, and 21-seed coupled replay. Zero crossings and zero invalid/land-gain steps across all 21 seeds; settled world seed passed `4/4` marks; `17/21` fixed seeds passed all marks (4 minor `11-dev` flags recorded). Awaiting owner approval before **3B-2 (storm trail)**. No game changes.

- 28 December 2026 · [Tropical temperature trial](docs/atmosphere/3a-tropics-trial.md#result--28-december-2026) for offline typhoon steering. Neither strength passed. The mild one left too many storms moving east, the strong one sent them west but over the equator on every seed and worsened Earth motion. The current band stays. Owner chose a smooth, always-on world value checker over further tuning, accepted the 3A-2 calendar maps and eastward storms, and opened 3B. Antigravity review confirmed the negative result and traced `T2+UV` crossings to removed poleward thermal `v`. No game changes.

- 28 December 2026 · [3A-2 offline calendar and maps](docs/atmosphere/3a-calendar.md). Compared 20 natural births per world, seasonal and 2C water, spacing and meetings. UV + 2C kept 378 storms, with 22 meeting deaths and no equator crossings. All three worlds passed pooled turns and reverse replay. Owner map review pending. No game changes.

- 28 December 2026 · [Offline trade wind comparison](docs/atmosphere/3a-trades.md#path-a-result--28-december-2026). Both corrections eliminated 12 equator crossings across 21 seeds and kept day-five separation above 4°. All three versions missed the 6° turn-spread requirement in one world on seed 17. The owner retained UV for offline steering and accepted its 5.946° turn spread only on 11-dev seed 17.

- 27 December 2026 · [Offline wobble comparison](docs/atmosphere/3a-limited.md) found 5.18° day-five separation with 1× wobble alone. Stronger settings crossed the equator. Limited moving systems removed runaway speeds and added little variation. The owner retained 1× wobble alone on 28 December.

- 27 December 2026 · [Regional typhoon wobble](docs/atmosphere/3a-wobble.md) reached 5.71° median day-five separation across three years. All three worlds passed pooled variety without crossings. Fast tracks and historical motion errors increased. Offline candidate only.

- 27 December 2026 · [Typhoon variety trial](docs/atmosphere/3a-variety.md) compared moving systems and wobble on the retained band. Together they cleared both natural date groups but missed fixed-date separation. No equator crossings. Offline only, awaiting owner review.

- 27 December 2026 · [Typhoon-only band](docs/atmosphere/3a-band.md) now blends east–west and north–south steering separately in offline trials. Zero equator crossings, pooled variety passed in all three worlds. NW Pacific typhoon motion improved but combined error rose versus the previous latitude trial. Same-source coverage remains limited. Gameplay unchanged.

- 27 December 2026 · [Latitude-dependent typhoon steering](docs/atmosphere/3a-latitude.md) eliminated crossings at both speeds. Mean motion improved across six basins, but NW Pacific typhoons moved too little westward and 11-dev failed turn variety. Offline trial only. Gameplay unchanged.

- 27 December 2026 · [3A-2 steering revision](docs/atmosphere/3a-steering-revision.md) removed 79 shared observations from the outer sample and traced storms past their normal end to audit crossings. Two storms crossed while active in all 36 configurations. Baseline and reverse replay matched. Offline only. Paused for owner review.

- 27 December 2026 · Corrected [T3 snow evidence](docs/atmosphere/t3-readability.md) and moved cleanup to a scenario hook. The one-hour spell was perceived as snow for 5,060 ticks (2.024 game hours). Release build clean, windowed T3 passed 1/1 (`pickle-crjvt1g5`). Gate T remains passed. No gameplay changes.

- 27 December 2026 · Completed T2 review fixes (`b9530a7`, `pickle-04rdnt7l`) and [T3 readability review](docs/atmosphere/t3-readability.md) (`pickle-yj22if_5`, 1/1 passed, 19 screenshots inspected). Owner passed **Gate T** and assigned the T3 changeover, freezing-threshold snow, sky-widget cue, cloud-shadow priority, and hourly-caching items to Phases 4–5. Phase 3 (3A · Codex) is next.
- 27 December 2026 · Added a developer-only weather trial for one colony. It replays the Phase 2 weather with matching temperature, wind and sky, plus a small movable panel that describes what can be seen. Off by default, never saved, and 1.1 weather is unchanged when it is off. Release build clean. The windowed trial scenario and the T1 input scenario passed. [Evidence](IMPLEMENTATION_PLAN.md#t2-evidence).
- 27 December 2026 · Added a developer-only input reader for the Beijing twin. The trial starts off and reads one site without changing gameplay. Release build clean. One windowed Pickle scenario matched the climate exports and RimWorld seasons on six dates. [Evidence](IMPLEMENTATION_PLAN.md#t1-evidence).

## Unreleased · Offline research

- 27 December 2026 · Reviewed the [3A-2 typhoon band](docs/atmosphere/3a-pacific-review.md#claude-review). Results reproduced. Storms from one birthplace on similar dates nearly repeat their tracks, so a variety trial is proposed. Added a storm trail that cools the sea and dries the air to the 3B plan. Offline only.

- 27 December 2026 · Reviewed [3A-2 typhoon steering and track checks](docs/atmosphere/3a-tracks.md#antigravity-review-result), fixed the `self.tile` degree-conversion bug (`0.4957625` → `0.284051°`, updating crossings to `19` physical / `18` matched and 14-day survival to `214` / `153` of `425`), and added `25–35°` and ERA5 `bend` diagnostics (`bend_diagnostics.csv`, where `ERA5 1/4` leads `3/8`, `5/12`, and `600 hPa`). Recommends keeping steering first in 3A-2 and environmental intensity in 3B, awaiting owner decision. Offline only; gameplay unchanged.

- 27 December 2026 · Reviewed 3A-1 and [agreed with conditions](docs/atmosphere/3a-steering.md#claude-review). Results reproduced exactly. Fixed 1/4 and 3/8 tie overall but suit different basins. Offline only.

- 27 December 2026 · Added the [3A-1 offline typhoon reference, motion scores and maps](docs/atmosphere/3a-steering.md). Fixed 3/8 led on both year splits. .NET 10 Release built cleanly, reverse rebuild and longitude checks passed. No runtime changes. Owner review precedes track experiments.

- 27 December 2026 · Restored the original `fronts` cloud replay and pre-CLEAN array fallback. Verified layer selection on synthetic inputs without rescoring Gate B.

- 27 December 2026 · Completed Gate B revision [`fronts_v2`](docs/atmosphere/front-variety-proposal.md#gate-b-revision-fronts_v2-results--27-december-2026--dec9a8b): longer cold fronts with poleward occlusion, variable front strength (with unattenuated upper/mid cirrus), grazing-low `cf < wf` air-jump fix, ±18% seeded year-to-year rainfall variation, London benchmark, and Beijing-twin (`11-dev-earth30`, `tile 314338`) previews. Every registered mark passed (`81/81` ledger, `27/27` concentration, `27/27` cloud sites, `5/5` cloud marks, `52/52` paired arrivals, `0` cold-front reversals, `21/21` unit tests). Offline only.

- 27 December 2026 · Completed [Stage 2D blind review and Gate B recommendation](docs/atmosphere/2d-review.md) on `.local/atmosphere/2c/clean/`. All 24 shadows-off views were read blind and reconciled against the 9 diagnostic strips, 11 paired arrivals, 3-year averages, and storyteller veto. Recommends accepting Phase 2 and proceeding to T1/T2 with `Colony 3` (`11-dev-earth30` interior; alternative `Colony 6`), awaiting owner Gate B decision. Offline only.

- 27 December 2026 · Reviewed 2C and applied all fixes as [`CLEAN`](docs/atmosphere/2b-rain-temperature.md#2c-review-fixes-clean-results--27-december-2026--e338b13) (frontal shield attribution, `sea_snow` land mask, stratiform cloud separation, `lift_at` `active` guard, overcast `"sun still shining"` wording, and `held` sign on blocked strips). All marks passed (`81/81` ledger, `27/27` concentration, `27/27` cloud sites, 10/10 unit tests). Offline only.

- 27 December 2026 · [Wet and dry spells now follow the world seed](docs/atmosphere/2b-rain-temperature.md), so different worlds get different rainy days. All marks passed. Offline only.

- 27 December 2026 · The [fifth rain correction](docs/atmosphere/2b-rain-temperature.md) passed every mark. Dry spells now occur in every climate, deserts keep their rain, and cold mountain edges get regular summer rain. Added a check on hundreds of unscored colony tiles. Offline only.

- 27 December 2026 · Tried a [fourth rain correction](docs/atmosphere/2b-rain-temperature.md) that restored rain in eight of nine desert years. Cold mountain edges still get too much rain in single storms. The rule stays off. Offline only.

- 27 December 2026 · Tried a [third rain correction](docs/atmosphere/2b-rain-temperature.md) for drier winters and February snow. Rain days improved in Numazu and Beijing, but all nine desert years failed and rain became too concentrated. The rule stays off. Offline only.

- 27 December 2026 · Compared the offline weather with [Singapore, Numazu and Beijing](docs/atmosphere/2c-clouds-and-sequences.md#three-real-places--27-december-2026). Rain falls on too many days in all three. Moved the mockup weather card to the top. No weather rules changed. Offline only.

- 27 December 2026 · [Stage 2C](docs/atmosphere/2c-clouds-and-sequences.md) smoothed sea temperature through the year and derived clouds, sky signs and player wording from the offline weather. It adds ten-day pictures for nine colonies, example scenes and an interactive HUD mockup. All registered marks passed. Offline only.

- 27 December 2026 · [2B second correction](docs/atmosphere/2b-rain-temperature.md) removed a break in rain timing at the 180° line, made moisture follow sea temperature and let open sea restore moisture after mountains. All 81 site-years passed. Offline only.

- 27 December 2026 · [2B correction](docs/atmosphere/2b-rain-temperature.md) reduced persistent tropical rain and redistributed excessive hourly amounts. All 81 site-years passed, including annual totals, seasonal timing, hourly limits and temperature drift. Offline only.

- 27 December 2026 · [2B first pass](docs/atmosphere/2b-rain-temperature.md) added offline rainfall budgets and weather-dependent daily temperatures. All 81 annual amounts and seasonal temperature checks passed. Two desert years exceeded the hourly share limit. Paused before correction. No gameplay changes.

- 27 December 2026 · Verified the selected 2A blend across cold, world-switch and reordered input replays including warm and cold arrival times. No model changes.

- 27 December 2026 · [Stage 2A](docs/atmosphere/2a-systems-and-fronts.md) built the offline stateless moving highs, lows, and attached warm/cold fronts engine over frozen `SC+M2+I + FZ`, locked 9 primary + 18 control sites across `11-dev`, `11-dev-earth30`, and `11-dev-earth40`, and audited the 2B rainfall prerequisite (`SurfaceTile.rainfall` absent from the 12-column TSVs). After the owner-approved Pass 2 correction (equatorward front rays `+30°/+125°` with exact perpendicular normals, `P_BIRTH_BASE = 0.023`, dual WF/CF tracking, and layout fixes), **`blend_bounded`** passed every exit mark on all three worlds (`15–17 h` median passage, `86.5–107.0 h` median interval, `0.016–0.021` tropical/midlatitude ratio, `0.5–1.8%` stalls, `0.0–0.6%` caps, `0` skipped boundaries). Every world recorded 3–4 shared frontal Low passages sweeping coast → interior in order with `0.000 h` geometric error. Pass 1 preserved intact under `.local/atmosphere/2a/`. Verified `test_2a.py` (8/8), `--check`, and Pass 2 PNG inspection. Ready for Codex in 2B. No gameplay changes.

- 27 December 2026 · [Roadmap revised](IMPLEMENTATION_PLAN.md#atmosphere-roadmap) with standalone planned for the next release. New world data rules, a new Phase 2 order, a one-colony trial before typhoons and 1.1 storm tracks bent by wind. An [assumptions review](docs/atmosphere/assumptions-review.md) found that the wind model runs on basic planet data. No model or gameplay changes.

- 27 December 2026 · [1U-2](docs/atmosphere/1u2-steering.md#results--27-december-2026--codex) retained `FZ`. Both trials preserved the jet, lower winds, pressures and equatorial Atlantic on the applicable checks. Neither met the NW Pacific steering limit in either season. Verified output hashes and recorded maps for Earth and three development worlds. Steering carries to 3A. Claude Code reproduced the results and agreed. It also found that the Earth input lacks the west Pacific warm pool, to be checked before 2C. No gameplay changes.

- 27 December 2026 · [1U](docs/atmosphere/1u-upper-wind.md) corrected the 250 hPa wind. The jet moves out of the tropics on every generated world, and Earth agreement rises from 82.8% to 87%. Surface and 850 hPa winds are unchanged. NW Pacific storm steering still misses its mark. Codex reproduced the results. The owner froze `FZ` and accepted the confirmation limitation. No gameplay changes.

- 27 December 2026 · [1E](docs/atmosphere/1e-confirmation.md) tested the frozen wind model on the reserved worlds. Three of four pass. `parity-beta` misses the 850 hPa ocean belt mark (12.30° against 10°). Results repeat exactly, and tile order, world switching and year wrap pass. Preparing a world takes 211 ms in Python and a landing query 0.044 ms. The strongest upper winds sit too close to the equator on every generated world and need a fix. Mountain-edge winds improved. Awaiting the owner at Gate A. No model or gameplay changes.

- 27 December 2026 · Owner [froze SC+M2+I for 1E](IMPLEMENTATION_PLAN.md#freeze-1t6d) with seven accepted misses. Codex verified saved code and output hashes and reviewed regional results. Added [later wind reviews](IMPLEMENTATION_PLAN.md#circulation-reviews) and prepared the Claude Code handoff. Reserved worlds remain sealed until 1E. No model or gameplay changes.

- 26 December 2026 · [1T-6d](docs/atmosphere/1t6d-shelter-drag-heating.md#results--26-december-2026--antigravity) tested smooth basin-fetch shelter (`S`), tight coastal drag (`D`), and row-mean-preserving seasonal land heating (`H`). **`SC+M2+I`** reached **`24/31`** checks with **`14/14` inherited passes** (Arabian DJF cap `20.04° ≤ 20.34°`, Arabian JJA restored to `80.6%`, East Asia SON `80.9%`, DJF speeds `5.42 / 5.34 m/s`). Both `D` and `H` were rejected. All earlier hashes matched. The trial ended without an automatic freeze.

- 26 December 2026 · [1T-6c](docs/atmosphere/1t6c-arabian-sea.md) diagnosed the Arabian Sea through the year. Summer wind responds too weakly to pressure in both monsoon seas, which Bengal's steep pressure hides. April and October have the wrong pressure slopes, including almost no east–west slope. Pressure flattening causes the high winter speeds. All rebuilt values match 1T-6b. No model, freeze or gameplay change.

- 26 December 2026 · [1T-6b](docs/atmosphere/1t6b-followup.md) corrected annual temperatures and the equatorial cutoff, then checked all seven combinations. Corrected E3+M2 retained 14 inherited passes. C+M2 ranked first at 20/30. All candidates missed three Arabian Sea targets. No freeze or gameplay change.

- 26 December 2026 · [1T-6](docs/atmosphere/1t6-equator-monsoon.md#results--26-december-2026--antigravity) scored a coupled equatorial correction and extended monsoon season (`E3_strong+M2_contrast`). Equatorial sea rose from 41% to 62%, Equatorial Pacific from 21% to 69%, Bay of Bengal spring/autumn from 0/0% to 94/54%, India spring from 13% to 78%, and World from 73% to 76%, passing all 14 inherited checks (19/22 total). Three Arabian Sea checks missed (`MAM 32%`, `SON 0%`, `JJA 69%`). No freeze yet; 1E stays on hold pending owner decision. No gameplay changes.

- 26 December 2026 · [1T-6 diagnosis](docs/atmosphere/1t6-equator-monsoon.md) found that winds near the equator and in the spring and autumn monsoon seas have been mostly wrong since 1A. 1E is on hold for the fix. No model or gameplay changes.

- 26 December 2026 · [1T-5](docs/atmosphere/1t5-ice-sheets.md) added cold air draining off ice sheets. Surface wind within 45° of ERA5 rose from 42% to 87% in Antarctica and 12% to 63% in the Greenland region. All 14 inherited checks pass. The owner approved the [final freeze](IMPLEMENTATION_PLAN.md#final-1e-freeze) for 1E after Codex verified the saved evidence and recorded the regional mask and frozen summit limitations. No gameplay changes.

- 26 December 2026 · [Claude Code reviewed 1T-4](docs/atmosphere/1t4-mountain-wind.md#claude-review) and agrees with Codex: keep the tentative freeze, no further tuning. Added a reproducible check showing the gain is mainly on very high ground in the Himalaya and Rockies. Final owner confirmation is pending before 1E. No gameplay or model changes.

- 26 December 2026 · [Codex reviewed 1T-4](docs/atmosphere/1t4-mountain-wind.md#codex-review). The owner accepted the missed selection criteria and retained the tentative freeze. Corrected western results, slowing and blocking comparisons, and sample counts. The reporting script verified 11 saved hashes and reconstructed matched windward penalties of 2.80° east and 3.52° west. No gameplay or model changes.

- 26 December 2026 · Owner approved a **tentative freeze** on `P3_belts + U2_broad + O3_soft + p3d_1000_2500_e5` at `4d0fffc` ([decision](docs/atmosphere/1t4-mountain-wind.md#owner-decision--26-december-2026)), keeping `1T` deflection/shelter off, dropping upstream blocking, and deferring tile-scale local modifiers to Phase 4B. Gameplay unchanged.

- 26 December 2026 · [1T-4](docs/atmosphere/1t4-mountain-wind.md) separated high-ground pressure (hypsometric thermal wind improves summer) from drag (`r_low` causes summer regressions), tested land-only horizontal pressure-gradient interpolation `G(z)` and upstream blocking, and verified `p3d_1000_2500_e5` passes 14/14 inherited checks at exact current caps with `0.0` pure-ocean change and 11/16 strict range wins for the drag family (one within roundoff). Upstream blocking failed. Wind model and gameplay unchanged.

- 26 December 2026 · [1T-3](docs/atmosphere/1t3-mountain-edges.md) compared winds with 0.25° ERA5 on 9,374 playable mountain-edge tiles; using the lower wind on high ground cut median direction error from 36° to 31° with no candidate passing every check. Independent [Antigravity review](docs/atmosphere/1t3-mountain-edges.md#independent-review--26-december-2026--antigravity) corrected coastal mixing, speed-scale bias, `turning.csv` altitude confounding, 5-way calm-mask truncation, and separated high-ground pressure (improves summer) from low drag (causes summer regressions). Wind model and gameplay unchanged.

- 26 December 2026 · [1T-2](docs/atmosphere/1t2-rockies.md) reproduced the 53.03° Rockies surface error and traced seasonal losses to P3 pressure belts and U2 summer circulation. Compared 236 control rows, verified four diagnostic tables and added a local interactive viewer. Wind equations and gameplay are unchanged.

- 26 December 2026 · Corrected the 1O Arabian Sea control and Japan lower-wind errors. [1T](docs/atmosphere/1t-terrain.md) selected ridge deflection on O3, passing 14/14 revised checks. Pooled median direction improved by 1.08° while regional medians stayed flat or worsened. Verified the 1O control, Earth comparisons, three development worlds and manifest hashes. Awaiting owner review. Gameplay is unchanged.

- 26 December 2026 · The owner accepted [`O3_soft`](docs/atmosphere/1o-ocean-currents.md#owner-decision--26-december-2026) (`α_air = 0.25`) from 1O at `6044840` as the frozen atmospheric+ocean base for `1T`, updating the two DJF exception caps (`Arabian Sea` sfc `20.34°`, `N. Atlantic` sfc `18.06°`). Gameplay is unchanged.

- 26 December 2026 · [Stage 1O gyre-aware ocean currents](docs/atmosphere/1o-ocean-currents.md) scored three candidates on frozen `U2_broad`. All three passed every SST mark (`O2_gyre_upwell`/`O3_soft`: `2.014°C` 4-box MAE, `1.183°C` global MAE, Labrador sign fixed, seasonal Somali upwelling present) and 12/14 atmospheric checks, bumping only the two P3 DJF caps by `0.09–0.79°`. Verified hashes and `O0_off == U2_broad`. Awaiting owner decision. Gameplay is unchanged.

- 26 December 2026 · [Reviewed 1R-5b](docs/atmosphere/1r5b-monsoon.md#review--26-december-2026--antigravity) and recorded the owner's decision to switch the frozen atmospheric base for 1O from `U3_reach` to [`U2_broad`](docs/atmosphere/1r5b-monsoon.md#revised-owner-decision--26-december-2026) at `3e17470`. Gameplay is unchanged.

- 26 December 2026 · The owner accepted [U3_reach](docs/atmosphere/1r5b-monsoon.md#owner-decision--26-december-2026) from 1R-5b as the atmospheric base for 1O. A comparison with U2 found no blocker. Gameplay is unchanged.

- 26 December 2026 · [1R-5b monsoon correction](docs/atmosphere/1r5b-monsoon.md) scored three candidates once. U2_broad passed every registered check, keeping the summer monsoon reversal while removing T3's false jet and excessive speeds. Verified hashes and archived control rows. Awaiting owner acceptance. Gameplay is unchanged.

- 26 December 2026 · [Reviewed 1R-5](docs/atmosphere/1r5-monsoon.md#review--26-december-2026--claude-code) and planned [1R-5b](IMPLEMENTATION_PLAN.md#atmosphere-1r-5b). No freeze stands. The review traced the winter misses to 1P drag and found a false jet at the correction's cutoff and excessive summer wind speeds. Gameplay is unchanged.

- 26 December 2026 · [1R-5 monsoon comparison](docs/atmosphere/1r5-monsoon.md) restored summer flow across South Asia in all four candidates. T3 and T4 recovered four of six regional checks. Winter errors, open-ocean lower winds and the strict North Pacific limit prevented a freeze. Verified archived control values and all output hashes. P3 and gameplay remain unchanged.

- 26 December 2026 · The owner accepted [P3_belts](docs/atmosphere/1p-core-physics.md#owner-decision-and-review) for 1R-5 with North Atlantic winter and North Pacific summer surface exceptions and skipped the drag trial. Corrected the P0 pressure correlations, documented upper belt attenuation and verified 20 seasonal turning rows and 10 Arabian Sea diagnostic rows. Physics, gate results and gameplay are unchanged.

- 25 December 2026 · Scored [Stage 1P](docs/atmosphere/1p-core-physics.md#results-and-recommendation) (`1p-core-physics-v1`, Antigravity substituting for Codex) once on daily-free Earth land and three dev worlds. `P3_belts` passed 6 of 7 gates: global SLP correlation rose from `0.596–0.681` to `0.840–0.897`, polar zonal biases dropped by 70–78%, surface trades improved by `17–19°`, opposing 250 hPa upper trades fell from `9/16` to `0/16`, and all dev-world belt and seam checks passed. Only `midlat_non_regression` missed on two agreeing NH westerly surface cells (`+12.5°`, `+10.8°`). No candidate passed automatically. Gameplay is unchanged.

- 25 December 2026 · Completed the independent [1R-4 review](docs/atmosphere/1r4-regional.md#review--25-december-2026--antigravity) confirming no freeze, identifying the isotropic `S30(T)` meridional-curvature artifact behind `H1–H5` latitude-mean failures, and documenting six structural core-physics gaps against ERA5. The owner adopted daily-free Earth land input (`1b_seasonal`), revised the dev-world prevailing-belt gate to annual-mean and open-ocean winds, skipped the `12°` M5 belt-shift test, and planned [Stage 1P](IMPLEMENTATION_PLAN.md#atmosphere-1p) (core planetary physics) for Codex ahead of `1R-5`, `1O`, and blocked `1E`. Gameplay is unchanged.

- 25 December 2026 · [Stage 1R-4-2](docs/atmosphere/1r4-regional.md#results-and-recommendation) scored five regional pressure corrections against M5. None passed. M5 and every candidate failed the South Asian summer check once Earth's daily temperature swing was removed from the land input. No candidate was frozen. Gameplay is unchanged.

- 25 December 2026 · [1R-4 diagnosis](docs/atmosphere/1r4-diagnosis.md) traced the 1R-3 pressure loss to latitude means south of 60°S, and M5's summer monsoon to land temperatures well above ERA5's seasonal mean. It also found that 1B's Earth land seasons include the daily cycle while Planetsmith's do not. H0–H5 are specified for the next stage and not yet scored. Gameplay is unchanged.

- 25 December 2026 · [Stage 1R-3](docs/atmosphere/1r3-regional.md#results-and-recommendation) compared six atmospheric configurations on Earth and three development worlds. G3 and G5 met South Asian wind targets but exceeded the seasonal pressure correlation loss limit. All six passed development-world checks. No candidate was frozen. Gameplay is unchanged.

- 25 December 2026 · [Stage 1R-2](docs/atmosphere/1r2-regional.md) audited 1R and scored the summer-only consistent Earth prescription (`1r-earth-consistent-v1`) against frozen M5. It met 10 of 10 requirements with zero 1C or M5 regressions, improved 850 hPa force bearing error to `6.38°`, lowered 4-box SST MAE to `1.10°C` and showed that pressure, currents and upwelling together pass all four South Asian summer direction checks without a jet push. The reviewed comparison uses area-weighted mean cell speeds throughout. No candidate was frozen and 1E stays blocked. Gameplay is unchanged.

- 25 December 2026 · [Stage 1R](docs/atmosphere/1r-regional.md) scored one prescribed Earth circulation against frozen M5. It met 8 of 10 requirements. Summer monsoon winds and offshore temperatures improved, but three previously agreeing winds regressed and the Arabian Sea pressure force moved further from ERA5. No candidate was frozen and 1E stays blocked. Gameplay is unchanged.

- 25 December 2026 · [Continental heating diagnosis](docs/atmosphere/1d-heating-reach.md) separated offshore smoothing from the latitude-wide reference and local pressure belt response. Both summer dates matched frozen M5. The Arabian Sea error remains 48.85° against 45°. No runtime or model changes.

- 25 December 2026 · [Arabian Sea pressure diagnosis](docs/atmosphere/1d-arabian-gradient.md) reproduced frozen M5's 48.85° error and located the largest mismatch south of 15°N. The 45° threshold and model remain unchanged. 1E is blocked.

- 25 December 2026 · [Stage 1D](docs/atmosphere/1d-terrain-ocean.md) compared terrain and offshore warmth against frozen M5 on Earth and three procedural worlds. All 42 control arrays matched. Offshore temperature error improved overall, ridge direction worsened and all four configurations missed the 45° Arabian Sea wind limit. No confirmation candidate was frozen. Gameplay is unchanged.

- 25 December 2026 · The owner conditionally accepted [1M](docs/atmosphere/1m-m5-m8.md#provisional-freeze). Froze and verified 42 arrays for the provisional M5 baseline. The Arabian Sea summer 850 hPa error remains 48.8° against 45° and is due for reassessment at the end of 1D. Gameplay is unchanged.

- 25 December 2026 · [Stage 1M M5–M8](docs/atmosphere/1m-m5-m8.md) measured wind strength, local directional agreement and the Arabian Sea to northwest India pressure gradient. M5 cleared all previous regression failures and passed three development worlds. Its Arabian Sea 850 hPa error was 48.8° against 45°. The targeted test passed, both controls reproduced and 26 output hashes matched. No candidate passed all marks.

- 25 December 2026 · [Stage 1M](docs/atmosphere/1m-monsoon.md) corrected the coastal water temperature reference, separated ERA5 land and ocean controls and made the four M4 maps reproducible. The coastal test passed and all eight output hashes matched. M4 now passes South Asia on 1B inputs but misses three wind comparisons and two pressure limits. No candidate was frozen. 1D remains on hold. Gameplay is unchanged.

- 25 December 2026 · [Stage 1C](docs/atmosphere/1c-earth-comparison.md) compared the unchanged wind model with ERA5 observations-based winds on Real Earth. Trades and westerlies agree at 850 hPa. Summer monsoon winds over India and the Arabian Sea come out reversed because fixed pressure belts nearly cancel land heating. Review separated seafloor bathymetry roughness drag (about half of excess tropical ocean surface turning; monsoon unchanged) and aligned the 850 hPa high-ground map masks, clipping and calm thresholds. Three targeted tests and all reference checks passed. Gameplay is unchanged.

- 25 December 2026 · [Stage 1B](docs/atmosphere/1b-real-earth.md) added an offline Real Earth reader. Three synthetic checks passed. All 590,492 tiles aligned, with ten geographic checks and a temperature check across 408,457 ocean tiles. Review replaced the estimated ocean and lake seasons with Planetsmith's milder rule, restoring most of the summer land–sea contrast. The 1A model and runtime mod are unchanged.

- 25 December 2026 · [Stage 1A](docs/atmosphere/1a-planetsmith-baseline.md) established a three-height wind and pressure baseline for Planetsmith exports. Review fixed polar sampling, added a check for jumps across the date line and separated calm air from zero turning on the maps. Eight targeted tests passed and all 7,776 seam comparisons passed across three development worlds. Gameplay is unchanged.

## 1.1.0 — [published on Steam Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3855699905) on 21 December 2026

- 25 December 2026 · **Changed:** Updated the Steam Workshop preview image (`Mod/About/Preview.png`, 725,122 bytes, SHA-256 `66b9433e5e89b7b0b4d8508b701a2c8c83da1ed1c38e6c7bac681adeaed89254`) from revision `46dac04` with no code or gameplay changes (`modVersion` remains `1.1.0`). **Verified:** Clean `Release` build (0 warnings, 0 errors), 40 allowlisted files (1,433,675 bytes), 13 valid XML files, Steam Workshop API (`visibility: 0`, `time_updated: 1798131975`, manifest `6281723889918204610`, `file_size: 1590948`), and restored `RimWorld.app/Mods/PlanetsmithLocalWeather` to `Mod/`.

- [Verified the release](docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md#workshop-1-1-0). All 40 staged files matched the downloaded Workshop copy.

- The [world map](docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md#forecast-spacing) shows current storms, possible rain areas and expanding circles for future centre positions. Crowded circles are skipped. The ship forecasts up to five days ahead. Colonies get up to 12 hours of warning and see a forecast until they lose contact.
- [Typhoons](docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md#typhoon-lifetime) gather speed, slow through the turn and accelerate eastward. Storms can survive up to 14 days. Four archived full planets averaged [45.3 formations per year](docs/archive/IMPLEMENTATION_PLAN_1.1.0_typhoon_update.md#typhoon-rate) after tuning. **Existing saves may see different storm dates and paths.**
- Included the Weather tab XML patch missing from the previous Workshop package.
- The [forecast API](docs/API.md) now uses ForecastHours as a ceiling, defaulting to 120 hours. The colony's contact window still limits the forecast.
- Release builds, XML checks, geographic reach and windowed map captures passed. Captures preceded the final spacing adjustment, which passed a build check. Tracking endpoints matched after reload before the scenario stopped on an unrelated forest rainfall check.

## 1.0.0 — 21 December 2026

- 21 December 2026 · **Added / Changed:** Finalized English, Simplified Chinese, and Japanese Steam Workshop BBCode descriptions (`docs/workshop/description.{en,zh-Hans,ja}.txt`) with 14 SHA-1-verified Steam Artwork GIF embeds (tightening Japanese to 7,169 UTF-8 bytes to fit Steam's 8,000-byte limit) and published [Local Weather 1.0.0](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#public-release-1-0-0) publicly on Steam Workshop ([3855699905](https://steamcommunity.com/sharedfiles/filedetails/?id=3855699905)). **Verified:** Clean `Release` build (0 warnings, 0 errors), XML parse check, allowlist stage manifest, Steam upload `OK` (manifest `5783885575328397954`, `time_updated: 1797800896`, `visibility: 0`), `PublishedFileId.txt` (`3855699905`), and restored `RimWorld.app/Mods/PlanetsmithLocalWeather` symlink to `Mod/`.

- 20 December 2026 · Added the [first animated preview image](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#preview-v1): the title in three languages beside in-game storms. File checks passed. Uploaded with the fifth hidden update, and it animates on Steam. Not yet seen in RimWorld's mod list.

- 20 December 2026 · [Fifth hidden Workshop update](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#hidden-5-staged), the first named Local Weather. The package now includes the licence and a notice with the source link. Release build passed. Uploaded by the owner. The text on the Steam page still needs updating.

- 20 December 2026 · [Investigated both failed runs](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#deferred-failure-investigation). The coastal test now waits for map preparation before advancing time. It passed with Weather Reimagined and all four tornado sounds initialized. The two-colony passage still fails when RimWorld checks a cached Anomaly pawn after map removal. No gameplay changes.

- 20 December 2026 · [Windowed checks after the open-sea change](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#deferred-live-4d8d81e). Fixed the coast test to check both dry endings and a shrinking eye over trailing rain. Gameplay is unchanged. Ten of eleven named all-DLC scenarios and the separate Earth-like map passed, including forecast reload. Reviewed the starting forecast and in-play Weather tab in English, Simplified Chinese and Japanese at 100%, 125% and 150%. Verified an overhead landing, controlled first-week hazards, alert cycling and filter choices. The two-colony passage and Weather Reimagined runs failed on game errors. Performance and platform checks remain open.

- 20 December 2026 · [Fixes after Antigravity's review of the landing typhoons](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#fixes-landing-typhoons): in the first 8 days, a typhoon that misses the landing site now brings its weather to every other place under its stripes, including a second colony. The Weather tab no longer announces a typhoon that has already cleared. Release builds, climate checks and the landing scenario passed.

- 20 December 2026 · Typhoons now form only over [wide, deep sea](docs/TYPHOON_OUTLOOK.md#open-sea), with 300 km of open water on every side, instead of in straits, bays and narrow seas. Full planets get about 10–15% more, while coasts on narrow seas get fewer. The Weather tab stays silent when no typhoon is coming, and player text no longer mentions the first 8 days. Release builds, climate checks and two windowed in-game scenarios passed.

- 20 December 2026 · [Typhoons on the starting screen](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#landing-typhoons): before landing, the world map shows every typhoon's whole path, fading as it weakens, and the Weather tab says when one will reach the selected site. A typhoon seen before landing can now hit a new colony. No later one can reach it in its first 8 days. Text and descriptions updated in all three languages. Release builds and a windowed in-game scenario passed. The Weather tab was seen in English only.

- 20 December 2026 · Rewrote the mod description in plainer words, built around how the weather works, with matching Chinese and Japanese. Removed the notes on updating from earlier test builds. XML check passed.

- 20 December 2026 · Hovering over an early typhoon sign now describes it in a full sentence. The alert itself keeps its short name. Release build and XML check passed. Not yet seen in game.

- 20 December 2026 · Wet and dry season notices now compare the seasons in plain words, such as "about twice as often", instead of percentages. The follow-up text is shorter. Release builds and XML check passed. Not yet seen in game.

- 20 December 2026 · The Weather tab now describes the rain range as "most years" instead of "the middle 80% of simulated years", in all three languages. The temperature range note is shorter too. The numbers are unchanged. XML check passed.

- 20 December 2026 · Added [Simplified Chinese and Japanese](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-13--translation-and-100-release-completed) for all player-facing text, with Steam descriptions in both languages. The mod is called 一方天气 in Chinese and 土地の天気 in Japanese. XML, key and placeholder checks passed. Not yet seen in game.

- 20 December 2026 · The mod is now called [Local Weather](IMPLEMENTATION_PLAN.md#mod-name), described as an addon mod for Planetsmith. Log messages start with `[Local Weather]`. The package ID is now `iamkifojp.localweather`, and the repository is `local-weather`. Settings and the API are unchanged. Turn the mod on again after updating from a hidden test build.

- 20 December 2026 · [Site filter fixes after Antigravity's review](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#fixes-filters): Landing Tile Filter now offers only weather found on the current planet, and clears old results fully when weather settings change. The in-game check with both mods passed again.

- 20 December 2026 · [Site filters](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#filters-built): Rim Embark and Landing Tile Filter can now search by 20 local weather traits, such as typhoons, blizzards, monsoon rain or coastal fog. Typhoon risk is quicker to work out, with the same result. Release builds and climate checks passed. A windowed in-game check with both mods passed, including matches against the Weather tab, presets and settings changes. No noticeable extra scan time.

- 20 December 2026 · The owner approved [Gates G and H](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-h-storms), completing Task 11. In-game checks remain deferred until after Task 13.

- 20 December 2026 · The Weather tab now shows typhoon risk wherever typhoons actually reach, including temperate, west-facing and inland sites, and says when it is rare. The season reads “Mostly summer and autumn”. [11j records corrected](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#fixes-11j). Release build and XML check passed. Not yet seen in game.

- 20 December 2026 · [11j review](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11j): offline results reproduced. Corrections requested for typhoon guidance before landing, storm forecasts when another mod owns the weather, and audit records. Gate G still needs owner approval. No code changed.

- 20 December 2026 · [11j offline audit for Gate H](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#audit-11j): verified `8abd203` freeze (only 5 read-only query lines in `TyphoonSchedule.cs` from `a561d96`), 25 final passing Pickle summaries (`11h`, wildlife, `11i-1`, `11i-2`), XML keys, all 5 Release builds (`0` warnings, `0` errors), `13,820` climate checks, `53` Python `ReleaseChecks` tests, and `weather_sanity.py` baseline. Fixed inland passing-front outlook wording (`LocalWeather_UpcomingLandFront` in `StormPreview.cs`), removed dead `LocalWeather_WindTurbines` key, aligned `About.xml`, updated `docs/API.md`, `docs/COMPATIBILITY.md`, `docs/TEST_RESULTS.md`, and fixed a broken `Program.cs` link in the plan. Zero game launches; all remaining live checks remain deferred until after Task 13. Ready for Claude review and owner Gate H.

- 20 December 2026 · [11i-2 review fixes](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11i2): volcanic winter lows now extend the lower climograph whisker like cold snaps (with shared axis scaling and updated legend explanation). Fixed inland frontal rain wording, typhoon season copy, negative-zero daytime ranges, multi-colony typhoon sign labels, wet/dry card consistency with the 5-point rule, sky-sign suppression during Eclipse/darkness conditions, exact lock-reason deduplication, header subtitle clearance, and `TileTyphoons.Centres` owner guard. Pruned dead English keys. Release build (0 warnings, 0 errors), English XML, and 13,820 pure climate checks passed. In-game confirmation deferred until after Task 13.

- 20 December 2026 · Centered each Weather tab icon and its labels together, including when a nearby caption wraps. Release build passed.

- 20 December 2026 · The Weather tab now puts the chart above two rows of local weather icons. Typical daytime temperatures replace the detailed tables. Whiskers and markers line up with the bars. Solid blue and light grey show usual rain and snow, with translucent extensions for extra precipitation from storms. Release build and English XML passed. The owner reviewed single and pinned starting sites.

- 19 December 2026 · Pinned forecasts now line up. Chart tooltips include day and night temperatures in the selected units. The outlook shows interruptions on loaded maps and drops seasonal typhoon guidance when disabled. Release build and one windowed review passed across Celsius, Fahrenheit and Kelvin.

- 19 December 2026 · Rain estimates now include typhoons. The HUD respects information access, storm stripes yield to competing weather mods and the eye closes as trailing rain ends. Restarting a heavy band preserves flooding without repeating its colony warning. Release build and both windowed site 7 checks passed in one scenario.

- 19 December 2026 · Softened the red sunset tint by about 18% while keeping the same fade. Release build passed. The owner approved the softer in-game capture.

- 19 December 2026 · [Red sunsets ahead of typhoons](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#11i-2--red-sunset--19-december-2026--codex) now fade in and out with the sunset sign. Turning off Storm colors keeps the alert. Release build and paired windowed comparison passed. Sky glow and solar output matched exactly throughout the hour.

- 19 December 2026 · [Typhoon alerts](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#11i-2--typhoon-alerts--19-december-2026--codex) show early signs up to 36 hours ahead. A critical countdown names each threatened colony and the expected strength up to 12 hours before arrival. Release builds, English XML and the focused windowed scenario passed.

- 19 December 2026 · [Weather tab storm outlook](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#11i-2--storm-section-and-local-outlook--19-december-2026--codex) adds seasonal guidance, the next regional episode through tomorrow, and current or approaching typhoons. Each pinned site uses its own local time. Release build and English XML syntax passed. In-game review is pending.

- 19 December 2026 · [Stacked precipitation bars](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#11i-2--stacked-rain-and-snow-bars--19-december-2026--codex) show rain in blue and snow in grey. Pale caps show added storm time. Hover over a quadrum for both shares and their total. Pinned charts share a scale. Release build and English XML syntax passed. Visual review remains open.

- 19 December 2026 · [Rain and snow calibration](docs/RAIN_SNOW_CALIBRATION.md) compared three sites over 15 years with regional storms off and on. The windowed weather replay completed. The initial winter snow discrepancy disappeared with [150 fresh seeds per site](docs/RAIN_SNOW_CALIBRATION.md#fresh-winter-replay). Both forecasts were within 0.70 percentage points including ordinary blizzards. Snow tuning remains unchanged.

- 19 December 2026 · [11i-2 started](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#temperature-whiskers). The Weather tab shows ordinary temperature ranges and possible heat wave highs and cold snap lows for each quadrum. Pinned sites share a scale. Volcanic winter lows appear in the tooltip. Release build and English XML syntax passed. In-game review is pending.

- 19 December 2026 · [Storms now run in ordinary play (11i-1)](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#integration-11i1). Regional storms, typhoons, tornadoes, storm floods and local temperature extremes are on by default, for updated settings too, each with its own switch. API only turns them all off. One letter warns of a storm's first tornado, and a new colony's own tile shows no typhoon stripes for 8 days. The v1 API adds the storm climate query and forecast hooks. The climate checks, Release builds and eight targeted windowed runs passed. [Codex review](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11i1) confirmed all eight saved results and flagged missed tornado warnings during overlapping storms and quarterly rain visible through locked forecasts. [Both are fixed](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#fixes-11i1), and the temperature checks for quests, reloads, pocket and orbital maps and a change of planet passed. [Follow-up review](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#recheck-11i1) closed both findings. Three-colony performance remains inconclusive.

- 19 December 2026 · [Wildlife temperature screening](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#wildlife-temperature) checks outdoor safety when a surface map generates or random wildlife arrives. Enabled by default with its own checkbox. API-only bypasses it. Release build and focused Core wildlife scenario passed.

- 19 December 2026 · The owner [approved Gate F](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-f-storms) and authorized 11i-1. The frozen tuning and Balanced defaults stand. Storm trials remain dormant pending integration.

- 19 December 2026 · [Addressed the five 11h review findings](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#fixes-11h). Corrected cold offset signs and flood labels, tightened evidence validation and corrected census and stage counters for future runs. The Release build passed and analysis of the original captures recorded zero misses. [The report](docs/HOLDOUT_CONFIRMATION.md) documents the original sampling limits. Gate F awaits owner approval.

- 19 December 2026 · [Codex reviewed Task 11h](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11h) at `1d71528`. The saved rain and snow results meet the ±5 pp limits. Antigravity has five evidence corrections open before owner Gate F. Tuning remains frozen.

- 19 December 2026 · Completed [Task 11h held-out confirmation](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#confirm-11h) on `local-weather-11-confirm` at frozen commit `8abd203` (`git diff 8abd203 -- src/` empty; all 11 trial switches off by default; zero retuning). All 5 final windowed runs passed (`pickle-kua0x4d5`, `pickle-1mdxt27d`, `pickle-5cubl8tp`, `pickle-om7gf3cn`, `pickle-bwur73r4`; init count `1` present / `0` absent). Zero misses across reload parity, Absent vs API-only exact parity (`0/0` ticks & starts), Gate A ±5 pp annual rain & cold-site snow, and Round 3 temperature incidents (`94.6–95.7%` heat / `99.0–99.8%` cold at 36 h, `100.0%` at 84 h). Honest zeros (`7` 0 typhoons, `8` 0 settled at moisture `1.09`, `4b` 0 supercells at potential `0.000`) and `4a` DLC biome difference (`Scarlands` vs `TemperateForest`) recorded in [docs/HOLDOUT_CONFIRMATION.md](docs/HOLDOUT_CONFIRMATION.md). Verified offline with `analyze_holdout_confirm.py`, `53` Python tests, and `13,820` climate checks. Handed to Codex for review; Gate F is the owner's decision.

- 19 December 2026 · Settled the pure Gate A temperature whisker calculation (`src/Climate/TemperatureRange.cs`, commit `8abd203`) and [froze all Task 11 tuning](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#freeze-11h) before opening the held-out world `local-weather-11-confirm`. Verified 36/36 site-quadrum parity against [docs/STORM_REGION_TABLES.md](docs/STORM_REGION_TABLES.md) (exact Core vs all-DLC match; suppressed inward cold extensions `4a Q1`, `4b Q1`, `4b Q3`), `13,820` climate checks, `53` Python tests, and clean Release build (`0` warnings/errors). All 11 trial switches remain off by default; no UI changes yet (display belongs to 11i-2). Ordinary play is unchanged.

- 19 December 2026 · Typhoon tornado numbers in the dormant trial now [scale with map area](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#typhoon-count-11g3). Added the owner's [standard colony](docs/DEVELOPMENT.md#standard-colony) for tests and closed 11g-3. The 13,820 climate checks and Release build passed. Ordinary play is unchanged.

- 19 December 2026 · In the dormant trial every typhoon core now brings [1 to 10 tornadoes by strength](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#typhoon-count-11g3), not aimed. The 13,820 climate checks and the windowed tornado scenario passed. Ordinary play is unchanged.

- 19 December 2026 · Claude [accepted the 11g-3 fixes](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#close-11g3) and corrected the thunder fire wording. The owner's tornado decisions come next. No gameplay change.

- 19 December 2026 · Completed fixes 1–7 from Claude's [11g-3 review](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11g3) (tests and docs only; no `src/` changes, trials still off by default): fixed the `DrawWorldLayers` map-switch error, added live supercell squall-hour auto-spawn and `SmallHills` steering coverage, eliminated false roof-collapse hits with paired no-tornado controls and full 5 h typhoon cores, fixed Group 4/5 dynamic pinning and solar sign with matched 2×2 controls, ran paired-seed Group 6 ordinary vs. added thunder fire comparisons, and updated [docs/COMBINED_HAZARDS.md](docs/COMBINED_HAZARDS.md). Verified with Release build (`0` warnings/errors), `@typhoon-tornado` (`pickle-yjvq39g7`, `1/1 passed`), and `combined-hazards.feature` (`pickle-zvu0rnj_`, `3/3 passed`). Handed back to Claude for review.

- 19 December 2026 · Claude [reviewed 11g-3](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11g3). No bug found in the mod code, but seven test and wording fixes are open, and the tornado scenario still needs a pass. Added how often tornadoes come and corrected the 11g-2 hit count. No gameplay change.

- 19 December 2026 · Tuned mid-latitude `Supercell` tornado `DamageScale` (`T0–T3`: `1.00–1.08×`) per owner request and added `SlateWall`/`LimestoneWall` to the direct-hit calibration (`pickle-5upo6gvj`): peak T3 destroys every wall up to `LimestoneWall` (`465 HP`) while leaving `GraniteWall` (`510 HP`) barely standing at `52/510 HP`. Climate checks (`13,820 passed`) and Release build (`0` warnings/errors) passed.

- 19 December 2026 · Completed [Task 11g-3](docs/COMBINED_HAZARDS.md): implemented two dormant, stateless tornado types (short, narrow, wind-aligned multi-burst typhoon spin-ups calibrated to break wood while sparing stone; wide, long-tracked mid-latitude continental supercells calibrated to collapse stacked stone walls), scaled rendered funnels, fixed the 6 tornado review items, captured 4 comparison screenshots, verified direct-hit wall calibration and map-size damage (`pickle-ftpvfkuw`), and ran the 6-group combined hazards matrix (`pickle-cw6gl7xr`, 3/3 passed). Release climate checks (`13,820 passed`) and Release build (`0` warnings/errors) passed. Ordinary play is unchanged.

- 19 December 2026 · Fixed the four items from Antigravity's [11g-2 review](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#fixes-11g2): the first-8-days rule, temperate forest rain estimates, two edge cases and the fade into a typhoon's eye. The 13,820 climate checks and three windowed scenarios passed. Ordinary play is unchanged.

- 19 December 2026 · Antigravity completed the independent review of 11g-2 and the 11g-1 revision (`46f17bc`, `3046339`), logged the scoped fixes and 11g-3/11i follow-ups in [IMPLEMENTATION_PLAN.md](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11g2), and handed fixes back to Claude. No runtime or gameplay changes.

- 19 December 2026 · When two typhoons in the dormant trial [meet](docs/TYPHOON_OUTLOOK.md), the stronger one now cancels the weaker. The 13,820 climate checks and the windowed typhoon outlook scenario passed. Ordinary play is unchanged.

- 19 December 2026 · Typhoons in the dormant trial no longer [form within 1,500 km of another](docs/TYPHOON_OUTLOOK.md), and their weather now arrives with the centre. On the world map the stripes are more see-through and a moving round hole marks the eye. The 13,820 climate checks and three windowed typhoon scenarios passed. Ordinary play is unchanged.

- 19 December 2026 · Typhoons in the dormant trial now [build slowly over warm open sea](docs/TYPHOON_OUTLOOK.md), needing about two days before they bring a gale and torrential rain. Their width follows their power, warnings never come before the storm exists, and pink stripes can show one and its next 6 hours on the world map. Our own storms can bring torrential rain to temperate forest. The 13,820 climate checks and three windowed typhoon scenarios passed. Ordinary play is unchanged.

- 19 December 2026 · The strongest quarter of rainy-season storms in the dormant storm trial now [bring torrential rain](docs/STORM_SCHEDULE.md#torrential-rainy-season) where the biome allows it, and the river rises before the floodwater spreads. Climate checks and the windowed long-storm scenario passed. Ordinary play is unchanged.

- 19 December 2026 · Typhoons now [cross loaded maps](docs/TYPHOON_OUTLOOK.md) in the dormant storm trial, with building rain, a gale core, sometimes a calm eye, and at most one river flood. Maps opened mid-storm join at the right stage, and nothing new is saved. None arrive in a colony's first 8 days. A separate tornado trial avoids mountains and ends with the core. The 13,820 climate checks and the directly affected windowed scenarios passed. Ordinary play is unchanged.

- 19 December 2026 · Fixed a name collision in the climate test runner. All 13,820 default checks and 11 [storm scenarios](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#catch-up-before-11g2) passed. Storm behavior is unchanged.

- 19 December 2026 · Checked [Earth-like planet](docs/COMPATIBILITY.md) with Local Weather on four full planets. It works, and its larger oceans [bring more typhoons to temperate coasts](docs/TYPHOON_OUTLOOK.md). No runtime change.

- 19 December 2026 · Typhoons in the dormant outlook now [form wherever tropical sea is warm enough](docs/TYPHOON_OUTLOOK.md), whatever the season. Warm sea strengthens them, cool sea fades them, and each land tile crossed takes 7%. They tend to turn poleward just east of dips in Planetsmith's wind belts. A current storm no longer hides the next warning or another storm's rain. Offline replays of three worlds, samples of two full planets and the windowed typhoon scenario back this up. Ordinary play is unchanged.

- 19 December 2026 · Added a dormant [typhoon outlook](docs/TYPHOON_OUTLOOK.md) with curved tracks, staggered arrivals and a 12-hour warning. The runtime and steps built cleanly. One windowed scenario reproduced two calendars after reload and measured autumn overlap. No storm data is saved and ordinary play is unchanged.

- 19 December 2026 · Thunder in the dormant trial's rainy-season storms now [follows warmth, moisture and storm strength](docs/STORM_SCHEDULE.md#storm-thunder). At the rainy-season test site strong storms thunder about 77% of the time and weak ones 33%. Total wet hours are unchanged. Offline replay and the windowed long-storm scenario passed. Ordinary play is unchanged.

- 19 December 2026 · Rainy-season storms in the dormant storm trial now [last longer when stronger](docs/STORM_SCHEDULE.md#monsoon-length), about 24 hours for weak ones and 37 for strong ones, with a longer heavy band. Afternoon thunderstorms are unchanged. Offline replays and one windowed long-storm scenario with a reload passed. Ordinary play is unchanged.

- 19 December 2026 · Owner approved [Gate D](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-d-storms). The dormant storm flood chance now follows each tile's moisture and the season. Storm wind uses its full range, and storm colours, heavier thunder rain and solar dimming will be on by default with off switches once settings arrive in 11i-1. Offline flood checks and the windowed trigger, season and reload scenario passed. Ordinary play is unchanged.

- 19 December 2026 · Built and measured the dormant [11f flood trial](docs/STORM_FLOODING.md). Rainy-season storms and sea fronts can start Odyssey's own river flood, and random river floods can follow the region's season. Measured ordinary rain, torrential rain and river floods on two full-size river maps, including a reload. Offline climate checks and both windowed flood scenarios passed. Ordinary play is unchanged.

- 19 December 2026 · Completed the remaining [11e measurements](docs/STORM_PRESENTATION.md) on macOS. Core and all-DLC night, rendering, lightning and solar charging checks passed, as did the live DBH and VFE Power check. Verified the corrected wind table against saved results. Windows is deferred to the release check. No gameplay changes.

- 19 December 2026 · Addressed all five [11e review findings](docs/STORM_PRESENTATION.md). Corrected turbine and battery units, replayed ordinary and scheduled weather, and bounded combined regional and storm wind. Coastal visuals now follow local precipitation. Rain and thunder fade smoothly and scheduled Dust keeps white particles suppressed through handover. Approved peaks and defaults are unchanged. Focused climate checks, Release build and three windowed Pickle scenarios passed.

- 19 December 2026 · Deepened Sandstorm and Dust cloud shadows while retaining Round 12’s bright puffs. The Release build and windowed presentation check passed. The owner approved both Round 13 variants.

- 19 December 2026 · Increased moving cloud contrast in the dormant [11e Sandstorm and Dust trial](docs/STORM_PRESENTATION.md). All 13,820 climate checks and one windowed all-DLC presentation scenario passed. Colour-only glow stayed identical and both inspected frames were free of white particle dots.

- 18 December 2026 · Completed [Task 11e](docs/STORM_PRESENTATION.md) dormant presentation trial (wind lulls/gales, per-family sky colour tints, optional functional dimming, and optional heavier thunder rain ambience; all switches default off, gameplay unchanged). Measured 5-year paired wind/battery impact across all 9 development sites (including all 6 southern roles), verified exact `CurSkyGlow`/solar/crop-light parity in colour-only mode, checked edge cases (Settled/Clear, Eclipse, GrayPall, lightning, game speed, map switch, call cost/allocs), and generated the shuffled unlabelled blind-review sheet in `.local/11e/blind-review.html`. Pure checks (13,820), `all-dlcs | storm-presentation.feature` and `core-fresh | wind-hook.feature` passed. Ready for Codex review and owner blind test.

- 18 December 2026 · Gate C approved for Task 11d, including autumn fronts at site 2; [STORM_REGIONS.md](docs/STORM_REGIONS.md) updated.

- 18 December 2026 · [11d autumn fronts](docs/STORM_SCHEDULE.md#autumn-fronts) now peak as moist temperate regions cool. Across 279 coastal tiles, autumn starts averaged 3.69, up from 0.68. Spring was unchanged. The retune remains in the trial. Core logged all nine forecast comparisons before interruption. All DLC remains unverified.

- 18 December 2026 · [11d seasonal retune](docs/STORM_SCHEDULE.md#season-retune) extended autumn fronts inland, reduced typical summer monsoon rain, varied wet spells by year, excluded deserts and shortened clear spells after thunder. The trial forecast now samples 20 years. All nine sites passed annual checks over 15 later years on Core and all DLC. Repeated the three-world survey and guarded map setup against worker-thread access. A higher rain rate remains an isolated test. Ordinary play is unchanged. Gate C awaits review.

- 18 December 2026 · [11d](docs/STORM_SCHEDULE.md#ordinary-live) added yearly rain ranges to the Weather tab. Solid blue bars show average rainy time in ordinary play. The tooltip keeps the quadrum ranges. Pale blue adds only the net increase from scheduled storms in the trial. The storm trial remains off in ordinary play. All nine development sites on Core and all DLC passed the annual mean checks. Measured regional variation, checked reload and winter thunder, ran a continuous year per profile and verified pinned comparisons before and after landing. Gate C awaits review.

- 18 December 2026 · Started [11d offline trials](docs/STORM_SCHEDULE.md#ordinary-replay) for monsoon, marine rain, coastal and inland snow, squalls, dry lightning and dust. Nine development sites matched across reload on Core and all DLC. Compared wet mix and post-thunder rain separately. Builds and offline checks passed. Gameplay unchanged.

- 18 December 2026 · Fixed two faults Codex found in the dormant [storm schedule](docs/STORM_SCHEDULE.md). Stages cut short by fire stayed off after reload in the tested cases. The owner accepted [an exception for overlapping rain locks](docs/STORM_SCHEDULE.md#loading-during-a-fire) and closed 11c. A stage whose weather temporarily has no odds now waits and joins once. Core, all-DLC and offline checks passed. Gameplay unchanged.

- 18 December 2026 · [Task 11c](docs/STORM_SCHEDULE.md) built the regional storm schedule as a dormant prototype. On test maps, neighbouring colonies started and finished the same thunderstorm on the same tick, including after a reload, and Gray Pall held back only the colony it covered. Scheduled rain reduced fire losses in a desert colony. The game's own large-fire rule cut that rain short, and scheduled lightning also started fires. Core, all-DLC and offline checks passed. Gameplay and public API unchanged.

- 18 December 2026 · Gate B approved for [Task 11b](docs/STORM_REGIONS.md) after Antigravity review (`df20cf4`). Kept local-only inputs for ordinary regional classification (spatial gradients remain diagnostic; `11g-1` may scan wider sea tiles for typhoons/hurricanes). Approved tightening `Marine` away from calm monsoon coasts, using live hourly temperature for rain vs. snow rather than a hard seasonal mask lock, keeping scheduled blizzards inland-only, keeping the rain-shadow requirement for enhanced dry lightning, and including calm subtropical belts in `Settled`. Required runtime-adapter fixes for the coastal `(-0.5, 0) °C` cutoff gap, east-ocean cyclone temperature lookup, and `MonsoonShare` saved-precision quantization. Provisionally accepted the additive v1 map-filter query blueprint (`1 << 9`) and nine preview drafts. `11c` opened for Claude. No gameplay or public API change.

- 18 December 2026 · Gate A approved. [Task 11b](docs/STORM_REGIONS.md) compared regional climate rules and gradients, drafted nine previews and proposed a map-free climate query. Core and all-DLC surveys matched across reload. Fixed consumer test setup and verified v1 present and absent. Climate checks and 53 Python tests passed. No gameplay or public API change.

- 18 December 2026 · [Gate A temperature review](docs/TEMPERATURE_VARIATION.md#round-3) verified the 18-site trial and corrected peak margins during incident ramps. Published tables reproduced unchanged. All 51 offline tests passed. Gameplay unchanged.

- 18 December 2026 · [Temperature variation round 3](docs/TEMPERATURE_VARIATION.md#round-3) tested the owner’s chosen distribution at 18 sites, including three new volatile ones. About 50% of settleable tiles are calm and 15% volatile. The owner then replaced the fixed 8 °C margin: heat waves and cold snaps now scale with each place’s ordinary variation in the trial, from about +4 °C on tropical coasts to +16 °C in volatile interiors, with no offset beyond vanilla’s. At least 93% of short events broke a 20-year record for the date at every site. Both windowed captures and 48 offline tests passed. Gameplay unchanged.

- 18 December 2026 · [Temperature variation round 2](docs/TEMPERATURE_VARIATION.md#round-2) compared 15 sites across 15 noise histories. About 56% of settleable tiles were calm and 1.6% were volatile under the trial. Typical incidents often missed the local record margin. Both windowed captures and 42 offline tests passed. Gameplay unchanged.

- 18 December 2026 · [Ordinary temperature trials](docs/TEMPERATURE_VARIATION.md) compared two coastal adjustments on nine development sites. Both removed the tropical coast’s three ordinary 50 °C days and reduced freezing at the monsoon coast. Core and all-DLC replays matched and 36 offline tests passed. Gameplay unchanged.

- 18 December 2026 · [Task 11a-4 simulations](docs/TEMPERATURE_EXTREMES.md#11a-4-results--18-december-2026) compared regional heat waves, cold snaps and volcanic winters across nine sites. All 14 seasonal windows cleared 8 °C in the strongest cases. Typical coastal events often fell short. Core and all-DLC results matched and 31 offline tests passed. Gameplay unchanged.

- 18 December 2026 · [Regional temperature investigation](docs/TEMPERATURE_EXTREMES.md) compared 20 years of ordinary hourly temperatures with possible heat-wave and cold-snap extremes on nine development tiles. Core and all-DLC summaries matched. Four windowed scenarios and 18 Python tests passed. The chart preview and incident models are test-only.

- 18 December 2026 · [Storm timing checks](docs/STORM_AUDIT.md) confirmed that rain can resume once after an Anomaly brightness change and still end on schedule. Planned rain and rainy thunder each needed only their own eligibility check. Six windowed Core and all-DLC runs passed 12 scenarios with five expected skips. All 13,810 offline checks and 13 fixture tests passed. Gameplay unchanged.

- 18 December 2026 · Established the nine Task 11 development fixtures on `local-weather-11-dev` (50% coverage, 6 southern roles) with fixed saved-precision selection rules, reserved the untouched confirmation world `local-weather-11-confirm` for 11h, and captured 100-year controlled baselines across Absent, API-only, and 10g Balanced on Core and all-DLCs with the Settlements Addon ([STORM_FIXTURES.md](docs/STORM_FIXTURES.md)). All 8 final windowed Pickle runs (12/12 scenarios, including `tile-climate`, `wind-direction`, `wet-world-monsoon`, and `wind-survey`), 13,810 offline checks, and `weather_sanity.py` passed. No gameplay changes.

- 18 December 2026 · Dynamic Atmosphere and Predictable Weather are now declared incompatible. Both are listed in the mod metadata and the description, and the launch notice names whichever is active, with a reason for each. Checked in game with both, with Predictable Weather alone and with neither. Gameplay unchanged.

- 18 December 2026 · [Storm feasibility audit](docs/STORM_AUDIT.md) ready for review. Predictable Weather is now listed as incompatible. Its in-game warning follows in 11a-2. Test storms respected Gray Pall across reloads. Odyssey torrential flooding spread from river and lake water and skipped saltwater. Changing the selected world tile changed river incident eligibility. With the Settlements Addon, eight final windowed runs passed 12 scenarios with five expected skips. All 13,810 offline checks passed. No gameplay changes.

- On 18 December 2026 the owner set the Balanced storm calibration limit to ±5 percentage points of typical annual rainy time per site, averaged over many years. A test-only storm started and ended on schedule in Core and with Predictable Weather. Its saved forecast queue ignored the interruption. Gameplay is unchanged.

- Gate E accepted on 18 December 2026: regional wind (Task 10) is complete. Still open, by owner decision: no Windows run, Tilt the Planet! not rechecked on Planetsmith 2.3.1, and the gaps already accepted at Gate C. Next is storms (Task 11).

- Regional wind passed its full regression check (10g) on 17 December 2026 and Claude's review on 18 December. Every release check ran again with wind on: DLCs, other mods, settlements, saves (adding, removing and older saves) and the API. No mod code changed. The review made two tests stricter, the API notes now explain the wind query, and the compatibility notes list the remaining gaps.

- Gate D passed on 17 December 2026: the owner accepted the reworded Weather tab. 10f is complete. Next is the 10g regression gate.

- Weather tab wind in plain words on 17 December 2026: "Wind usually blows from the east", windy or calm belt with a neutral band, sea or land upwind, "1.6% weaker than normal all year" when the seasons differ by under a point, otherwise winter and summer, live wind "on the game's wind scale", and an off message that says where to turn regional wind on. Weather tab passed on migrated and fresh profiles.

- Merged 10f-1 and 10f-2 into `main` on 17 December 2026. The Weather tab now follows the saved regional wind choice: off on an existing profile, Balanced 10% on a fresh one. Weather tab on both profiles, settings and wind hook passed in windowed RimWorld 1.7.5041, plus 13,810 pure checks. Gate D, the owner's visual check, is open.

- 10f-1 review fix on 17 December 2026: the first-run check now reads each save's mod list as XML. Wind stays off whenever a list cannot be read in full, and the settings file is then left unwritten. Fresh, existing and unreadable-save launches and the Core settings test passed. One earlier settings launch failed in an unchanged step, and its rerun passed.

- 10f-1 on 17 December 2026: regional wind is now a saved setting. New installations, with no settings file and no save that uses the mod, start with it on at Balanced. Existing installations keep it off until the player ticks "Regional wind". Presets set 5%, 10%, 20% or 30%. A slider sets Custom. API-only keeps it off. No preset or reset changes the choice. Added `TryGetWind` to API v1 without changing its existing members, plus a one-time log warning when a surface map has no climate data. Core settings, wind hook and two first-run launches passed in windowed RimWorld 1.7.5041, plus 13,810 pure checks.

- Added prevailing wind, upwind exposure, seasonal base speed changes and live map speed to the Weather tab and pinned comparison on 17 December 2026. Windowed Core passed the tab scenario and all three direction and reload scenarios. Gate D visual review and integration with 10f-1 remain open.

- Gate C decided on 17 December 2026: the owner kept wind speed. Both items before Gate C are closed. Deferred: the unknown cause of the one `core/wind-hook` failure (10f-1 adds a one-time warning), the live battery-shortfall check, reliability bands, and the whole-mod 1% tick target. Plan and changelog only; wind stays dormant until 10f-1.

- Recorded the full 15-launch 10e balance Pickle run log (6 passed, 9 failed, with failure causes from `messages.ndjson` and known test-harness fixes between attempts) in `IMPLEMENTATION_PLAN.md` on 17 December 2026, closing Review of 10e item 2 before Gate C. Plan and changelog only; no game runs.

- Reviewed 10e on 17 December 2026. Both analyses reproduce, and the direct wind cost is about 0.3% of a one-map tick with no allocation. The missing regional inputs in `core/wind-hook` (`pickle-ndovs7ns`) did not reproduce in five fresh windowed Core launches (`pickle-njpe83ha`, `pickle-6xdjdrij`, `pickle-m55amdbu`, `pickle-f3_rfuik`, `pickle-k970ukyq`). All passed on the first attempt. The cause remains unknown. No gameplay changes; wind stays dormant.

- Completed 10e wind balance and equipment verification on 17 December 2026 across three fresh worlds (25 sites, 125 histories), all four presets (Gentle 5%, Balanced 10%, Realistic 20%, Extreme 30%), 12 intermediate slider settings, separate Absent vs API-only/Off/Preset controls, battery shortfalls, Dubs Bad Hygiene wind pump capacity and live water delivery, and live Vanilla Furniture Expanded – Power advanced wind turbines alongside vanilla turbines and DBH. All six final windowed RimWorld 1.7.5041 Pickle launches (out of 15 total launches, with 9 earlier failures during test-harness fixes and one unconfirmed `core/wind-hook` failure), 13,810 pure checks and the 10e analysis script passed with zero errors; reliability bands exceeded the 2 pp hold-out bar and are recommended omitted for 10f. No gameplay changes; wind remains dormant pending Gate C.

- Measured 10e whole-tick performance on 17 December 2026. All 33 windowed Core scenarios passed. Balanced wind versus wind off measured +2.73% on one map and +1.37% on three. Repeat variation exceeded both changes, leaving the 1% goal inconclusive. No gameplay changes.

- Started 10e on 17 December 2026. The warmed wind calculation took about 43 ns per active call with zero measured managed allocations on one Core map. Live wind parity and reload passed. Whole-tick timing is pending.

- Regional wind now uses the Gate B Monsoon weight of 0.60 on 17 December 2026. Belt and Exposure are unchanged wherever there is no monsoon. The wind hook, survey and smoke tests passed in windowed RimWorld 1.7.5041, along with 13,810 pure checks. The wind hook remains dormant.

- Decided Gate B for regional wind on 17 December 2026. Belt and sea Exposure stay. Exposure falls up to 0.11 points short of its 3-point target in changing weather, about 2 W per turbine, and that shortfall is accepted. Monsoon stays at a stronger weight of 0.60, up from 0.45, for a more distinct wet-season wind. At that weight it missed the seasonal target at 2 of 9 new sites, both with weaker monsoons, and the owner accepted those misses. Balanced stays at ±10% of vanilla wind energy. The wind hook remains dormant.

- Tested Monsoon at weight 0.60 on 17 December 2026. All three tuning sites passed, but two of nine fresh sites missed the seasonal target. Four seeds gave only one qualifying southern site. The trial is withheld and the dormant runtime still uses 0.45. All five Pickle scenarios and 12,830 pure checks passed.

- Measured regional wind on 34 maps in Clear and changing weather on 17 December 2026. Belt passed. In changing weather, Exposure missed the annual target on 8 maps and Monsoon missed both seasonal targets on all three strong monsoon sites. Every energy ceiling held. All five wind scenarios and 8,909 pure checks passed. The wind hook remains dormant pending Gate B.

- Reran the Core regression on RimWorld 1.7.5041 on 17 December 2026: all 15 scenarios passed, with season-notices' expected skip. Test colonies no longer stop at the game's "name your colony" prompt, which had been waiting for someone to press Enter. This is a test-only change.

- The wind hook test now saves every Local Weather setting before it runs and restores all of them afterwards, even if a step fails, so a Custom profile is never left changed. Passed on Balanced and on a Custom copy of the Core profile with RimWorld 1.7.5041, 17 December 2026. Also recorded that RimWorld 1.7.5041 reads local mods from `RimWorld.app/Mods`.

- Recorded Aspct's confirmation that the storm track members the wind hook uses are stable, and his advice to round into new arrays, which the hook already does. Plan only, 17 December 2026.

- [Reviewed the dormant wind hook](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10c-review--16-december-2026--codex) on 16 December 2026. All 8,909 pure checks and eight windowed scenarios passed. A separate Core probe verified neutral and boundary factors, local wind sources and recovery after missing climate data. Player wind remains off pending dependency confirmation and balance and performance checks.

- Added the regional wind hook, switched off. Wind belts, open water upwind and the monsoon season can scale the game's base wind once a later task adds the setting; until then players see no change. On 16 December 2026, 8,909 pure checks and windowed wind-hook runs on Core, Odyssey and Dubs Bad Hygiene passed, with wind-trial and smoke. The hook matches the 10a model exactly, leaves weather, Odyssey's Windy minimum and wind equipment downstream, and repeats its factors after reload. Found that RimWorld's own base wind changes on every reload.

- Reran the Core regression on Planetsmith 2.3.1. On 16 December 2026, all 4,043 pure checks and 12 windowed Core scenarios passed. One daily-temperature check still expected the Terrain line to disappear when climate data is missing; it now expects the "Climate data unavailable" line shown since 15 December. Gameplay is unchanged.

- Recorded the owner's decision to carry Monsoon into the wind hook alongside wind belts and sea exposure. Monsoon is judged by its seasonal difference rather than the 3% annual difference, and still within the annual energy limit. Plan only, 16 December 2026.

- [Reviewed the 10a follow-up](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10a-follow-up-review--16-december-2026--codex) on 16 December 2026. All 55 paired histories met the annual energy limits. Comparing matching quadrums showed that Monsoon cleared the seasonal threshold in Clear weather but fell short in changing weather. Its annual effect remains below the Balanced target. Verified 4,043 pure checks and eight recorded Core scenarios.

- Confirmed the proposed `0.60 / 0.40 / 0.45` (`Belt` / `Exposure` / `Monsoon`) wind weights in the [10a follow-up](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10a-follow-up--proposed-weights-authentic-weather-transitions-and-reproducibility--16-december-2026--antigravity) with matched two-score controls, authentic `WeatherDeciderTick` / `WeatherManager` transition interpolation, reflected Perlin seeds, absolute starting ticks, raw quadrum Wh, unrounded ceiling checks, positive response checks, and direct quantized-input reload parity. On 16 December 2026, 4,043 pure checks and four windowed Core Pickle runs passed with zero errors. Gameplay is unchanged.

- [Reviewed the test-only 10a wind trials](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10a-review--16-december-2026--codex) on 16 December 2026. All 4,038 pure checks and eight recorded Core scenarios passed. Character shaping exceeded the Balanced ceiling on two coasts. Monsoon missed the Balanced visibility threshold at the tested weight. The proposed weights and live weather comparison still need confirmation. Gameplay is unchanged.

- Reviewed the [Gate A wind roadmap and 10a survey](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-a-roadmap-and-10a-brief-review--16-december-2026--codex). Clarified save precision, the 30% test path, paired turbine measurements and all four presets. Added checks for gravship landings during storms. Documentation only, 16 December 2026.

- Added the wind preset ladder to the plan (Gentle 5%, Balanced 10%, Realistic 20%, Extreme 30%) and gravship storm chasing to the Task 11 hurricane notes. Plan only, no code changed.

- Recorded the owner's Gate A decision and revised the [wind roadmap](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#revision-after-gate-a--16-december-2026--claude). Wind speed will follow Planetsmith's belts, sea exposure, monsoon season and temperature and moisture contrasts. Balanced stays within 10% of vanilla energy, and a slider allows up to 30%. Added the 10a survey brief and design notes for local-map hurricanes in Task 11. Plan only, no code changed.

- Reviewed the [10b-3 wind evidence](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#review-of-10b-3-and-gate-a-recommendation--16-december-2026--claude) and recommended a narrowed speed trial for Gate A. Open water upwind is a distinction players can read from the wind arrows. Rain shadow does not mark shelter: the exposed summit is the driest site. On 16 December 2026, 3,803 pure checks passed and the steps build was clean. Gameplay is unchanged.

- Compared [eight wind sites](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10b-3--wind-evidence--16-december-2026--codex) on Planetsmith 2.3.1 and added southern belt and compass tests. On 16 December 2026, 3,803 pure checks and five windowed Core scenarios passed. All 110 readings matched Terrain, including two first-save compass changes. Both stayed stable on the second reload. Gameplay is unchanged.

- Tested Predictable Weather and Dynamic Atmosphere alongside Local Weather. Neither patches Local Weather's hooks, and rain numbers stay on. Predictable Weather's forecast carries Local Weather's odds, but it decides each weather about a week ahead, so local seasonal rain arrives about 7.5–7.9 days late and a new map's local effects start about a week after settling. Dynamic Atmosphere passed the live odds, caravan, storm and season-letter scenarios. Its own jet stream may blow against Planetsmith's prevailing wind. On 16 December 2026, ten windowed runs, with test-assumption failures explained in the [plan](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#predictable-weather-and-dynamic-atmosphere-in-game--16-december-2026--claude). Gameplay is unchanged.

- Declared Seasonal Weather (Continued) and Nature's Pretty Sweet: Weather Effects incompatible, alongside Atmosphere Overhaul. Both set each biome's weather by calendar season, which would stack a second season on Local Weather's seasonal rain and, with NPS, silently change the Weather tab forecast. The mod list shows them, and one notice at the main menu lists every active incompatible mod. On 16 December 2026, three windowed startup tests passed (both mods, Atmosphere Overhaul, Core) and all 3,803 pure checks passed. Gameplay is unchanged. A new [weather mods survey](docs/WEATHER_MODS_SURVEY.md) records what other weather mods do.

- Declared Atmosphere Overhaul incompatible. The mod list shows it, and a notice opens at the main menu once per launch while both are active, because Atmosphere Overhaul runs its own wind and rain. On 16 December 2026, two windowed startup tests confirmed one original dialog with Atmosphere Overhaul and none on Core. All 3,803 pure checks passed. Gameplay is unchanged.

- Audited [Atmosphere Overhaul’s wind](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10b-2--atmosphere-overhaul-audit--16-december-2026--claude) in a test scenario only. On 16 December 2026, one windowed run passed: Atmosphere Overhaul reads map wind but powers turbines from its own simulation, and a 10% base wind change did not reach its wind. Gameplay is unchanged.

- Added a read-only [prevailing wind calculation](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#10b-1--terrain-wind-direction--16-december-2026--codex). On 16 December 2026, 3,803 pure checks and three windowed Core scenarios passed. All 50 readings matched Terrain. One of 14 fixtures shifted from W to NW on first reload along with Planetsmith’s own label. Accepted after Claude’s review on 16 December 2026: the label follows Terrain at every stage and stays fixed after the first save. Gameplay is unchanged.

- Tested [experimental wind scaling](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-10--wind-prototype) in Pickle only. On 16 December 2026, 3,777 pure checks and four windowed runs passed, including turbine output, Dubs Bad Hygiene pump capacity and Odyssey’s Windy minimum. Gameplay is unchanged.

- The Weather chart now uses translucent rain bars and a matching square in the legend. Day and night use round markers on both the lines and legend. On 16 December 2026, all three windowed Weather tab runs passed and screenshots were checked at 100%, 125% and 150%.

- The Weather tab now plots typical rain time and average day and night temperatures by quadrum. Pinned sites share the same scales. A pale line marks freezing and a question mark flags uncertain rain.
- On 16 December 2026, 3,570 pure checks and three windowed Weather tab runs passed. Reviewed Celsius and Fahrenheit comparisons on warm and freezing sites. [Climograph evidence](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12c1--climograph)

- Open Weather from the Terrain weather line or the new tab. Pin a site and select another to compare typical rain time by quadrum, local seasons and whether each site has distinct wet and dry seasons. Pins last for the current world session.
- On 16 December 2026, 3,570 pure checks and eight windowed Pickle scenarios passed. Checked the tab before and after landing with Core, all DLCs and Rim Embark, plus Terrain and season letters. [Weather tab evidence](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12c--weather-tab--16-december-2026--codex)

- Season notices are now letters ("Wet season" or "Dry season") that stay in the letter stack until the player dismisses them, instead of gray messages that fade within seconds. Clicking one jumps to the colony. The letter adds that the change lasts about half a year and that events can override it. It uses the game's own letter type, so saves that hold one still load without Local Weather.
- On 16 December 2026 the owner confirmed the Terrain rain range and table and unchanged Rim Embark clicks on Windows, and accepted the 12b follow-up and Anomaly fix. Notice tests now read the letter stack. A new windowed scenario lets the game play through a colony's season change at top speed. [Season letter evidence](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#season-notice-letters--16-december-2026--claude)

- Fixed missing Terrain rain tables and season notices with Anomaly. Gray Pall now enters the estimate when the monolith level or Ambient Horror allows it. Changing either refreshes the estimate. Terrain explains permanent Windy conditions, missing data, invalid weather durations, sampling failures and uncertain quadrums.
- On 15 December 2026, Standard matched the accepted Odyssey estimates at all 11 sites. Standard and Ambient Horror passed all 528 quadrum and 264 half-year comparisons against the game. All 24 applicable windowed Pickle scenarios passed, including Core, Odyssey, all five DLCs, VEE, ReGrowth and Rim Embark. [12b Anomaly evidence](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#anomaly-and-hidden3--15-december-2026--codex--awaiting-owner-review)

- Restored typical rain numbers and eligible season notices with Vanilla Events Expanded and ReGrowth 2. The tooltip explains event overrides and names unsupported weather mods. Disabled weathers now count as zero weight. With Rim Embark loaded, the weather line sits below the biome description so the biome filter no longer covers it.
- On 15 December 2026, 3,570 pure checks and nine applicable windowed Pickle scenarios passed, including the three mods together, Terrain at three scales, settings and Core and Odyssey notices. [Task 12b follow-up](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12b-follow-up--awaiting-review--15-december-2026--codex)

- Added windowed Core and Odyssey tests for caravan settlement, camping and live thunderstorms. On 15 December 2026 both map types used normal opening weather and temperatures, then local effects applied by tick 60. Verified early snow expiry, rain transitions, live odds and 25 lightning strikes per final storm. All eight selected scenarios and 3,570 pure checks passed. No gameplay changes. [Task 12b part 3 handoff](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12b-part-3--accepted--15-december-2026--codex)

- Terrain’s weather tooltip shows typical rain time and equivalent days by quadrum. Uncertain quadrums keep words. Colonies announce distinct wet and dry seasons when their local summer phase changes sign. The comparison uses the six twelfths on each side of that crossing and switches to words when either half is uncertain. Terrain shows the lowest and highest reliable quadrum percentages when all four are available. The notice setting defaults to on. Messages leave no archive entry.
- The 15 December 2026 review fix passed 264 fresh half-year and 528 quadrum comparisons in Core and Odyssey. All prior quadrum estimates stayed identical. Verified HUD agreement in both hemispheres, reloads, settings, mod removal, Terrain at three scales with and without Location Matters, settlement parity and 3,570 pure checks. One Odyssey removal run failed in WorldPawnsTick and passed twice on the same save. [Task 12b part 2 handoff](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12b-part-2--accepted--15-december-2026--codex)
- Added a cached estimate of typical rainy time by quadrum. The 15 December review fix accounts for weather ending early as temperatures cross its limits. It withholds numbers for unreliable quadrums and tiles with added game conditions such as Odyssey’s Windy. All 528 Core and Odyssey rain comparisons passed the absolute and relative limits across 11 sites. Uncached estimates took 1.14 ms at the median and 4.47 ms at worst on the test Mac. All 3,563 pure checks and 28 final windowed Pickle runs passed. [Task 12b part 1 review](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#part-1-review--15-december-2026)
- Developer diagnostics are off by default and after Reset All or Reset Display. The checkbox keeps its own setting across presets. Existing users who want diagnostics can opt in again.
- Terrain shows one short weather line below the biome name. The “Local weather:” line describes hotter days and colder nights or cooler days and milder nights when rain and fog are unremarkable. “Little local change here.” appears only when all three effects are unremarkable. The preview stays hidden on water and in API-only mode. Missing climate data now gets an explanation on land.
- The 15 December review fix passed both Terrain profiles at all three scales, plus landing, settings and daily temperature. The line updates immediately when the day–night setting or strength changes.
- Verified Task 12a on RimWorld 1.7 with Planetsmith 2.2.1. Nine Pickle profile and feature pairs passed, including Terrain at 100%, 125% and 150% before landing and during play, with and without Location Matters. All 3,539 climate checks passed. [Task 12a handoff](docs/archive/IMPLEMENTATION_PLAN_1.0.0.md#task-12a--passed-awaiting-owner-review--15-december-2026--codex)
- Fixed missing seasonal rain and Terrain previews on Planetsmith 2.2.0 wet-world tiles with raw monsoon strengths above 1. The API returns the raw strength and keeps the derived rain share within 0–1. Verified the API, the rendered Terrain tab and live odds on a VeryHigh rainfall world.
- Revalidated the Core regressions, R1b weather matrix and three paired survival profiles on Planetsmith 2.2.0 using the original sites and pass rules.
- Verified compatibility, save lifecycle and the three individual DLC profiles on Planetsmith 2.2.0. Repeated warmed profiling measured a three-map overhead above the provisional target.
- Added three-map call counts and within-process hook comparisons. The earlier slowdown did not track gameplay hooks. Repeat noise prevented a 1% verdict.

## 1.0.0 · 14 December 2026

### Added

- Published public API, compatibility, and release verification documentation in [docs/API.md](docs/API.md), [docs/COMPATIBILITY.md](docs/COMPATIBILITY.md), and [docs/TEST_RESULTS.md](docs/TEST_RESULTS.md).
- Added release-gate verification suites covering the 6-archetype elapsed weather matrix, 4-preset hourly farming/exposure evaluation, real-pointer HUD tooltip hover, DLC and third-party mod compatibility, warmed 1-map and 3-map performance profiling, paired real-time survival, and full save lifecycle (`add`, legacy non-Planetsmith save, Odyssey orbit/pocket removal, Location Matters removal).
- Added the RimWorld 1.7 mod scaffold, with Harmony and Planetsmith declared as required dependencies.
- Added .NET 10 builds for the runtime and separate Pickle steps, plus a main-menu startup smoke test.
- Added a map-free internal reader for Planetsmith tile climate, with per-field availability and static caching tied to the active world.
- Added a Local Weather diagnostics section to the selected tile's Terrain tab in developer mode.
- Added a dev-only settlement timing probe in the Pickle steps assembly (excluded from `LocalWeather.dll`) to check cache availability during world and faction generation without consuming RNG.
- Added a standalone three-seed paired-world settlement parity harness supporting Location Matters desirability, settlement levels, and custom biome weights.
- Added the seasonal rain, coastal fog and weight calculations as pure code.
- Added a game-free climate test program, with a C# port of `weather_sanity.py` and a preset comparison report.
- Rain is now more likely in summer and less likely in winter where Planetsmith's monsoon brings part of the year's rain. Fog is more likely on coasts cooled by a cold current, if the biome allows fog.
- Added settings to turn seasonal rain and coastal fog on or off, and to keep the game's normal odds during large fires and droughts.
- Added internal queries for a map's current conditions and for the weather changes in effect, plus a "Log weather odds" developer action.
- Added landing weather traits on the world tile Terrain tab (omitting low-share noise, ineligible biomes and dry-winter wording where winters freeze).
- Added a live weather hover tooltip on the colony weather label and a setting to toggle landing traits and live weather notes.
- Days and nights now differ by location. Damp places near the sea change less between day and night, and dry or inland places change more. The largest change at any hour is about 1 °C on Balanced, 3 °C on Realistic and 4 °C on Extreme. Average temperatures and the growing period stay the same.
- Added a setting for local day and night temperatures, and a Terrain tab row where the difference is noticeable.
- Added Balanced (default), Gentle, Realistic, Extreme and API-only presets, together with advanced weather controls (seasonal rain, coastal fog, and day–night controls bounded to Extreme's `0%–150%` / `0.55×–1.60×` limits), independent developer diagnostics and Balanced section/global resets.
- Added the public read-only Local Weather API v1 for tile climate, season, live conditions and intended modifiers. The API-only preset keeps these queries available with neutral gameplay factors.

### Changed

- Updated mod metadata and assembly version to `1.0.0` with a player-facing description for the `Balanced` (default), `Gentle`, `Realistic`, `Extreme`, `API only`, and `Custom` presets.

### Fixed

- Season and map queries now handle invalid tiles and partially initialized maps. Outdoor conditions are available on initialized surface maps outside pockets.
- The weather hook validates its map field at startup and keeps the original weight if scaling overflows or rounds to zero. The developer log labels weights as candidates.
- The weather-odds test fixture now requires recorded seasonal temperatures and the climate fields used to score a site.
- The daily temperature hook reads just the two climate fields it needs. The Terrain preview includes both 5% boundaries, and settings describe when outdoor readings and pasture estimates update.
- Earlier settings files keep their switches and inherit Balanced strengths. Custom values are validated on load, including explicit zero strengths.
- Corrected compatibility, performance, survival and API statements that the Task 09 tests did not support, and removed the claim that yearly rain balance is preserved from the mod description.
- Choosing API only, Gentle or Balanced now stays in effect when a later version adds settings or adjusts a preset. Custom setups keep all their own values, and an unreadable strength in the settings file falls back to Balanced.

### Verified · 13 December 2026

- Both Release projects built with zero warnings and errors. The runtime output contained only `LocalWeather.dll`.
- On RimWorld 1.7.5028 rev893 with Core, Harmony and Planetsmith 2.0.1, Local Weather initialized once and introduced no startup errors. The Pickle smoke passed 1 of 1 scenarios.
- Task 02 passed both windowed Pickle scenarios. The reader matched Planetsmith's values through generation, save/load and a world switch. The Terrain tab added diagnostic rows only with developer mode enabled.
- Task 03 passed all four windowed Pickle profiles (0 errors) and paired-world parity checks across three 30% seeds with and without Location Matters (including zeroed `TemperateForest` weight), confirming full 10-field cache availability at first NPC placement, zero RNG drift, and 100% bit-for-bit settlement parity.
- Task 04 passed all 2,188 climate checks on .NET 10, covering recorded tiles in both hemispheres, zero settings, malformed input and the planning baseline. The rebuilt mod also passed the startup and tile climate scenarios on five seeds. No game code calls the calculations yet.
- Task 05 passed on Core and with Odyssey. Live weather odds matched an unpatched copy of the game's method times the reported factor through a full year in both hemispheres, and again after saving and reloading. Forced weather, fire relief, drought and random draws were unaffected.
- The Task 05 review fixes passed a clean .NET 10 build, all 2,191 climate checks and fresh windowed Pickle runs on Core (4/4) and Odyssey (2/2).
- Task 06 passed all 2,224 climate checks, Core Pickle runs (4/4), and Location Matters UI runs (2/2) at 100% and 125% UI scale, confirming matched tropical seasonal separation (+11.11 percentage points, −0.25 points annual drift, and longer winter dry spells over 10 years).
- Task 07 passed all 3,524 climate checks and the windowed Pickle runs on Core (5/5), Odyssey (3/3) and Location Matters (2/2) with temperature on. Yearly growth on 153 temperate forest tiles stayed within 2.2% of normal, and settlements matched the Task 03 controls exactly in all nine worlds.
- The Task 07 review passed 3,526 climate checks and fresh windowed Pickle runs on Core (5/5), Odyssey (3/3) and Location Matters (3/3). The yearly farming checks, freezing-point rain and snow transitions, real Odyssey pocket temperature, zero-allocation hook check and nine settlement parity comparisons passed.

### Verified · 14 December 2026

- Task 08 passed 3,532 climate checks and windowed Pickle on Core (6/6), Odyssey (3/3) and Location Matters (2/2). Core covered legacy settings, zero strengths, both reset paths and API-only play through a save reload.
- The independent consumer passed with Local Weather installed and with it absent.
- Task 08 review follow-up passed windowed Pickle on Core (6/6). A colony saved with Local Weather loaded, ran and saved again with the mod removed.
- Task 09 release checks ran on macOS arm64 (`RimWorld 1.7.5028 rev893`, Planetsmith `2.0.1`, Harmony `3.0.5.0`). A later review reopened the gate. The original runs covered the following checks.
  - 100% settlement parity across `API-only` and `Balanced` with and without `Location Matters`.
  - Core full regression and 6-archetype 60d/5y weather matrix (`9/9`), watch-mode real-pointer HUD tooltip and dual-row Terrain UI (`1/1`), Odyssey (`4/4`), Anomaly (`4/4`), Dubs Bad Hygiene `3.2.3260` (`4/4`), Location Matters + DBH (`3/3`), Alpha Biomes + Weather Reimagined (`2/2`), and `Tilt the Planet!` (`2/2` with Local Weather daily temperatures off).
  - Paired warmed 1-map/3-map profiling (inconclusive at the 1% target, `0 B` in 200k `OffsetFromSunCycle` calls), paired real-time survival (`10/10` crops alive across all 4 sites; seven pawn deaths with no recorded cause), save lifecycle (add-to-save, legacy Core-only save, Odyssey/LM/Core removal), clean `1.0.0` allowlist zip packaging, and staged production boot verification.
  - Owner follow-up exposing `Realistic` and `Extreme` presets (with `Balanced` preserved as default): passed `3,539` climate checks, `4` Release builds (`0` warnings/errors), scoped Core Pickle (`4/4` covering `smoke`, `weather-odds`, `daily-temperature`, and 5-preset `settings`), visually verified widened settings sliders, re-staged `1.0.0` zip (`73d8ea9a812b33cda7f47ccabbfd5e0f4ef849fa8254a108d8e8517ea1e7f2d7`), and verified clean staged production boot (`1` init, `0` unexpected errors).

- The Task 09 R1–R3 rerun passed all five Release builds with zero warnings and all 3,539 climate checks. The hourly preset study passed. API-only matched the mod-absent weather control across 108 measurements. Balanced missed the warm-site 2-point rainy-time drift limit at both warm sites on seed `5124` (−4.14 and −2.74 points), along with three seasonal, fog, or snow targets on seed `5123`. A later review found three seeds too few to decide these targets, and found that the survival runs did not test crops or exposure properly. Both need a follow-up, and R4–R6 remain open. [Measured results](docs/TEST_RESULTS.md)
- R1b passed the windowed Core weather targets with 200 paired seeds per warm site and 100 elsewhere. The paired 95% intervals met both warm-site limits and the cold-coast fog target. All 4,800 absent/API-only rows matched exactly.
- R3b traced the old crop result to roofs built over the test plots, then passed the repaired crop and pawn checks across three profiles. Both mod-absent probe crops died at exactly −21 °C. Balanced lost 14 additional autumn crops to cold at the temperate interior, which the owner accepted as intended. All five Release builds were warning-free and all 3,539 climate checks passed. R4–R6 remain open. [Measured weather and survival results](docs/TEST_RESULTS.md)
