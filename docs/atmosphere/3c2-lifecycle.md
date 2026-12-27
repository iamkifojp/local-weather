# 3C-2 · Storm growth, decay and recovery

## Diagnosis · 28 December 2026

Claude Code substitutes for Codex. Phase gate clear through the [3C-1b review](3c1-formation.md#claude-code-review--28-december-2026). One read-only diagnosis of the current rules on the accepted births (years 0–2, no trails, no meetings) and every fourth observed Earth start.

| | 11-dev | earth30 | earth40 | Earth |
|---|---:|---:|---:|---:|
| Median life, hours | 87 | 102 | 84 | 108 |
| Alive at 120 h | 40% | 44% | 37% | 47% |
| Never above the starting 14 m/s | 5% | 10% | 7% | 37% |
| Median latitude at the end | 20° | 20° | 20° | 20° |
| Reach 30° while alive | 6% | 12% | 10% | 19% |
| Would reach 30° if kept alive | 85% | 85% | 90% | 67% |
| Loss after peak from land / cold / shear | 59 / 15 / 26% | 34 / 19 / 46% | 46 / 15 / 39% | 54 / 34 / 13% |

Steering already carries most storms to temperate latitudes. They die first. Two rules have almost no effect: the relief for storms meeting a front (front contact is near zero below 35°) and the dry-air loss (0% of losses). Growth potential also drops from 20 m/s to nothing at 26 °C.

## Registration

Written before any candidate rule was run. Offline only. Births, steering, size rules, starting wind, 336 h limit and the 10 m/s endpoint stay fixed. Code: [lifecycle_3c2.py](../../tools/atmosphere/lifecycle_3c2.py), [run_3c2.py](../../tools/atmosphere/run_3c2.py), [score_3c2.py](../../tools/atmosphere/score_3c2.py).

### Rules

`moist = clip((q − 0.28) / 0.30, 0, 1)`, `dry = clip((0.70 − q) / 0.45, 0, 1)`. Rates per hour.

| Rule | Change from the current rules |
|---|---|
| `sea` | Potential tapers from 20 m/s at 26 °C to 0 at 22 °C. A storm above its potential weakens toward it instead of toward zero. A weaker storm may strengthen up to it, so at most to about 20 m/s near 26 °C. |
| `vent` | Shear hurts more in dry air and less in moist air. Growth: shear excess × (0.7 + 0.6 dry). Loss: × (0.5 + dry). Dry-air loss starts at q 0.55 with rate 0.010. |
| `land` | Weakens at 0.095 toward a leftover wind of `13 · moist · exp(−land hours / 48)` m/s, then at 0.02. The 0.095 rate and roughly 13 m/s level follow Kaplan and DeMaria's inland decay. No leftover in dry air. Land hours recover at half speed over water. |
| `post` | Below 26 °C and beyond 18° latitude, shear in moist air turns the storm post-tropical over 2 days or more. This removes up to 65% of cold and shear loss. It never adds wind. |
| `full` | All four. |

Constants come from the sources and shapes above, not from scores. No second setting will be tried in this round.

### Earth clock

Three clocks: season advances at 60/365.25 of elapsed time, weather systems and wobble run hourly from the starting season, and wakes use true hours since 1990. The old fused clock must reproduce saved 3C storms exactly before the new clock is used. Earth has no formation target.

### Arms and measures

- **Coupled:** `control` and `full`, each without and with trails, on all worlds. Single rules with trails on the generated worlds. Births are forced and held fixed. Meetings and wakes are resolved again for each arm. Year −1 births supply wakes and survivors. Score years 0–2.
- **Matched:** every rule, and the 1.1 rule, on the no-trail control path. This separates wind changes from path changes.
- **Report:** survival at 48 and 120 h, life, share that never strengthens, peak wind, 24 h loss after peak, pressure and radii, main cause of ending, re-entry and recovery, first and repeat landfall, landfall at or beyond 30°, crossings and their severity, spacing conflicts, survival without conflicting births, named examples. Compare with 1.1 and original 3C over years 0–2.
- **Endpoint, report only:** life with a 7.5 m/s end, and with 10 m/s held for 12 h, from the same wind curves.

### Pass criteria for `full` with trails

1. **Safety.** On each generated world zero crossings through 336 h, zero invalid steps, jumps, oscillations and all-land gains, speed below 30 m/s, and pooled turns 15–85% with spread ≥ 6°.
2. **Longer lives.** Share alive at 120 h at least 10 points above control on each world.
3. **Temperate coasts.** At least 5% of storms make landfall at or beyond 30° on each world.
4. **No overcorrection.** Median peak wind within 25% of control, share alive at 120 h no more than 20 points above 1.1, and at most 15% reach the 336 h limit.
5. **Cutoffs.** Unit checks: any storm up to 60 m/s ends within 30 h over dry land and 72 h over moist land, and never gains over land.
6. **Earth.** Against control with trails on the corrected clock: 120 h survival error against observations no larger, and equal-basin landfall error no more than 2 points worse. Observed survival is the last fix with USA wind ≥ 20 kt.

The limits use saved baselines for years 0–2. Alive at 120 h: 42 / 66 / 60% for 1.1 and 38 / 44 / 36% for control. A 10-point ceiling over 1.1 would have left almost no room on 11-dev, so it was set to 20 before any new rule was scored.

**Precondition.** `control` with trails must reproduce the accepted 3C-1b births, five-day counts, turns, spread and peak speed. A rehearsal on control arms only passed on all three worlds, with no crossings through 336 h and no spacing conflicts.

**Named examples.** Per world, `full` against `control` with trails: largest life gain, largest life loss, strongest landfall at or beyond 30°, and largest recovery after leaving land. Ties go to the lower ID.

Crossings on Earth are reported for 3C-3, not a pass mark here. A miss stops the round for the owner. Run once.

### Commands

```sh
export PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages
python3 -B -m unittest tools.atmosphere.test_3c2
python3 -B -m tools.atmosphere.run_3c2 rehearse && python3 -B -m tools.atmosphere.score_3c2 rehearse
python3 -B -m tools.atmosphere.run_3c2
python3 -B -m tools.atmosphere.score_3c2
```

Raw tracks go to `.local/atmosphere/3c2/`, tables and maps to `docs/atmosphere/3c2/`.
