# Storm presentation trial · 11e · 18 December 2026

RimWorld `1.7.5041 rev1065` (macOS arm64, windowed), Harmony `3.0.5.0`, Planetsmith `2.3.1`, Planetsmith - Settlements Addon `1.0.1` (`3856908241`), RimLogging, Pickle and Local Weather. All 11e runtime switches in [StormPresentationState.cs](../src/Game/StormPresentationState.cs) default to `false` (dormant), leaving ordinary gameplay unchanged until 11i-1.

- Pure model: [StormPresentation.cs](../src/Climate/StormPresentation.cs) · [StormPresentationChecks.cs](../tests/Climate.Tests/StormPresentationChecks.cs)
- Dormant hooks: [WindSpeedPatch.cs](../src/Patches/WindSpeedPatch.cs) · [StormSkyPatch.cs](../src/Patches/StormSkyPatch.cs)
- Scenario & steps: [storm-presentation.feature](../Mod/Pickle/Features/storm-presentation.feature) · [StormPresentationSteps.cs](../tests/Pickle.Steps/StormPresentationSteps.cs)
- Local captures & blind review: `.local/11e/blind-review.html` (answer key kept separate in `.local/11e/answer-key.txt`)

## Loaded `WeatherDef` wind and glow baseline

| WeatherDef | `windSpeedFactor` | `windSpeedOffset` | `maxGlow` | `rainRate` | `snowRate` |
|---|---:|---:|---:|---:|---:|
| `Clear` | 1.0 | 0.00 | 1.00 | 0 | 0.0 |
| `Fog` | 0.5 | 0.00 | 1.00 | 0 | 0.0 |
| `Rain` | 1.5 | 0.00 | 1.00 | 1 | 0.0 |
| `FoggyRain` | 1.5 | 0.00 | 1.00 | 1 | 0.0 |
| `RainyThunderstorm` | 1.5 | 1.25 | 1.00 | 1 | 0.0 |
| `DryThunderstorm` | 1.5 | 1.25 | 1.00 | 0 | 0.0 |
| `SnowGentle` | 1.5 | 0.00 | 1.00 | 1 | 0.8 |
| `SnowHard` | 1.5 | 0.00 | 1.00 | 1 | 1.2 |
| `Overcast` | 1.0 | 0.00 | 0.95 | 0 | 0.0 |
| `Windy` | 1.5 | 1.50 | 1.00 | 0 | 0.0 |
| `Sandstorm` | 1.5 | 1.25 | 1.00 | 0 | 0.0 |
| `Blizzard` | 1.5 | 1.25 | 1.00 | 1 | 1.5 |
| `TorrentialRain` | 1.5 | 0.00 | 1.00 | 1 | 0.0 |

## Wind lulls, gales and battery impact (9 development sites, 5 paired years)

### Corrected comparison · 19 December 2026

Windowed all-DLC run `pickle-demvb2ee` on `local-weather-11-dev`, seed 5122, Balanced regional wind at 0.10. For each map the 11c replay advanced the clock, temperature cache, weather age and actual weather decider through a warmup quadrum and five local years twice. Both runs began with the same RNG seed. Ordinary weather (10g) and scheduled weather (11d) can diverge after a storm changes the next decision. The three scheduled columns use exactly the same weather history, including vetoes, changes at freezing and 4,000-tick weather blends.

Every 250 ticks the game’s wind manager sampled map-seeded wind with weather factors, offsets, minima and sources. Bounded mode clamps the combined regional and storm factor to 0.90–1.10 before weather. Expanded mode allows the full storm factor. One unobstructed turbine supplies 2,300 W times wind capped at 1.5 (3,450 W maximum). Task 10e’s battery calculation uses one half-full 600 Wd battery (14,400 Wh), 50% charging efficiency, 5 W self-discharge and a constant 900 W load. Equipment results are modeled from these samples. The replay does not simulate a colony or storyteller.

