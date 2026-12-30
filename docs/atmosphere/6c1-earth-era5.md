# 6C-1 · Earth with ERA5 climate and city records

**30 December 2026 · Antigravity** · Canonical Earth input (`590,492` Real Earth tiles with ERA5 `0.25°` daily-free seasonal air/sea temperatures and annual rainfall) and 10-year hourly ERA5 city records (`11` calibration + `7` check-only + `5` cold-cyclone pressure series). All frozen Phase 1–4 offline modules remain untouched. No wind tuning or 6C-2 model scoring was performed in this stage.

## Sources and sizes

- **WeatherBench 2 `0.25°` (`1440×721`, `1990–2019` 6-hourly climatology):** `gs://weatherbench2/datasets/era5-hourly-climatology/1990-2019_6h_1440x721.zarr` — `2m_temperature`, `sea_surface_temperature`, and `total_precipitation_24hr` across the same 20 3-day seasonal blocks used in 1T-3/4B (`120` chunks, `1.5 GiB` under `.local/atmosphere/6c1/era5_025/`).
- **WeatherBench 2 `128×64` (`1990–2019` full 366-day climatology):** `total_precipitation_24hr` (`37 MiB` under `.local/atmosphere/6c1/era5_coarse/`) for the seasonal-sampling cross-check.
- **Open-Meteo Historical Weather API (`models=era5`, `2010-01-01` to `2019-12-31` UTC, `cell_selection=land`, `m/s`, CC BY 4.0):**
  - Reused 5 saved cities from `.local/atmosphere/4f/cities/era5.json` (`12 MiB`): Sydney, Cape Town (calibration); London, New York, Beijing (check-only).
  - Downloaded 13 remaining cities (`wind_speed_10m,wind_direction_10m`) and 5 cold-cyclone pressure series (`pressure_msl`: Hamburg, Halifax, Sapporo, Seattle, New York) — `55 MiB` total under `.local/atmosphere/6c1/cities/`.
- **Terrain & coastlines:** Installed Real Earth preset (`Preset.xml`, `TerrainData.xml`, `RealEarthClimate.xml`, hashes recorded in `.local/atmosphere/6c1/manifest.json`).
- **Attribution:** ERA5 data are provided by the Copernicus Climate Change Service (C3S), accessed via WeatherBench 2 and Open-Meteo (CC BY 4.0).

## ERA5 `0.25°` vs Real Earth mod and `128×64` cross-check

All temperatures average `00/06/12/18 UTC` per 3-day block so seasonal winter/summer values carry **no diurnal swing**. Water tiles use coastal-aware bilinear SST interpolation (ignoring land NaNs) and fall back to 2 m air temperature only where no finite SST corner exists (`318` ocean tiles and `104` lake/sea-ice tiles).

| Cross-check metric | ERA5 `0.25°` (20 blocks) | ERA5 `128×64` (reference) | Difference |
|---|---:|---:|---:|
| Global annual precipitation (mm/yr) | `1,068.7` | `1,069.0` (full 366 d) / `1,069.0` (20 blocks) | `-0.02%` / `+0.01%` |
| Global mean 2 m air temperature (°C) | `14.35` | `14.36` | `-0.01 °C` |
| Global mean SST (°C) | `18.26` | `17.96` | `+0.30 °C` |

Each of the 590,492 approximately equal-area tiles counts once. Only the regular latitude–longitude source grids above need cosine weights.

| Mask | Tiles | Winter °C (RE → ERA5) | Summer °C (RE → ERA5) | Rain mm/yr (RE → ERA5) |
|---|---:|---:|---:|---:|
| Land | 171,893 | -6.69 → 0.67 | 24.70 → 17.65 | 737.6 → 836.7 |
| Ocean | 408,457 | 8.84 → 17.44 | 27.42 → 19.98 | 0.0 → 1,183.9 |
| Ocean within 20° of equator | 153,921 | 19.13 → 26.56 | 29.23 → 27.67 | 0.0 → 1,507.4 |
| Other water (lake/sea ice) | 10,142 | -26.72 → -1.09 | 2.65 → 0.18 | 203.9 → 414.6 |

## Finer ERA5 (`0.25°`) terrain-edge wind baseline

Reported first because most RimWorld colonies sit on mountain edges, hill edges, or coasts (equal-tile means from saved `.local/atmosphere/4b/hourly.npz`, latitude in `(-60°, 70°)` land tiles):

