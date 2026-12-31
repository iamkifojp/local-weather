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

## Results · 28 December 2026

**`full` misses the registered marks. Nothing is accepted.** It passed safety, overcorrection, cutoffs and Earth. It missed the lifetime gain on two of three worlds and temperate landfall on all three. Registered at `17de70e`, run once in 84 s, no retuning. The precondition passed again before the new rules were read. [All marks](3c2/gates.csv).

| Mark for `full` with trails | 11-dev | earth30 | earth40 |
|---|---:|---:|---:|
| Crossings / bad steps | 0 / 0 | 0 / 0 | 0 / 0 |
| Turn share, spread | 50%, 9.3° | 62%, 11.2° | 70%, 11.7° |
| Gain in share alive at 120 h (need 10 points) | **+6.9** | +14.3 | **+7.4** |
| Landfall at or beyond 30° (need 5%) | **3.4%** | **1.5%** | **2.2%** |
| Median peak wind against control | ×1.10 | ×1.11 | ×1.07 |
| Reach the 336 h limit (at most 15%) | 3.4% | 8.3% | 5.9% |

### What changed

With trails, control → `full`. [Coupled rows](3c2/coupled.csv), [matched paths](3c2/matched.csv), [maps](3c2/tracks.png).

| | 11-dev | earth30 | earth40 | 1.1, own births |
|---|---:|---:|---:|---:|
| Alive at 48 h | 85 → 96% | 85 → 92% | 84 → 95% | 99–100% |
| Alive at 120 h | 38 → 45% | 44 → 58% | 36 → 44% | 42 / 66 / 60% |
| Median life, hours | 87 → 105 | 102 → 138 | 84 → 102 | 99 / 144 / 138 |
| Never strengthens | 5 → 3% | 11 → 2% | 7 → 2% | 13 / 6 / 11% |
| Reaches 30° alive | 6 → 9% | 12 → 21% | 10 → 18% | 44 / 63 / 59% |
| Wind lost in 24 h after peak, m/s | 3.0 → 1.3 | 2.7 → 0.6 | 2.9 → 0.6 | |
| Median pressure deficit at peak, hPa | 20 → 24 | 20 → 23 | 19 → 23 | |
| Recovers at least 2 m/s after land | 9 → 10 | 0 → 4 | 1 → 4 | |

- **By rule, points of 120 h survival (11-dev / earth30 / earth40):** `sea` +2 / +5 / +4, `vent` +1 / +5 / +4, `land` +3 / +6 / +2, `post` 0 / 0 / 0. `post` does almost nothing alone because few storms live long enough in moist air to change type. Its share inside `full` was not isolated.
- **Endings.** Shear drops from 28–46% of endings to 8–16%. Land is the largest cause on 11-dev and earth40, and ties with cold water on earth30. Outer radius changes little.
- **Wakes** change median life by 0 h and median peak wind by at most 1.1 m/s in `full`.
- **Endpoint.** Ending at 7.5 m/s instead of 10 adds about 9–13 h to mean life and 4–8 points at 120 h, with the same wind. Requiring 12 h below 10 m/s adds under 2 h.
- **Crowded births.** Meetings end 2 / 5 / 6 storms, up from 0 / 1 / 2. Longer lives put 7 / 5 / 7 accepted births within 13.5° of a living storm. [Listed](3c2/conflicts.csv), none dropped. Two die in a meeting within the first hour. Leaving crowded births out changes 120 h survival by about 1 point at most.

### Why temperate coasts stay quiet

- **Slow movement.** Storms need about 210–219 h to reach 30°, twice the 105–108 h of 1.1. Most die first.
- **Land comes first.** Storms that come ashore first do so at a median 16–19°.
- **Stronger storms take different paths on earth30.** Wind rules alone, on the control paths, land 6.0% of storms beyond 30° there, above the mark. Once the added strength feeds back into steering, 1.5% do. The six lost landfalls follow paths further east. None ended in a meeting. 11-dev and earth40 miss either way (2.6% and 3.0% on control paths).

Longer lives could still clear the mark. The 1.1 wind rule on the control paths lands 18–24% beyond 30°, at median lives of 9–12 days.

**Earth, for information only.** Measured after scoring on 1,713 observed starts at 8–20° in the seven basins. Observed tracks stop at the last wind of 20 kt or more.

| | Median life, h | Reach 30° | Landfall beyond 30° | Poleward, °/day over 72 h |
|---|---:|---:|---:|---:|
| Observed | 150 | 24% | 6.2% | 1.4 |
| 1.1 | 138 | 62% | 28.1% | 2.0 |
| Control | 120 | 13% | 2.6% | 1.1 |
| `full` | 222 | 27% | 7.2% | 1.1 |

