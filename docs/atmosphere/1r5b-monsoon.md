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

## Results and recommendation · 26 December 2026

**Recommend U2_broad.** Scored once at `d167944`. U2 is the first tier to pass every registered check. U1 fails only the jet limit (5.11 m/s). U3 also passes. Nothing is frozen until the owner accepts.

Daily-free Earth, JJA unless noted. Errors are degrees from ERA5. Speeds are ratios to ERA5 at P3 scale.

| Measure | P3 | T3 | U1 | U2 | U3 | Limit |
|---|---:|---:|---:|---:|---:|---:|
| Arabian Sea surface / 850 hPa error | 164.2 / 175.9 | 1.9 / 6.2 | 2.8 / 6.4 | 3.9 / 8.0 | 0.9 / 4.2 | 45 |
| Arabian Sea 850 hPa south / north error | 174.4 / 177.7 | 16.1 / 15.3 | 16.9 / 16.5 | 17.4 / 10.4 | 14.0 / 16.5 | report |
| India and Bay surface / 850 hPa error | 158.3 / 173.2 | 7.8 / 10.7 | 8.4 / 10.8 | 8.9 / 11.2 | 9.0 / 11.1 | 45 |
| Arabian Sea 250 hPa error | 52.7 | 1.2 | 16.5 | 16.1 | 16.1 | 29.85 |
| India and Bay 250 hPa error | 56.3 | 13.9 | 21.2 | 23.7 | 23.7 | 24.46 |
| Arabian Sea 850 / 250 hPa speed | 0.24 / 0.57 | 0.71 / 1.92 | 0.53 / 1.02 | 0.60 / 1.17 | 0.53 / 1.17 | 0.5–1.5 |
| India and Bay 850 / 250 hPa speed | 0.30 / 0.44 | 1.72 / 2.98 | 1.32 / 1.40 | 1.24 / 1.43 | 1.11 / 1.43 | 0.5–1.5 |
| Worst false jet, m/s | 0 | 13.33 | 5.11 | 4.81 | 4.81 | 5 |
| Worst ocean rise vs P0, away from coasts | — | 10.84 | 9.52 | 9.09 | 8.30 | 10 |
| Worst ocean rise vs P0, all ocean, 850 hPa | — | 16.96 | 16.12 | 15.58 | 15.50 | report |
| Saharan low, hPa (ERA5 −1.62) | −0.99 | −5.08 | −4.3 | −4.1 | −3.3 | report |
| Northwest Indian low, hPa (ERA5 −11.36) | −0.4 | −11.0 | −9.6 | −9.9 | −9.8 | report |
| Japan 850 hPa error | 7.0 | 12.5 | 16.7 | 18.4 | 18.4 | report |
| JJA pressure correlation, global / tropical | 0.840 / 0.747 | 0.855 / 0.815 | 0.858 / 0.819 | 0.859 / 0.822 | 0.862 / 0.838 | report |

All U tiers reverse surface winds by at least 160° in all four monsoon regions. West Africa's DJF reference is calm, so its winter direction remains unverified. Both winter exceptions stay within tolerance of P3 (19.93° and 13.08° in U2). The original 1P midlatitude and all-ocean belt gates still fail as written. They pass only under the accepted exceptions and the revised ocean rule.

### Limits of this result

- **Margins are thin.** U2 clears four limits narrowly: false jet, India 250 hPa direction and speed, and away-from-coast ocean.
- **South Asian agreement is calibrated.** Strengths were chosen from T3's scored results. Later confirmation on independent worlds still matters.
- **Japan's summer 850 hPa direction worsens** by 11.4° from P3. It still agrees within 45°. This is U2's largest regional loss from P3.
- **Deserts are only partly separated.** U2's Saharan low is still about 2.5 hPa too deep. U3 is closer.
- **West African 850 hPa wind is about 3.5 times ERA5**, on a weak 1.25 m/s reference.
- On observed temperatures, U2 agrees in every South Asian and external monsoon row with a defined reference. India's 250 hPa JJA error is 32.2° there.

U3 improves pressure, the Sahara and West African speed, but lowers Arabian Sea 850 hPa speed to 0.53. The registered order selects U2.

### Evidence

`.local/atmosphere/1r5b/` holds 25 maps, eleven CSVs, `results.json` and `manifest.json`. All 43 code and 37 output hashes verified. P0, P3, T3 and M5 match 1R-5 exactly where tables overlap (1,248 regional, 32 pressure and 36 development rows). No non-finite values, seam flags or wrap differences. Inspected U2's Asia and `11-dev` maps, where T3's straight bands near 30–35° are gone. The shared map helper titles the regional maps "1R-5". No tuning after scoring, game launches or reserved seeds.

## Owner decision · 26 December 2026

**U3_reach is frozen at `d167944` as the atmospheric base for 1O.** The registered order recommended U2. Both tiers passed every check, and the owner chose U3 after seeing the scores because it performs slightly better overall. This is a post-score choice between two passing tiers, not a new threshold or tuning.

