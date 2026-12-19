# Combined hazards and two-type tornado review · Task 11g-3 · 19 December 2026

RimWorld `1.7.5041 rev1065` (macOS arm64, windowed `1600×900`), Harmony `3.0.5.0`, Planetsmith `2.3.1`, Planetsmith - Settlements Addon `1.0.1` (`3856908241`), all five DLCs active, development world `local-weather-11-dev` (`50%` coverage, seed `5122`). Holdout world `local-weather-11-confirm` was **not touched**. All trial switches remain **off by default**.

## 1. Two-Type Tornado System (Owner Decision, 19 December 2026)

Implemented statelessly in RimWorld's saved `Tornado.direction` field (zero new save data, zero Def edits, safe mod removal). Vanilla tornadoes return `true` immediately from every prefix in `TornadoPatch.cs` and remain completely untouched.

| Type | Heading mark | Close / Far radius | Visual scale | Duration (ticks) | Bursts / storm | Motion | Damage multiplier (`k`) |
|---|---|---|---:|---|---|---|---:|
| **Typhoon spin-up** (T0–T3) | `72,000 + tier × 7,200` | `2.2–2.6` / `4.5–5.5` | `0.52×–0.62×` | `900–2,400` | `1–4` spaced slots (skips Eye) | Straight line aligned to cyclonic typhoon wind (flips across Eye), ±4° sway | `0.75–1.35×` |
| **Original vanilla** | `< 36,000` | `4.2` / `10.0` | `1.00×` | `2,700–10,080` | — | Wandering noise | `1.00×` |
| **Mid-latitude supercell** (T0–T3) | `144,000 + tier × 7,200` | `4.5–6.0` / `10.0–13.0` | `1.07×–1.43×` | `3,600–10,080` | At most `1` per severe continental `Squall` | Wandering noise | `1.00–1.08×` |

**Mid-latitude supercell climate potential (`TornadoProfile.SupercellPotential`):** derived from upper-level westerly wind shear (`RegionalWind.BeltScore`, `25°–55°`), moisture fuel (`Moisture ≥ 0.65`), continental air-mass clash (`Continentality ≥ 0.45` and `Summer − Winter ≥ 22 °C`), and flat/open terrain (`Flat = 1.0`, `SmallHills = 0.75`, `LargeHills/Mountainous = 0.0`). Zero on tropics, poles, coasts, deserts, and mountains.

**Six 11g-2 tornado review fixes applied:**
1. Damage-radius clearance uses each tornado's own `CloseRadius` disk (`GenRadial.NumCellsInRadius`).
2. Eye-storm typhoon slots exclude the Eye (`Stage 2`, `7–9 h`): slot 0 at `5.75 h`, slots 1–3 at `9.5 / 10.5 / 11.25 h` in `Stage 3`.
3. `map.IsPlayerHome` guard on auto-spawning.
4. Tiny-map guard in `TrySpawn` (`minDim < 2 × clearance + 4`).
5. Heading re-normalization in `Steer` (on turns and when drifting past `baseMark − 360` / `+ 720`).
6. Mid-tornado toggle-off safety: `StormStagePatch.BeforeDecision` still calls `SafeTickTornado(allowSpawn: false)` when `TyphoonTornado.HasAny(map)` so already-spawned marked tornadoes fade out within 2 seconds.

**Mountain avoidance (owner confirmed):** active for both types (`center over mountain = 0` across `187,044` swept points on a `48%` mountain map; `shortLived(<500) = 0`; `headingBad = 0`; vanilla control spent `2,388` ticks over mountain). `own-disk mountain ticks = 333` (transient edge grazing before a turn clears the full disk).

### Direct-Hit Wall, Door, and Roof Calibration (`pickle-5upo6gvj`)

Deterministic centerline pass across roofed test lanes covering every vanilla stone wall type (`.local/11g-typhoon/tornado-wall-calibration.json`):

| Type | Roofs torn | Wood Door (`104`) | Wood Wall (`195`) | Steel (`300`) | Marble (`360`) | Slate (`390`) | Sandstone (`420`) | Limestone (`465`) | Granite (`510`) |
|---|---:|---|---|---|---|---|---|---|---|
| **Typhoon Peak (T3)** `R=2.6, k=1.35` | `169/169` | **DESTROYED** | **DESTROYED** | `32/300` | **`67/360`** | **`132/390`** | **`161/420`** | **`172/465`** | **`246/510`** |
| **Original Vanilla** `R=4.2, k=1.00` | `169/169` | DESTROYED | DESTROYED | DESTROYED | `38/360` | `73/390` | `98/420` | `142/465` | `195/510` |
| **Supercell Peak (T3)** `R=6.0, k=1.08` | `169/169` | **DESTROYED** | **DESTROYED** | **DESTROYED** | **DESTROYED** | **DESTROYED** | **DESTROYED** | **DESTROYED** | **`52/510`** |