| Terrain group | Tiles | Mean (m/s) | Median (m/s) | Vector (m/s) | MAM | JJA | SON | DJF |
|---|---:|---:|---:|---:|---:|---:|---:|---:|
| Mountain edge | 9,374 | 1.845 | 1.759 | 0.724 | 1.905 | 1.867 | 1.795 | 1.813 |
| Hill edge | 22,702 | 3.102 | 3.022 | 1.224 | 3.141 | 3.138 | 3.059 | 3.068 |
| Open flat (inland) | 50,017 | 3.441 | 3.583 | 1.187 | 3.513 | 3.324 | 3.388 | 3.538 |
| Coast | 10,550 | 3.691 | 3.542 | 1.455 | 3.598 | 3.557 | 3.699 | 3.908 |
| Mountainous | 6,517 | 1.458 | 1.360 | 0.581 | 1.476 | 1.467 | 1.430 | 1.459 |

## Calibration cities (`11`, `2010–2019` hourly ERA5)

Every city mapped to a land tile within `2.6–27.0 km` and an ERA5 grid cell within `0.22°` (zero `≥ 0.4°` offset flags).

| City | Tile | Lat, Lon | Elev (m) / Hill | ERA5 Win / Sum (°C) | Rain (mm) | Mean (m/s) | `<3 m/s` | `≥5 m/s` | P95 | SD | Vector | From (°) |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Buenos Aires | `470931` | `-34.57, -58.58` | `21 / 1` | `10.9 / 22.9` | `1,074` | `4.48` | `23.2%` | `36.5%` | `7.94` | `1.94` | `0.96` | `84` |
| Cape Town | `164785` | `-33.93, 18.45` | `96 / 2` | `13.5 / 19.6` | `576` | `5.34` | `19.8%` | `52.2%` | `9.70` | `2.52` | `2.04` | `167` |
| Casey Station | `113238` | `-66.17, 110.87` | `315 / 2` | `-14.6 / -3.2` | `462` | `5.34` | `39.1%` | `35.3%` | `16.60` | `4.96` | `4.02` | `84` |
| Hamburg | `562710` | `53.67, 10.11` | `31 / 1` | `2.2 / 17.1` | `805` | `3.80` | `35.7%` | `23.4%` | `6.97` | `1.75` | `1.27` | `234` |
| Miami | `395229` | `25.76, -80.46` | `7 / 1` | `20.3 / 27.5` | `1,222` | `2.67` | `65.3%` | `7.6%` | `5.41` | `1.45` | `0.85` | `87` |
| Mumbai | `135237` | `19.09, 72.88` | `24 / 1` | `24.6 / 27.4` | `1,812` | `3.09` | `53.0%` | `13.6%` | `6.07` | `1.62` | `1.46` | `268` |
| Numazu | `418944` | `35.03, 138.78` | `216 / 3` | `7.5 / 23.2` | `2,354` | `2.73` | `64.9%` | `9.5%` | `5.86` | `1.61` | `0.57` | `259` |
| Seattle | `216829` | `47.59, -122.48` | `50 / 1` | `6.0 / 17.6` | `1,264` | `2.39` | `70.9%` | `7.8%` | `5.54` | `1.59` | `1.02` | `187` |
| Sydney | `87853` | `-33.72, 151.20` | `89 / 2` | `13.6 / 21.8` | `878` | `4.91` | `21.4%` | `45.0%` | `9.04` | `2.31` | `0.42` | `182` |
| Tromsø | `490570` | `69.58, 18.75` | `343 / 3` | `-6.3 / 11.2` | `1,326` | `2.30` | `80.4%` | `2.8%` | `4.39` | `1.09` | `0.76` | `158` |
| Ulaanbaatar | `291272` | `47.89, 106.84` | `1,478 / 3` | `-19.7 / 15.6` | `352` | `2.68` | `69.6%` | `9.7%` | `5.89` | `1.54` | `0.71` | `346` |

## Check-only cities (`7`, held out — do not tune on these)

