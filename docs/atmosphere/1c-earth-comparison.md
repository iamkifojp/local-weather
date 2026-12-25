# Stage 1C · Real Earth comparison

25 December 2026 · Claude Code · Reviewed by Antigravity · Comparison complete, monsoon work assigned to [1M](../../IMPLEMENTATION_PLAN.md#atmosphere-1m)

## Result

The frozen model reproduces Earth's steady winds but not its monsoon reversals. Westerlies and trades agree at 850 hPa in every season. At the surface, westerlies are within 17° but trades are 22–45° off. Summer winds over the Arabian Sea and India blow almost exactly backwards near the ground. Supplying observed temperatures does not fix this, so 1B's temperature inputs are not the cause. Its straight-belt estimate was not tested.

| Height | Agrees | Partial | Opposes | Calm |
|---|---:|---:|---:|---:|
| Surface, 10 m | 39 | 2 | 6 | 1 |
| Lower, 850 hPa | 41 | 0 | 4 | 3 |
| Upper, 250 hPa | 29 | 1 | 14 | 4 |

Each count covers 12 regions on 4 dates. Shifting the reference by a month either way leaves 38–39, 43–44 and 29–31 agreeing.

## Japan

- **Winter works broadly.** Surface wind is from the west (270°) against the observed northwest (310°). The lower wind is within 10° and the upper within 5°.
- **Summer near the ground does not.** The regional error of 36° counts as agreement, but only 34% of moving cells are within 45° and 42% of the region is calm. The observed wind is from the south, the model's from the southwest. The lower and upper winds are both within 5°.
- **The seasonal swing is too small.** Surface wind turns 53° from summer to winter, against 128° observed.

## Direction error by region

Error of the regional mean wind on days 5 / 20 / 35 / 50. Bold opposes the observed wind.

| Region | Surface, day 5 / 20 / 35 / 50 | Lower | Upper |
|---|---|---|---|
| Japan | 23° / 36° / 73° / 40° | 9° / 4° / 2° / 10° | 2° / 4° / 4° / 5° |
| Arabian Sea | **111°** / **174°** / **101°** / 3° | calm / **171°** / **92°** / 1° | **148°** / 20° / 83° / 1° |
| India and Bay of Bengal | **176°** / **176°** / calm / 14° | **155°** / **167°** / calm / 3° | **146°** / 15° / **96°** / 4° |
| North Atlantic westerlies | 5° / 7° / 13° / 5° | 12° / 0° / 2° / 16° | 2° / 6° / 4° / 7° |
| North Pacific westerlies | 8° / 12° / 15° / 10° | 3° / 5° / 2° / 7° | 1° / 7° / 3° / 7° |
| North Pacific trades | 22° / 22° / 25° / 26° | 18° / 16° / 18° / 23° | **165°** / **180°** / **172°** / 18° |
| North Atlantic trades | 23° / 24° / 32° / 24° | 11° / 15° / 22° / 11° | **168°** / calm / **170°** / 10° |
| South Pacific trades | 39° / 38° / 42° / 45° | 21° / 22° / 22° / 24° | **164°** / 12° / calm / **157°** |
| South Atlantic trades | 23° / 23° / 24° / 23° | 10° / 13° / 14° / 9° | **171°** / 3° / calm / **141°** |
| Southern Indian Ocean westerlies | 14° / 17° / 15° / 12° | 9° / 10° / 9° / 8° | 7° / 8° / 7° / 6° |
| South Pacific westerlies | 16° / 16° / 9° / 12° | 9° / 6° / 5° / 8° | 6° / 3° / 5° / 7° |
| Northern Australia | 28° / 22° / 42° / **162°** | 15° / 17° / 21° / calm | **168°** / 4° / **154°** / calm |

## Why the monsoon fails

Surface wind turns only 13° from summer to winter over the Arabian Sea, against 159° observed, and 15° over India and the Bay of Bengal, against 176°.

Pressures here are differences from the mean over ground below 1,500 m. ERA5 is in hPa and the model in its own relative hPa. In June–August the real pressure over northwest India and Pakistan is 11.4 below the mean. The model puts it 1.2 above. Heating lowers pressure there by 6.2 hPa, but the fixed subtropical high-pressure belt adds 7.3. The belts shift by at most 6° of latitude and at the same rate everywhere, so the two nearly cancel. Observed temperatures make it worse (+3.7), because 1B's Indian summer is hotter than ERA5's.

Siberia in winter has the same problem. Observed pressure is 16.2 above the mean and the model gives 1.4, because cooling (+11.3) is cancelled by the fixed 60° low-pressure belt (−10.1). Northern Australia also misses its summer reversal.

The cancellation is measured. Its remedy is not. Three candidates remain untested:

- Belts that shift or weaken over heated and cooled land.
- Bent belts for Earth. 1B assumed straight ones, while tracks on 11-dev bend by up to about 13°. A fixed bend would not reverse with the seasons by itself.
- Stronger or less smoothed land heating.

## What each height adds

| Compared with ERA5 | Own height, day 20 / 50 | Shared flow, day 20 / 50 |
|---|---:|---:|
| Surface, median cell error | 35° / 29° | 24° / 20° |
| Upper, median cell error | 10° / 13° | 35° / 73° |

- **Upper: keep it outside the tropics.** It is much better than shared flow, and temperature drives the gain. In the trade-wind regions it still blows from the east when the real wind is from the west, in 9 of 16 cases.
- **Surface: its turning is too strong.** Over tropical ocean the surface wind turns 23° from the lower wind, against 13° observed. At 35–55° it is 13° against 6–9°. Copying the lower direction currently beats the separate surface height. Roughly half of the excess turning over tropical ocean comes from seafloor bathymetry entering the roughness drag (see [Input errors](#input-errors)).
- **Lower: the most dependable height** apart from the summer monsoon.

## Pressure and speed

Pressure patterns correlate at 0.61–0.69 with ERA5. Belts alone reach 0.53–0.66, so land–sea heating adds little. One relative unit is about 4.1 m/s at the surface, 4.8 at 850 hPa and 13.9 at 250 hPa. These factors match speeds, not vectors, so direction errors do not shrink them. The protocol did not say which, and it affects no direction score. Southern Indian Ocean westerlies come out at a third to a half of the observed speed at the surface and a third at 850 hPa. The South Pacific's are closer, at roughly three-quarters and a half.

## Input errors

| Sea-level air temperature, °C | Input, day 20 / 50 | ERA5, day 20 / 50 |
|---|---:|---:|
| East Asia land | 33.0 / −4.9 | 26.7 / 1.5 |
| Northwest Pacific | 25.0 / 9.3 | 20.7 / 11.3 |
| India land | 39.7 / 13.9 | 29.0 / 21.6 |
| Arabian Sea | 27.5 / 19.6 | 27.3 / 25.2 |
| North Atlantic | 21.5 / 1.5 | 14.1 / 8.2 |
| Southern Ocean | 2.1 / 21.8 | 4.3 / 6.7 |
| Siberia | 24.8 / −30.7 | 17.5 / −21.5 |

Seasons in the 1B inputs are too strong on land and sea, most of all over the Southern Ocean. Replacing them with ERA5 leaves the surface and lower counts unchanged. The upper wind pattern improves (vector correlation 0.78 to 0.82 on day 20, 0.76 to 0.83 on day 50), although fewer regions agree (24 instead of 29). Input error is real but does not explain the main failures.

**Seafloor roughness drag.** Because `prepare_grid` computes within-cell `elev_std_m` over raw elevation including underwater depths, Real Earth's bathymetry makes open-ocean cells (`ocean_frac > 0.9`, median `247.7 m`, p90 `919.3 m`) and coastal cells (median `381.0 m`, p90 `1,486.9 m`) more than twice as rough as land (median `111.4 m`, p90 `441.8 m`). Re-evaluating with ocean elevation clamped to `0 m` (`bathymetry_roughness` in `results.json`) lowers tropical ocean `r_sfc_eff` from `0.310` to `0.236` and surface-to-lower turning from `23.0–23.1°` to `18.0°` (vs `12.6–12.7°` ERA5) at 5–20° and from `12.7–13.0°` to `9.4°` (vs `6.0–9.0°` ERA5) at 35–55°. Surface errors improve by 4–6° in all four trade-wind regions, 3–4° in the Southern Hemisphere westerlies, `40° → 32°` in Japan winter, and ~4° in global surface median error (`35.1° → 31.3°` day 20, `28.9° → 24.9°` day 50). The monsoon reversal is unchanged (Arabian Sea `174° → 179°`, India `176° → 180°`, Northern Australia `162° → 164°`).

## Limits

- The lower and upper pressure levels are assumed matches. ERA5 averages 30 years, so it hides individual storms and years.
- Grid cells of 2.5° cannot show local Japanese winds, valleys or sea breezes.
- Observed temperature is 2 m air on a 2.8° grid. It blends land and sea at coasts.
- Terrain deflection and ocean currents are absent by design.
- Largest regional surface calm exclusion shares (full table in `regions.csv`): India autumn `70.6%`, Japan summer `41.9%` and spring `34.7%`, India winter `26.1%` and spring `24.9%`, and Northern Australia autumn `22.5%`.

## For 1M and 1D

Keep `.local/atmosphere/1c/unchanged_run.npz` as the baseline. Terrain and ocean warmth, 1D's planned effects, do not directly address the belt and heating balance. Work on the monsoon would change the frozen equations or 1B's belt estimate, so the owner gave it a separate stage, 1M, before 1D. Test the three candidates above separately. Also review surface turning and tropical upper winds; in 1D, restrict `elev_std_m` to land / above-sea-level terrain before adjusting `r_sfc_ocean`. Score any change on all 12 regions, not only Japan and India.

## Reproduce

From the repository root. Generated data, maps and downloads stay under ignored `.local/atmosphere/1c/`.

```sh
python3 -m unittest tools.atmosphere.test_run_1c
.local/atmosphere/1c/venv/bin/python -m tools.atmosphere.readers.era5_climatology
python3 -m tools.atmosphere.run_1c
```

The [reader](../../tools/atmosphere/readers/era5_climatology.py) needs numcodecs 0.18.0 and 13 downloaded files (617 MB) in `era5/`, named `<variable>__<chunk>`: chunk `0.0.0.0` of 10 m wind, sea-level pressure and 2 m temperature, chunks `0.0.1.0.0` and `0.0.3.0.0` of pressure-level wind, and five coordinate arrays. The dataset's `.zmetadata` is saved beside them as `zmetadata.json`. Downloads matched the published MD5 sums. The [run](../../tools/atmosphere/run_1c.py) stops if the 1A model changed or a reader check fails. All checks passed. Its manifest holds source, code and output hashes. `regions.csv` and `globe.csv` hold every score, including controls and month shifts. Six map sheets pair the model with ERA5.

## Credits

Contains modified Copernicus Climate Change Service information 2026. Neither the European Commission nor ECMWF is responsible for any use that may be made of the Copernicus information or data it contains. ERA5 is used under the Copernicus licence shipped with the dataset, through [WeatherBench 2](https://github.com/google-research/weatherbench2) (Rasp et al., 2023, [arXiv:2308.15560](https://arxiv.org/abs/2308.15560)). No ERA5 data is tracked in Git.

## Protocol, fixed before the first run

**Model.** `1a-baseline-v1` with its frozen settings on the reviewed [1B inputs](1b-real-earth.md). No tuning.

**Reference.** ERA5 6-hourly climatology for 1990–2019, WeatherBench 2 copy `1990-2019_6h_128x64_equiangular_with_poles_conservative.zarr`. Global, about 2.8°. It is a reanalysis, meaning a weather model constrained by observations. It is independent of the wind model and of Real Earth's WorldClim temperatures as a product, though both draw on some of the same weather stations. All hours and days in a season are averaged as eastward and northward components, then interpolated to the model's 2.5° grid.

**Dates.** Day 5 = March–May, day 20 = June–August, day 35 = September–November, day 50 = December–February. RimWorld's calendar has no exact match, so repeat the scores with the reference shifted one month earlier and later. The unshifted match is the headline result. The shifted runs only show sensitivity.

**Heights.** Surface = 10 m. Lower = 850 hPa. Upper = 250 hPa. The model's heights have no defined pressure, so the lower and upper matches are assumptions. Exclude cells where land elevation times land fraction exceeds 1,500 m from 850 hPa and sea-level pressure, where the reference is extrapolated below ground.

**Calm.** Exclude direction where the model is under 0.08 rel_wind or the reference seasonal mean is under 1 m/s (10 m and 850 hPa) or 2 m/s (250 hPa). Report the share excluded. A regional mean under either threshold is reported as calm and not scored.

**Measures.** Area weighted.
- Shortest angular error of the regional mean wind, plus the median cell error and share within 45°.
- Agreement labels on the regional mean wind: within 45° agrees, 45–90° partial, over 90° opposes.
- Seasonal turning from day 20 to day 50, model against reference.
- Vector correlation of the wind maps. Correlation of pressure anomalies after removing each global mean.
- One scale factor per height, by least squares over all four dates, to draw relative winds in m/s. It affects maps and speed ratios only, never direction.

**Regions.** Degrees east, degrees north.

| Region | Longitude | Latitude | Why |
|---|---|---|---|
| Japan | 128 to 146 | 30 to 45 | Owner's first case |
| Arabian Sea | 55 to 72 | 8 to 22 | Indian monsoon reversal |
| India and Bay of Bengal | 75 to 95 | 8 to 24 | Indian monsoon reversal |
| North Atlantic westerlies | −50 to −10 | 42 to 57 | Midlatitudes |
| North Pacific westerlies | 160 to −140 | 38 to 52 | Midlatitudes |
| North Pacific trades | −170 to −120 | 10 to 20 | Trades |
| North Atlantic trades | −55 to −25 | 10 to 20 | Trades |
| South Pacific trades | −150 to −100 | −20 to −10 | Southern control |
| South Atlantic trades | −30 to 5 | −22 to −8 | Southern control |
| Southern Indian Ocean westerlies | 40 to 110 | −55 to −42 | Southern control |
| South Pacific westerlies | −170 to −90 | −55 to −42 | Southern control |
| Northern Australia | 120 to 145 | −20 to −10 | Southern monsoon |

**Controls.** Each uses the frozen equations.
1. Shared flow, where all heights take the lower direction.
2. Belts only, with `thermal_enabled=False`. This removes land–sea heating and the temperature-driven thickness at the two upper heights. The seasonal belt shift stays on.
3. Observed temperature, replacing 1B's temperatures with ERA5 2 m air temperature for the same season, reduced to sea level by the model's own lapse rule. Each date gets its own input with winter and summer both set to that season's value, so the frozen code runs untouched. Differences from the unchanged run show input error. Errors that remain belong to the model or the date and height matching.

**Reader checks before scoring.** Coordinate order and pressure levels come from the files. December–February pressure must be higher over Siberia (100°E, 50°N) than the Aleutians (180°, 52°N). Arabian Sea 10 m wind (62°E, 14°N) must blow from the southwest in June–August and northeast in December–February. The 850 hPa wind at 45–55°S must blow toward the east. Tibet must be colder than the Bay of Bengal.