Annual energy is in kWh. Weather-only changes are relative to 10g. Both storm wind changes are relative to weather alone. Hour columns follow the same four-column order. A low spell is consecutive sampled wind below 0.15. The local `.local/11e/wind-results.json` includes per-map noise seeds, quadrum energy and minimum battery charge.

| Site | 10g | Weather only | Bounded | Expanded | Longest low spell (h) | Shortfall (h/year) |
|---|---:|---:|---:|---:|---:|---:|
| 1 | 2,027.6 | 2,240.0 (+10.47%) | 2,242.4 (+0.11%) | 2,242.5 (+0.11%) | 8.9 / 9.1 / 9.1 / 9.1 | 3.1 / 7.1 / 7.1 / 7.1 |
| 2 | 1,923.5 | 2,048.3 (+6.49%) | 2,059.8 (+0.56%) | 2,065.2 (+0.83%) | 9.2 / 9.2 / 9.2 / 9.2 | 14.4 / 7.6 / 7.5 / 7.5 |
| 3 | 2,081.6 | 2,184.2 (+4.93%) | 2,184.2 (+0.00%) | 2,207.6 (+1.07%) | 9.1 / 9.0 / 9.0 / 9.0 | 3.3 / 2.1 / 2.1 / 2.1 |
| 4a | 2,131.6 | 2,151.7 (+0.94%) | 2,154.8 (+0.15%) | 2,165.2 (+0.63%) | 9.5 / 9.1 / 9.1 / 9.1 | 4.5 / 3.2 / 3.2 / 3.2 |
| 4b | 2,193.3 | 2,226.0 (+1.49%) | 2,240.1 (+0.63%) | 2,253.2 (+1.22%) | 8.9 / 8.9 / 8.9 / 8.9 | 0.9 / 0.0 / 0.0 / 0.0 |
| 5 | 2,003.4 | 2,054.4 (+2.54%) | 2,054.8 (+0.02%) | 2,055.0 (+0.03%) | 9.1 / 9.1 / 9.1 / 9.1 | 0.0 / 0.0 / 0.0 / 0.0 |
| 6 | 2,049.6 | 2,163.5 (+5.56%) | 2,164.2 (+0.03%) | 2,164.8 (+0.06%) | 8.8 / 8.8 / 8.8 / 8.8 | 0.0 / 0.0 / 0.0 / 0.0 |
| 7 | 2,097.1 | 2,232.5 (+6.46%) | 2,233.4 (+0.04%) | 2,237.2 (+0.21%) | 9.4 / 8.9 / 8.9 / 8.9 | 7.2 / 7.8 / 7.8 / 7.8 |
| 8 | 1,826.2 | 1,790.4 (-1.96%) | 1,750.8 (-2.21%) | 1,680.7 (-6.13%) | 8.7 / 9.0 / 9.0 / 9.0 | 7.7 / 0.9 / 1.7 / 41.7 |

Scheduled weather raised annual energy by 0.94–10.47% across the eight stormy sites. Bounded gusts added up to 0.63% and expanded gusts up to 1.22%. At settled site 8, shortfall rose from 0.9 h/year with weather alone to 1.7 h/year bounded and 41.7 h/year expanded. These values replace the earlier fixed-weather simulation. They describe one development world and one load.

### Presentation through weather changes

The running local precipitation selects Marine or CoastalSnow visuals while the episode keeps its wind family. Thunder fades before the Clear stage. Extra rain follows episode strength over time and the visual intensity setting, reaching the approved 0.85 opacity at full effect. The Odyssey prefix now targets only `WeatherOverlay_SandHard.DrawOverlay`. It suppresses particles from the first scheduled Dust tick and tracks the outgoing transition per map. The replay checked suppression at 4,867 active and 656 outgoing samples. The two fresh desert peak frames showed no visible dots. All peak palettes, cloud weights, layer counts and default switches are unchanged.

## Sky colour parity, optional functional dimming & edge cases

Measured on site `3` (Marine over `Rain` at midday, identical camera/weather/hour) in `pickle-demvb2ee`. The last column checks only the sky target.

