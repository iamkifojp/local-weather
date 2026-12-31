# 1T-6b · Equatorial winds and monsoon transitions

## Registration · 26 December 2026 · Codex

The owner approved one follow-up after [1T-6](1t6-equator-monsoon.md). The [1T-5 baseline](../../IMPLEMENTATION_PLAN.md#final-1e-freeze) remains Final. Earlier accepted exceptions stand. No 1E access, reserved worlds, new observations, game changes or freeze. Stop after one comparison and report misses.

### Review corrections

Use each world's annual mean after O3's annual anomaly, including in structural and development reports. For the observed-temperature control, use the supplied full-year mean and seasonal Earth grid for static footprints and ice. The old adapter used the single date as the annual mean. Check every candidate and its separate components for finite values and seams on Earth and the three development worlds. On Earth check the mirrored increment against 1e−7, exact solstice parity against equator alone, and exact surface pressure and wind parity outside 20° against timing alone. Restore the pre-equator e5 wind outside 20° even in combinations because the centered pressure derivative crosses the boundary. This can slightly change the historical E3+M2 scores.

### Fixed comparison

[Equations](../../tools/atmosphere/equator_1t6.py) and [runner](../../tools/atmosphere/run_1t6b.py) use the 1T-6 equations and constants except as follows. All geography comes from the input grid. The transitions below use the existing cubic smoothstep.

* Compare corrected E3+M2 and E2+M2. For the remaining arms keep E3 drag and M2 timing.
* P scales the smoothed pressure increment and C scales the momentum coefficient. Compare P alone, C alone and both (PC). Each multiplier is one minus the greater of the two hemispheres' maximum summer plateau footprint ramped from 0.15 to 0.85 and the equatorial land fraction ramped from 0.10 to 0.45. Average land after 8° spherical smoothing with a 6° Gaussian latitude weight centered on the equator. This tests whether mountain-driven monsoons and interrupted ocean fetch should limit the open-ocean trade correction.
* PC+L adds a transition-season low on the equatorward side of heated mountain ranges. For each hemisphere, smooth land fraction times the 500–3000 m elevation ramp by 8°. Average with cosine area and a 31° latitude Gaussian of width 7°. Divide by 0.45 and cap at one. Multiply by the summer plateau footprint, minus 2.4 hPa, one minus squared unlagged solar phase and a 13° latitude Gaussian of width 9°. Add to the surface timing perturbation before its existing smoothing. The western flank should favor flow from the northwest during weak transitions.
* PC+LI also reduces the surface response to extended monsoon heating inland. Blend surface vectors back toward Final by the product of the 20–31° absolute latitude ramp and the 0.25–0.8 ramp of 5° smoothed land fraction. This diagnostic leaves pressures and upper winds intact. It tests whether the autumn loss over East Asia comes from extending the surface response too far inland.

### Decision and evidence

Keep all 22 [original checks](1t6-equator-monsoon.md#protocol-for-antigravity) including the 14 inherited checks as one group at their exact caps. Add eight safeguards against Final. Allow at most five percentage points of direction loss in equatorial Indian JJA/SON/DJF, Maritime Continent SON/DJF and East Asia land SON. Allow at most 0.5 m/s more absolute mean speed error in each monsoon sea in DJF. These exploratory tolerances are fixed before scoring. Require all 30 for a pass. Rank non-baseline arms by inherited pass, total passes, original passes, summed Arabian Sea spring/summer/autumn direction scores, then world direction score, retaining listed order on ties.

Run `python3 -B -m tools.atmosphere.run_1t6b` once. It runs structure before scores and refuses to replace an existing output directory. Save per-season direction, opposition (>90°), speeds, monthly winds, development changes, exact caps, inputs and hashes under `.local/atmosphere/1t6b/`. Use the 1T-6 monthly convention and [ERA5 credits](1c-earth-comparison.md#credits). Seasonal marks use four representative model dates, each against a three-month reference.

## Results · 26 December 2026 · Codex

**No pass. Keep 1E on hold.** C+M2 ranked first because it preserved all inherited checks. It passed 19 of the original 22 and one new safeguard. PC+LI passed more checks overall but broke two inherited checks. Neither is ready to freeze.

The registered command ran once at `eb6dd1f` with Python 3.14.8 and NumPy 2.5.5. Verified 60/60 source and 6/6 output hashes against the saved manifest. All pairs and components passed structural checks on Earth and the three development worlds. No nonfinite values or seams. Maximum added mirror error was 1.67e−9. The zero-momentum control, cutoff and solstice differences were zero. The corrected E3+M2 retains all 14 inherited passes and the same three Arabian Sea misses.

### Direction within 45° of ERA5

Values are area percentages. The original column counts all inherited checks as one. Spring, summer, autumn and winter correspond to MAM, JJA, SON and DJF.

| Candidate | Inherited /14 | Original /22 | Extra /8 | Eq sea | Eq Pacific | Arabian spring / summer / autumn | Bengal spring / autumn | India spring | World |
|---|---:|---:|---:|---:|---:|---|---|---:|---:|
| Final | 14 | — | — | 40.9 | 20.9 | 7.7 / 80.6 / 0 | 0 / 0 | 12.5 | 73.1 |
| E3+M2 | 14 | 19 | 0 | 62.0 | 68.7 | 32.0 / 69.1 / 0 | 93.7 / 54.3 | 78.4 | 76.5 |
| E2+M2 | 14 | 19 | 0 | 60.1 | 62.8 | 28.1 / 70.7 / 0 | 93.7 / 58.8 | 73.8 | 76.2 |
| P+M2 | 12 | 18 | 1 | 61.9 | 68.2 | 14.8 / 70.7 / 1.8 | 84.1 / 58.8 | 73.8 | 76.2 |
| **C+M2** | **14** | **19** | **1** | **63.2** | **68.8** | **28.2 / 72.4 / 0** | **96.9 / 90.9** | **78.4** | **76.3** |
| PC+M2 | 12 | 18 | 2 | 63.3 | 68.2 | 14.8 / 74.0 / 1.8 | 84.1 / 95.4 | 73.8 | 76.2 |
| PC+L | 12 | 18 | 2 | 64.7 | 68.2 | 26.4 / 74.0 / 23.6 | 62.7 / 86.5 | 61.3 | 76.3 |
| PC+LI | 12 | 18 | 3 | 64.7 | 68.2 | 26.4 / 74.0 / 23.6 | 62.7 / 86.5 | 61.3 | 76.3 |

### Regional trade-offs

| Candidate | Eq Indian summer / autumn / winter % | Maritime Continent autumn / winter % | East Asia land autumn % | Arabian / Bengal winter m/s | Arabian winter error ° |
|---|---|---|---:|---|---:|
| Final | 76.8 / 47.1 / 64.3 | 72.1 / 69.4 | 83.6 | 4.91 / 4.95 | 20.34 |
| E3+M2 | 43.9 / 32.5 / 42.1 | 54.8 / 44.1 | 51.4 | 6.62 / 6.77 | 16.57 |
| E2+M2 | 49.6 / 34.1 / 42.8 | 54.8 / 49.9 | 51.4 | 6.44 / 6.58 | 17.37 |
| P+M2 | 64.8 / 40.6 / 48.4 | 51.9 / 48.2 | 51.4 | 5.74 / 5.15 | 22.47 |
| C+M2 | 47.1 / 52.8 / 45.2 | 52.8 / 45.8 | 51.4 | 6.61 / 6.76 | 18.39 |
| PC+M2 | 69.6 / 54.4 / 53.2 | 51.9 / 53.5 | 51.4 | 5.76 / 5.13 | 24.44 |
| PC+L | 69.6 / 56.1 / 53.2 | 49.9 / 53.5 | 45.9 | 5.76 / 5.13 | 24.44 |
| PC+LI | 69.6 / 56.1 / 53.2 | 49.9 / 53.5 | 80.9 | 5.76 / 5.13 | 24.44 |

* Reducing momentum carry-over alone restored Indian Ocean autumn and improved Bengal autumn. It barely changed winter speeds. Reducing pressure flattening improved speeds toward ERA5's 4.55 / 3.88 m/s and helped Indian Ocean summer, but every P variant exceeded the Arabian winter 20.34° cap. That one error failed both regional limits and recovery rows (5/6).
* The transition low helped Arabian autumn, yet October wind still came from 51° against 303° in ERA5, a 108° error. The share of Arabian autumn winds more than 90° wrong fell from 87.4% in Final to 58.2% in C+M2 and 43.5% in PC+LI. Winter equatorial Indian opposition rose from 17.4% to 34.1% in C+M2. Opposed shares use the same reference speed floor of 1 m/s and model floor of 0.3 m/s as 1T-5.
* Inland blending recovered 35 points over East Asia versus PC+L. The largest remaining PC+LI losses were Maritime Continent autumn and winter (22.1 and 15.9 points). Japan autumn lost 11.8 points.
* Across seasons C+M2 median absolute equatorial sea turns were 16–26° on 11-dev, 26–32° on earth30 and 24–30° on earth40. The 5–25° sea band turned 1–8° across those worlds. The inherited false jet maximum was 4.839 m/s.

**Recommendation.** Keep Final as the comparison baseline. Before another candidate round, diagnose the missing eastward component over the Arabian Sea in April and October and separate winter pressure-gradient direction from magnitude. No additional search, game launch or reserved-world validation was performed.
