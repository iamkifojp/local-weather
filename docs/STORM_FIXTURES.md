# Storm development fixtures, reservation and baselines · 11a-3 · 18 December 2026

RimWorld `1.7.5041 rev1065` (macOS arm64, windowed), Harmony `3.0.5.0`, Planetsmith `2.3.1`, Planetsmith - Settlements Addon `1.0.1` (`3856908241`), RimLogging, Pickle and Local Weather (`d4c0772` runtime unchanged; zero `src/` edits). Evidence comes from [storm-fixtures.feature](../Mod/Pickle/Features/storm-fixtures.feature), [storm-fixtures-absent.feature](../tests/ConsumerSmoke/Mod/Pickle/Features/storm-fixtures-absent.feature), [StormFixtureBaseline.cs](../tests/ReleaseChecks/StormFixtureBaseline.cs), [analyze_storm_fixtures.py](../tests/ReleaseChecks/analyze_storm_fixtures.py), and [test_storm_fixtures.py](../tests/ReleaseChecks/test_storm_fixtures.py).

## Development world and reserved confirmation world

| World | Seed | Coverage | Rainfall / Temp / Pop / Landmarks | Planetsmith settings | Worldgen RNG seed | Status |
|---|---|---:|---|---|---|---|
| **Development** | `local-weather-11-dev` | `50%` (`0.5f`) | Normal / Normal / Normal / Normal | Default `PlanetsmithWorldSettings` | `5122` | Active (9 fixtures locked below) |
| **Confirmation (reserved)** | `local-weather-11-confirm` | `50%` (`0.5f`) | Normal / Normal / Normal / Normal | Default `PlanetsmithWorldSettings` | `5122` | **Untouched — withheld until 11h** |

`local-weather-parity-beta` (30%) and `local-weather-11-dev` (30%) had `0` strict candidates for role `2` (`rainy_season`: southern hemisphere + river + adjacent ocean + `TorrentialRain` biome + monsoon ≥ 0.35) due to sparse southern-hemisphere land at 30% coverage. Stepping to `50%` (`0.5f`) on `local-weather-11-dev` yielded strict candidates for all nine roles (6 southern, 3 northern) with 154,787 land tiles (139,511 passing common filters).

Reusable 9-colony absent saves (safe to load in both Absent and Present profiles in 11c–11g) were saved to `.local/11a/saves/lw-11a-dev-all-dlcs.rws` and `.local/11a/saves/lw-11a-dev-core.rws`.

## Fixed site-selection rules

Applied deterministically in [StormFixtureSteps.cs](../tests/Pickle.Steps/StormFixtureSteps.cs) on `all-dlcs` before any tuning, using **saved-precision (half-float quantized) Planetsmith cache fields and `StormTrack`** so selection is invariant across save/reload. Tie-break is always lowest `tileId`. NPC settlement placement is never used to assign or score weather.

- **Common filter:** `!WaterCovered`, `PrimaryBiome != null`, `TileFinder.IsValidTileForNewSettlement(tile)`, `ClimateFields.All` available, zero permanent game-condition mutators (`additionalGameConditions.Count == 0`, required for `TileRain.ForTile`), and zero weather-frequency mutators (`weathersToAffect.Count == 0`).
- **Pick order (scarcest first, distinct tiles):** `2 → 7 → 4b → 3 → 4a → 6 → 1 → 5 → 8`.
- **Hemisphere guarantee (`≥ 3` southern roles including `2`):** If fewer than 3 selected sites have `latitude < 0`, re-select from the southern-only subset in priority order `3, 6, 8, 5, 1, 4a, 4b, 7` until `≥ 3` are southern. On `local-weather-11-dev` (50%), 6 roles (`1, 2, 3, 4a, 4b, 8`) were naturally southern without forcing.