| Metric | 10g (off) | Colour-only | Colour + Dimming | Visual-off + Dimming |
|---|---:|---:|---:|---:|
| `CurSkyGlow` | `1.0000` | `1.0000` (Δ `0.0000`) | `0.8448` (−15.52%) | Lower than baseline |
| `CompPowerPlantSolar` output | `1700.00 W` | `1700.00 W` (Δ `0.00 W`) | `1436.16 W` (−15.52%) | — |
| Outdoor `GlowGrid` | `1.0000` | `1.0000` (Δ `0.0000`) | `0.8448` (−15.52%) | — |
| Indoor roofed `GlowGrid` | `0.3106` | — | `0.3106` (Δ `0.0000`) | — |

- **Heavier thunder rain trial (`HeavyRainTrialEnabled`):** boosts `RainyThunderstorm` ambient rain volume from `1.00` to `1.34` (+34%) and brightens rain overlay without changing `rainRate` or electrical fire risk; zero effect on `Marine` or when disabled.
- **Edge cases verified:** `Settled`/`Clear` never darkens; `GameCondition_Eclipse` preserves colour-only `CurSkyGlow` parity; Anomaly `GameCondition_GrayPall` immediately suppresses storm sky and wind; the original lightning check was inconclusive and is superseded by the midnight measurement below; 1× vs 3× game speed produces identical sky targets; active storm on site `3` produces zero bleed on site `1`; visual-off restores exact 10g sky.
- **Call cost & allocations (`CurrentSkyTarget`, 5,000 calls after 600 warmup calls):** `420.2 ns/call` dormant vs `557.2 ns/call` active (+137 ns/call, excluding overlay rendering), with **0 net extra allocations** (`400,040` vs `400,000` bytes from reflection boxing in the benchmark loop; pure `StormPresentation` verified 0 bytes allocated across 1,000 calls in `StormPresentationChecks`).

## Owner blind recognition test