### Map-Size Damage Comparison (`pickle-5upo6gvj`, `.local/11g-typhoon/tornado-11g3.json`)

| Map size | Type | Material | Trials | Hit base | Mean wall HP lost | Worst hit | Hurt | Dead |
|---|---|---|---:|---:|---:|---:|---:|---:|
| `250×250` | Typhoon T3 (1 burst) | Wood | 12 | `6/12` | `0.1%` | `0.2%` | `0/60` | `0` |
| `250×250` | Typhoon T3 (1 burst) | Granite | 8 | `4/8` | `0.0%` | `0.1%` | `0/40` | `0` |
| `250×250` | Supercell T3 | Wood | 12 | `6/12` | `1.1%` | `12.1%` | `5/60` | `2` |
| `250×250` | Supercell T3 | Granite | 8 | `6/8` | `7.0%` | `29.6%` | `0/40` | `0` |
| `75×75` | Typhoon T3 (1 burst) | Wood | 12 | `10/12` | `3.1%` | `11.3%` | `0/60` | `0` |
| `75×75` | Supercell T3 | Wood | 12 | `12/12` | `22.1%` | `77.9%` | `15/60` | `4` |

## 2. Combined Hazards Matrix (`pickle-cw6gl7xr`, `.local/11g-3/combined-hazards.json`)

All **3/3** scenarios passed (`exit 0`, zero errors, zero skips, zero flakes). Uses a reversible test-only Harmony harness implementing the Gate A proportional temperature model (`m = (0.60 + 0.40 × Inland) × (0.65 + 0.95 × clamp((|Belt| − 20)/30, 0, 1))`).

- **JIT-inlining check (for 11i-1):** `TileTemperaturesComp.CachedTileTemperatureData.OffsetFromDailyRandomVariation(int)` was **not inlined** (`patched=True, calls=2` live). No fallback patch is required.

### Group 1 — Temperature Stacking & Untouched Sources

Exclusivity verified on 1.7.5041 defs: `HeatWave` excludes `ColdSnap` and `VolcanicWinter`; `ColdSnap` and `VolcanicWinter` **can coexist**.

**Naturally legal (`ColdSnap + VolcanicWinter`):**

| Site | `m` | Vanilla `CS+VW` | Prop `ColdSnap` | Prop `VolcanicWinter` | Prop `CS+VW` |
|---|---:|---:|---:|---:|---:|
| `4b` (Tundra inland) | `1.60` | `−27.0 °C` | `−18.8 °C` | `−6.6 °C` | **`−25.4 °C`** |
| `4a` (Boreal coast) | `0.99` | `−27.0 °C` | `−11.7 °C` | `−4.1 °C` | `−15.8 °C` |
| `3` (Temp. coast) | `0.93` | `−27.0 °C` | `−11.0 °C` | `−3.8 °C` | `−14.8 °C` |
| `2` (Temp. swamp) | `0.62` | `−27.0 °C` | `−7.3 °C` | `−2.6 °C` | `−9.8 °C` |
| `8` (Temp. inland) | `0.65` | `−27.0 °C` | `−7.6 °C` | `−2.7 °C` | `−10.3 °C` |

**Forced probes (untouched sources verified at `1.0×`):**
- `ColdSnap + DeepFreeze` (Odyssey, strict def check): `DeepFreeze = −20.00 °C`, prop `ColdSnap = −18.82 °C`, total `−38.82 °C` (vanilla `−40.00 °C`).
- `ColdSnap + ClimateAdjustment`: `−18.82 + −10.00 = −28.82 °C`.
- `HeatWave + ClimateAdjustment`: `+16.00 + −10.00 = +6.00 °C`.
- `ColdSnap + ClimateCycle`: `−18.82 + −19.45 = −38.27 °C`.
- `HeatWave + ClimateCycle`: `+16.00 + −19.45 = −3.45 °C`.
- `HeatWave + UnnaturalHeat`: `+16.00 + +20.00 = +36.00 °C`.
- `HeatWave + HeatVentHeat`: `+16.00 + +15.00 = +31.00 °C`.
- **Quest parity (`4b`):** quest-tagged `ColdSnap` (`−18.82 °C`) matched storyteller `ColdSnap` (`−18.82 °C`).