| Role | Pool (South) | Hard constraints (saved-precision) | Deterministic score |
|---|---:|---|---|
| `1` · Afternoon thunderstorms | 29,179 (14,378) | `|lat| ≤ 23.5°`, `mean ≥ 20 °C`, `winterMin ≥ 12 °C`, `rain ≥ 1200 mm`, `aridity ≥ 0.8`, `monsoonShare ≤ 0.35`, `RainyThunderstorm` eligible | `mean/30 + min(aridity, 2)·0.5 + 0.5 (TropicalRainforest/Swamp)` |
| `2` · Rainy season | 6 (6) | `lat < 0`, river, adjacent `Ocean`, `TorrentialRain` + `Rain` + `FoggyRain` eligible, `TropicalRainforest`/`TropicalSwamp`/`TemperateSwamp`, `winterMin ≥ 5 °C`, `monsoonShare ≥ 0.35` | `monsoonShare·2 + min(rain/2500, 1)` |
| `3` · Grey, windy rain | 375 (218) | `|beltLat| ∈ [35°, 60°]`, upwind `Ocean` (not `SeaIce`), `fromHeading ∈ [180°, 360°]`, `mean ∈ [2, 18] °C`, `monsoonShare ≤ 0.25`, `Rain` + `FoggyRain` eligible | `beltScore + min(rain/2000, 1) + 0.3 (Overcast) + 0.3 (Windy)` |
| `4a` · Snowy windward coast | 638 (313) | Upwind `Ocean` (not `SeaIce`), `winterMin ≤ −5 °C`, `mean ≤ 8 °C`, `rain ≥ 400 mm`, `SnowGentle` + `SnowHard` eligible | `min(−winterMin, 30)/30 + min(rain/1500, 1) + max(beltScore, 0)·0.5` |
| `4b` · Cold continental blizzards | 7,394 (3,647) | `BorealForest`/`Tundra`, `Blizzard` + `SnowGentle` + `SnowHard` + `RainyThunderstorm` eligible, `continentality ≥ 0.50`, `winterMin ≤ −15 °C`, `summerMax ≥ 10 °C`, `rain ≥ 300 mm`, no adjacent `Ocean` | `2.0 (river) + continentality + min(−winterMin, 45)/45 + 0.3 (summerMax ≥ 12)` |
| `5` · Dry thunderstorms | 27,735 (15,935) | `DryThunderstorm` eligible, `continentality ≥ 0.40`, no adjacent `Ocean`, `summerMax ≥ 25 °C`, `aridity ≤ 0.65`, `rain ∈ [100, 700] mm`, `monsoonShare ≤ 0.40` | `summerMax/40 + (1 − aridity) + rainShadow·0.5 + 0.3 (AridShrubland/Grasslands)` |
| `6` · Dust storms | 11,771 (7,111) | `Sandstorm` eligible (`Desert`/`ExtremeDesert`), `mean ≥ 15 °C`, `summerMax ≥ 28 °C`, upwind land, `rain ≤ 350 mm` | `(1 − aridity) + beltScore·0.5 + summerMax/50` |
| `7` · Typhoons / hurricanes | 12 (7) | `|lat| ∈ [10°, 35°]`, river, `TorrentialRain` eligible (`TropicalRainforest`/`TropicalSwamp`/`TemperateSwamp`), adjacent east `Ocean` (`30°–150°`), easterly `fromHeading ∈ [15°, 165°]` or upwind `Ocean`, `oceanSummerMax ≥ 22 °C`, `winterMin ≥ 5 °C` | `(oceanSummerMax − 20)/10 + 0.5 (fromHeading ∈ [45°, 135°]) + 0.5 (upwind Ocean)` |
| `8` · Settled weather | 29,063 (15,608) | `Clear` eligible, `continentality ≥ 0.40`, no adjacent `Ocean`, upwind land, `monsoonShare ≤ 0.15`, `beltScore ≤ −0.25` | `−beltScore·2 + rainShadow·0.5 + continentality·0.5 + 0.3 (AridShrubland/TemperateForest/Grasslands)` |