`full` reaches 30° about as often as observed because two errors cancel: storms live too long and move poleward too slowly. The 1.1 storms follow a set latitude schedule, so every one still alive passes 30° at 126 h. The pace column uses the 1,054 storms lasting 72 h in every version.

### Earth, corrected clock

[Rows](3c2/earth.csv) and [basins](3c2/basins.csv), all 2,921 starts, with trails.

| | Control, old clock | Control, corrected clock | `full` | 1.1 | Observed |
|---|---:|---:|---:|---:|---:|
| Alive at 120 h | 42% | 48% | 69% | 61% | 65% |
| Never strengthens | 43% | 39% | 23% | 37% | |
| Landfall error, equal basins | 25.2 | 22.5 | 18.1 | 17.7 | |

- The clock alone removed 2.8 points of landfall error. The fused clock first reproduced 20 saved 3C storms exactly. The 576 h wake window holds across a year boundary.
- NW Pacific landfall error improved from −22.7 to −6.8 points and N Indian from −27.7 to −9.9. SW Indian and SW Pacific worsened to +48.6 and +51.4. Those come from steering shared by every arm.
- **Some lives are now too long.** 33% reach the 336 h limit, and 96% of N Atlantic starts are alive at 120 h against 71% observed. Median peak wind is still low, 22 m/s in the NW Pacific against 36 observed.
- **Crossings are now a real issue for 3C-3.** Live crossings rose from 7 to 31 of 2,921 (0.2% to 1.1%). Some travel 10–15° beyond the equator for 10 days and strengthen to 28–30 m/s. [Cases](3c2/crossings.csv). Generated worlds still have none through 336 h. `2014275N06166`, the longest original case, no longer crosses.

### Named examples

[Table](3c2/examples.csv) and [wind curves](3c2/examples.png), picked by the registered rule.

- **Temperate landfall:** 11-dev `1534667817782403973` peaks at 63 m/s and comes ashore beyond 30° at 40 m/s.
- **Recovery:** earth30 `10614577451429048085` crosses land, falls near 10 m/s, then regains 21 m/s over warm water. Under current rules it dies on land at 48 h.
- **Lingering:** `13668735476814468583` drifts at 14–19 m/s for 10–14 days on all three worlds.
- **Crowded:** 11-dev `9186528302488587697` dies within an hour of birth, 5.3° from a living storm.

### Decision for the owner

Both marks were missed, so nothing carries forward without a decision.

- **A. Take `full` into 3C-3 with the misses recorded (recommended).** Keep 5% temperate landfall as a required mark there. Slow movement and the earth30 path shift are steering problems, which 3C-3 covers. Risk: steering may not close the gap, and weak storms still linger.
- **B. Run a second 3C-2 round.** Lengthen life further and shorten lingering weak storms. This can raise temperate landfall directly, but the evidence so far needs 9–12 day lives to do it.

Earth closeness is not a reason to accept the miss. Generated worlds are judged on believable behaviour, including stormy temperate coasts.

Limits: years 0–2 on three worlds sharing one seed. Temperate landfalls are 4, 2 and 3 storms, so those shares are rough. 1.1 has its own births and no wind calibration. The 1.1 rows omit a final sample, which shortens lives by about 3 h. Raw tracks, including row-level winds and losses, are in `.local/atmosphere/3c2/`. Manifest SHA-256 `62d72d3b86e948632dc30f487cfad7c27f679d8157c30091d0398a4f0c565ab9`. Follow-up scripts and outputs are in its `review/` folder. Raising the ceiling over 1.1 from 10 to 20 points before scoring did not change any mark (+2.4 / −7.9 / −16.2). No other tool has reviewed this stage. No game, save or runtime code changed and no game tests ran.

## Owner decisions and diagnosis · 28 December 2026

**Decided by the owner**
- Missing coasts is fine. The 5% landfall mark beyond 30° no longer applies to later rounds.
- A birth too close to a living storm is cancelled. The birth rate is raised so enough storms remain.

**Question.** Do storms fail before 30° because conditions are too harsh, losses too strict, or movement too slow? Answered by replaying the saved paths. These are what-ifs, not candidate rules.

Conditions over sea at every saved position, all three worlds, against observed Earth tracks sampled in the same way:

| Latitude | Sea, °C: worlds / Earth | Wind shear, m/s: worlds / Earth |
|---|---:|---:|
| 20–25° | 23.8–24.8 / 26.4 | 24 / 13 |
| 25–30° | 21.9–22.3 / 27.1 | 29 / 17 |

