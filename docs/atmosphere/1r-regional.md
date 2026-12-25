# 1R · Prescribed Earth circulation

25 December 2026 · Codex. Owner authorized Earth-specific geography for a **combined feasibility experiment first**. The 1D miss (48.85° at 850 hPa), weak offshore anomalies, rejected ridge adjustment and absence of a general candidate remain recorded. M5 is the unchanged comparison. No 1E or procedural work.

## Protocol before scoring

Compare one complete `1r-earth-combined-v1` prescription against frozen M5, using [regional.py](../../tools/atmosphere/regional.py). No isolated jet, pressure or ocean trials. Retain M0 as the original 1C regression reference. Model settings come from a schematic interpretation of the literature and engineering judgment. The team has seen the regional scores in prior work. This is an in-sample feasibility check, not independent validation. No ERA5 arrows, geopotential or SST values are copied into the prescription.

- The [India Meteorological Department](https://imdpune.gov.in/faq_monsoon.php) describes the Mascarene High, equator crossing near Kenya, passage along Somalia and summer extension to India. [IMD's jet discussion](https://mausam.imd.gov.in/newdelhi/mcdata/press_release_hi.pdf#page=29) and [Journal of Climate](https://journals.ametsoc.org/view/journals/clim/36/17/JCLI-D-22-0804.1.xml) guide the height, bend and speed scale. Prescribe a curved seasonal wind corridor from 65°E, 26°S to 96°E, 22°N via the Somali coast and India, with a weaker northeast monsoon returning southwest in winter. Use a 6° Gaussian width, 4° tangent averaging, lower peak target 4 relative units (about 19 m/s using the previous M5 display scale), surface factor 0.68 and up to 16° turning. Replace at most 90% of the local velocity, with smooth edges. No direct upper jet.
- Pressure targets in relative hPa use a +10 southern Indian Ocean high, −13 northwest Indian low and −5 Bay trough. Use +8 continental high and −5 ocean low in winter. Blend with the underlying M5 pressure anomaly using a tapered regional window, up to 90% replacement. Send the pressure change through M5's existing vertical smoothing and recompute winds before blending the prescribed flow. The direct wind contribution need not balance the pressure. Check the pressure field separately.
- Summer and winter use squared positive and negative halves of a 60-day cosine peaking at day 20. The prescribed annual ocean corridors follow the broad [western and eastern boundary current patterns](https://assets.press.princeton.edu/chapters/i9534.pdf#page=6). Add [summer upwelling near Somalia and Oman](https://agupubs.onlinelibrary.wiley.com/doi/full/10.1029/2024JC022023). Peak temperatures and widths are assumptions. Gulf Stream extension +4°C, Kuroshio, Agulhas and East Australian +3°C, California and Benguela −3°C, Humboldt −4°C, summer western Arabian Sea −3°C. Limit to majority ocean. As in 1D transfer half the anomaly to ocean air, accounting for mixed cells and the annual mean. No land, lake or rainfall adjustment. Prescribed pathways represent climatic effects without deep circulation.
- **Unchanged 1M Earth checks.** Use the original four dates, masks and calm rules. On 1B require summer Arabian Sea and India/Bay surface and lower errors ≤45° and surface turns ≥90°. No 1C agreement lost or worsened by >10°, and no seasonal pressure correlation loss >0.02 versus 1C. Report the same regression comparisons against M5, both check regions and winter effects.
- **Additional evidence for the whole system.** Require increased day 20 within-45° non-calm area in both boxes at both heights vs M5. Require lower summer pressure anomaly RMSE over low ground in 40–100°E, 35°S–35°N and lower Arabian Sea regional force bearing error vs ERA5 850 hPa geopotential. Require the original South Asian direction and reversal marks with ERA5 land-only and all-tile temperatures. For ERA5 ocean or all-tile substitution the supplied ocean air supersedes the artificial increment. Keep pressure and wind prescriptions active for all substitutions. Report the unprescribed western Africa and northern Australia checks separately.
- Require reduced annual mean absolute SST anomaly error vs 1D's inferred route on its four boxes (equal weighting of boxes). Report each season and the summer upwelling box 48–62°E, 3–22°N. Use the same zonal centering, SST mask and cosine weights. For annual means use one quarter of peak seasonal cooling. Check finite fields and seam flags. Report paired offline timings for the four dates on prepared grids. No game performance inference.
- Stop after this comparison even if it succeeds. A directly imposed regional wind can pass a directional test while masking a pressure problem. The outcome cannot demonstrate which individual mechanism is necessary, whether the flow is dynamically self-consistent or whether it generalizes to other worlds.

## Results · 25 December 2026 · Claude Code substituting for Codex

**The combined system does not pass its protocol: 8 of 10 requirements met.** It reproduces the summer monsoon winds, but it worsens three winds that agreed in 1C and turns the Arabian Sea pressure force too far east. This was the only scoring run. No settings changed. Nothing is frozen and 1E stays blocked.

| Requirement | M5 | 1R | Result |
|---|---|---|---|
| South Asian direction ≤45° and reversal ≥90° on 1B | Missed at 48.85° | Worst direction 14.34°, smallest turn 171.03° | Pass |
| No 1C agreement lost or worsened by >10°, pressure correlation loss ≤0.02 | Passes | 3 wind regressions, all pressure correlations rose | **Fail** |
| More area within 45° in both boxes at both heights | 40.0–51.2% | 96.6–100% | Pass |
| Lower June–August pressure RMSE, 40–100°E, 35°S–35°N | 3.15 hPa | 2.75 hPa | Pass |
| Lower Arabian Sea 850 hPa force bearing error | 22.92° | 38.27° | **Fail** |
| South Asian marks with ERA5 land temperature | Reversed | Pass | Pass |
| South Asian marks with ERA5 temperature everywhere | Reversed | Pass | Pass |
| Lower annual SST error than 1D's route (2.61°C) | – | 1.40°C | Pass |
| Finite fields | 0 non-finite | 0 non-finite | Pass |
| Seam flags | 0 | 0 | Pass |

### South Asian winds

June–August regional direction errors in degrees and regional mean speeds in relative units.

| Region and height | Error M5 → 1R | Speed M5 → 1R | Area within 45° M5 → 1R |
|---|---:|---:|---:|
| Arabian Sea, surface | 36.65 → 4.20 | 0.24 → 1.78 | 42.2 → 97.7% |
| Arabian Sea, 850 hPa | 48.85 → 1.69 | 0.25 → 2.42 | 40.0 → 100% |
| India and Bay, surface | 31.33 → 4.88 | 0.49 → 1.02 | 42.0 → 98.1% |
| India and Bay, 850 hPa | 32.51 → 14.34 | 0.40 → 1.40 | 51.2 → 96.6% |

This agreement is largely built in. Up to 90% of the wind in the corridor is prescribed along the route the literature describes. For the same reason, the passes with ERA5 temperatures show that the prescription overrides the temperature response, not that the response is fixed.

### What failed

- **Arabian Sea upper wind, June–August:** 20.44° in 1C and 20.50° in M5, now 72.35°. No upper jet is prescribed, so this comes from the pressure and ocean-temperature changes passed to that height.
- **Arabian Sea surface wind, December–February:** 2.77° in 1C and 2.89° in M5, now 16.49°. It still agrees with ERA5 but exceeds the 10° regression limit.
- **Northern Australia surface wind, September–November:** 41.93° in 1C and 42.86° in M5, now 45.08°, just over the limit. The seasonal wind, pressure and upwelling terms are zero on that date, so only the year-round ocean temperatures can cause it.
- **Pressure under the monsoon wind:** the 850 hPa force should point toward 352°. M5 points to 330° and 1R to 31°. South of 15°N the error improved from 90.01° to 31.60°, but in the north it grew from 6.87° to 44.03°. The prescribed wind hides this, as the protocol warned.

Against M5 directly, the same three winds regress, plus Arabian Sea upper wind in December–February (0.71° → 10.72°, 0.004° over the limit).

### Other checks

- **Winter:** Arabian Sea 850 hPa error rose from 1.40° to 8.89° and India and Bay from 2.16° to 4.57°. India and Bay surface improved from 14.50° to 8.35°. December–February pressure RMSE in the Indian Ocean box improved from 2.95 to 2.51 hPa. March–May and September–November worsened slightly (2.81 → 2.86 and 3.04 → 3.12 hPa).
- **Unprescribed regions on 1B:** West Africa and Northern Australia keep their reversals. With ERA5 land temperatures both still miss, as in M5.
- **Cost:** four dates on a prepared grid took a median 18.7 ms against 13.2 ms for M5 (30 interleaved repeats, offline Python). This says nothing about in-game cost.

Annual SST error in °C. The last box is reported only and is not part of the four-box mean.

| Region | No anomaly | 1D | 1R |
|---|---:|---:|---:|
| Japan | 0.81 | 0.69 | 0.85 |
| North Atlantic | 3.11 | 3.17 | 2.19 |
| California | 3.52 | 2.82 | 1.16 |
| Atacama | 4.61 | 3.75 | 1.40 |
| Western Arabian Sea | 0.50 | 0.58 | 0.39 |

Japan is worse than applying no anomaly: +1.25°C prescribed against +0.79°C in ERA5. Its error is largest in spring and winter. In June–August the western Arabian Sea averages −1.17°C against −1.20°C in ERA5, and its error falls from 1.41°C in 1D to 0.77°C. The boxes do not test the areas in the [1D review](1d-terrain-ocean.md#review--25-december-2026--claude-code) where 1D had the wrong sign.

### Conclusion for owner review

Prescribing Earth's circulation can reproduce the intended monsoon wind pattern and most of the ocean warmth. As built, the wind and pressure do not support each other over the Arabian Sea, and the pressure change disturbs the upper wind. This run cannot say which part is necessary or whether any of it works on other worlds.

## Reproduce

Needs the 1B inputs, [1C climatology](1c-earth-comparison.md#reproduce), [M5 freeze](1m-m5-m8.md#provisional-freeze), [1D SST](1d-terrain-ocean.md#reproduction-and-evidence) and [850 hPa geopotential](1d-arabian-gradient.md#reproduce). No new data. [ERA5 credits](1c-earth-comparison.md#credits) apply.

```sh
python3 -m tools.atmosphere.run_1r
```

The prescription was committed at `f7d5c31` and the runner at `2621f1b`, before scoring. A dry run with M5 in place of the prescription reproduced M5's marks and pressure results exactly. That dry run also revealed the annual SST pass before the runner was committed, because the check reads the prescribed ocean anomaly directly. The other nine outcomes were first seen in the scoring run. All 42 M5 arrays matched. The 10 output hashes and all code hashes match `.local/atmosphere/1r/manifest.json`. `results.json` includes timings, so its hash will differ on a rerun. That directory holds `results.json`, five tables and four map sheets, all inspected. East Asia is little changed. No game launch, development worlds, reserved seeds or 1E work.