## Selected nine development fixtures (`local-weather-11-dev`, 50%)

All 9 tiles have **identical biomes** on `all-dlcs` and `core`, are settleable on both, and passed save/reload parity: zero drift on all quantized climate fields, wind scores, and prevailing wind octants; max `TileRain.ForTile` first-save drift was `0.000110` (0.011 pp) rain and `0.000045` (0.0045 pp) snow.

| Code | Role | Tile | Lat / Lon | Elev / Hill | River | Biome (all-DLC & Core) | Mutators | Rain (mm) | Mean / WMin / SMax (°C) | Cont / Arid / Shdw / CAnom / MonSh | Upwind (Oct) | Belt | Wind 10% (W/S) | Swing | Ref Ocean Min/Max (°C) |
|---|---|---:|---|---|---|---|---|---:|---|---|---|---|---|---|---|
| `1` | Afternoon thunder | `177348` | −0.50° / 71.89° | 2 m Flat | No | `TropicalRainforest` | `Coast` | 3613 | 35.1 / 31.9 / 38.2 | 0.05 / 2.04 / 0.00 / +1.00 / 0.03 | Land (E) | −0.80 | 0.952 / 0.956 | 0.850 | 29.4 / 35.8 |
| `2` | Rainy season | `15617` | −23.04° / −2.37° | 1 m Flat | **Yes** | `TemperateSwamp` | `Coast, RiverDelta` | 1268 | 13.4 / 5.3 / 21.5 | 0.05 / 1.60 / 0.00 / −1.00 / 0.90 | Ocean (W) | −0.73 | 0.996 / 1.045 | 0.850 | 9.2 / 24.9 |
| `3` | Grey, windy rain | `274818` | −44.68° / −26.09° | 42 m Flat | No | `TemperateForest` | `Coast` | 2056 | 11.3 / −1.5 / 24.1 | 0.05 / 3.00 / 0.00 / +1.00 / 0.01 | Ocean (SW) | +1.00 | 1.100 / 1.100 | 0.850 | −3.8 / 21.1 |
| `4a` | Snowy windward coast | `55673` | −59.28° / −51.18° | 23 m Mountainous | No | `BorealForest` | `Coast, MixedBiome, Mountain` | 1845 | −4.0 / −20.0 / 12.0 | 0.05 / 3.00 / 0.00 / +1.00 / 0.00 | Ocean (W) | +0.66 | 1.080 / 1.080 | 0.850 | −22.2 / 8.9 |
| `4b` | Cold continental blizzards | `232147` | −58.27° / −27.23° | 867 m Mountainous | **Yes** | `Tundra` | `Caves, Mountain, River, SteamGeysers_Increased` | 611 | −12.3 / −36.8 / 12.2 | 1.00 / 3.00 / 0.14 / 0.00 / 0.00 | Land (SW) | +0.10 | 1.006 / 1.006 | 1.150 | — |
| `5` | Dry thunderstorms | `294167` | 18.08° / −32.61° | 1124 m SmallHills | No | `ExtremeDesert` | none | 110 | 18.2 / 7.7 / 28.7 | 0.90 / 0.10 / 0.73 / 0.00 / 0.00 | Land (E) | −0.16 | 0.991 / 0.991 | 1.150 | — |
| `6` | Dust storms | `13445` | 15.60° / −34.18° | 288 m Flat | No | `Desert` | none | 317 | 25.6 / 15.9 / 35.3 | 0.90 / 0.21 / 0.22 / 0.00 / 0.00 | Land (E) | +0.06 | 1.004 / 1.004 | 1.150 | — |
| `7` | Typhoons / hurricanes | `3331` | 14.39° / 18.81° | 46 m Flat | **Yes** | `TropicalRainforest` | `Coast, PlantGrove, River` | 2376 | 29.7 / 23.4 / 35.9 | 0.05 / 1.36 / 0.00 / +1.00 / 0.46 | Ocean (E) | +0.15 | 1.049 / 1.096 | 0.850 | 21.2 / 33.2 |
| `8` | Settled weather | `164709` | −0.74° / −21.16° | 1687 m SmallHills | No | `TemperateForest` | none | 661 | 18.4 / 13.3 / 23.4 | 1.00 / 0.61 / 0.82 / 0.00 / 0.00 | Land (E) | −0.79 | 0.952 / 0.952 | 1.150 | — |

