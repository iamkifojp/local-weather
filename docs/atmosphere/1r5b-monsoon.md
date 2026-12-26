# 1R-5b · Monsoon correction round

## Registered protocol · 26 December 2026 · Claude Code

One round on frozen P3, starting from [1R-5's T3](1r5-monsoon.md). The owner approved the changes and check revisions in the [plan](../../IMPLEMENTATION_PLAN.md#atmosphere-1r-5b). Phase gate clear: no open PRs or runs, and the 1R-5 misses are carried by that decision. Drag stays frozen. No currents, ridge effects, game work or reserved seeds.

### Candidates

[Equations](../../tools/atmosphere/regional_1r5b.py) reuse 1R-5's symbols: summer phase s, hemisphere latitude y, continental extent F, plateau A and Gaussian G(c,b). Units are degrees and relative hPa.

| Tier | Change |
|---|---|
| U1_soft | T3 with strength q = 4.8F + 8A (was 6F + 10A). Trough width stays 9 equatorward and becomes 14 poleward. The fade runs from 32° to 58° (was 29–40°). The 250 hPa high is s(0.8F + 3.6A)G(28,12), 40% of T3. |
| U2_broad | U1 with plateau smoothing 20 (was 12), A saturating over 0.045–0.155 (was 0.03–0.28) and q = 4.5F + 7.5A. |
| U3_reach | U2 with the equatorial rise 0.40G(3,9) replaced by 0.25G(5,6). The trough is multiplied by 1 − 0.5D(1 − A), where D ramps from 0 to 1 as 8° smoothed land fraction rises from 0.80 to 0.95. |

Axis 17 + 5s + 4A, the 0.88 factor at 850 hPa and final 3° smoothing are unchanged. D is a distance-from-water proxy for dry interiors. T4's winter ridge is dropped.

**How strengths were chosen.** Scaling between the saved P3 and T3 box winds suggested about 80% of T3 near the surface and 40% at 250 hPa. T3's plateau pull was too strong over India and too weak over the Arabian Sea, which motivates U2. These are calibrated to already scored 1R-5 results, so agreement in the South Asian boxes is not independent evidence. Footprints and D were inspected on Earth geography only.

**Computed before registration.** The runner was smoke-tested in a scratch folder with only P0, P3, T3 and M5, which 1R-5 had already scored. All 1,248 regional rows matched 1R-5. Under the new checks T3 fails three: away-from-coast ocean on `11-dev` day 20 (+10.84° at 850 hPa), speed (three of four rows) and false jet (12.65 m/s on Earth, 13.33 at worst on development worlds, where M5 has 4.62 on Earth). The jet metric was narrowed from an all-sector average to 30° stretches after that test because the average diluted T3's jet. No U candidate wind has been compared with ERA5 or the development belts before this commit.

### Checks

Run `python3 -B -m tools.atmosphere.run_1r5b` once into a fresh `.local/atmosphere/1r5b/`. Inputs, dates, masks and calm rules match 1R-5. Score P0, P3, T3 and U1–U3, with M5 as reference. All 1R-5 checks stay except:

- **Winter exceptions.** Arabian Sea surface and India and Bay 850 hPa DJF must stay within 0.01° of P3 or better. The North Atlantic and North Pacific exceptions get the same tolerance.
- **Open ocean.** The seasonal 10° limit applies away from monsoon coasts. On days 20 and 50 this excludes ocean at 0–30° in the summer hemisphere within 10° of cells whose heated land fraction exceeds 0.5 at 0–45°. Days 5 and 35 have no exclusion. The annual limit still covers every cell. Excluded cells and the original all-ocean result are reported.
- **Speed.** JJA mean wind over the Arabian Sea and India and Bay at 850 and 250 hPa must be 0.5–1.5 times ERA5, at P3 scale.
- **False jet.** Average the easterly added to P3's 850 hPa zonal wind over every 30° stretch of longitude. Its largest value at 28–55° in the summer hemisphere must be ≤5 m/s at P3 scale, on Earth and all three development worlds.

Report Arabian Sea south and north errors, the Saharan low and Japan 850 hPa beside P3 and T3.

**Selection.** Recommend the first U tier passing every check. Otherwise recommend no freeze and give the owner the choice between the best candidate and P3. No tuning after scoring and no 1R-5c.