- **Round 1 (`pickle-pktdy7o3`, invalidated):** Owner reported that stills looked alike and that the bottom-right weather label was visible. Inspection confirmed three harness bugs (`thunder` captured at `stage = 1` clearing stage so it was untinted; `ScreenshotModeHandler.Active` was off so HUD/labels/toasts leaked; single paused stills hid precipitation motion) plus overly subtle tints against RimWorld's already-grey `Rain` and tan `Sandstorm` overlays. Owner still singled out `squall` (`clip-14`) as the darkest rain still.
- **Round 2 (`pickle-tf9oppnx`, owner scored):** Separated all three intense rain storms (`monsoon`, `squall`, `thunder`) from both vanilla rain/thunder controls (**5/6 = 83%** rain storm-vs-ordinary; `marine` read as ordinary rain). Strict overall score was **6/13 (46%)** storm-vs-ordinary and **4/13 (31%)** exact family: all three snow clips read as light snow, both dust clips looked alike (and 11e dust was too yellow), and dry lightning/thunder clips missed lightning flashes in the 1.5 s loop.
- **Round 3 (`pickle-s6izjpw3`, owner scored):** Non-snow recognition jumped to **9/10 (90%) storm-vs-vanilla** (all 4 non-snow vanilla controls identified; `thunder`, `dry_lightning`, `marine`, `dust`, `squall` all separated cleanly; only `monsoon` read as normal rain). Snow still felt too light and `inland_snow` read darker rather than whiter; owner requested 2×/3× falling snow with whiter whiteout, darker reddish-brown `dust`, and heavier `monsoon`.
- **Round 4 (`pickle-j8cnk20r`, after 1 startup flake `pickle-hbyowvbw`):** Added stacked offset `WeatherOverlay_SnowHard` (2× `CoastalSnow`, 3× `InlandSnow`) and `WeatherOverlay_Rain` (2× `Monsoon`, `Thunder`/`Squall` heavy-rain) layers plus double whiteout/dust mist passes in [StormSkyPatch.cs](../src/Patches/StormSkyPatch.cs), flipped snow brightness so heavier snow gets whiter, shifted `Dust` to dark reddish-brown, and darkened `Monsoon`. Colour-only `CurSkyGlow` parity remains `0.0000` diff.
- **Round 5 (`pickle-gx21qck4`, owner approved rain/thunder/squall/marine/monsoon/dry lightning):** Owner confirmed non-snow/non-dust clips look great and ranked all three snow clips in exact order (`ctrl-snow` < `CoastalSnow` < `InlandSnow`), requesting even stronger `InlandSnow` whiteout and removing Odyssey's tiny white dots in `Dust` for a darker, sun-blocking Beijing-style dust storm.
- **Round 6 (`pickle-9nojvx06`):** Left all five approved families untouched. Boosted `InlandSnow` to **4× snow** + **3 mist passes** + `0.22` whiteout veil (`CoastalSnow` at 2× snow + 2 mist passes + `0.08` veil). Added dormant `WeatherWorker.DrawWeather` prefix in [StormSkyPatch.cs](../src/Patches/StormSkyPatch.cs) to suppress Odyssey's white-dot `Sandstorm` overlay during 11e `Dust` storms, replacing it with 3 dark dusty brown-umber haze passes + `0.40` sun-blocking veil + lamp glow pop (and `DimmingFloor = 0.55` when optional functional dimming is on; colour-only `CurSkyGlow` parity remains `0.0000` diff). Built side-by-side `.local/11e/compare-snow-dust.html` alongside `.local/11e/blind-review.html`.
- **Round 7 (`pickle-nne94g9h`):** Kept Round 6's Beijing dust lighting ("eerily accurate"), moved `ScreenVeil` strictly beneath world weather overlays (`AltitudeLayer.Weather.AltitudeFor() - 0.01f`), and brightened `Dust` `MistColor` to `(0.64, 0.50, 0.38)` so lighter billowing dust-smoke patches drift visibly across the dark storm (with zero white dots). Awaiting owner decision on whether to add an orange-tinted `Sandstorm` variant (`ExtremeDesert` vs unscheduled vanilla `Sandstorm` vs single Beijing `Dust` look).
- **Round 8 (`pickle-s90df9ho`):** Calibrated two dot-free biome variants under `StormType.Dust` directly to the owner's uploaded reference edits (`sandstorm.mp4` and `duststorm.mp4`), using a lighter `0.14–0.16` `ScreenVeil` + dual-contrast fast dark cloud troughs (`DarkCloudAlpha = 0.50–0.52`) + 2 bright billowing smoke passes:
  - `ExtremeDesert` **Sandstorm**: measured mean RGB `(0.280, 0.132, 0.051)` vs reference `(0.343, 0.184, 0.071)` (fiery burnt-orange/copper).
  - `Desert` **Dust storm**: measured mean RGB `(0.171, 0.146, 0.160)` vs reference `(0.260, 0.203, 0.223)` (cool dusty mauve-taupe).