Since 20 December 2026 site 7 gets few typhoons, because its sea is too narrow for them to form. The typhoon scenarios use tile `284348` instead.

## Weather eligibility across the nine sites

`+` = positive weight in both Core and all-DLCs; `O` = Odyssey-only positive weight (`all-dlcs` only); `—` = zero weight / ineligible. (`GrayPall` is ineligible at monolith level 0 in Standard Anomaly.)

| Code | Biome | Clear | Fog | Rain | FoggyRain | RainyTh | DryTh | SnowG | SnowH | Overcast | Windy | Sandstorm | Blizzard | Torrential |
|---|---|---|---|---|---|---|---|---|---|---|---|---|---|---|
| `1` | `TropicalRainforest` | + | + | + | + | + | + | + | + | O | — | — | — | O |
| `2` | `TemperateSwamp` | + | + | + | + | + | + | + | + | O | — | — | — | O |
| `3` | `TemperateForest` | + | + | + | + | + | + | + | + | O | — | — | — | — |
| `4a` | `BorealForest` | + | + | + | + | + | + | + | + | O | — | — | O | O |
| `4b` | `Tundra` | + | + | + | + | + | + | + | + | O | O | — | O | — |
| `5` | `ExtremeDesert` | + | — | + | — | + | + | + | + | — | — | O | — | — |
| `6` | `Desert` | + | — | + | — | + | + | + | + | — | — | O | — | — |
| `7` | `TropicalRainforest` | + | + | + | + | + | + | + | + | O | — | — | — | O |
| `8` | `TemperateForest` | + | + | + | + | + | + | + | + | O | — | — | — | — |

## 9 × 9 expected outcomes matrix (by season and DLC)

Assert absence **only** where marked **Excluded** or **Impossible**. A rare vanilla weather draw is not evidence that a Local Weather episode occurred.