| City | Tile | Lat, Lon | Elev (m) / Hill | ERA5 Win / Sum (°C) | Rain (mm) | Mean (m/s) | `<3 m/s` | `≥5 m/s` | P95 | SD | Vector | From (°) |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Anchorage | `450229` | `61.14, -149.91` | `233 / 3` | `-7.4 / 12.6` | `1,003` | `1.93` | `85.1%` | `1.8%` | `4.04` | `1.12` | `0.81` | `58` |
| Antofagasta | `580613` | `-23.63, -70.38` | `492 / 3` | `14.1 / 18.8` | `72` | `2.58` | `64.4%` | `2.9%` | `4.76` | `1.25` | `2.38` | `221` |
| Beijing | `346328` | `39.94, 116.34` | `53 / 1` | `-1.8 / 26.4` | `570` | `2.00` | `84.5%` | `3.1%` | `4.41` | `1.19` | `0.41` | `299` |
| Darwin | `572593` | `-12.48, 130.90` | `16 / 1` | `25.1 / 28.1` | `1,842` | `2.31` | `72.8%` | `3.2%` | `4.63` | `1.25` | `0.31` | `64` |
| London | `207685` | `51.54, -0.24` | `43 / 1` | `5.3 / 16.6` | `698` | `4.04` | `33.1%` | `27.9%` | `7.63` | `1.93` | `1.33` | `240` |
| New York | `65821` | `40.66, -74.12` | `22 / 1` | `1.7 / 23.3` | `1,170` | `3.15` | `52.7%` | `12.2%` | `6.13` | `1.58` | `0.92` | `284` |
| Singapore | `286837` | `1.52, 103.91` | `27 / 1` | `26.2 / 27.2` | `2,688` | `2.56` | `66.5%` | `4.0%` | `4.83` | `1.24` | `0.39` | `48` |

## Cold-cyclone pressure series (`5`, `2010–2019` hourly ERA5 `pressure_msl`)

| City | Tile | Obs Lat, Lon | Hours | Min (hPa) | P01 (hPa) | Median (hPa) | Max (hPa) |
|---|---:|---:|---:|---:|---:|---:|---:|
| Hamburg | `562710` | `53.75, 10.00` | `87,648` | `970.6` | `988.6` | `1,015.2` | `1,044.5` |
| Halifax | `393648` | `44.75, -63.50` | `87,648` | `957.8` | `987.5` | `1,015.2` | `1,050.0` |
| Sapporo | `177853` | `43.00, 141.25` | `87,648` | `968.0` | `993.5` | `1,013.0` | `1,037.5` |
| Seattle | `216829` | `47.50, -122.50` | `87,648` | `979.3` | `996.3` | `1,016.8` | `1,044.5` |
| New York | `65821` | `40.75, -74.00` | `87,648` | `965.9` | `996.7` | `1,016.6` | `1,044.5` |

### Review · 30 December 2026

Corrected both tile tables and the tropical SST check. The regenerated input files and city outputs retain their original hashes. The offline checks passed 199/199. The SST cross-check excludes all-missing land cells, which produce two NumPy empty-slice warnings.

Halifax now has a separate 2,439,534-byte [Open-Meteo ERA5 wind record](https://archive-api.open-meteo.com/v1/archive?latitude=44.75&longitude=-63.5&start_date=2010-01-01&end_date=2019-12-31&hourly=wind_speed_10m,wind_direction_10m&models=era5&wind_speed_unit=ms&cell_selection=nearest&timezone=GMT) in `cities/halifax_wind.json`. The runner verifies the pressure cell (44.75° N, 63.50° W), all 87,648 UTC hours and finite speeds in m/s. Its input hash is in the manifest. It stays outside the 18 wind cities.

## Reproduction and outputs

```sh
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.run_6c1
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.test_6c1
```

Outputs under `.local/atmosphere/6c1/` (all SHA-256 verified in `manifest.json`; `test_6c1`: **199/199 checks passed**):
- `earth_era5.npz` — Python `WorldInput` (load via `tools.atmosphere.earth_6c1.load_earth_era5()`).
- `earth_era5.bin` — C# binary input matching `.local/atmosphere/4f/cities/input.py` with all 18 wind cities and 3-ring hill/elevation neighbors.
- `cities_era5.json` & `cities_summary.csv` — 18 city wind series and summary stats (`split` column marks `calibration` vs `check`).
- `cities/cold_cyclone_pressure.json` — 5 hourly `pressure_msl` series for 6C-2's cold-cyclone study.
- `terrain_edges_era5.csv` — `0.25°` terrain-edge wind baseline.
- `era5_025_climate.npz` — decoded `0.25°` seasonal `t2m_c`, `sst_c`, `precip_mm_day`, and `annual_precip_mm`.