- **Round 9 (`pickle-u4zom1o5`):** Fixed a shared-material overwrite bug in [StormSkyPatch.cs](../src/Patches/StormSkyPatch.cs) by cloning `worldOverlayMat` per overlay layer with distinct tiling scales, initial offsets and explicit weather altitudes (`baseAlt - 0.02`..`+ 0.032`). Stacked snow/rain layers are now genuinely staggered; however, vanilla `Weather/FogOverlayWorld` is inherently low-contrast/smooth and does not produce the chunky billowing clouds seen in Odyssey's `Sandstorm` or the owner's reference clips. Next option: either inspect Odyssey's `Sandstorm` `overlayClasses` to keep its cloud layer while suppressing only dots, or add one small seamless grayscale cloud texture under `Mod/Textures/`.
- **Round 10 (`pickle-vj3ui0iu`):** Inspected Odyssey's `WeatherOverlay_SandHard` and confirmed it splits `Weather/Sandstorm/CloudLayer` (billowing clouds at `0.04`/`0.08` pan speed) from `Weather/Sandstorm/ParticleLayer` (tiny white dots). Added `ClonedSandCloudOverlay` in [StormSkyPatch.cs](../src/Patches/StormSkyPatch.cs) (guarded by `ModsConfig.OdysseyActive`) to draw two cloned `CloudLayer` passes (dark troughs + bright puffs) while keeping `ParticleLayer` suppressed. Visual inspection of `f04` vs `f18` confirmed bold, fast-moving billowing clouds with zero white dots matching both `sandstorm.mp4` and `duststorm.mp4`.
- **Round 11 (`pickle-f7l97pab`):** Deepened `Sandstorm` and `Dust` cloud-layer contrast by drawing `sandCloudDark` (`0.92` alpha, near-black umber / charcoal-violet) **on top** of `sandCloudLight` (`0.52` alpha) and dropping flat `ScreenVeil` to `0.06` so dark cloud banks carve deep shadows across the drifting puffs.
- **Round 12 · 19 December 2026 · `pickle-f7ld40_p`**. The live material log confirmed that both `RainOverlay` (CloudLayer, queue 3201) and `FogOverlay` (3169) use `SrcAlpha OneMinusSrcAlpha` with depth writes off. RainOverlay doubles the sum of two tinted Perlin samples. Their original alpha weights were just 0.043 and 0.035. The two clones now use neutral texture tints with weights of 0.125 for shadows and 0.135 for puffs. Shadows draw at 3202. This keeps the original textures, motion and weather stencil. The shared material and all trial defaults are unchanged.
  - Both raw `f04` captures showed distinct cloud banks with no visible white particle dots. Colour-only glow difference was 0.0000. Review the [local comparison](../.local/11e/compare-snow-dust.html) for final visual acceptance.
  - Over the central 60% of each dimension, resized to 96 × 64 across all frames, Sandstorm mean RGB was (0.300, 0.181, 0.052) against (0.312, 0.165, 0.050) for the same reference crop. Dust was (0.225, 0.205, 0.223) against (0.236, 0.183, 0.189). Mean per-pixel temporal green-channel standard deviation on a 0–255 scale rose from 1.79 to 4.54 for Sandstorm (reference 4.53) and 1.42 to 2.97 for Dust (reference 4.99). Motion contrast improved, but the deepest troughs remain lighter than the references, especially in Dust.
- **Round 13 · 19 December 2026**. Raised each dark texture weight from 0.125 to 0.185 in both variants and deepened the Desert shadow tint to (0.010, 0.005, 0.015). The bright pass stays at 0.135. The owner approved both variants from the Round 13 screenshots in `.local/11e/round13/` after the windowed capture passed (`pickle-5dx9f458`, glow difference 0.0000). The video comparison still shows Round 12.
- **Compatible visual mods (owner decision, for 11i-1 Workshop text):** Keep Local Weather's default visuals lightweight and vanilla-asset-based (independently toggleable), and recommend players explore compatible visual rain mods (*Realistic Rain*, *Weather Reimagined*, *Weathering*) if they want extra shader flavour (puddles, splashes, 3D clouds).
- Open `.local/11e/blind-review.html` in a browser to review the **14 HUD-free 2-second looping clips** (9 colour-only storms + 5 vanilla 10g controls at 13:00). The answer key is stored separately in `.local/11e/answer-key.txt`. Site `7` (typhoons) visual checks repeat after 11g.

## Remaining 11e measurements · 19 December 2026

### Night and optional dimming

[Storm light steps](../tests/Pickle.Steps/StormLightSteps.cs) ran windowed on all DLCs (`pickle-byao1l73`) and Core (`pickle-mwwzsec_`). The local comparison is `.local/11e/night.html`. Each profile has a separate `light.json` and original PNGs. Both profiles passed all applicable checks. Core omits the Odyssey sand overlay.