| Site \ Storm type | 1 · Afternoon thunder | 2 · Rainy season | 3 · Grey, windy rain | 4a · Snowy windward | 4b · Cold blizzards | 5 · Dry thunder | 6 · Dust storms | 7 · Typhoons | 8 · Settled weather |
|---|---|---|---|---|---|---|---|---|---|
| **`1` (`177348`, Trop. RF)** | **Primary (year-round)** | Excluded (low monsoon 0.03) | Excluded (equatorial, calm belt) | Impossible (winter 31.9 °C) | Impossible (winter 31.9 °C) | Excluded (humid, aridity 2.04) | Impossible (non-desert) | Excluded (equatorial `|lat| 0.5°`) | Unlikely (wet tropics) |
| **`2` (`15617`, Temp. Swamp, S, river)** | Unlikely (cool winter, strong monsoon) | **Primary (southern summer, Torrential + river flood on Odyssey)** | Unlikely (calm belt −0.73) | Excluded (winter 5.3 °C) | Impossible (winter 5.3 °C, coastal) | Excluded (humid, coastal) | Impossible (non-desert) | Coexisting / Unlikely (west-facing, cold ocean anomaly −1.0) | Coexisting (dry winter) |
| **`3` (`274818`, Temp. Forest, S)** | Unlikely (cool mid-lat) | Excluded (monsoon 0.01) | **Primary (year-round, winter gales)** | Coexisting (brief winter, min −1.5 °C) | Excluded (coastal, mild winter) | Excluded (humid, aridity 3.0) | Impossible (non-desert) | Excluded (high lat −44.7°, westerlies) | Unlikely (storm track) |
| **`4a` (`55673`, Boreal, S)** | Excluded (cool summer 12 °C) | Excluded (monsoon 0.00) | Coexisting (mild season) | **Primary (winter, upwind Ocean)** | Coexisting (Odyssey Blizzard eligible; coastal) | Excluded (humid, aridity 3.0) | Impossible (non-desert) | Impossible (cold ocean, lat −59.3°) | Unlikely (stormy coast) |
| **`4b` (`232147`, Tundra, S, river)** | **Coexisting: summer squall lines (summer 12.2 °C)** | Excluded (monsoon 0.00) | Excluded (inland, cont. 1.0) | Excluded (inland) | **Primary (winter, Odyssey Blizzard + spring snowmelt river)** | Unlikely (cold) | Impossible (non-desert) | Impossible (inland, cold) | Unlikely (high lat) |
| **`5` (`294167`, Ext. Desert, N)** | Excluded (arid 0.10, 110 mm) | Excluded (monsoon 0.00) | Excluded (inland, arid) | Impossible (inland, warm) | Impossible (warm winter 7.7 °C) | **Primary (hot/dry season)** | Coexisting (Odyssey Sandstorm; Impossible Core) | Impossible (inland) | Coexisting (calm/clear spells) |
| **`6` (`13445`, Desert, N)** | Excluded (arid 0.21, 317 mm) | Excluded (monsoon 0.00) | Excluded (inland, arid) | Impossible (inland, warm) | Impossible (warm winter 15.9 °C) | Coexisting (hot/dry season) | **Primary (Odyssey Sandstorm; Impossible Core)** | Impossible (inland) | Coexisting (clear spells) |
| **`7` (`3331`, Trop. RF, N, river)** | Coexisting (warm/humid) | Coexisting (summer monsoon 0.46) | Excluded (easterlies, tropical) | Impossible (winter 23.4 °C) | Impossible (winter 23.4 °C) | Excluded (humid, aridity 1.36) | Impossible (non-desert) | **Primary (late summer, Torrential + river flood on Odyssey, optional tornado trial)** | Unlikely (wet coast) |
| **`8` (`164709`, Temp. Forest, S)** | Unlikely (sheltered, 661 mm) | Excluded (monsoon 0.00) | Excluded (inland, calm belt −0.79) | Impossible (winter 13.3 °C) | Impossible (winter 13.3 °C) | Unlikely (moderate aridity 0.61) | Impossible (non-desert) | Impossible (inland, equatorial) | **Primary (year-round calm/clear)** |

## Controlled 100-year baselines (Absent vs API-only vs 10g Balanced)

Each arm simulated 100 complete local years (seeds `5122..5221`, 15-day burn-in strictly past day-8 opening, 250-tick steps, zero forced/interrupted ticks, Anomaly level 0 Standard).

- **Absent vs API-only parity (both post-reload):** **exact `0` tick difference and `0` start difference** (`maxMeanRainDiff = 0.0000 pp`, `maxMeanSnowDiff = 0.0000 pp`) across all 9 sites on both `all-dlcs` and `core` (360,000,000 simulated ticks per site).
- **Weather tab (`TileRain`) vs 10g Balanced simulation:**
  - `all-dlcs`: rain error **−0.64 to +0.20 pp** (limit: ±5 pp); snow error **−0.35 to +0.52 pp** (limit: ±5 pp).
  - `core`: rain error **−0.56 to +0.17 pp** (limit: ±5 pp); snow error **−0.71 to +0.00 pp** (limit: ±5 pp).

### `all-dlcs` (100 controlled years per site)

