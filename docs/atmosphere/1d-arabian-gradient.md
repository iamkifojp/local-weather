# Arabian Sea · 1D follow-up

25 December 2026 · Codex · Owner authorized diagnosis of the 1D miss only. Retain frozen M5 and the original ≤45° mark. No 1E work or new candidate.

## Diagnostic design fixed before measuring

Use the 1C day 20 (June–August) Arabian Sea box, 55–72°E and 8–22°N, ≤1,500 m grid-mean land relief, cosine weights and original calm rules. Verify the M5 replay against the frozen lower pressure and winds. Report the full box, plus southern and northern halves split at 15°N to expose cancellation. Keep all cells for regional means and jointly moving cells for wind agreement. These subregions are explanatory only.

1. Compare the downhill direction of M5 lower pressure with ERA5 negative 850 hPa geopotential gradient. Use the same spherical finite differences after interpolating the seasonal mean to 2.5°. Also compare surface pressure directions. Inspect belt, thermal and thickness terms separately. Bearings point **toward** the destination, clockwise from north. Reverse wind bearings for the original source convention.
2. Decompose the regional wind bearing discrepancy into force bearing difference and difference in net force-to-wind turning. These are bearings of mean vectors. Spatial weighting contributes to the latter. Compare individual cell errors as well.
3. Diagnostic only, rotate each M5 force to the ERA5 force bearing at fixed local M5 magnitude, rotation and damping. Separately check the full reference gradient with M5 response, normalized by a single positive factor matching regional mean force magnitude. Neither substitution qualifies for acceptance. Keep pressure magnitudes in their respective units.

## Finding

**M5 still fails at 48.85° against 45°.** Its 850 hPa analogue loses the northward pressure force south of 15°N. The lower wind there goes northwest on average while the reference goes nearly east. The northern half alone is within 25.2°. No M5 settings changed.

The original score compares wind **from** 211.55° in M5 with 260.40° in ERA5. Below, all bearings point **toward** motion or downhill force. Force on an isobaric surface points down the geopotential gradient ([University at Albany dynamics review](https://www.atmos.albany.edu/facstaff/brose/classes/ATM316_Fall2014/resources/Review.pdf#page=5), see also [UC Davis momentum equation](https://climate.ucdavis.edu/ATM121/AtmosphericDynamics-Chapter03-Part01-NaturalCoordinates.pdf#page=43)). M5 lower pressure is a proxy. Angles are comparable across the two products. Their gradient magnitudes have different units.

| Box | Cells | Force M5 / ERA5 | Wind M5 / ERA5 | Absolute wind error | Area within 45° |
|---|---:|---:|---:|---:|---:|
| Whole | 42 | 329.51° / 352.43° | 31.55° / 80.40° | 48.85° | 40.0% |
| South | 21 | 261.37° / 351.38° | 315.29° / 79.09° | 123.80° | 14.3% |
| North | 21 | 346.58° / 353.45° | 57.56° / 82.76° | 25.19° | 66.6% |

The regional force points 22.92° too far west. M5 turns that mean force clockwise by 62.04° and ERA5 winds lie 87.97° clockwise from their mean force. The 25.93° difference in effective turning plus 22.92° gives the 48.85° wind gap. This identity does not isolate friction. Spatial cancellation, wind strength and processes absent from M5 all affect the turning of regional means. Median cell force error is 69.58°, much larger than the mean-vector gap. No cells were calm in the full-box wind comparison.

### Where the force changes sign

Northward components of the lower pressure force in relative hPa per degree of arc. Belt and heating contributions include both surface and lower smoothing. Thickness is the lower layer's additional temperature term. The three terms reconstruct the negative lower pressure gradient to floating-point precision.

| Box | Belt | Thermal | Thickness | Net north | Net east |
|---|---:|---:|---:|---:|---:|
| Whole | −0.2631 | +0.4774 | −0.1192 | +0.0951 | −0.0560 |
| South | −0.2258 | +0.3364 | −0.1201 | −0.0096 | −0.0632 |
| North | −0.3016 | +0.6235 | −0.1183 | +0.2036 | −0.0486 |

In the south the thermal term falls just short of the combined opposing terms and the sum is slightly negative. The westward component dominates. Thirteen southern cells have southward force, versus zero in ERA5. The southern mean surface force is already wrong (227.98° vs 348.81°). Across the whole box its discrepancy appears to be only 4.43° because the northern part offsets it. The earlier sea-to-inland pressure drop cannot resolve this pattern. The lower thickness term alone does not explain it.

### Fixed-response diagnostics

| Force supplied to M5 | Regional wind error | Median cell error | Area within 45° |
|---|---:|---:|---:|
| Unchanged | 48.85° | 74.50° | 40.0% |
| ERA5 orientation, local M5 magnitudes | 19.76° | 24.83° | 97.6% |
| ERA5 orientation and relative magnitude pattern | 24.86° | 24.83° | 97.6% |

Giving the solver only the observed force direction improves southern wind error from 123.80° to 31.80° and northern error from 25.19° to 12.87°. The regional mean speed changes because local vectors cancel less. The full-reference scale is 0.00519176, the ratio of weighted means of local force magnitudes. The two reference diagnostics share local directions and differ in regional weighting. Neither changes the acceptance result. The result suggests investigating the spatial reach of the global heating and belt terms before changing damping. It does not justify feeding ERA5 into the model or fitting a local correction.

## Reproduce

Use the [1C environment and credits](1c-earth-comparison.md#credits) and [M5 frozen inputs](1m-m5-m8.md#provisional-freeze). The separate WeatherBench 2 ERA5 1990–2019 geopotential chunk contains three pressure levels. Metadata and level coordinates select index 1 within chunk 3 (850 hPa). Use all four 6-hourly values per day across 92 days. Native units are m²/s². The download matched the published MD5 in base64 `5YHd7fCrOJLp6lm76NPC7A==`. Contains modified Copernicus Climate Change Service information 2026 via [WeatherBench 2](https://github.com/google-research/weatherbench2). Neither the European Commission nor ECMWF is responsible for use of this information.

```sh
mkdir -p .local/atmosphere/1d-gradient
curl -fsSL -D .local/atmosphere/1d-gradient/headers -o .local/atmosphere/1d-gradient/geopotential.blosc https://storage.googleapis.com/weatherbench2/datasets/era5-hourly-climatology/1990-2019_6h_128x64_equiangular_with_poles_conservative.zarr/geopotential/0.0.3.0.0
.local/atmosphere/1c/venv/bin/python -m tools.atmosphere.readers.z850_1d
python3 -m tools.atmosphere.run_1d_gradient
python3 -m tools.atmosphere.render_1d_gradient
```

Day 20 surface and lower pressure and both lower wind components matched the frozen arrays exactly. Recomputed wind and the component sum passed the numerical checks. The original error reproduced within 1e−10°. Verified `cells.csv` and `results.json` against the manifest and inspected `bearings.png` in the output directory. No other experiments, game tests, reserved seeds or 1E work.
