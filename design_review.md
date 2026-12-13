# Planetsmith Local Weather • Design review

**Recommendation — release for RimWorld 1.7 first.** Give players a readable choice between sites in the same biome. Start with seasonal rain, modest coastal fog where eligible, and a landing-site description. Prototype temperature alongside them. Include it as an independent option if the tests below pass. Leave wind and regional fronts for later.

A useful comparison is two tropical rainforest tiles with equal annual rainfall. One gets steady rain throughout the year. The other has a long dry interval and a concentrated summer wet season. The player deciding when to clear firebreaks or how much backup power to build should be able to anticipate the difference before landing. Describe tendencies, never a guaranteed forecast.

## What the code supports

Reviewed the supplied Planetsmith 2.0.1 checkout, Job Posting decompilation and installed RimWorld 1.7.5028 rev893 Core definitions. Source paths below are relative to the named reference projects. The decompilation's precise build was not independently established. No live game patch or performance test was run.

1. **Split the build targets.** Planetsmith's `src/Planetsmith.csproj` targets `net10.0` for 1.7 and freezes the 1.6 DLL at 1.3.0. Mirror its 1.7 reference setup with compile-only dependencies. A 1.6 release needs a separate build, API audit and game tests. Its presence in About.xml does not establish API parity.
2. **Use the saved world settings.** Follow `src/Overlay/KoppenMapMode.cs` and `src/Generation/Passes/MonsoonPass.cs`. Raw strength is recorded before the player's monsoon multiplier. At zero tuning a strong-looking tile can receive zero monsoon rain. Use the fraction of annual rainfall attributed to monsoon, independent of the Köppen label. Am and Aw are classification outcomes, not reliable triggers. Cfb alone says nothing about the direction of an ocean current.
3. **Avoid counting dryness twice.** OrographyPass and OceanCurrentPass already change rainfall. AridityPass derives its index from rainfall and evaporation. Core WeatherDefs/Weathers.xml then maps tile rainfall to rain, storm, snow and fog weights. Extra permanent rain suppression compounds this. In the proposal an arid tile with zero shadow also gets no change because both formulas use shadow alone. Reserve shadow for a later storm mix experiment. High runoff is a drainage proxy, not measured humidity or shelter.
4. **Protect the game's decisions.** In Job Posting `Decompiled/RimWorld/WeatherDecider.cs`, ChooseNextWeather handles forced weather and tutorial clear before normal selection. CurrentWeatherCommonality applies repeat, temperature, early-game, rain and DLC restrictions, biome weights, a 15× rain bonus in large fires, rainfall curves, conditions and tile mutators. Postfix the private method with the instance map field and ref result. Preserve all zero weights, including Clear. Skip the entire adjustment during large fires so competing weights cannot weaken the rescue bias. Skip active Odyssey drought initially since rain can end it. Avoid extra random draws, shared Def edits, scanning the world and per-tick weather work.
5. **Weather starts and duration differ.** Core Fog inherits 16,000–160,000 ticks in Verse/WeatherDef.cs, about 6.4–64 game hours. Morning weighting can encourage fog to start around dawn and still last through the following day. Describe coastal fog as more frequent. Core Desert lacks Fog and IceSheet gives it zero weight. A multiplier cannot create it. Avoid promising desert sea mist. Consider a later cosmetic effect if early dissipation matters.
6. **Know what affects survival.** Ordinary rain does not supply a vanilla crop water meter. RimWorld/Plant.cs applies a separate Odyssey drought factor and checks local temperature and light. Fire.cs uses actual rain. GameCondition_Drought.cs checks current weather rainRate. Regional weather can change wildfire exposure, daylight and drought relief without inventing irrigation. Core snow also has rainRate 1. Use explicit weather identities, not rainRate alone. Test Odyssey TorrentialRain separately. Leave unknown weather weights alone and explain that normalized probabilities can still shift.

## First implementation to test

Use the same pure calculation for preview, debug inspector and live selection. Require a valid cache, valid root tile, non-pocket map for live weather, in-range finite inputs and positive annual rainfall. Check each feature's own fields. Read the active world's tuning. Don't retain static tile IDs across worlds. Cache validity and PlanetsmithSeasons.IsActive are separate checks, especially on older saves. With no data, show no traits and return the original weights.

```text
summerRain = MonsoonPass.RainfallAt(strength, PlanetsmithWorldParameters.Active.tuning)
share = clamp01(summerRain / tile.rainfall)
rainFactor = clamp(1 + 0.75 * share * phase * intensity, 0.25, 1.75)
```

Use a smooth phase peaking at local summer (+1) and bottoming at winter (−1). Align with GenTemperature.OffsetFromSeasonCycle using absolute ticks and signed seasonal amplitude, including southern inversion. Handle negligible amplitude explicitly without division by zero. Start neutral if no reliable phase. Avoid permanent-summer UI labels as a clock. Test near the equator. The sine is a gameplay approximation to Köppen's even summer-half surplus.

