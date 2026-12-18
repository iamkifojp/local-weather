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

> **19 December review · Superseded for Gate D.** The following historical simulation uses a constant neutral-weather control, separate regional and storm bounds, a 2,300 W turbine cap and a 600 Wh battery. Vanilla peaks at 3,450 W and stores 600 Wd per battery. The 10g deltas and shortfall estimates require a corrected comparison. See the [11e review](../IMPLEMENTATION_PLAN.md#review-11e).

Measured on `local-weather-11-dev` (`all-dlcs`, `pickle-pktdy7o3`, 250-tick intervals, 2,300 W turbine cap at `1.5`, 600 Wh battery, 900 W load, `0.15` low-output threshold, Task 10 Balanced `k = 0.10`). All six southern roles (`1, 2, 3, 4a, 4b, 8`) are included directly.

| Code | Role | S? | 10g Wh/yr | 11d Weather-only (Δ%) | 11e Bounded (Δ% vs 11d) | 11e Expanded (Δ% vs 11d) | Max Low (h) 10g→Exp | Shortfall h/yr 10g→11d→Exp |
|---|---|---|---:|---:|---:|---:|---:|---:|
| `1` | `afternoon_thunder` | Yes | 1161.0k | 1319.1k (+13.62%) | 1319.5k (+0.03%) | 1319.6k (+0.03%) | 9.1→9.1 | 710→632→632 |
| `2` | `rainy_season` | Yes | 1231.3k | 1292.8k (+4.99%) | 1303.0k (+0.79%) | 1303.9k (+0.86%) | 9.1→9.1 | 655→618→615 |
| `3` | `grey_windy_rain` | Yes | 1314.5k | 1383.1k (+5.22%) | 1394.3k (+0.81%) | 1396.9k (+0.99%) | 8.8→8.8 | 574→544→541 |
| `4a` | `snowy_windward_coast` | Yes | 1290.1k | 1341.5k (+3.99%) | 1351.0k (+0.71%) | 1352.4k (+0.81%) | 8.9→8.9 | 600→572→568 |
| `4b` | `cold_blizzard` | Yes | 1220.8k | 1293.7k (+5.98%) | 1304.9k (+0.86%) | 1313.8k (+1.56%) | 8.9→8.9 | 647→610→605 |
| `5` | `dry_thunder` | No | 1191.3k | 1233.5k (+3.55%) | 1233.6k (+0.01%) | 1233.7k (+0.02%) | 8.9→8.9 | 684→668→668 |
| `6` | `dust_storm` | No | 1223.6k | 1297.8k (+6.06%) | 1298.0k (+0.02%) | 1298.2k (+0.03%) | 9.2→9.2 | 651→626→626 |
| `7` | `typhoon` | No | 1288.0k | 1372.2k (+6.54%) | 1374.9k (+0.19%) | 1375.0k (+0.20%) | 9.2→8.9 | 598→561→560 |
| `8` | `settled_weather` | Yes | 1147.6k | 1147.6k (+0.00%) | 1096.9k (−4.42%) | 1071.2k (−6.66%) | 9.3→9.3 | 714→714→784 |

**Key findings for Gate D:**
- Weather-only wind from 11d scheduled storms already raises annual turbine output by **+3.55% to +13.62%** on stormy sites because RimWorld's storm `WeatherDef`s carry `windSpeedFactor = 1.5` (and `windSpeedOffset = 1.25` for thunder, sandstorm and blizzard).
- Extra storm gusts add only **+0.02% to +1.56%** above 11d weather-only because turbines already saturate at `1.5`. Live `BaseWindSpeedAt` stayed inside `[0.04, 2.0]`, and `core-fresh | wind-hook.feature` passed 2/2.
- Settled lulls at site `8` reduce annual turbine output by **−4.42%** (bounded to Task 10 `±10%`) or **−6.66%** (expanded `0.85×`), raising battery shortfall from `714` to `784 h/yr` while keeping max low-output spell at `9.3 h`.

## Sky colour parity, optional functional dimming & edge cases

Measured on site `3` (`Rain` at midday 12:00, identical camera/weather/hour) in `pickle-pktdy7o3`:

| Metric | 10g (off) | Colour-only | Colour + Dimming | Visual-off + Dimming |
|---|---:|---:|---:|---:|
| `CurSkyGlow` | `1.0000` | `1.0000` (Δ `0.0000`) | `0.8836` (−11.64%) | `0.8836` (−11.64%) |
| `CompPowerPlantSolar` output | `1700.00 W` | `1700.00 W` (Δ `0.00 W`) | `1502.12 W` (−11.64%) | `1502.12 W` (−11.64%) |
| Outdoor `GlowGrid` | `1.0000` | `1.0000` (Δ `0.0000`) | `0.8836` (−11.64%) | `0.8836` (−11.64%) |
| Indoor roofed `GlowGrid` | `0.0000` | `0.0000` (Δ `0.0000`) | `0.0000` (Δ `0.0000`) | `0.0000` (Δ `0.0000`) |

- **Heavier thunder rain trial (`HeavyRainTrialEnabled`):** boosts `RainyThunderstorm` ambient rain volume from `1.00` to `1.34` (+34%) and brightens rain overlay without changing `rainRate` or electrical fire risk; zero effect on `Marine` or when disabled.
- **Edge cases verified:** `Settled`/`Clear` never darkens; `GameCondition_Eclipse` preserves colour-only `CurSkyGlow` parity; Anomaly `GameCondition_GrayPall` immediately suppresses storm sky and wind; the lightning check permits unchanged glow (Round 13 measured 1.0 before and after); 1× vs 3× game speed produces identical sky targets; active storm on site `3` produces zero bleed on site `1`; visual-off restores exact 10g sky.
- **Call cost & allocations (`CurrentSkyTarget`, 5,000 calls after 600-tick warmup):** `1009.2 ns/call` dormant vs `1323.9 ns/call` active (+314.7 ns/call, ~0.3 µs/frame), with **0 net extra allocations** (`400,040` vs `400,000` bytes from reflection boxing in the benchmark loop; pure `StormPresentation` verified 0 bytes allocated across 1,000 calls in `StormPresentationChecks`).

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

## Not tested in this pass

- Live DBH wind pump and VFE Power advanced turbine run (deferred to avoid extra launch scope; downstream `BaseWindSpeedAt` contract is unchanged and already verified in 10e/10g and `wind-hook.feature`).
- Core-only sky run, typhoon site `7` visuals (after 11g), Windows, and full test suite.