A check of saved scores plus an in-memory comparison on the four scored worlds found no blocker:

- No regional wind changes agreement label between U2 and U3 on either input. The largest U3 loss is 2.5° (West Africa 850 hPa JJA). The largest gain is 3.8° (Arabian Sea 850 hPa JJA).
- Tropical land with a surface wind turn of at least 90° between days 20 and 50, U2 then U3: Earth 54% and 51%, `11-dev` 60% and 55%, `earth30` 46% and 47%, `earth40` 52% and 53%. At 850 hPa, U3 is lower on Earth (67% to 63%) and higher on all three development worlds.
- Mean tropical summer wind over land is about 5–14% weaker than in U2.

**Carried forward with U3.** Arabian Sea 850 hPa JJA speed is 0.53 times ERA5 against a 0.50 minimum, so later stages have little room to weaken it. Large dry interiors turn less often than in U2 (surface, `11-dev`: 53% to 46%). The remaining limits listed above also apply, including Japan's JJA 850 hPa error of 18.4°. P3 stays as the fixed comparison.

## Review · 26 December 2026 · Antigravity

Reviewed `bc4f976..b1d022d` against the registered protocol, saved outputs, code, and maps.

- **Integrity verified.** `43/43` code hashes and `37/37` output hashes match `.local/atmosphere/1r5b/manifest.json` at `d167944`. Input hashes match 1R-5, all `1,248` overlapping control rows (`P0`, `P3`, `T3`, `M5`) match `.local/atmosphere/1r5/regions.csv` with zero differences, and `regional_1r5b.py` / `run_1r5b.py` match the registered protocol. Both `U2_broad` and `U3_reach` pass all 14 registered checks (while still failing the original 1P `midlat_non_regression` and `dev_belts` gates as written).
- **Minor reporting gaps.** `run_1r5b.py` omitted the `*_vs_p3` delta columns in `pressure.csv`, `turning.csv`, and `regions.csv` that `run_1r5.py` wrote. Only `U2_broad`'s Asia and `11-dev` maps had been visually inspected prior to acceptance; `U3_reach`'s maps were not checked before the initial freeze.
- **`U3_reach` claim audit and mechanism decomposition.** Headline whole-box errors and `[5°, 30°]` area-weighted turn figures reproduce (`67.5%` rounds to `68%` rather than `67%`), while on `[0°, 30°]` summer land speed drops up to `−15.3%` and `earth40` surface reversal is flat (`59.0% → 58.8%`). Splitting `U3`'s two edits on Earth JJA (`1b_seasonal`, day 20) shows:
  1. **Equatorial rise (`0.40G(3,9) → 0.25G(5,6)`):** drives the SLP correlation gain and `11-dev` d20 open-ocean improvement (`+9.09° → +2.73°`), but `U3`'s Arabian Sea 850 hPa whole-box gain (`7.97° → 4.18°`) comes from opposite-signed north/south cancellation (`−14.0° / +16.5°`). Force-bearing error worsens everywhere (`12.20° → 16.45°` whole, `3.37° → 6.70°` south, `23.61° → 29.91°` north), north-half wind error worsens (`10.45° → 16.48°`), surface `within_45` drops `97.6% → 88.3%`, and 850 hPa speed falls to `0.53×`.
  2. **Dry-interior cutout (`1 − 0.5D(1 − A)`):** does not fire in Australia (`max_dry = 0.00`) and punches a relative high / calm hole into the Sahara (visible in `U3_reach_Africa.png`), degrading West Africa 850 hPa `median_cell_error` (`15.96° → 27.44°`; `16.77° → 30.55°` on `observed_temperature`) and `within_45` (`96.6% → 82.9%`), Sahara surface cells (`23.6° → 31.5°`, `within_45 91.6% → 76.6%`), and Earth dry-interior surface cells (`22.7° → 37.8°`, `within_45 96.1% → 70.0%`).

### Revised owner decision · 26 December 2026

After reviewing these findings and downstream trade-offs, the owner switched the frozen 1R-5b atmospheric base for 1O from `U3_reach` to **`U2_broad`** (`regional_1r5b.LADDER[1]`) at `d167944`. `P3_belts` remains the fixed comparison.

**Carried forward with `U2_broad`.** False jet `4.81 m/s` (limit `5`), India 250 hPa JJA `23.7°` / `1.43×`, `11-dev` away-from-coast ocean `+9.09°` (limit `10°`), Japan JJA 850 hPa error `18.4°` (`+11.4°` vs `P3`), Saharan low `−4.1 hPa` (ERA5 `−1.62 hPa`), and West Africa 850 hPa speed `3.4×` on a weak `1.26 m/s` reference. Arabian Sea 850 hPa JJA speed retains more margin (`0.60×` vs `0.50×` floor).