| Code | Role | TileRain 10g R% / S% | Absent R% / S% | 10g R% (SD) | Rain Err (pp) | 10g S% (SD) | Snow Err (pp) | 10g−Abs R (pp) | Dry (h) | Clr (h) | Aft Th% | WndF |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `1` | Afternoon thunder | 25.73 / 0.00 | 25.22 / 0.00 | 25.17 (6.80) | −0.57 | 0.00 (0.00) | +0.00 | −0.06 | 282.4 | 212.3 | 31.6 | 1.113 |
| `2` | Rainy season | 12.24 / 0.25 | 11.27 / 0.34 | 11.62 (5.24) | −0.62 | 0.25 (0.46) | +0.00 | +0.35 | 522.9 | 270.7 | 29.3 | 1.025 |
| `3` | Grey, windy rain | 11.95 / 1.57 | 11.48 / 1.14 | 12.15 (4.24) | +0.20 | 1.22 (0.94) | −0.35 | +0.67 | 420.5 | 275.1 | 34.4 | 1.050 |
| `4a` | Snowy windward coast | 5.79 / 13.96 | 5.15 / 13.18 | 5.34 (3.38) | −0.45 | 13.71 (4.97) | −0.25 | +0.19 | 375.4 | 258.2 | 32.1 | 1.077 |
| `4b` | Cold blizzards | 1.47 / 11.55 | 1.48 / 12.43 | 1.45 (1.73) | −0.02 | 12.07 (4.92) | +0.52 | −0.04 | 497.3 | 264.8 | 25.0 | 1.100 |
| `5` | Dry thunder | 0.53 / 0.01 | 0.53 / 0.00 | 0.57 (1.13) | +0.04 | 0.00 (0.00) | −0.01 | +0.05 | 1323.8 | 598.5 | 38.5 | 1.036 |
| `6` | Dust storms | 2.80 / 0.00 | 2.85 / 0.00 | 2.86 (2.60) | +0.05 | 0.00 (0.00) | +0.00 | +0.01 | 1034.5 | 581.7 | 27.1 | 1.042 |
| `7` | Typhoons | 20.30 / 0.00 | 20.35 / 0.00 | 19.94 (6.08) | −0.36 | 0.00 (0.00) | +0.00 | −0.41 | 360.2 | 250.8 | 31.3 | 1.083 |
| `8` | Settled weather | 7.29 / 0.00 | 6.64 / 0.00 | 6.64 (4.06) | −0.64 | 0.00 (0.00) | −0.00 | +0.00 | 754.7 | 383.4 | 29.5 | 1.029 |

### `core` (100 controlled years per site)

| Code | Role | TileRain 10g R% / S% | Absent R% / S% | 10g R% (SD) | Rain Err (pp) | 10g S% (SD) | Snow Err (pp) | 10g−Abs R (pp) | Dry (h) | Clr (h) | Aft Th% | WndF |
|---|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| `1` | Afternoon thunder | 24.69 / 0.00 | 24.68 / 0.00 | 24.69 (5.77) | −0.01 | 0.00 (0.00) | +0.00 | +0.01 | 281.8 | 254.9 | 32.5 | 1.109 |
| `2` | Rainy season | 12.48 / 0.27 | 11.93 / 0.32 | 12.15 (4.56) | −0.33 | 0.27 (0.41) | −0.00 | +0.22 | 547.8 | 381.4 | 28.5 | 1.043 |
| `3` | Grey, windy rain | 12.84 / 1.70 | 12.33 / 1.41 | 13.00 (4.33) | +0.16 | 1.40 (1.10) | −0.30 | +0.66 | 383.3 | 309.0 | 30.9 | 1.054 |
| `4a` | Snowy windward coast | 5.65 / 13.46 | 5.39 / 12.50 | 5.49 (3.25) | −0.16 | 13.18 (4.37) | −0.28 | +0.10 | 346.7 | 289.3 | 34.9 | 1.076 |
| `4b` | Cold blizzards | 1.74 / 12.00 | 1.68 / 11.58 | 1.59 (1.84) | −0.15 | 11.29 (4.36) | −0.71 | −0.09 | 493.1 | 404.1 | 32.1 | 1.055 |
| `5` | Dry thunder | 0.56 / 0.01 | 0.67 / 0.01 | 0.65 (1.55) | +0.08 | 0.01 (0.09) | +0.00 | −0.03 | 1340.7 | 883.6 | 33.3 | 1.011 |
| `6` | Dust storms | 2.92 / 0.00 | 3.09 / 0.00 | 3.09 (2.70) | +0.17 | 0.00 (0.00) | +0.00 | +0.00 | 1030.8 | 721.6 | 34.1 | 1.024 |
| `7` | Typhoons | 19.70 / 0.00 | 20.68 / 0.00 | 19.83 (5.27) | +0.13 | 0.00 (0.00) | +0.00 | −0.85 | 329.4 | 292.9 | 31.9 | 1.080 |
| `8` | Settled weather | 7.92 / 0.01 | 7.36 / 0.00 | 7.36 (4.26) | −0.56 | 0.00 (0.00) | −0.01 | +0.00 | 717.2 | 515.8 | 25.5 | 1.033 |

