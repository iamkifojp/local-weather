# 2B · Rain timing and daily temperatures

## Registration · 27 December 2026 · Codex

2A replay cleared in 4d96d4f. No open PRs or listed CI runs. Prior accepted limits and policy skips unchanged. Offline only. Use the exact [2A inputs and controls](2a-systems-and-fronts.md), no reserved worlds. Preserve SC+M2+I, FZ and blend_bounded at moderate pacing. Relative wind to m/s multipliers 3.792324, 5.871622 and 23.193407 from 1E (full precision in runner). All directions from, system motion toward. Calm below 0.08 relative units has no bearing.

### Calibration

No complete annual mm in the 11g exports. ClimatePass sets rainfall, then moisture advection and orography modify it. Read final SurfaceTile.rainfall in mm/year. One windowed Pickle-only export (pickle-0lwshsvd, 1/1, exit 0), no colony, no assertions. Vanilla reported no ordinary content in the temporary Pickle-only mod. Pickle discovered and executed its step. No second launch. Under ignored .local/atmosphere/2b keep Budget.cs, Budget.csproj, profile/Config, reports, the TSVs and join.json. Game 1.7.5041, all DLC, Harmony, Planetsmith, settlements addon, RimLogging and Pickle. Plain world first, then load Earth-like planet's normal elevation patch in process for 40% default and 30% with Planetsmith sea-level control. Seed local-weather-11-dev, Rand 5122, 100% coverage, normal settings. The raw reader joins by exact configuration and tile ID. All three sets of 590,492 matched coordinates (three decimals), land mask and rounded metres, no missing annual amounts. No inversion of aridity. Hilliness, monsoon, coastal anomaly and rain shadow supplied. New level 3 dependency for timing is monsoon strength. Retain 2A site choices even for mountainous or impassable tiles.

Run `python3 -B -m tools.atmosphere.budget_2b` on saved data, then `python3 -B -m tools.atmosphere.run_2b` once. Python 3.14.8 and NumPy 2.5.5. SHA-256 in world order 11-dev, earth30, earth40 followed by site lock and code.

```
2a9886d42cdaa6139a6f1eb3e32ba8a36f31e11445a3826242c1e76fbb5f6bee  .local/11g-typhoon/full-local-weather-11-dev.tsv
37678b47416f2b17f3301c0e30f040302d30800a240580107583ff35bee68f31  .local/11g-typhoon/full-local-weather-11-dev-earth30.tsv
28c7d7c3a4e51581d5f6021c0b9d76f47ab83b6cb7955cc183bae8cc430d99da  .local/11g-typhoon/full-local-weather-11-dev-earth40.tsv
3c3cf88a6b1f047ba208ed7d2b51f5ab3641ad19c552fd4e405df83182c01ad1  .local/atmosphere/2b/11-dev.tsv
ac06bc4015063b880cfe8c3cd07f6fdbe43acbd58d07e5e392a37b178e868b81  .local/atmosphere/2b/11-dev-earth30.tsv
1e6cea36cdeedaed1d1b960c2633a33045b203be97f87ac19630cc2a9f058aa1  .local/atmosphere/2b/11-dev-earth40.tsv
5bc0ba60f03b4fbb38096702292568372fb036a9ea427ef9bff0b9cc2707ef8b  .local/atmosphere/2a/pre_registration/locked_sites.json
80a579bdc29f925ad174bc97a9bb3e2d75573ef9097ab397f9daf1d5dfb66c30  tools/atmosphere/contract.py
eaa5e5fdd592f09776600a0ba9a6388d17d1c8dd07b5467f79f95fd8241056c0  tools/atmosphere/budget_2b.py
8535222d2ddcb34064659725610a71ed92da0cda814b9c93588b3c6fbc5e155d  tools/atmosphere/run_2b.py
e7ca77334ba4d6ccc857c5fc62ef12a5349014c6aee7ffe95429cd26aea1d2c5  tools/atmosphere/trace_2b.py
247e1834261f00c825d989aa3e59764e29466a26c6c06f4efd2da06cf2017d06  tools/atmosphere/weather_2b.py
```

### First pass rules

- Score absolute hours [0,4320) including prior births. Cold, shuffled (seed 7) and switched replay of the 11-dev coast, identical IDs and phases, exact numeric except shuffled tolerance 1e-6. Publish full ledgers, primary windows [15,25) and [55,65), first supplements for quiet primary windows, first wet and dry frontal examples within two hours with matching primary system throughout.
- Six upwind 2.5° samples along local 850 flow. Use nearest saved ocean date, 3×3 ocean-weighted mean with residual limited to ±2°C, 14% land drying per step, ridge depletion up to 65%. A smooth two-wave disturbance modulates convection and monsoon surges. Combine independent lift contributions by complement product. Eligibility requires lift × √moisture above 0.14 + 0.12 × dryness. One weight per hour. No veto. Test ±12% exposure by mirrored rainfall across the highest nearby ridge. Only retain if wet arrival counts align better on wetter slopes with dry crossings preserved. Reweighting alone cannot establish that, so keep diagnostic results separate.
- Scale annual weight once, zero exact, positive without eligible hours fails. Require error ≤1%, no hour over 100 mm or 10% of annual supply (design guardrails for a compressed year). Dry means zero. Compare each desert with its world's tropical moist site by wet hours each year. Both locked monsoon controls must exceed 50% raw and scaled in local warm half, NH [5,35), SH complement. Report 10% and 90% accumulation dates from local summer-centred years, wrapping within each scored year, and longest in-year dry run in hours.
- Daily solar range 3–26°C, maximum 15 local, modulated by latitude, season, continentality, aridity, moisture, lift and speed. Front transitions span four hours with 14 h relaxation, combined air effect limited to ±6°C. Rain cooling up to 3°C. Remove a continuous piecewise linear baseline fitted to each 15-day mean. Require ≤0.1°C drift each block. Snow at or below 0°C, rain above, using the same corrected temperature. No inferred cloud layers.
- Diagnostic masks in trace_2b.py. Compare days 5/20/35/50, ocean fraction >0.5 at 10–25° for trades. Earth uses verified 1B inputs and cached seasonal ERA5 winds only. Daily flux and migration are model proxies. No daily observational claims. First miss goes to owner before any correction.
