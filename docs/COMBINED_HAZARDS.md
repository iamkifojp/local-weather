# Combined hazards and two-type tornado review · Task 11g-3 · 19 December 2026

RimWorld `1.7.5041 rev1065` (macOS arm64, windowed `1600×900`), Harmony `3.0.5.0`, Planetsmith `2.3.1`, Planetsmith - Settlements Addon `1.0.1` (`3856908241`), all five DLCs active, development world `local-weather-11-dev` (`50%` coverage, seed `5122`). Holdout world `local-weather-11-confirm` was **not touched**. All trial switches remain **off by default**.

> Typhoon counts and typhoon damage below predate the [1–10 rule](archive/IMPLEMENTATION_PLAN_1.0.0.md#typhoon-count-11g3), which replaces the burst slots and their frequency.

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

**Mountain avoidance (owner confirmed):** active for both types.
- **Typhoon T2 sweep (`pickle-yjvq39g7`):** `center over mountain = 0` across `187,044` swept points on a `48%` mountain map (`24/24` spawned, `shortLived(<500) = 0`, `headingBad = 0`, `own-disk mountain ticks = 448`, vanilla control spent `4,000` ticks over mountain).
- **Supercell live auto-spawn & SmallHills steering (`pickle-yjvq39g7`):** `SupercellPotential(mountainMap) == 0.0`. On `SmallHills` mid-latitude tile `91260` (`rock = 5.9%`, `potential = 0.750`), a `T3` supercell auto-spawned on its own at the squall hour (`EpisodeStart + 1 h`), faded cleanly when the squall ended, and across a `12`-supercell (`6 T2 / 6 T3`) steering sweep logged `center over mountain = 0`, `own-disk mountain ticks = 11`, `headingBad = 0` across `215,444` swept points.

**How often tornadoes come** (calculated from saved worlds before live weather vetoes, from [11g-3 review](archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11g3)):

| Type | Where | How often |
|---|---|---|
| Supercell | `8–9%` of land on two worlds, `22%` on the southern one (all land treated as flat, upper limit) | One per `5–6` years on a typical such tile, one per `3` years on the worst (`~18%` peak tier) |
| Typhoon | East coasts, belt `20–30°` | `0.4–1.1` a year |
| Typhoon | East coasts, belt `30–36°` | `0.1–0.6` a year |

About half of typhoon cores (`45–66%`) now bring at least one tornado, against `~35%` at Gate E.

### Direct-Hit Wall, Door, and Roof Calibration (`pickle-yjvq39g7`)

Deterministic centerline pass across roofed test lanes covering every vanilla stone wall type (`.local/11g-typhoon/tornado-wall-calibration.json`):

| Type | Roofs torn | Wood Door (`104`) | Wood Wall (`195`) | Steel (`300`) | Marble (`360`) | Slate (`390`) | Sandstone (`420`) | Limestone (`465`) | Granite (`510`) |
|---|---:|---|---|---|---|---|---|---|---|
| **Typhoon Peak (T3)** `R=2.6, k=1.35` | `169/169` | **DESTROYED** | **DESTROYED** | `39/300` | **`90/360`** | **`127/390`** | **`141/420`** | **`209/465`** | **`255/510`** |
| **Original Vanilla** `R=4.2, k=1.00` | `169/169` | DESTROYED | DESTROYED | DESTROYED | `54/360` | `59/390` | `104/420` | `143/465` | `194/510` |
| **Supercell Peak (T3)** `R=6.0, k=1.08` | `169/169` | **DESTROYED** | **DESTROYED** | **DESTROYED** | **DESTROYED** | **DESTROYED** | **DESTROYED** | **DESTROYED** | **`40/510`** |

*(A granite wall survives a single centerline pass; wandering trials that cross or linger over the same wall can still collapse granite.)*

### Map-Size Damage Comparison with Paired Controls (`pickle-yjvq39g7`, `.local/11g-typhoon/tornado-11g3.json`)

Base rebuilding now clears roofs and `roofCollapseBuffer` before removing walls, eliminating the false `torn=6` roof-collapse hits seen in earlier files. Every trial ran beside a paired **no-tornado control** during the same storm. Across all **64 paired controls**, `gone=0`, `torn=0`, `hurt=0`, and `dead=0` (`0/64` non-lightning hits; control mean wall HP loss was `0.00%–0.27%` across all 6 arms). Wood-wall controls occasionally logged `lost=79–636 HP` from natural `RainyThunderstorm` lightning strikes (`0` on both granite arms). Typhoon arms run a **full 5-hour core** (`Strength = 1.0`, `4` burst slots). In `250×250 Typhoon T3 wood`, `2/12` trials were actual tornado hits (`torn > 0`, mean `2.25%`) and `1/12` (trial 1) was a lightning-only hit (`lost = 167 HP, torn = 0, gone = 0`).

| Map size | Type | Material | Trials | Hit base | Mean bursts (max) | Mean wall HP lost | Worst hit | Hurt | Dead | Ctrl lightning hits (`torn=0`) |
|---|---|---|---:|---:|---:|---:|---:|---:|---:|---:|
| `250×250` | Typhoon T3 (full 5 h core) | Wood | 12 | `3/12` | `3.33 (4)` | `2.3%` | `15.1%` | `4/60` | `1` | `1/12` |
| `250×250` | Typhoon T3 (full 5 h core) | Granite | 8 | `1/8` | `3.38 (4)` | `0.2%` | `1.8%` | `0/40` | `0` | `0/8` |
| `250×250` | Supercell T3 | Wood | 12 | `1/12` | `1.00 (1)` | `4.7%` | `55.9%` | `4/60` | `0` | `1/12` |
| `250×250` | Supercell T3 | Granite | 8 | `2/8` | `1.00 (1)` | `6.9%` | `37.1%` | `4/40` | `0` | `0/8` |
| `75×75` | Typhoon T3 (full 5 h core) | Wood | 12 | `12/12` | `3.67 (4)` | `11.7%` | `28.8%` | `2/60` | `1` | `7/12` |
| `75×75` | Supercell T3 | Wood | 12 | `11/12` | `1.00 (1)` | `13.4%` | `41.4%` | `20/60` | `12` | `3/12` |

## 2. Combined Hazards Matrix (`pickle-zvu0rnj_`, `.local/11g-3/combined-hazards.json`)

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

### Group 4 — Sky-Only Conditions (`pickle-zvu0rnj_`)

Checked `Eclipse`, `Aurora`, `ToxicFallout`, `VolcanicWinter`, `VolcanicAsh`, and `NoxiousHaze` across `Thunder`, `Marine`, `InlandSnow`, `Dust`, and `Typhoon`. Dynamic `PinVisual` kept every pinned storm active at peak during measurement (`TryGetEffect` true, `BlendWeight > 0.3`, `GlowMultiplier < 0.99`, and solar wattage sign corrected):
- **Colour-only mode:** **`0.0000` `CurSkyGlow` diff** across all 30 storm × condition pairs.
- **Dimming mode:** reduced `CurSkyGlow` and `SolarGenerator.DesiredPowerOutput` whenever baseline `controlGlow > 0.05`.
- `Eclipse` and `VolcanicAsh` already set vanilla `CurSkyGlow` to `0.00` (below both `0.51` plant cutoff and `0.25` readability).
- `Dust + NoxiousHaze` and `Typhoon + NoxiousHaze`: glow dropped from **`0.73` → `0.51`**, solar from **`1,232 W` → `859 W`** (at/below the `0.51` plant cutoff).

### Group 5 — Storms + Temperature Incidents & Power (`pickle-zvu0rnj_`, 24 h)

Matched 2×2 controls with dynamic `PinVisual` (`active=240/240` sampled ticks on every storm arm, `0/240` on clear controls) and corrected solar output sign:

| Site | Condition | Storm active | Max outdoor °C | Solar (Wh) | Turbine (Wh) |
|---|---|---:|---:|---:|---:|
| `8` | `Settled` control (no HW) | `240/240` | `25.4 °C` | `23,854` | `27,538` |
| `8` | `Settled + HeatWave` | `240/240` | `30.3 °C` | `23,852` | `17,824` |
| `6` | `Clear` control (no storm, no HW) | `0/240` | `33.7 °C` | `22,203` | `24,608` |
| `6` | `Clear + HeatWave` (no storm) | `0/240` | `38.3 °C` | `22,223` | `37,969` |
| `6` | `Dust` (dim ON, no HW) | `240/240` | `32.9 °C` | `12,463` (`−44%`) | `78,369` |
| `6` | `Dust` (dim OFF) `+ HeatWave` | `240/240` | `40.2 °C` | `22,285` | `78,874` |
| `6` | `Dust` (dim ON) `+ HeatWave` | `240/240` | `41.5 °C` | `12,505` (`−44%`) | `81,157` |

### Group 6 — Thunder Fire Losses: Ordinary vs. Added Rates (`pickle-zvu0rnj_`)

Paired-seed comparison using rates from [STORM_SCHEDULE.md#storm-thunder](STORM_SCHEDULE.md#storm-thunder) (`~2` strikes/h, `1,250`-tick spacing, `2,500`-tick post-strike burn, `7×7` wood shed with `WoodLog` stacks as fuel, `5` trials each):

| Site | Arm | Strikes | Peak fires | Remaining fires | Burned walls | Burned fuel |
|---|---|---:|---:|---:|---:|---:|
| `2` | `RainyThunderstorm` (ordinary) | `14` | `98` | `108` | `26/120` | `19/60` |
| `2` | `RainyThunderstorm` (added, `+11`) | `25` | `74` | `86` | `20/120` (`−6`) | `36/60` (`+17`) |
| `7` | `RainyThunderstorm` (ordinary) | `24` | `36` | `56` | `8/120` | `27/60` |
| `7` | `RainyThunderstorm` (added, `+2`) | `26` | `267` | `19` | `20/120` (`+12`) | `28/60` (`+1`) |
| `5` | `DryThunderstorm` (dry control) | `14` | `40` | `4` | **`120/120`** | **`65/65`** |

Rain cuts fire losses heavily compared to the dry control (total loss at `14` strikes). The wet arms show no clear trend: at Site `2` added thunder burned more fuel but fewer walls, and at Site `7` two more strikes gave more burned walls, so chance outweighs the strike count here. Every strike was aimed at one open `7×7` shed. In play the extra 8–12 strikes a year fall on random unroofed cells of the whole map, about `0.3` a year on an area the size of the tornado test base (`46×32` on a `250×250` map). Site `7` used `+2` strikes, not its full `+8` a year.

## 3. Owner Decisions Before 11h Freeze

1. **Typhoon burst counts & supercell chance:** Current trial values are `1–4` narrow typhoon bursts per core (`R=2.2–2.6`; full 5 h cores averaged `3.33–3.67` bursts) and `SupercellChance = 0.22 × potential × strength` on flat/small-hill continental `Squalls` (`R=4.5–6.0`). Confirm whether to freeze these for `11h` or adjust.
2. **Very small (`75×75`) maps:** In the clean full-core run (`pickle-yjvq39g7`), Supercell T3 killed `12/60` colonists on `75×75` (vs. `0/60` on `250×250`), while Typhoon T3 killed `1/60` on `75×75` (and `1/60` on `250×250`). Confirm whether to keep full severity on tiny maps or add a small-map option.
3. **Comparison screenshots:** `.local/11g-typhoon/shots/tornado-{compare-3up,typhoon,original,midlat}.png` captured at `1600×900` midday on a flat map (visual scales `0.62×` / `1.00×` / `1.43×` accepted by owner; mountains settled: both types avoid mountains).