## Visited NPC settlement check

- `all-dlcs`: visited surface NPC settlement at tile `923` (`Kottya Kinroar`, `BorealForest`, initial weather `Clear`); all `248` other surface NPC settlements remained unloaded (`FindMap == null`).
- `core`: visited surface NPC settlement at tile `1440` (`Tribe of Bacarexe`, `BorealForest`, initial weather `SnowHard`); all `248` other surface NPC settlements remained unloaded (`FindMap == null`).

## Gate A metrics and limits summary

- **Annual liquid rain share (owner approved, 18 Dec):** long-run Balanced share within **±5 percentage points inclusive** of `TileRain.ForTile` at each site (10g baseline max error: `0.64 pp`).
- **Annual snow / frozen share (owner approved, 18 Dec):** long-run Balanced share within **±5 percentage points inclusive** on cold sites (`4a`, `4b`). 10g baseline snow error is `−0.71` to `+0.52 pp` with per-year SD `4.36–4.97 pp`.
- **Timing, performance and remaining Gate A prerequisites:** zero ticks of selection slip at the decider, zero steady per-tick allocations, and retaining the §8 performance goal. [11a-1 A and B closed and fixture revision accepted](archive/IMPLEMENTATION_PLAN_1.0.0.md#11a-1-followup). See the [Gate A decisions](archive/IMPLEMENTATION_PLAN_1.0.0.md#storm-gate-a).

## Pickle run audit

- **Chosen runs (8 final launches, 12/12 scenarios passed, 0 failures, 0 skips, 0 flakes, 0 errors):**
  - `all-dlcs/storm-fixtures.feature` (`pickle-6c7msz3y`), `core-fresh/storm-fixtures.feature` (`pickle-776ild7u`), `all-dlcs-absent/storm-fixtures-absent.feature` (`pickle-bnsovdya`), `core-absent/storm-fixtures-absent.feature` (`pickle-c90z3u_y`): refreshed 11a-3 fixtures, reload parity, and baselines after adding strict DLC-set and discovery-only override guards.
  - `core-fresh/tile-climate.feature` (`pickle-fj79oq8g`), `core-fresh/wind-direction.feature` (`pickle-e1itfy3k`), `core-fresh/wet-world-monsoon.feature` (`pickle-1edw4qrj`), `core-fresh/wind-survey.feature` (`pickle-0qvl2zuz`): 11a-3 climate and wind regressions with Settlements Addon loaded.
- **Skipped runs (1-line reasons):**
  - `incompatible-mods`, `neighbour-mods`, `storm-audit`, `storm-timing`: already passed and reviewed in 11a-1/11a-2; `src/` is untouched.
  - Individual DLC profiles (Royalty, Ideology, Biotech, Anomaly-only, Odyssey-only): Odyssey and Anomaly are covered in `all-dlcs` and 10g already verified all individual DLCs; `src/` is untouched.
  - Windows automated run: macOS arm64 only.
