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
