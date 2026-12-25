# Stage 1C · Real Earth comparison

25 December 2026 · Claude Code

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
