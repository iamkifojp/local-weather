# 1R-4-2 · Regional pressure corrections on M5

25 December 2026 · Claude Code (reassigned from Antigravity by the owner) · `1r4-regional-v1`

## Protocol registered before scoring

The [1R-4-1 diagnosis](1r4-diagnosis.md) and its [predictions](1r4-diagnosis.md#what-this-means-for-h0h4) were committed first. This run keeps frozen [M5](1m-m5-m8.md#provisional-freeze) as the planetary background and adds one pressure correction before solving winds. Earlier modules are unchanged. The Earth data have been seen before, so this is not a confirmation run.

| Candidate | Correction | Tier |
|---|---|---|
| H0_control | None. Verify all 42 frozen arrays | Reference |
| H1_reference | Full correction | 1 |
| H2_no_rows | Full correction with every latitude mean removed | 1 |
| H3_active | Correction only near seasonally heated land | 2 |
| H4_active_no_rows | H3 with every latitude mean removed | 3 |
| H5_faded_rows | Full correction with latitude means faded toward both poles | 2 |

[Equations](../../tools/atmosphere/regional_1r4.py) use 1A's spherical smoothing S with Gaussian widths in degrees and M5's sea-level temperature T.

- **Correction.** C = −0.85 S8(zonal mean T − S30(T)). This is the 1R-3 regional reference minus M5's latitude-mean reference.
- **Activation (H3, H4).** Multiply C by M5's own heating weight A before any further smoothing. A combines smoothed land share (6°, ramp 0.10–0.60), local contrast with the latitude's water temperature (5°, ramp 0–6°C) and warmth above the annual mean (5°, ramp 0–5°C). It is zero in winter.
- **Heights.** Add S3(C) at the surface, S5(S3(C)) at 850 hPa and S7.5(S3(C)) at 250 hPa, all at full weight as in 1R-3.
- **Latitude means.** At each height after smoothing, let Z be the unweighted mean of each full latitude row. H2 and H4 subtract Z. H5 subtracts (1 − w)Z, with w = 1 − smoothstep((|latitude| − 45°) / 15°).
- **Unchanged.** M5 belts, heating, thickness and all damping. No shallow heating, drag change, upstream momentum, ocean effect or place-specific rule.

**Checks before scoring.** On all five inputs and four dates, each identity must hold within 1e−9: A equals M5's weight, H1's surface pressure equals 1R-3's G3, H2 and H4 have zero latitude means at every height, and H5 equals H1 to 45° and H2 from 60°. `--check` ran and passed before registration. A dry run of the scoring path used H0 only, to test the runner. No H1–H5 score was computed.

## Decision and evidence

Run `python3 -m tools.atmosphere.run_1r4` once from the repository root with the [1R-3 inputs](1r3-regional.md#decision-and-evidence). Outputs go to ignored `.local/atmosphere/1r4/ladder/`.

- **Gates.** Identical to [1R-3](1r3-regional.md#decision-and-evidence): both South Asian boxes within 45° in JJA at the surface and 850 hPa with at least 90° surface reversal, every 1C agreement in 12 regions kept and at most 10° worse, seasonal pressure correlation loss at most 0.02, finite and seam-free fields on every input, and dev-world belt error at most 10° above 1A.
- **Daily-free input.** `1b_seasonal` uses Earth land mean ± (seasonal − daily amplitude), with water unchanged. The runner stops unless the median land swing is 9.34°C. "Holds on daily-free" means passing the same South Asian marks there. It is not a gate.
- **Selection.** Lowest passing tier on 1B, then smallest Arabian Sea JJA 850 hPa error, then candidate ID. Recommend a freeze only if the selected candidate also holds on the daily-free input. H5 was designed after seeing Earth scores, and any pass must say so.
- **Reported beside the gates.** Arabian Sea errors and coverage for the whole box and both halves split at 15°N, agreements lost against M5 and 1C on the same input across 13 regions, 30°S–30°N pressure correlation, pressure split into latitude means and deviations, and the 1R-3 diagnostics. Maps pair days 20 and 50 for South Asia, East Asia and 11-dev.
- **If nothing holds on both land inputs,** recommend against further heating-reference changes and propose one belt-movement test without running it. No tuning after scoring. No reserved seeds, game launch or 1E work.

## Results and recommendation

**25 December 2026 · No candidate passes and none is recommended for a freeze.** Scored once at `811191e` with no later change to settings. H1, H3, H4 and H5 meet the South Asian marks on 1B. Each fails another gate, and every one fails South Asia on the daily-free input. So does M5, whose Arabian Sea summer wind is then fully reversed.

### Gates on 1B

JJA errors in degrees, surface / 850 hPa. Δr is the smallest seasonal pressure correlation change from 1C. Belt Δ is the worst surface / lower change against 1A over 12 dev world–date pairs, limit 10°. All runs were finite and seam-free.

| ID | Arabian Sea | India and Bay | South Asia | Min Δr | 1C agreements worsened beyond tolerance | Belt Δ | Result |
|---|---:|---:|---|---:|---|---:|---|
| H0 | 36.65 / 48.85 | 31.33 / 32.51 | Fail | +0.0080 | None | 6.70 / 8.86 | Fail |
| H1 | 26.31 / 31.83 | 23.28 / 20.32 | Pass | −0.1215 | India 250 hPa JJA, 14.7 to 26.5° | 3.20 / 0.57 | Fail |
| H2 | 34.88 / 54.35 | 25.48 / 19.04 | Fail | +0.0152 | None | 6.03 / 8.05 | Fail |
| H3 | 23.64 / 29.25 | 22.75 / 21.22 | Pass | −0.0135 | India 250 hPa JJA, 14.7 to 42.7°. Japan 250 hPa JJA, 4.4 to 16.2° | 4.71 / **10.06** | Fail |
| H4 | 26.13 / 34.93 | 24.19 / 21.84 | Pass | −0.0122 | India 250 hPa JJA, 14.7 to 27.6°. Japan 250 hPa JJA, 4.4 to 15.4° | 5.57 / **10.23** | Fail |
| H5 | 26.31 / 31.83 | 23.28 / 20.32 | Pass | −0.0311 | India 250 hPa JJA, 14.7 to 26.5° | 6.49 / 4.98 | Fail |

H3 and H4 pass the pressure limit. Their belt misses are both on 11-dev, day 20, where M5 already uses 8.83° of the 10° allowance.

### Arabian Sea at 850 hPa on every input

Each cell gives whole-box error and coverage within 45°. South Asian marks passed in bold.

| ID | 1B | Daily-free land | ERA5 land | ERA5 ocean | ERA5 everywhere |
|---|---:|---:|---:|---:|---:|
| H0 | 48.8°, 40% | 178.8°, 0% | 167.6°, 0% | **30.9°, 52%** | 143.4°, 0% |
| H1 | **31.8°, 57%** | 177.4°, 0% | 165.5°, 0% | **28.0°, 59%** | 142.5°, 0% |
| H2 | 54.4°, 33% | 173.8°, 0% | 172.7°, 0% | **33.8°, 42%** | 155.1°, 0% |
| H3 | **29.3°, 59%** | 61.1°, 28% | 124.0°, 0% | **26.9°, 62%** | 90.3°, 7% |
| H4 | **34.9°, 47%** | 127.7°, 19% | 141.4°, 0% | **30.1°, 57%** | 117.2°, 5% |
| H5 | **31.8°, 57%** | 177.4°, 0% | 165.5°, 0% | **28.0°, 59%** | 142.5°, 0% |

Errors in the southern / northern halves:

| ID | 1B | Daily-free land |
|---|---:|---:|
| H0 | 123.8 / 25.2 | 174.9 / 163.7 |
| H1, H5 | 62.1 / 20.1 | 176.4 / 163.8 |
| H2 | 159.6 / 23.4 | 168.4 / 172.8 |
| H3 | 52.6 / 18.8 | 127.6 / 33.3 |
| H4 | 79.6 / 20.7 | 168.7 / 47.1 |

No candidate has a correct southern half on either land input.

### Pressure, lost agreements and other diagnostics on 1B

Correlations are JJA / SON. Squared error is JJA, in squared relative hPa.

| ID | Global | 30°S–30°N | Latitude-mean error | Deviation error | Agreements lost against M5 | Upper trades opposed | Reversing cells, 11-dev |
|---|---:|---:|---:|---:|---:|---:|---:|
| H0 | 0.698 / 0.705 | 0.749 / 0.781 | 25.57 | 12.20 | 0 | 9 | 3,933 |
| H1 | 0.568 / 0.582 | 0.771 / 0.836 | 39.96 | 10.77 | 4 | 11 | 3,183 |
| H2 | 0.705 / 0.711 | 0.752 / 0.802 | 25.54 | 10.77 | 1 | 10 | 3,866 |
| H3 | 0.676 / 0.706 | 0.742 / 0.787 | 25.36 | 16.28 | 2 | 9 | 3,851 |
| H4 | 0.677 / 0.705 | 0.724 / 0.782 | 25.71 | 16.28 | 2 | 9 | 3,786 |
| H5 | 0.659 / 0.686 | 0.771 / 0.836 | 29.60 | 10.77 | 4 | 11 | 3,844 |

"Lost" includes agreements that worsened by more than 10°. All but one are at 250 hPa. West Africa becomes opposing in DJF under H1 and H5 and in JJA under H3. With ERA5 temperatures everywhere, H3 and H4 recover Northern Australia's reversal (179°), which all other runs lose. H3 and H4 raise the JJA deviation error by 4.1, all of it between 0° and 60°N. They deepen land lows that are mostly too deep already. Over the Sahara (10°W–30°E, 12–30°N) H3 gives −14.9 against −10.9 in H0 and −1.6 in ERA5. That box was chosen after scoring to explain the result.

Force bearings are Arabian Sea JJA at 850 hPa, whole / south / north, against ERA5's 352.4 / 351.4 / 353.4°. Japan gives surface errors JJA / DJF and the seasonal turn. Siberia is the DJF anomaly (ERA5 +16.2 hPa). Ocean turning is JJA at 5–20° / 35–55°.

| ID | Force bearings | Japan surface | Japan 850 hPa | Japan 250 hPa | Siberia | Ocean turning |
|---|---:|---:|---:|---:|---:|---:|
| H0 | 329.5 / 261.4 / 346.6 | 29.4 / 37.9 / 60.7 | 5.1 / 7.1 | 7.4 / 4.8 | +9.4 | 22.8 / 13.1 |
| H1 | 343.9 / 320.3 / 351.4 | 27.9 / 24.5 / 75.6 | 5.5 / 4.3 | 2.9 / 8.0 | +13.6 | 23.3 / 13.2 |
| H2 | 325.7 / 227.0 / 348.3 | 33.4 / 44.1 / 50.6 | 0.7 / 12.4 | 2.6 / 7.0 | +7.5 | 22.9 / 13.2 |
| H3 | 346.2 / 329.0 / 352.7 | 23.5 / 37.9 / 66.6 | 12.1 / 7.1 | 16.2 / 4.8 | +9.7 | 22.7 / 13.2 |
| H4 | 340.5 / 303.2 / 350.9 | 25.3 / 37.9 / 64.8 | 10.5 / 7.1 | 15.4 / 4.8 | +9.4 | 22.8 / 13.2 |
| H5 | 343.9 / 320.3 / 351.4 | 27.8 / 24.6 / 75.6 | 5.7 / 4.3 | 2.9 / 8.0 | +12.4 | 23.3 / 13.3 |

Surface seasonal turns in degrees for West Africa / Northern Australia. A dagger marks failure of the 1M check, which needs a 90° turn and a local summer error of at most 45°.

| ID | 1B | Daily-free land | ERA5 land | ERA5 everywhere |
|---|---:|---:|---:|---:|
| H0 | 163.1 / 178.4 | 138.7 / 3.5† | 102.4† / 2.2† | 144.1 / 2.2† |
| H1 | 168.1 / 178.3 | 150.9 / 5.7† | 142.3 / 3.3† | 157.5 / 6.8† |
| H2 | 165.5 / 178.2 | 144.4 / 5.2† | 108.0 / 3.1† | 150.7 / 7.0† |
| H3 | 167.2 / 178.1 | 150.1 / calm† | 143.0 / 5.1† | 157.7 / 178.6 |
| H4 | 165.8 / 177.7 | 147.6 / 26.8† | 138.3 / 4.8† | 155.2 / 178.8 |
| H5 | 168.1 / 178.3 | 150.9 / 5.7† | 142.3 / 3.3† | 157.5 / 6.8† |

On daily-free land every run keeps West Africa's reversal and loses Northern Australia's.

### Predictions checked

| ID | Predicted | Outcome |
|---|---|---|
| H1 | Fails pressure | Correct |
| H2 | Keeps pressure, misses Arabian Sea | Correct |
| H3, H4 | Uncertain | Pass South Asia and pressure on 1B, fail upper winds and belts |
| H5 | Little pressure loss, part of the gain | Arabian Sea passed. Pressure loss was larger than expected and exceeds the limit |

### What this shows

1. **The input definition decides the monsoon.** Removing the daily swing from Earth's land temperatures takes M5 from 48.8° to 178.8°. M5's conditional acceptance in 1M rests on temperatures that Planetsmith's definition does not include.
2. **Limiting the correction to heated land is the only version with useful robustness.** H3 moves the daily-free error from 178.8° to 61.1°. It is still a miss with 28% coverage.
3. **Applying the correction at full strength at 250 hPa causes most of the wind losses.** The 250 hPa wind changes only through that term. Reducing it aloft is an obvious remedy for H3, but it would be tuning after scoring and would not fix the daily-free miss.
4. **A latitude fade cannot separate the wind gain from the pressure loss.** H5 differs from H2 only by the latitude means equatorward of 60°. Adding them improves the Arabian Sea and the tropical correlation, but lowers the global JJA correlation from 0.705 to 0.659. The 1R-4-1 statement that these means do not harm the global score was wrong without the gains north of 60°N.

### Recommendation

- **Freeze nothing.** M5 stays the provisional planetary baseline. Do not describe its summer monsoon as validated. 1E stays blocked.
- **Settle the input first.** Adopt the daily-free definition for Earth land before any further monsoon test. [1B](1b-real-earth.md) records that the land swing is half the gap between the hottest month's maximum and the coldest month's minimum (BIO5, BIO6), and the daily part is half the mean daily range (BIO2). Their difference approximates the monthly-mean swing that Planetsmith represents. This is an owner decision because it changes 1B and requires a fresh M5 baseline under the 1C and 1M scoring.
- **Stop changing the heating reference,** as registered. Keep H3 on record as the most robust variant.
- **Proposed single belt test, not run.** On the daily-free input, change only M5's maximum local belt shift from 6° to 12°, the value M1 already used. This tests whether the trough can follow heated land. M1 failed South Asia on 1B with that shift (147.5° surface and 172.6° at 850 hPa in the Arabian Sea), without M5's heating, so expectations should be modest. M5 is close to the dev belt limit, so the test may fail there, and the owner should first decide whether departing from Planetsmith's prevailing wind over heated land is a defect or the intended effect.
- **If that fails,** consider accepting M5 for planetary winds and documenting that monsoon reversals are limited.

### Handoff

- Ran once with Python and NumPy versions recorded in the manifest. All 37 code and 27 output hashes match. Outputs include 18 maps in `.local/atmosphere/1r4/ladder/maps/`. Viewed H3's South Asia and 11-dev maps only.
- H3's 1B map still shows summer winds too southerly across the western Arabian Sea at 850 hPa.
- Not done: independent review, reserved seeds, game launch, runtime changes, belt test or input change.

## Review · 25 December 2026 · Antigravity

Reviewed `1e6ddc4..3e371b4` (the 1R-3 review, [1R-4-1 diagnosis](1r4-diagnosis.md), and 1R-4-2 registration and results). **The conclusions stand: no H candidate passes, M5 stays provisional without validated summer monsoons, and 1E stays blocked.** Earlier sections above are unchanged.

- **Integrity and reproduction.** `git diff 811191e..3e371b4 -- tools/atmosphere/` is empty, confirming no code or setting changes after pre-registration. All 37 code and 27 output hashes in `.local/atmosphere/1r4/ladder/manifest.json` (plus 5 code and 11 output hashes in `diagnosis/manifest.json`) match. An in-memory reproduction from cached `.local/atmosphere/1b/{inputs,reference}.npz`, `.local/atmosphere/1c/era5_monthly.npz`, and the three non-reserved dev worlds (`11-dev`, `earth30`, `earth40`) matched all structural checks (`≤ 1.1e-14`), Earth H0–H5 scores and pressure correlations (`max_diff = 0.00e+00`), and dev-world `max_belt_delta` values (`max_diff = 0.00e+00`). `.local/atmosphere/1r4/` was left untouched.
- **Daily-free formula and Planetsmith match.** Checked `../planetsmith/src/Generation/Passes/SeasonalityPass.cs` (read-only): Planetsmith sets winter/summer to `mean ± swing` from latitude (`3–22°C`) and continentality with no daily component. Real Earth's `seasonalAmplitude − dailyAmplitude` has `0` negative tiles across all `171,893` land tiles (`min 0.00°C`, `p01 0.50°C`, `p05 1.03°C`, `median 9.34°C`, `max 30.11°C`) and removes the afternoon bias (NW India `41.6°C → 35.1°C` vs ERA5 `31.3°C`). M5's collapse on `1b_seasonal` (`178.8°` Arabian Sea 850 hPa, `3.5°` Northern Australia turn) is confirmed.
- **Why H1–H5 latitude means fail (meridional curvature artifact).** Evaluating `zonal_mean(T) − S30(T)` directly on day 20 shows that an isotropic 2D `30°` Gaussian blur of raw temperature acts as a meridional curvature (`∇²T`) filter rather than a regional land–sea reference: it injects `+12.83 hPa` at `76.25°S` (damaging global SLP correlation), `+7.82 hPa` at `78.75°N` (accidentally masking a pre-existing Arctic `p_belt` bias), and `−6.55 hPa` at `23.75°N` (supplying the tropical northward push while non-zonal deviations push the wrong way). This confirms the post-scoring correction on `H5` (`−0.0311` JJA correlation loss) and rules out isotropic 2D broad-blur temperature references.
- **H3 gains, misses, and maps.** Inspected `diagnosis/pressure.png` and all 18 PNGs in `.local/atmosphere/1r4/ladder/maps/`. Even in `H3_active` (`29.3°` on `1B`, `61.1°` on `1b_seasonal`), 850 hPa JJA winds in the southern Arabian Sea (`<15°N`) stay too southerly/easterly (`52.6°` on `1B`, `127.6°` on `1b_seasonal`). East Asia JJA surface winds over Japan remain too westerly/southwesterly rather than turning around the North Pacific High, and full 250 hPa propagation degrades India (`14.7° → 42.7°`) and Japan (`4.4° → 16.2°`). On `11-dev`, all six candidates are seam-free; `H3`/`H4` cross the `10°` lower belt cap (`10.06°`/`10.23°`) mainly because M5 already uses `8.83°` on day 20.
- **Six structural gaps in `1a-baseline-v1` / M5 against ERA5.** Measured directly on day 20/50 against ERA5, regional heating tweaks alone cannot close these separate core gaps:
  1. `1B` diurnal land inflation (`15.4°C` median swing vs `9.34°C` daily-free).
  2. Rigid symmetric `p_belt` knots `(-4, +9, -12, -2)`: `60–71°S` is `+13.1 to +16.1 hPa` too high vs ERA5 (`−24 to −25 hPa`), `59–74°N` is `−7.6 to −9.5 hPa` too low, and JJA `28.75°N` imposes `+6.57 hPa` vs ERA5 `+2.28 hPa`.
  3. Pure local dry thermal pressure over-deepens the Sahara (`−10.88` on `1B` / `−4.44` on `1b_seasonal` vs ERA5 `−1.62 hPa`), under-deepens NW India on `1b_seasonal` (`−2.97` vs ERA5 `−11.10 hPa`), and shifts the SH winter high onto Southern Africa (`+9.71`) instead of the Southern Indian Ocean (`+6.91` vs ERA5 `+12.38 hPa`), leaving a fake trough near `6°N`.
  4. Full `p_sfc` propagation into 250 hPa causes upper-level regressions and lets the surface subtropical gradient (`dP_sfc/dy = +0.479`) overpower weak tropical thickness (`+0.067`), inverting 9–11 tropical upper-trade boxes.
  5. Unfixed seafloor bathymetry roughness (`elev_std_m` `260–410 m` over open ocean) inflates ocean `r_sfc_eff` (`0.22 → 0.27–0.32`), causing `23–26°` surface-to-850 hPa turning and `22–45°` surface trade errors; `r_eq_low = 0.25` under-turns Arabian Sea 850 hPa flow (`~65°` vs `~88°`).
  6. Latitude-only ocean temperatures lack gyre boundary currents and upwelling (swapping ERA5 ocean temperatures alone cuts M5's Arabian Sea 850 hPa error from `48.8°` to `30.9°`).

### View on open owner decisions (and decisions recorded)

1. **Adopt daily-free Earth land input (`1b_seasonal`):** Strongly recommended and **approved by the owner on 25 December 2026**, alongside revising the dev-world `10°` prevailing-belt gate to check annual-mean and open-ocean winds instead of penalizing summer coastal monsoon reversals.
2. **Proposed single `12°` belt-shift test on M5:** Recommended **against**. `M1` already missed South Asia by `147–173°` at `12°`, and the test leaves Gaps 2–6 unaddressed. **Superseded by owner decision on 25 December 2026** in favor of planning core-physics [Stage 1P](../../IMPLEMENTATION_PLAN.md#atmosphere-1p) first.
