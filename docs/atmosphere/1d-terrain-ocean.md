# Stage 1D · Mountains and ocean warmth

25 December 2026 · Codex substituting for Antigravity. Owner launched after the [conditional M5 freeze](1m-m5-m8.md#provisional-freeze). Review found no earlier blockers. M5's 48.8° Arabian Sea error is deferred only until this stage exits.

## Protocol before scoring

Run **off** (frozen M5), **terrain**, **ocean** and **both** with the same 2.5° grid, 1B inputs, 11-dev, earth30, earth40 and days 5, 20, 35, 50. Keep the M0 control (1C on Earth, 1A on procedural worlds). No retuning, reserved worlds, game launch, currents from reference data or runtime changes.

- **Terrain.** Use the gradient of land-fraction-weighted elevation smoothed at 1.5°. Attenuate the upslope normal component by up to 45% at surface and 22% at lower height. Reduce downslope speed by up to 20% and 10% respectively. Scale both by slope magnitude divided by magnitude plus 100 m/degree, with additional cosine taper near poles. Keep pressure and upper winds unchanged. Compare with matched untreated winds. Sample Taiwan (118–124°E, 21–26°N), Rockies (120–104°W, 38–52°N), New Zealand (165–179°E, 47–39°S). Group cells by signed incident wind along the slope, excluding calm and slopes below 10 m/degree. Compare turns, speeds and median cell errors against ERA5. The 2.5° grid can show broad shelter only.
- **Ocean.** Use the annual mean M5 surface circulation to advect a persistent western-boundary warm and eastern-boundary cool signal on connected ocean cells. Sources use the west minus east land fraction across up to four ocean steps, scaled by 3°C and a 12–55° latitude window. Spread along poleward and eastward routes with local winds, damping on each step. Apply 50% of the SST anomaly to ocean air at both endpoints, with zero land/lake increment. Planetsmith OceanCurrentPass already adjusts land. Keep existing seafloor drag unchanged to isolate the two effects.
- **Independent SST.** Use the withheld ERA5 SST field from the same WeatherBench 2 climatology as 1C (1990–2019). Compare annual and four seasonal anomalies from the same-latitude ocean mean, using ocean fraction ≥0.9, finite SST and cosine weights. Japan (140–160°E, 28–38°N), North Atlantic (65–30°W, 35–48°N), California (135–120°W, 27–40°N), Atacama (85–70°W, 28–16°S). Compare to zero anomaly. SST is independent of the predictors but shares the wind reference product. Do not compare absolute ocean air temperatures to SST.
- **Decision.** Retain the original 1M gates against M0 (including the 45° day-20 Arabian Sea lower limit, 90° surface turn, 10° regression limit, 0.02 pressure tolerance, finite winds, zero seam flags and ≤10° core-band degradation). Retain both reversal checks as diagnostics. For an added effect require lower pooled annual box SST mean absolute error than zero for ocean and lower pooled median absolute surface direction error on moving ridge samples than matched untreated for terrain. Prefer fewer effects among passes, then smaller Arabian Sea lower error. If none qualifies, preserve M5 as the provisional comparison only and report to owner before 1E. Do not open parity-beta. Carry the same procedural tolerances to any later confirmation, with the candidate pinned before confirmation.

## Exit decision · 25 December 2026

**No configuration qualifies. The owner-approved 1M deferral has reached its review point.** The lowest Arabian Sea June–August 850 hPa regional error was 48.85° with M5 alone, 3.85° above the unchanged 45° limit. Keep M5 as a comparison only. No new candidate is frozen. Do not open 1E without an owner decision.

Drop this terrain adjustment from consideration for now. It slowed flow on both sides of ridges and worsened pooled direction. Retain the offshore anomaly as an experiment for revision. It improves the SST comparison but weakly represents poleward warmth and worsens the deferred wind error. Before further tuning, inspect the orientation of lower pressure gradients and wind components over the Arabian Sea. A scalar pressure drop alone cannot explain the wind angle.

### Matched Earth results

Summer direction errors are surface / 850 hPa in degrees. Turning is the day 20 to 50 surface angle in the Arabian Sea / India and Bay of Bengal. Last columns give Arabian Sea lower regional speed (relative), area within 45° of ERA5 among moving cells and sea-to-inland surface pressure drop per 1,000 km. M0 is 1C, off is 1M. The reference lower speed is 12.06 m/s in different units and the ERA5 pressure gradient is +3.45 hPa per 1,000 km.

| Configuration | Arabian Sea | India and Bay | Turning | Speed | Within 45° | Gradient |
|---|---|---|---|---|---|---|
| M0 | 174.46 / 170.92 | 176.06 / 167.33 | 12.94 / 14.62 | 0.916 | 0% | −1.782 |
| Off | 36.65 / 48.85 | 31.33 / 32.51 | 161.72 / 167.63 | 0.248 | 40.0% | +4.019 |
| Terrain | 36.74 / 48.97 | 29.88 / 32.11 | 161.74 / 169.37 | 0.244 | 40.0% | +4.019 |
| Ocean | 38.06 / 49.65 | 31.38 / 32.39 | 160.08 / 167.61 | 0.253 | 40.0% | +4.017 |
| Both | 38.22 / 49.78 | 29.94 / 31.98 | 160.04 / 169.35 | 0.249 | 40.0% | +4.017 |

- The lower wind came from 210.6–211.6° versus 260.4° in ERA5. Even the strongest of these four winds missed by 49.65°. All other South Asian marks passed. No loss of 1C agreement or >10° regression occurred among previously agreeing winds. Minimum seasonal pressure correlation changes were +0.0080 without and +0.0086 with the ocean effect. West Africa and Northern Australia retained modeled reversals.
- The winter Siberian High remained +9.36 to +9.37 versus ERA5 +16.2 and M0 +1.36. Japan winter surface error ranged from 37.75° to 38.40° versus M0 39.65°. Replacing land temperatures alone still reversed summer flow relative to ERA5 (Arabian Sea 166.4–168.2°, India 168.6–169.3° surface error). The ocean increment stays fixed for land-only substitution. ERA5 ocean or all-tile substitution supersedes it. These sensitivity runs do not score acceptance.
- No change to 1C's seafloor roughness drag, tropical upper-wind formulation or 1B seasonal inputs. These experiments cannot rule out those sources of error.

### Broad terrain response

Median surface direction error over 145 matched moving cell-dates rose from 31.02° to 31.69° without ocean and from 30.84° to 31.61° with ocean. All four dates contribute. Cells can change sides between seasons. This is a slope-based regional sample including adjacent offshore cells. Windward is positive incident upslope flow. Lee is descending flow with speed damping only. No wind shadow is traced across multiple cells.

| Region | Windward / lee cell-dates | Median windward turn | Windward error before → after | Lee speed before → after |
|---|---|---|---|---|
| Taiwan | 10 / 14 | 2.07° | 50.40° → 51.06° | 0.74 → 0.73 |
| Rockies | 15 / 41 | 5.61° | 33.85° → 38.34° | 0.65 → 0.59 |
| New Zealand | 24 / 41 | 3.52° | 37.06° → 35.75° | 1.06 → 1.03 |

The table pairs terrain with off. New Zealand improved locally but the Rockies worsened more. Taiwan has only six grid positions across its box. The numbers do not establish colony-scale winds or validate shelter speed against observations.

### Offshore temperatures

Annual mean absolute error averaged equally over the four boxes fell from 3.015°C to 2.607°C. The comparison is against zero additional anomaly. Each box uses cosine-weighted cell errors. SST is interpolated with valid weights renormalized near missing land values. The inferred route is persistent and has no seasonal variation.

| Region | Cells | ERA5 mean anomaly | Model mean anomaly | Error off → ocean |
|---|---:|---:|---:|---:|
| Japan | 31 | +0.79 | +0.22 | 0.81 → 0.69 |
| North Atlantic | 66 | +2.43 | +0.07 | 3.11 → 3.17 |
| California | 27 | −3.52 | −0.70 | 3.52 → 2.82 |
| Atacama | 25 | −4.61 | −0.86 | 4.61 → 3.75 |

The North Atlantic error increased in every season. Both cool coasts improved in every season. Japan improved except in winter. The short, damped stencil produces weak nearshore anomalies and misses the Atlantic extension. Planetsmith's OceanCurrentPass classifies shoreline land and carries influence inland. No land temperature, rain, terrain or lake value was adjusted here.

### Development worlds

For 11-dev, earth30 and earth40 the maximum increases in median prevailing-belt error versus 1A were as follows. All three heights remained finite, no flagged seams occurred and all increases stayed within 10°.

| Configuration | Surface | Lower |
|---|---:|---:|
| Off | 6.70° | 8.86° |
| Terrain | 6.53° | 8.84° |
| Ocean | 6.63° | 8.88° |
| Both | 6.43° | 8.87° |

## Review · 25 December 2026 · Claude Code

**The exit decision stands.** An in-memory rerun matched every saved pass mark on Earth and the development-world maxima. No scoring bugs found. These findings do not change the 1R protocol.

- **The offshore rule has the wrong sign in places.** It warms every western ocean edge and cools every eastern one from 12° to 55° latitude. The areas below were chosen after seeing the map, so they are supporting evidence only. They use the same annual SST, zonal centring, mask and weights as the four scored boxes.

| Area | Bounds | ERA5 mean anomaly | Model mean anomaly | Error off → ocean |
|---|---|---:|---:|---:|
| Western Europe | 20°W–0°, 36–55°N | +3.14 | −0.51 | 3.19 → 3.65 |
| Labrador and Newfoundland | 65–45°W, 45–55°N | −2.91 | +0.41 | 2.91 → 3.32 |
| Western Australia | 100–116°E, 35–18°S | −0.30 | −0.67 | 0.74 → 1.01 |

- Strengthening the rule would worsen these areas. It still helps where it acts: error fell from 2.04 to 1.70°C over the 598 cells with an inferred anomaly above 0.3°C. 1R scores the original four boxes, so a pass there will not show this is fixed. Revisit it with any general model.
- **Lee shelter is untested, not rejected.** 96 of the 145 ridge samples are lee cells, where the rule changes speed but never direction. Of the 49 windward samples, 34 worsened and 15 improved, which supports dropping the deflection. Shelter speed was not compared with observations.
- **Record-keeping.** `run_1d.py` does not check for finite winds. The review checked all three heights in every Earth and development-world run and found no non-finite values. The two follow-up manifests omit their plots and `belts.csv`. The gradient manifest keys code by file name, so it records only one of two `__init__.py` files.

## Reproduction and evidence

Protocol and equations committed at `6ede9f6`. Use the [1C environment, reference and credits](1c-earth-comparison.md#credits), existing exports and [frozen 1M archive](1m-m5-m8.md#provisional-freeze). Python 3.14.8, NumPy 2.5.5, Pillow for maps and the existing numcodecs environment for SST. NOAA's directory responded late. We used the separate ERA5 SST variable to match dates and grid. The downloaded chunk matched the published MD5 (base64 `rHGpAsjSIf41Ik6nqk5P2g==`). Of 8,192 reference positions, 6,228 had finite SST at the first time step. Equal-hour and day means use all 366 climatological days. The reader converts kelvin to °C. Contains modified Copernicus Climate Change Service information 2026 via [WeatherBench 2](https://github.com/google-research/weatherbench2). Neither the European Commission nor ECMWF is responsible for use of this information.

```sh
mkdir -p .local/atmosphere/1d
curl -fSL -D .local/atmosphere/1d/sst.headers -o .local/atmosphere/1d/sst.blosc https://storage.googleapis.com/weatherbench2/datasets/era5-hourly-climatology/1990-2019_6h_128x64_equiangular_with_poles_conservative.zarr/sea_surface_temperature/0.0.0.0
.local/atmosphere/1c/venv/bin/python -m tools.atmosphere.readers.sst_1d
python3 -m tools.atmosphere.run_1d
```

All 42 M5 arrays matched exactly. Reference checks passed and 18 output hashes matched `.local/atmosphere/1d/manifest.json`. The same directory holds `regions.csv`, `gradients.csv`, `centres.csv`, `pressure.csv`, `ocean_turning.csv`, `development.csv`, `ridges.csv`, `sst.csv` (day 0 annual), `results.json` and nine map sheets. Regional arrow lengths use one M5 scale per layer across all configurations. Global maps use relative model speeds. No gameplay tests, full suite, new worlds, reserved inputs or 1E work.