Apply to positive Rain, RainyThunderstorm and FoggyRain weights only. Leave Clear alone. Use intensity 0–1 initially. Test a separate modest Fog-only boost on negative CoastalAnomaly with coastal influence enabled. Do not stack fog and monsoon on FoggyRain. Show a trait only where eligible weather exists. Example landing text — “Summer rains • Drier winters • Mild nights.” Only show the last trait if temperature scaling is active. Use the geographic pattern in the preview, without transient fire or incident overrides.

## Quantitative sanity check

Run `python3 weather_sanity.py` in this folder. Each row models 100 seeds × 30 years under warm Core TropicalRainforest eligibility after day eight. Includes rainfall curves, repeat rules and sampled durations. Values are percentages of time assigned to the three rainy weather types. Summer and winter mean half-years. These are synthetic inputs, not measured world frequencies. No DLC, weather transitions, temperature changes, fires, conditions, mutators or other mods. The proposal's Clear reduction is interpolated linearly. The script uses Python random sampling, not the game RNG.

| Annual mm / strength | Model | Summer | Winter | Annual |
|---|---|---:|---:|---:|
| 1400 / 1.0 | Baseline | 15.3 | 15.3 | 15.3 |
| | Proposal | 38.2 | 5.7 | 22.0 |
| | Trial | 20.4 | 8.7 | 14.6 |
| 2600 / 0.6 | Baseline | 20.9 | 20.9 | 20.9 |
| | Proposal | 35.5 | 12.1 | 23.8 |
| | Trial | 23.0 | 18.5 | 20.7 |
| 4000 / 1.0 | Baseline | 26.1 | 25.9 | 26.0 |
| | Proposal | 51.4 | 10.7 | 31.1 |
| | Trial | 28.8 | 22.8 | 25.8 |

At peak strength, tripling rain while cutting Clear to 0.35 multiplies rain-to-clear odds by 8.57. The dry-season ratio is 0.10 of baseline. Neither the per-weight clamp nor a zero-mean seasonal input conserves annual rainy hours. Aim for small measured drift, not exact conservation. Static world rainfall stays unchanged. The gentler trial may feel subtle on wet tiles. Playtest before increasing it.

## Release gates

- **1.0 weather and site preview.** Compare matched sites in the same biome and rainfall band, both hemispheres, zero monsoon tuning, a coastal pair and an ineligible desert. Run multiple seeds and years. Log time per weather, integrated rain rate separated from snow, longest dry spells, daylight, fire response and forced events. Suggested initial target within two percentage points of baseline annual rainy time on the warm test cases, with clear summer/winter separation at high share. Verify zero intensity is identical, including RNG consumption. Check new game, load, world switch, multiple maps, orbit, pocket maps, missing cache, add/remove on copied saves and DLC combinations. No new saved state is a design goal. Existing weather and duration can persist after removal.
- **1.0 option or 1.1 temperature.** Correct signature is Verse.GenTemperature.OffsetFromSunCycle(int absTick, PlanetTile tile). RimWorld.Planet/TileTemperaturesComp.cs uses it for outdoor tile temperatures beyond the colony. A tile-only hook cannot distinguish every map context. Keep the multiplier constant across each day. Try 0.85–1.15 first. The proposal reaches 1.45, so an 8°C mean with no other offsets goes from a +1°C minimum to −2.15°C. RimWorld/PlantUtility.cs checks actual temperatures. Preserving the cycle mean cannot guarantee growth, sowing, crop survival or unchanged rain/snow eligibility. Compare hourly threshold crossings, plant growth, cold losses, caravan exposure and landing estimates on temperate and marginal sites before enabling by default.
- **1.2 storm mix and wind if justified.** Trial a small shift from rainy to dry storms only where both are eligible, separately adjustable. Measure fires and total storm hours. Verse/WindManager.cs computes BaseWindSpeedAt(int) each tick before weather, condition minima and wind sources. Cache a scalar per map, stay inside the original base range and test turbine production including the 1.5 cap in CompPowerPlantWind.cs. Avoid scaling final speed. PrevailingWind is a planetary vector, not a local wind-direction control. No automatic seasonal reversal follows from the helper. Omit direction until a visible consumer exists.
- **Defer fronts.** GenerationContext builds UpwindGraph on demand. The saved storm track is not a live graph of fronts. If longer weather runs prove desirable, test a bounded, deterministic regional bias sampled only at weather selection before committing to a world simulation.

## Compatibility claims to remove

Planetsmith's Mod/About/About.xml lists sjaandi.realtiltmod and both Realistic Planets IDs as incompatible. Respect that list. Treat Earth-Like Planet, Atmosphere Overhaul and other weather overhauls as unverified until their specific versions and patch interactions are checked. Avoid a hard incompatibility declaration based only on assumed overlap. Keep the implementation independent of the private Atmosphere Overhaul project.
