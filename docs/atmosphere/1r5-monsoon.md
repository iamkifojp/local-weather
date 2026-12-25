# 1R-5 · General monsoon and regional recovery

## Registered protocol · 26 December 2026

Codex substituting for Claude Code. The [roadmap](../../IMPLEMENTATION_PLAN.md#atmosphere-1r-5) and preceding diff at `1e9e32a` were reviewed. No new blockers or open PRs. Prior carryovers and the two P3 exceptions stand. The owner skipped the ocean drag trial. No new worlds, game work, reserved seeds, currents or ridge deflection.

### Hypothesis and fixed ladder

A heated landmass can move the pressure minimum away from the equator across a whole longitude sector, including coastal water. A broad high plateau might strengthen the gradient without applying the same deep low to every hot desert. Test the low first, then an upper high and winter ridge. This is a pressure approximation to seasonal convergence migration. It does not calculate precipitation or transport moisture. No momentum adjustment in this run because a residual after correcting pressure has yet to be established.

[Equations](../../tools/atmosphere/regional_1r5.py) operate on frozen P3 at `394dc75`. All widths are degrees, heights metres and pressure increments relative hPa. S is P3 spherical Gaussian smoothing. R(x,a,b) is smoothstep on the clipped fraction (x−a)/(b−a). For each hemisphere h = ±1 let y = h × latitude, s = max(0,h × land phase)² and w = max(0,−h × land phase)². G(c,b) = exp(−0.5((y−c)/b)²). B(x,c,b) averages a field over latitude at each longitude with weights cos(latitude) × G(c,b).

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