Real storms favour kinder places and seasons, so part of this gap is selection.

Share still alive past 30°, on the same paths:

| What if | 11-dev | earth30 | earth40 |
|---|---:|---:|---:|
| As run | 9% | 21% | 19% |
| Ocean losses halved | 11% | 22% | 20% |
| Movement 1.5× faster | 11% | 21% | 20% |
| Movement 2× faster | 13% | 22% | 20% |
| Shear halved, sea +2 °C | 18% | 27% | 23% |
| No land | 18% | 23% | 24% |
| Shear halved, sea +2 °C, no land | 60% | 53% | 59% |

- **Conditions: yes.** Past 20° the wind a storm can sustain drops to 4–7 m/s at the median, and to about zero past 25°.
- **Growth is too weak.** From observed 25–40 m/s winds at 10–15°, our rules lose 2.7 m/s in a day where real storms gained 7.1. Water at 26 °C supports only 20 m/s before moisture and shear.
- **Loss strength: mostly no.** At 20–40°, daily loss for 25–40 m/s storms is within 0.4 m/s of observed. Losses above 40 m/s are weaker than observed.
- **Slow movement: a small part alone.** Slowness does not drain the storm directly. It keeps it longer in poor water.
- **Land and direction matter too.** 75 / 50 / 66 storms cross land and never pass 30°. Our storms drift east from about 15°, while observed storms move west until about 25°. Poleward speed at 20–30° is 2.0–2.2 m/s against 2.6–3.1 observed.
- **Weak lingerers are rare:** 1 / 1 / 3 storms under 20 m/s last 7 days or more.

**Observed storms past 30°**, winds of 20 kt or more, all starts: 31% overall, N Atlantic 57%, NW Pacific 38%, SW Indian 32%, SW Pacific 28%, Australia 9%, NE Pacific 5%, N Indian 0%.

Scripts and outputs are in `.local/atmosphere/3c2/review/` (`severity`, `combine`, `earthmove`, `basin30`).

**Proposed next round, 3C-2b, not started.** Raise the wind that warm water supports and soften its shear penalty, keep the loss rates, cancel crowded births with a higher base rate and cap, and replace the landfall mark with a share alive past 30°. Early eastward drift and slow poleward movement go to 3C-3.

## 3C-2b sizing · 28 December 2026 · paused before scoring

The owner approved 3C-2b with stronger warm-water support, a softer shear penalty, cancelled crowded births, a higher birth rate and a mark of 25% alive past 30° on each world. Sizing on saved births shows the storm changes cannot reach that mark. **No candidate was registered or scored, and the birth changes are not built.**

These are what-ifs on the accepted births, one seed, no storm trails or meetings. "New storm rules" support 34 m/s at 26 °C instead of 20, reach zero at 20 °C instead of 22, and widen the shear scale from 14 to 20 m/s.

| Alive past 30° | 11-dev | earth30 | earth40 |
|---|---:|---:|---:|
| 3C-2 rules | 10% | 21% | 19% |
| New storm rules | 13% | 21% | 19% |
| New rules, eastward upper wind halved | 23% | 29% | 23% |
| New rules, sea +2 °C | 18% | 26% | 24% |
| New rules, both | 26% | 30% | 26% |
| 3C-2 rules, both | 25% | 31% | 24% |

- **The world's values are the limit.** Strong eastward upper wind raises shear and pushes storms east. The easing is full strength up to 25° and fades out by 40°. Sea warming starts at 10° and is full from 20° to 35°.
- **It also restores westward movement.** With both eased and the new rules, 55 / 73 / 68% of storms are west of birth at 48 h, against 42 / 56 / 52% as run.
- **The new storm rules add little.** Once the world is eased they change the share by −1 to +2 points. They also overgrow weak storms: +8.1 m/s a day at 10–20° against +3.7 observed. Support of 28 m/s at 26 °C, with the other terms unchanged, gives +4.7.
- **Limits.** The easing amounts are rough and not derived from a range. No crossings appeared here, but an earlier [easing trial](3a-tropics-trial.md) crossed the equator on all 21 seeds, so that needs a full check.

**Recommendation.** Bring the offline [world value checker](../../IMPLEMENTATION_PLAN.md#world-value-checker) forward. The plan already places it before the tracks are frozen, and it starts with how fast the tropics cool. Then run 3C-2b on eased worlds with the mild 28 m/s support, the birth changes and the same 25% mark.

`lifecycle_3c2.Rules` gained `warm`, `cool` and `width`. Their defaults keep the 3C-2 rules, and `6/6` unit tests pass. Scripts and outputs are in `.local/atmosphere/3c2b/design/`.