- At local midnight all nine all-DLC variants and the seven Core variants preserved baseline glow (0.0000). The all-DLC frames show distinct blue thunder and purple squall, subtler green marine rain, bright inland snow with reduced ground contrast, and dark mauve and orange desert clouds. Inland snow is visibly brighter than the coastal version even at zero functional glow. Thunder and squall obscure fine detail. These are observations from paused captures with pinned peak weather, without retuning approved values.
- Under tinted Thunder, the live flash went from 0.0000 to 1.0000 on tick three and returned to 0.0000 after removal. The original check sampled a newly created flash at age zero. Both scenarios now use a strict increase.
- At site 3 the same solar panel supplied a fixed 900 W load and a half-full 600 Wd battery for six in-game hours starting in local hour 9. Peak Marine strength was pinned at 0.8. The test feeds solar output to the actual battery component each tick, including its charge efficiency and self-discharge, isolated from colony power demand. Both profiles produced the same results.

| Mode | Solar generation (Wd) | Final charge (Wd) | Outdoor light above 0.9 (ticks) | At or below 0.3 |
|---|---:|---:|---:|---:|
| Off | 425.00 | 398.42 | 15,000 | 0 |
| Colour only | 425.00 | 398.42 | 15,000 | 0 |
| Colour + dimming | 359.04 | 365.46 | 0 | 0 |

Colour alone preserved sky glow, solar watts and outdoor ground glow on every sampled tick. Dimming left 32.96 Wd less charge and moved outdoor light from overlit to lit. Ground glow measures available crop light. This experiment does not measure harvest yield or whole-colony blackouts.

### Weather rendering

The test timed the actual `DrawAllWeather` call including the overlay postfix. For each profile and weather it sampled 96 draws per mode in off/on/on/off order with eight warmup frames per block. Each frame figure is the median of eight 12-frame averages. The camera and clock stayed fixed. These CPU timings include the vanilla weather draw. Frame pacing near 60 Hz limits conclusions about GPU headroom and moving overlays at high simulation speeds.

| Profile and storm | Median draw off → on (µs) | On p95 (µs) | Frame off → on (ms) |
|---|---:|---:|---:|
| All DLCs · Thunder | 1.50 → 7.25 | 14.1 | 16.648 → 16.657 |
| All DLCs · InlandSnow | 2.30 → 19.80 | 29.9 | 16.678 → 16.669 |
| All DLCs · Dust | 5.20 → 17.85 | 29.6 | 16.672 → 16.676 |
| Core · Thunder | 1.70 → 4.65 | 14.5 | 16.661 → 16.669 |
| Core · InlandSnow | 2.40 → 20.35 | 33.3 | 16.667 → 16.665 |

### Live equipment and wind audit

[Equipment steps](../tests/Pickle.Steps/StormEquipmentSteps.cs) ran in the combined DBH and VFE Power profile (`pickle-x6uwele0`). At one coastal site each row uses the same buildings and fixed weather while changing the storm wind setting. The tuples give off / bounded / expanded. Values are rounded for display.

| Stage | VFE advanced turbine (W) | DBH pump capacity (L/day) |
|---|---:|---:|
| Settled · Clear | 2,864 / 2,434 / 2,434 | 1,102 / 936 / 936 |
| Squall · Rain | 4,296 / 4,296 / 5,757 | 1,652 / 1,652 / 2,214 |

Both consumers matched rated output times capped wind within 0.01. At wind 3.0 they capped at 7,800 W and 3,000 L/day. The regional factor already used the available upper bound at this site. The bound is relative to the game's unadjusted speed. The pump measurement is capacity. Water delivery and obstruction checks remain covered by Task 10e.

Codex reviewed the paired replay, turbine conversion, time units and battery calculation against the game and Task 10e. Recalculation from the saved nine-site JSON matched all 36 annual totals, 27 changes and 72 hour entries to displayed precision. All 36 quadrum sums matched annual values within rounding. Bounded wind relative to scheduled weather alone changed site 8 energy by −2.12%, −2.01%, −2.29% and −2.43% across local quadrums. At the eight stormier sites the corresponding changes ranged from 0.00% to +1.05%. This is an author audit of the corrected tests and table. Claude reviewed the runtime changes separately.

Windows is deferred to the release check by owner decision. Typhoon visuals follow 11g. [Gate D](archive/IMPLEMENTATION_PLAN_1.0.0.md#gate-d-storms) chose the full storm wind range, with storm colours, heavier thunder rain and dimming on by default.