**Prepared vs. unprepared cold survival at `4b` (`ColdSnap + VolcanicWinter + Blizzard`, 48 h, `minOut = −30.4 °C`):**
- Unprepared (wood room, no heat, shirt/pants): `minIndoor = −28.7 °C`, max hypothermia `1.00`, **`3/3` dead**.
- Prepared (granite room, 2 heaters, wind turbine + battery, parka/tuque): `minIndoor = −25.6 °C` (heaters drew from turbine/battery, `99%` battery left), max hypothermia `0.00`, **`0/3` downed or dead**.

### Group 2 — Rain Vetoes

- Odyssey **`Drought`** held back scheduled `Monsoon` (site `2`) cleanly and rejoined to the exact remaining `segment.End` once ended. `Dust` (site `6`) ran normally during `Drought` (non-rain stage unaffected).
- **`Flashstorm`** (`preventRain = True`): post-flashstorm `ticksWhenRainAllowedAgain` lockout held back scheduled `Monsoon` cleanly and rejoined once the lockout expired.

### Group 3 — Forced Weather

All four active forced-weather conditions (`BloodRain`, `DeathPall`, `UnnaturalDarkness`, `WeatherController`; `ForceWeather` is not a separate def name in 1.7.5041) forced weather cleanly, suppressed `TryGetActiveEffect` (`yielded = True`), and rejoined the scheduled `Typhoon` `TorrentialRain` stage cleanly once ended.

### Group 4 — Sky-Only Conditions

Checked `Eclipse`, `Aurora`, `ToxicFallout`, `VolcanicWinter`, `VolcanicAsh`, and `NoxiousHaze` across `Thunder`, `Marine`, `InlandSnow`, `Dust`, and `Typhoon`:
- **Colour-only mode:** **`0.0000` `CurSkyGlow` and solar diff** across all 30 storm × condition pairs.
- `Eclipse` and `VolcanicAsh` already set vanilla `CurSkyGlow` to `0.00` (below both `0.51` plant cutoff and `0.25` readability).
- **Measurement note:** `EffectOverride` did not trigger live `dimmedGlow` reduction during the static midday snapshot (`TryGetActiveEffect` gates on `state.Running`). A live dimmed battery-drain check with `ToxicFallout` / `VolcanicWinter` / `NoxiousHaze` remains open for `11i-1` / `11j` if desired.

### Group 5 — Storms + Temperature Incidents & Wind Power

- `site 8` `Settled + HeatWave` (`dim = False`, 24 h): `max = 31.9 °C`, turbine `25,456 Wh`.
- `site 6` `Dust + HeatWave` (24 h): `max = 39.6–40.0 °C`, turbine `77,288–80,024 Wh`.
- **Measurement note:** standalone test `SolarGenerator` was un-wired to a power net, so `DesiredPowerOutput` reported `0 Wh`; wind output and outdoor temperature were measured directly.

### Group 6 — Thunder Fire Losses (20 strikes / trial × 5 trials)

| Site | Weather | Peak fires | Remaining fires (end) | Walls burned |
|---|---|---:|---:|---:|
| `2` | `RainyThunderstorm` (wet) | `42` | `129` | `0/120` |
| `7` | `RainyThunderstorm` (wet) | `29` | `90` | `0/120` |
| `5` | `DryThunderstorm` (dry control) | `24` | `118` | `0/120` |

Wood walls did not finish burning down within the 500-tick post-strike window in any arm.

## 3. Owner Decisions Before 11h Freeze

1. **Typhoon tornado mountain rule:** Confirm whether typhoon tornadoes should keep steering around mountains (`center = 0`, matching Decision 7) or literally cross mountains.
2. **Typhoon burst counts & supercell chance:** Current trial values are `1–4` narrow typhoon bursts per core (`R=2.2–2.6`) and `SupercellChance = 0.22 × potential × strength` on flat/small-hill continental `Squalls` (`R=4.5–6.0`). Confirm whether to freeze these for `11h` or adjust.
3. **Very small (`75×75`) maps:** Supercell T3 killed `13/60` colonists on `75×75` (vs `3/60` on `250×250`), while Typhoon T3 caused `0/60` deaths on both sizes. Confirm whether to keep full severity on tiny maps or add a small-map option.
4. **Comparison screenshots:** `.local/11g-typhoon/shots/tornado-{compare-3up,typhoon,original,midlat}.png` captured at `1600×900` midday on a flat map for owner visual review.
