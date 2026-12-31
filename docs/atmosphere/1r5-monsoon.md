# 1R-5 · General monsoon and regional recovery

## Registered protocol · 26 December 2026

Codex substituting for Claude Code. The [roadmap](../../IMPLEMENTATION_PLAN.md#atmosphere-1r-5) and preceding diff at `42470a2` were reviewed. No new blockers or open PRs. Prior carryovers and the two P3 exceptions stand. The owner skipped the ocean drag trial. No new worlds, game work, reserved seeds, currents or ridge deflection.

### Hypothesis and fixed ladder

A heated landmass can move the pressure minimum away from the equator across a whole longitude sector, including coastal water. A broad high plateau might strengthen the gradient without applying the same deep low to every hot desert. Test the low first, then an upper high and winter ridge. This is a pressure approximation to seasonal convergence migration. It does not calculate precipitation or transport moisture. No momentum adjustment in this run because a residual after correcting pressure has yet to be established.

[Equations](../../tools/atmosphere/regional_1r5.py) operate on frozen P3 at `1538a05`. All widths are degrees, heights metres and pressure increments relative hPa. S is P3 spherical Gaussian smoothing. R(x,a,b) is smoothstep on the clipped fraction (x−a)/(b−a). For each hemisphere h = ±1 let y = h × latitude, s = max(0,h × land phase)² and w = max(0,−h × land phase)². G(c,b) = exp(−0.5((y−c)/b)²). B(x,c,b) averages a field over latitude at each longitude with weights cos(latitude) × G(c,b).

With land fraction L and P3 seasonal sea-level temperature minus its annual mean D, define H = L × R(D,0,5).

- Continental extent F = R(B(S9(H),23,7),0.04,0.55).
- Plateau A = R(B(S12(H × R(land elevation,500,3000)),31,8),0.03,0.28).
- Winter extent C = R(B(S10(L × R(−D,0,8)),30,9),0.10,0.65).

| Tier | Contribution in each hemisphere |
|---|---|
| T1_land | Axis x = 17 + 5s, strength q = 9F. Add d = s q (0.40 G(3,9) − G(x,9)) at surface and 0.88d at 850 hPa. |
| T2_plateau | Replace x with 17 + 5s + 4A and q with 6F + 10A. This changes both strength and position. |
| T3_column | Keep T2 and add s (2F + 9A) G(28,12) at 250 hPa. |
| T4_winter | Keep T3 and add r = 6w C G(29,10) at surface and 0.8r at 850 hPa. |

Sum each layer across hemispheres, apply S3, multiply by 1 − R(|latitude|,29,40), add to P3 pressure and solve with unchanged P3 damping. The taper can influence winds near its edge. Pressure components and unused shared controls remain P3 diagnostics.

### Evaluation and selection

Run `python3 -B -m tools.atmosphere.run_1r5` once after registration. The [runner](../../tools/atmosphere/run_1r5.py) requires a fresh `.local/atmosphere/1r5/`. Check frozen inputs against 1P. Score P0, P3 and T1–T4 on days 5, 20, 35 and 50. M5 is an Earth reference only. Use 1P masks, cosine weighting and calm thresholds. Use daily-free Earth for decisions and ERA5 temperature separately for diagnosis. Render JJA/DJF winds at P3 scales, seasonal pressure residuals and 11-dev winds.

- Retain all [1P checks](1p-core-physics.md#pre-registered-pass-marks-7-gates), reporting the original unwaived result. Replace only the midlatitude decision with all previously agreeing P0 rows, requiring agreement and error increase ≤10°. The two accepted surface rows must stay at or below P3 error. Require seasonal global correlation ≥P0 − 0.02. Keep the 1P health and annual and per-date ocean belt limits on the three exports.
- Require all six [recovery rows](../../IMPLEMENTATION_PLAN.md#atmosphere-1r-5) individually. The P0 limit also applies to both JJA upper rows even when they recover agreement. Report gaps to M5 and P3 separately.
- Both South Asian boxes require JJA surface and lower errors ≤45°, surface turning ≥90° and surface agreement in both seasons. West Africa and Northern Australia require surface turning ≥90° and agreement in each season with a defined reference. A calm reference is unassessable, never evidence of agreement. A calm model cannot establish a turn. Label a failure of either external reversal regional at most.
- Recommend the first T tier passing every check for review. Otherwise recommend no freeze. No post-score tuning. Stop before 1O.

## Results and recommendation · 26 December 2026

**No freeze.** Scored once at `3dc13f3`. Every T candidate restored the South Asian summer winds and both external surface reversals. All failed the open-ocean 850 hPa belt check, two winter recovery checks and the strict North Pacific comparison. Keep P3 as the accepted planetary base. Stop before 1O.

**T3 is the best starting point for further diagnosis.** T1 already reverses the circulation. T2 brings the northwest Indian low close to ERA5 and improves all four South Asian summer direction errors. T3 restores both upper winds without changing the two lower layers. T4 reduces the number of failing ocean cases from three to one, but worsens the Indian winter error and recovers no additional row. No evidence here calls for a momentum adjustment.

### Seasonal circulation

Errors are degrees from ERA5. Summer pairs are surface / 850 hPa. Turns are absolute JJA–DJF surface differences, with 90° required. The last two columns give West Africa and Northern Australia. West Africa's DJF reference mean is calm, so its winter direction remains unverified. All four T candidates agree with the West Africa JJA and both Northern Australia surface references.

**1b_seasonal**

| Run | Arabian Sea JJA | India and Bay JJA | Sea / India turns | W. Africa turn | N. Australia turn |
|---|---|---|---|---|---|
| P0_control | 169.5 / 168.6 | 172.0 / 166.7 | 7.0 / 11.0 | 27.2 | 1.9 |
| P3_belts | 164.2 / 175.9 | 158.3 / 173.2 | 17.1 / 29.1 | 106.4 | 2.7 |
| T1_land | 8.1 / 12.9 | 10.7 / 14.1 | 173.3 / 176.8 | 168.5 | 174.4 |
| T2_plateau | 1.9 / 6.2 | 7.8 / 10.7 | 179.4 / 179.7 | 164.9 | 174.6 |
| T3_column | 1.9 / 6.2 | 7.8 / 10.7 | 179.4 / 179.7 | 164.9 | 174.6 |
| T4_winter | 1.9 / 6.2 | 7.8 / 10.7 | 179.7 / 179.1 | 168.9 | 176.4 |
| M5_ref | 179.7 / 178.8 | 143.2 / 169.8 | 15.6 / 57.0 | 138.7 | 3.5 |

**observed_temperature**

| Run | Arabian Sea JJA | India and Bay JJA | Sea / India turns | W. Africa turn | N. Australia turn |
|---|---|---|---|---|---|
| P0_control | 176.8 / 173.3 | 167.6 / 164.9 | 19.1 / 2.2 | 37.5 | 1.6 |
| P3_belts | 147.5 / 176.0 | 180.0 / 170.6 | 39.2 / 3.4 | 130.5 | 3.6 |
| T1_land | 15.8 / 16.9 | 7.5 / 11.9 | 171.0 / 175.9 | 172.3 | 175.5 |
| T2_plateau | 7.4 / 8.9 | 6.3 / 10.0 | 179.3 / 177.0 | 169.8 | 174.1 |
| T3_column | 7.4 / 8.9 | 6.3 / 10.0 | 179.3 / 177.0 | 169.8 | 174.1 |
| T4_winter | 7.4 / 8.9 | 6.3 / 10.0 | 177.8 / 178.0 | 172.6 | 174.9 |
| M5_ref | 151.4 / 143.4 | 169.5 / 166.7 | 51.6 / 3.3 | 144.1 | 2.2 |

**Arabian Sea 850 hPa.** Triplets are whole / south / north. Force bearings point toward the pressure force. ERA5 gives 352.4° / 351.4° / 353.4°. Coverage is the percentage of moving cell area within 45°.

| Run | Input | Errors (°) | Coverage (%) | Force (°) |
|---|---|---|---|---|
| P0_control | 1b_seasonal | 168.6 / 164.3 / 171.3 | 0.0 / 0.0 / 0.0 | 183.8 / 185.2 / 182.9 |
| P0_control | observed_temperature | 173.3 / 167.6 / 177.2 | 0.0 / 0.0 / 0.0 | 188.6 / 188.3 / 188.8 |
| P3_belts | 1b_seasonal | 175.9 / 174.4 / 177.7 | 0.0 / 0.0 / 0.0 | 184.1 / 184.9 / 183.3 |
| P3_belts | observed_temperature | 176.0 / 179.2 / 169.4 | 0.0 / 0.0 / 0.0 | 193.1 / 189.4 / 196.7 |
| T1_land | 1b_seasonal | 12.9 / 13.6 / 8.2 | 92.7 / 100.0 / 84.4 | 358.2 / 358.4 / 357.5 |
| T1_land | observed_temperature | 16.9 / 15.3 / 20.3 | 83.7 / 95.2 / 71.8 | 352.9 / 356.6 / 344.5 |
| T2_plateau | 1b_seasonal | 6.2 / 16.1 / 15.3 | 90.5 / 90.4 / 90.6 | 7.1 / 356.2 / 22.3 |
| T2_plateau | observed_temperature | 8.9 / 17.2 / 9.6 | 95.1 / 90.4 / 100.0 | 3.9 / 355.0 / 16.4 |
| T3_column | 1b_seasonal | 6.2 / 16.1 / 15.3 | 90.5 / 90.4 / 90.6 | 7.1 / 356.2 / 22.3 |
| T3_column | observed_temperature | 8.9 / 17.2 / 9.6 | 95.1 / 90.4 / 100.0 | 3.9 / 355.0 / 16.4 |
| T4_winter | 1b_seasonal | 6.2 / 16.1 / 15.3 | 90.5 / 90.4 / 90.6 | 7.1 / 356.2 / 22.3 |
| T4_winter | observed_temperature | 8.9 / 17.2 / 9.6 | 95.1 / 90.4 / 100.0 | 3.9 / 355.0 / 16.4 |

### Six regional checks

Each entry gives error in degrees, agreement label, within-45° coverage and calm share in percent. The reference is M5 for JJA and P0 for DJF. The 45° recovery criterion and full P0 regression check both apply in summer. Values below are rounded for display.

| Region | Reference | P3 | T1 | T2 | T3 | T4 |
|---|---|---|---|---|---|---|
| West Africa surface JJA | 12.61 agrees · 85.1% / 0.0% | 52.75 partial · 43.2% / 12.4% | 7.46 agrees · 100.0% / 0.0% | 4.45 agrees · 100.0% / 0.0% | 4.45 agrees · 100.0% / 0.0% | 4.45 agrees · 100.0% / 0.0% |
| West Africa lower JJA | 18.60 agrees · 85.2% / 32.3% | 140.40 opposes · 24.3% / 27.3% | 20.10 agrees · 93.2% / 27.3% | 18.13 agrees · 93.2% / 27.3% | 18.13 agrees · 93.2% / 27.3% | 18.13 agrees · 93.2% / 27.3% |
| Arabian Sea upper JJA | 19.12 agrees · 97.6% / 0.0% | 52.65 partial · 36.2% / 7.0% | 52.65 partial · 36.2% / 7.0% | 52.65 partial · 36.2% / 7.0% | 1.20 agrees · 81.3% / 0.0% | 1.20 agrees · 81.3% / 0.0% |
| India and Bay of Bengal upper JJA | 11.40 agrees · 98.3% / 0.0% | 56.28 partial · 54.0% / 5.3% | 56.28 partial · 54.0% / 5.3% | 56.28 partial · 54.0% / 5.3% | 13.93 agrees · 98.3% / 0.0% | 13.93 agrees · 98.3% / 0.0% |
| Arabian Sea surface DJF | 3.75 agrees · 100.0% / 2.3% | 19.95 agrees · 95.3% / 2.3% | 19.90 agrees · 95.3% / 2.3% | 19.92 agrees · 95.3% / 2.3% | 19.92 agrees · 95.3% / 2.3% | 19.61 agrees · 97.6% / 2.3% |
| India and Bay of Bengal lower DJF | 2.46 agrees · 75.0% / 15.8% | 13.08 agrees · 84.7% / 19.2% | 13.08 agrees · 84.7% / 19.2% | 13.08 agrees · 84.7% / 19.2% | 13.08 agrees · 84.7% / 19.2% | 15.06 agrees · 61.9% / 8.8% |

T3 and T4 recover all four summer rows. Against M5, T3 reduces both West Africa errors and the Arabian Sea upper error. Its India upper error remains 2.53° higher than M5. The two winter misses still agree within 45° but exceed the tighter P0 limits of 13.746° over the Arabian Sea at the surface and 12.462° over India at 850 hPa. All T candidates worsen the accepted North Pacific surface JJA error by 0.000003–0.000006°. This counts under the exact rule despite negligible magnitude. The North Atlantic exception is unchanged. See `recovery.csv` for every gap and `regressions.csv` for every violation.

### Planetary and development checks

Daily-free Earth, four seasons. Pressure columns give minimum global correlation, minimum tropical change vs P0 and mean absolute southern / northern polar band biases in hPa. Trade changes are four-season surface direction error changes vs P0 in North Pacific, North Atlantic, South Pacific and South Atlantic order. Turning gives tropical / midlatitude means. All T candidates passed the global and tropical pressure, trade and turning, upper trade, health and seasonal pressure non-regression tests. All retain zero opposing upper trades. The raw 1P midlatitude and development belt gates failed for every T candidate.

| Run | Recovered | Global | Tropical Δ | S / N | Trades Δ (°) | Turning (°) | Opposing / 16 |
|---|---|---|---|---|---|---|---|
| P0_control | 4/6 | 0.5957 | 0.0000 | 14.95 / 10.87 | 0.0 / 0.0 / 0.0 / 0.0 | 22.95 / 12.81 | 9 |
| P3_belts | 0/6 | 0.8403 | -0.0050 | 3.33 / 3.27 | -17.3 / -18.9 / -18.4 / -17.0 | 15.38 / 5.79 | 0 |
| T1_land | 2/6 | 0.8550 | -0.0069 | 3.46 / 3.13 | -16.6 / -17.8 / -18.8 / -17.4 | 15.46 / 5.79 | 0 |
| T2_plateau | 2/6 | 0.8546 | -0.0050 | 3.43 / 3.17 | -16.6 / -18.2 / -18.7 / -17.2 | 15.61 / 5.79 | 0 |
| T3_column | 4/6 | 0.8546 | -0.0050 | 3.43 / 3.17 | -16.6 / -18.2 / -18.7 / -17.2 | 15.61 / 5.79 | 0 |
| T4_winter | 4/6 | 0.8547 | -0.0050 | 3.33 / 3.27 | -17.1 / -18.2 / -18.7 / -17.2 | 15.67 / 5.79 | 0 |

Worst median error increases in degrees vs P0 across all exports. Each pair gives surface / lower. The first two pairs each have a 10° limit. Full per-date results are diagnostic. All Earth and development runs had zero non-finite values, seam flags and wrap differences.

| Run | Annual | Open ocean | Full per date |
|---|---|---|---|
| P0_control | 0.00 / 0.00 | 0.00 / 0.00 | 0.00 / 0.00 |
| P3_belts | 1.81 / 0.46 | 1.36 / 2.69 | 6.32 / 4.63 |
| T1_land | -0.80 / 1.24 | 9.65 / 24.22 | 13.73 / 29.06 |
| T2_plateau | 1.06 / 2.48 | 5.93 / 16.96 | 13.03 / 27.41 |
| T3_column | 1.06 / 2.48 | 5.93 / 16.96 | 13.03 / 27.41 |
| T4_winter | 1.85 / 0.89 | 6.93 / 16.35 | 13.29 / 18.05 |

**All failing open-ocean rows**

| Run | Export | Day | 850 hPa Δ vs P0 | Δ vs P3 |
|---|---|---|---|---|
| T1_land | 11-dev | 20 | 22.369 | 19.679 |
| T2_plateau | 11-dev | 20 | 16.901 | 14.210 |
| T3_column | 11-dev | 20 | 16.901 | 14.210 |
| T1_land | 11-dev | 50 | 24.219 | 23.742 |
| T2_plateau | 11-dev | 50 | 16.960 | 16.482 |
| T3_column | 11-dev | 50 | 16.960 | 16.482 |
| T4_winter | 11-dev | 50 | 16.345 | 15.868 |
| T1_land | 11-dev-earth40 | 20 | 10.910 | 12.981 |
| T2_plateau | 11-dev-earth40 | 20 | 10.723 | 12.794 |
| T3_column | 11-dev-earth40 | 20 | 10.723 | 12.794 |

### Interpretation and handoff

T3 raises JJA global pressure correlation from 0.840 to 0.855 and tropical correlation from 0.747 to 0.815. Its northwest India anomaly reaches −11.02 hPa against −11.36 observed. The Sahara still falls too low (−5.08 vs −1.62). The Mascarene and Siberian highs remain weak (+7.26 vs +12.38 and +6.91 vs +16.18). Japan's summer surface error improves from 30.5° to 25.1°, with winter near 24.3°. The four-season pressure changes and all regional direction changes from P3 are in `pressure.csv` and `regions.csv`.

Inspected `maps/T3_column_Asia.png` and `maps/T3_column_dev.png`. Summer surface inflow and upper easterlies over the Arabian Sea follow ERA5 across much of the basin. The 11-dev lower maps show a broad fast tropical band in the summer hemisphere. Because the pressure amplitude is computed per longitude, it can extend over open ocean far from the land that generated it. That is a hypothesis for the belt failures. Before adding currents, investigate the distance from heated land of the affected ocean cells and the winter pressure gradients over both South Asian boxes. No follow-up experiment has been run.

Evidence lives in `.local/atmosphere/1r5/` with 25 seasonal maps, nine CSVs, `results.json` and `manifest.json`. All 41 source and 35 output hashes verified. Compared shared columns against archived 1P tables for P0, P3 and M5 on Earth (936 regional and 24 pressure rows) and P0 and P3 on development worlds (24 rows). All matched exactly. No tuning, game launches, reserved seeds or full suites. Independent review and owner decision pending.

## Review · 26 December 2026 · Claude Code

**No freeze stands.** The code matches the registered equations and the 1R-5 session log shows no scoring before `3dc13f3`. The findings below correct parts of the interpretation above. The registered protocol and results are unchanged.

1. **The two winter misses come from 1P's drag change.** Arabian Sea surface DJF error is 3.75° in P0, 19.55° in P1_drag and 19.95° in P3. India 850 hPa DJF is 2.46°, 13.09° and 13.08°. T1–T3 have no winter term for the cooled hemisphere, and T4 worsens India to 15.06°. With drag frozen, winter pressure gradients are unlikely to be the right lever.
2. **The 29–40° taper creates a false easterly jet.** Averaged over 60–120°E at 33.75°N in JJA, T3's 850 hPa zonal wind is −1.66 relative (about −9.7 m/s at P3 scale) against −0.1 m/s in ERA5. With the taper removed it is −0.82. 11-dev shows the same bands on days 20 and 50. No registered check covers this.
3. **The open-ocean misses are mainly near heated land.** The hypothesis above pointed to distant ocean. In 11-dev summer tropics on day 50, median 850 hPa error within 10° of heated land rises from 17.5° in P3 to 81.7° in T3. A smaller rise appears in the winter tropics on day 20 (39.3° to 60.6°). Midlatitude ocean is nearly flat. The target belts contain no monsoon, so a real reversal also scores as error.
4. **Speeds were neither scored nor reported.** JJA means in m/s at P3 scale:

   | Region and height | P3 | T3 | ERA5 |
   |---|---:|---:|---:|
   | India and Bay 250 hPa | 4.8 | 32.8 | 11.0 |
   | Arabian Sea 250 hPa | 7.1 | 23.7 | 12.3 |
   | India and Bay 850 hPa | 2.3 | 13.4 | 7.8 |

5. **Some regional results need context.** The Arabian Sea 850 hPa error of 6.2° averages −16.1° in the south and +15.3° in the north. T1 is closer in both halves. The Saharan JJA low deepens from −0.99 hPa in P3 to −5.08 in T3 against −1.62 in ERA5, so deserts are not yet separated from monsoon land. Japan's JJA 850 hPa error rises from 7.0° to 12.5°.
6. **The North Pacific miss is numerical noise.** It fails the registered rule by 0.000006°. Later stages need a tolerance.

**Checks.** Reproduced 1,017 daily-free regional errors exactly. Matched 936 regional, 24 pressure and 24 development control rows against 1P, plus all 41 code and 35 output hashes. Input hashes equal the 1P manifest, but three source XML files were not located for independent re-hashing. The no-taper comparison and distance bands were in-memory review diagnostics, not candidates. No game tests or reserved seeds.

**Next.** [1R-5b](../../IMPLEMENTATION_PLAN.md#atmosphere-1r-5b) makes one narrow correction round from T3.
