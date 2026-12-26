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
