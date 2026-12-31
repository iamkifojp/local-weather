# Stage 2D · Independent Review and Gate B Recommendation

**27 December 2026 · Antigravity.** Offline review of [`.local/atmosphere/2c/clean/`](2b-rain-temperature.md#2c-review-fixes-clean-results--27-december-2026--e338b13) (`5abc1d3`, registered at `e338b13`). No runtime code, saves, settings, or model equations changed.

## 1. Phase Gate & Method

- **Phase Gate:** **Clear.** All registered marks pass across 2A Pass 2 (`blend_bounded`), 2B Pass 3, and 2C `CLEAN` (`81/81` ledger, `27/27` concentration, `27/27` cloud sites, `5/5` cloud marks, `10/10` unit tests).
- **Status only (not blocking):** `main` is 116 commits ahead of `origin/main` (offline research only). Earlier owner-approved exceptions and holds stand (Windows verification, suppressed-storm forecasts, two-colony passage limitation, unrelated `ForestRainCounts` skip, frozen Phase 1 `SC+M2+I` + `FZ` limits, storm steering carried to 3A, day–night cycle and [front-variety proposals](front-variety-proposal.md) on hold).
- **Blind-first protocol:** All 24 shadows-off player views (`.local/atmosphere/2c/clean/sky/player/colony_{1..9}_*.png`) were read strictly blind by three isolated zero-context readers (Colonies 1–3, 4–6, 7–9) before opening `key.json`, `diagnostic/`, `scenes/`, or CSVs. All 9 colony diagnostic strips were then visually inspected and cross-checked against the hourly ledgers.

## 2. Blind Shadows-Off Readings vs Hourly Diagnostic Records

| Colony | World & site | Biome · lat · z · mm/yr | Blind rating | 3-yr wet days (`>0`/`≥1`) · fronts/yr | `d15_25` / `d55_65` / `supp` wet days | Key cues & findings |
|---|---|---|---|---:|---|---|
| **Colony 1** | `11-dev-earth30` coast | TemperateForest · `−43.1°` · `72 m` · `1,494` | **Useful** | `46.0` / `43.3` · `4.0` | `10` / `7` / — | `d55_65` gave 4–8 h darkening ramps before every storm; `d15_25` was wet 10/10 days (`73.4%` `disturbance` sea-snow arches) and buried `S+0028-C15-0-L` (`h=491`) under 49 h of existing snow (`0 h` warning). |
| **Colony 6** | `11-dev-earth40` coast | TemperateForest · `+39.5°` · `16 m` · `834` | **Mixed** | `14.3` / `13.7` · `2.0` | `3` / `1` / `4` | `supplement` Day 2 gave the clearest single high-veil/streak precursor (3–4 h notice); `d15_25` had abrupt ~10 AM convective rain, uncaptioned dawn mist (`h=389`), and nighttime front `S+0061-C73-0-L` (`h=742`, `22.9 h` local, `0 h` warning). |
| **Colony 8** | `11-dev` coast | Desert · `+45.0°` · `46 m` · `451` | **Mixed** | `15.0` / `14.0` · `1.3` | `3` / `1` / — | Clean contrast between dry afternoon puffs (`d15_25` / `d55_65` Day 4) and rain-bearing morning overcast (`d55_65` Day 8, 10 h buildup), plus dry wind swings (`d55_65` Days 2 & 10). Rigid 4-day spacing (`d15_25` Days 3, 7, 11; `84.8%` convection, `62%` starts `10–14 h`) and unannounced dawn onset of `S+0045-C70-0-L` (`h=598`, first wet `h=584`). |
| **Colony 3** | `11-dev-earth30` interior | TemperateForest · `−37.3°` · `457 m` · `746` | **Mixed** (`d55_65` best in Group 1) | `20.7` / `20.0` · `4.0` | `2` / `7` / `2` | `d55_65` showed textbook high-veil/streak + wind shift + rain across two back-to-back fronts (`S+0112-C31-0-L`, `S+0120-C12-0-L`) and a seamless year-boundary wrap (`Day 59 → Day 0`), plus realistic dry-vs-wet high-cloud uncertainty (`d15_25` Days 4 & 10 dry vs `d55_65` Day 6 wet). `supplement` Day 6 snow-to-rain (`S+0019-C19-0-L`, `h=333`) arrived overnight (`0 h` daytime notice). |
| **Colony 4** | `11-dev` interior | Desert · `+46.5°` · `316 m` · `477` | **Mixed** | `14.3` / `12.3` · `2.0` | `6` / `0` / `7` | Clean frontal wind rotation and NW clearing (`supplement` Day 6, `S+0045-C70-0-L`) and dry winter (`d55_65` `0/10` wet days), but clockwork ~10 AM convective onsets (`77.9%` convection, `49%` starts `10–14 h`) and no high clouds in its windows. |
| **Colony 5** | `11-dev-earth40` interior | Desert · `+37.8°` · `767 m` · `238` | **Mixed** (`supp` best in Group 2) | `12.7` / `11.7` · `1.7` | `3` / `0` / `3` | `supplement` gave multi-hour advance warning on both wet spells (Day 2 morning thickening; Day 6 still air → SE return → pale overcast → `SE→S→W→NW` rotation on `S+0061-C73-0-L`), dry cumulus contrast, and dry morning-overcast ambiguity (`d55_65` Day 3). `d15_25` had frozen N wind and `92.4%` convection (`62%` starts `10–14 h`). |
| **Colony 9** | `11-dev-earth30` lower_slope | Tundra · `−45.9°` · `2,081 m` · `266` | **Useful** (`d55_65` best in Group 3) | `17.7` / `16.0` · `3.7` | `2` / `3` / — | Strongest overall readability: `d15_25` gave 10–24 h high-veil snow telegraphing (`S+0029-C17-0-L`); `d55_65` had zero surprise storms, rain-to-snow transitions, and believable dry-cloud uncertainty (Day 7–8). |
| **Colony 7** | `11-dev` lower_slope | Tundra · `+45.5°` · `2,390 m` · `280` | **Mixed** | `22.3` / `17.7` · `3.7` | `3` / `0` / `4` | Strong snow telegraphing in `supplement` (Day 6 high veil + rising SW wind on `S+0092-C81-0-L`, Day 8 dry wind shift on `S+0095-C72-0-L`, Day 9 morning-to-evening buildup) and dry-cloud ambiguity (`d55_65` Days 3 & 7); robotic 4-day dawn-to-dusk storms in `d15_25` (Days 2, 6, 10) with zero prior-day cue on Days 2 & 6. |
| **Colony 2** | `11-dev-earth40` lower_slope | Tundra · `+45.5°` · `2,086 m` · `287` | **Misleading** | `22.0` / `17.3` · `3.7` | `3` / `0` / `4` | Near-twin of Colony 7 (same coordinates `45.5°N, 42.1°E` and shared seed `−1401110502`). Same `supplement` high-veil strengths and same robotic 4-day `d15_25` storms with midnight cutoffs. |

**Decisions supported across all three site types:** scheduling outdoor harvesting and hauling in reliably dry mornings before convective builds; acting on high veils/streaks or thickening morning overcast for 3–12 h preparation before rain/snow; waiting for post-frontal NW wind shifts or breaking cloud before launching caravans; and recognizing small afternoon cumulus puffs and clear-sky wind swings as often harmless.

## 3. Cited Contradictions & Root-Cause Classification

### True model contradictions (for T1/4A triage)

1. **Grazing-low inverted front order (`warm_front_hour > cold_front_hour`).**
   - `11-dev-earth30` interior (`Colony 3`), `S+0112-C31-0-L`: `cf=1442.5 h < wf=1443.0 h`; `air_c` rises **`+0.73 °C`** (`−0.59 → +0.14 °C`) from `h=1441` to `h=1445` after the cold front.
   - `11-dev-earth30` lower_slope (`Colony 9`), `S+0171-C17-0-L`: `cf=2142.6 h < wf=2142.9 h`; `air_c` rises **`+1.45 °C`** (`−1.17 → +0.28 °C`) from `h=2141` to `h=2145`.
   - *Cause:* grazing a Southern Hemisphere low centre where `wf` slightly lags `cf`. Small clamp/ordering fix recommended for T1/4A.
2. **Periodic 3.7-day `disturbance` wave & clockwork `10:00–14:00` onset.**
   - Visible 4-day rain spacing (`Colony 2`/`7` `d15_25` Days 2, 6, 10; `Colony 8` `d15_25` Days 3, 7, 11) and sinusoidal 30–36 h sea-snow arches (`Colony 1` `d15_25` Days 1–3, 5–6, 9, burying `S+0028-C15-0-L` at `h=491`).
   - Daytime `solar > 0` convection puts `49–62%` of wet starts between `10:00–14:00` local solar hour in Colonies 4, 5, and 8.
3. **Nighttime and shield-induced zero-notice wet fronts.**
   - `16` wet fronts across the 9 primary colonies had `0 h` visible notice — e.g., `Colony 6` `S+0061-C73-0-L` (`h=742`, local `22.9 h`), `Colony 8` `S+0045-C70-0-L` (`h=598`, first wet `h=584`), and `Colony 3` `S+0019-C19-0-L` (`h=333`, first wet `h=329`).
   - *Cause:* night masks high/dark-bank cues (`sun <= 0.02`) and the ±9 h `shield` starts rain ahead of the front.
4. **Rare and nearly always wet fronts.**
   - `1.3–4.0` fronts/yr across the 9 colonies; only **2 dry fronts** in 3 years (`Colony 3` `S+0053-C19-0-L`, `h=723`; `Colony 8` `S+0311-C80-0-L`, `h=3748`). Already captured in the on-hold [front-variety proposal](front-variety-proposal.md).

### Static PNG 3-sample-hour artifacts (not hourly contradictions)

The static PNGs print captions only at local solar hours `8`, `13`, and `19`, and wind arrows at `2, 6, 10, 14, 18, 22`; live `hud.html` and T2 update every hour. Spot-checks confirmed the hourly records are consistent:

- `Colony 3 supplement` Day 6 Midday (`h=336`, `lsh=13`): rain fell `h=333–334` (`lsh=10–11`) and stopped at `h=335`, so `lsh=13` legitimately read `wind_turn`.
- `Colony 6 d15_25` Day 2 Midday (`h=397`, `lsh=13`) & Dawn mist (`h=389`, `lsh=5`): clouds cleared to `low=0.03` by `lsh=13`, and mist lifted before `lsh=8` (`Morning`).
- `Colony 2 supplement` Day 5 Midday (`h=1115`, `lsh=13`) & Day 9 Evening (`h=1217`, `lsh=19`): snow ended at `lsh=12` and `lsh=18`, one hour before the caption sample.
- `Colony 5 d15_25` Day 3 Evening (`h=425`, `lsh=19`): `sun = +0.02` (borderline twilight).

### Minor UI wording/visual notes (for T2/5A)

- `"A plain grey sky"` groups harmless pale low decks with thickening pre-rain banks.
- `"Heaped clouds are growing tall"` (`Colony 6 d55_65` Day 5 `h=1429–1430`) looked flat in the simple PNG drawing.
- `"Rain is being held back"` only displays on would-be wet hours inside a 36 h veto rather than continuously through the dry event.

## 4. Paired Arrivals & Storyteller Veto

**All 11 shared coast → interior fronts across all three worlds arrived in the right geographic order** (`+10.7` to `+19.5 h` lag):

- `11-dev` (`Colony 8 → Colony 4`, 4 fronts): `S+0045-C70-0-L` (`598.2→617.7`, `+19.5 h`, both wet — `two_colonies` scene), `S+0190-C80-0-L` (`+17.4 h`, both wet), `S+0221-C70-0-L` (`+13.5 h`, both wet), `S+0311-C80-0-L` (`3747.6→3765.0`, `+17.5 h`, **dry coast / wet interior**).
- `11-dev-earth30` (`Colony 1 → Colony 3`, 4 fronts): `S+0045-C17-0-L` (`+11.0 h`, both wet), `S+0053-C19-0-L` (`712.5→723.2`, `+10.7 h`, **wet coast / dry interior**), `S+0131-C19-0-L` (`+10.8 h`, both wet), `S+0143-C19-0-L` (`+10.8 h`, both wet).
- `11-dev-earth40` (`Colony 6 → Colony 5`, 3 fronts): `S+0061-C73-0-L` (`742.3→761.4`, `+19.2 h`, both wet), `S+0077-C73-0-L` (`+16.0 h`, both wet), `S+0245-C70-0-L` (`+14.2 h`, both wet).

**Storyteller veto (`interruption` scene):** `S+0045-C70-0-L` at `Colony 8` (`11-dev coast`), 36 h forced dry window `[581, 617)`, blocking **18 wet hours (`163.80 mm`)** logged separately in `.local/atmosphere/2c/clean/sky/veto.csv`. Player view and `hud.html` display `"Rain is being held back"` while clouds and wind continue; `interruption_blocked_diagnostic.png` outlines the blocked bars in red and prints `held` in `Player sign`.

## 5. Three-Year Seasonal Averages & Regional Review

- **18 regional controls (`CLEAN` ledger):**
  - `monsoon_nh` (9 site-yrs): `4,354–4,662 mm/yr`, `30.0` wet days/yr, `82.5–94.2%` warm-half (`onset d7.5–8.7`, `retreat d30.9–31.7`).
  - `monsoon_sh` (9 site-yrs): `1,312–4,019 mm/yr`, `27.6` wet days/yr, `88.7–97.7%` warm-half (`onset d37.9–40.9`).
  - `tropical`: `4,680–5,150 mm/yr`, `39.4` wet days/yr. `island`: `1,478–3,284 mm/yr`, `39.9` wet days/yr.
  - `desert`: `92–128 mm/yr`, `12.7` wet days/yr (`9–12` at `≥ 1 mm`).
  - `lower_slope` / `opposite_slope`: `265–516 mm/yr`, `19.2–20.7` wet days/yr.
- **Quiet samples vs input limits vs persistent biases:**
  - *Quiet samples:* `d55_65` continental winters on Colonies 2, 4, 5, and 7 (`0/10` wet days).
  - *Input limits:* Shared seed `−1401110502` makes Colonies 2 & 7 near-twins; the Earth test input lacks the west Pacific warm pool (`0.1–0.2 °C` contrast vs ERA5 `2.3–5.4 °C`), whereas `earth30`/`earth40` have `3.6–4.2 °C`.
  - *Persistent circulation/moisture biases:* Earth JJA Arabian Sea speed (`7.74 m/s`) remains weaker than Bengal (`9.91 m/s`) and north India JJA moisture flux drops to `0.00` (south `0.89`, central `0.50`). Australian summer (DJF) reverses modestly (`north Australia` flux `0.42` vs JJA `0.35`; `interior Australia` `0.00`). Inland mountain-edge sites on `11-dev`/`earth40` sit `> 6` grid steps from ocean, so `mean_ridge_loss` is `0.000–0.005` (the world rainfall budget supplies wet/dry side contrast while `upslope` differs `0.54` vs `0.25`). High-latitude marine coast `Colony 1` (`43.1°S`) stays over-wet (`46.0/60` days/yr, `73.4%` `disturbance`). City benchmarks still show Sapporo summer (`71%` vs `32%`) and Beijing winter (`20%` vs `6%`) somewhat wet.

## 6. Worst Sequence & Phase 2 Missed / Narrow Marks

- **Worst active sequence:** **`colony_1_d15_25`** (`11-dev-earth30 coast`, hours `360–600`) — `10/10` wet days dominated by sinusoidal 30–36 h `disturbance` sea-snow arches that bury front `S+0028-C15-0-L` (`h=491`). Runner-up for mechanical timing: `colony_2_d15_25` / `colony_7_d15_25` (exact 4-day dawn-to-dusk cadence on Days 2, 6, 10 with zero prior-day cues on Days 2 & 6).
- **Phase 2 mark history:**
  - *Fixed in stage:* 2A Pass 1 (front-ray sign & `earth30` spacing) → fixed in Pass 2 (`blend_bounded` passed all 3 worlds). 2B Pass 1 (desert hourly share cap) → fixed in Pass 2 (`81/81`).
  - *Rejected and kept off:* 3rd and 4th rain corrections (`quiet`, `balanced`).
  - *Current `CLEAN` margins (all passing):* narrowest is `interior` front warning `12/22` (`55%` vs `50%` mark; `streaks`/`veil` alone `11/22` = `50%` vs `4.0%` ordinary); `coast` `streaks`/`veil` alone is `6/21` (`29%` vs `3.1%` ordinary; any warning `13/21` = `62%`); `1` withheld hour showed a mid-cloud `veil` (known limitation since original 2C).

## 7. Proposed T1/T2 Colony & Gate B Recommendation

- **Proposed single T1/T2 colony:** **`Colony 3`** (`11-dev-earth30`, `interior`, `tile_id 118337`, `37.33°S, 150.10°W`, `457 m`, `TemperateForest`, `746 mm/yr`, `−16.7..31.1 °C`, `20.7` wet days/yr, `19%` snow, `4.0` fronts/yr, dry front `S+0053-C19-0-L`, 4 paired arrivals from `Colony 1`, and strongest window in blind Group 1).
  - *Mild NH coastal alternative if preferred:* **`Colony 6`** (`11-dev-earth40`, `coast`, `tile_id 31398`, `39.54°N, 14.16°E`, `TemperateForest`, `834 mm/yr`, `−4.4..32.3 °C`, `2.0` fronts/yr, `4%` snow).
- **Gate B checklist:**
  - All 2A–2C registered marks pass (`81/81`, `27/27`, `27/27`, `5/5`, `10/10` unit tests): **Yes.**
  - All three site types offer useful shadows-off cues: **Yes** (`Colony 1`/`6`/`8`, `3`/`4`/`5`, `9`/`7`).
  - Uncertainty is visible both statistically (`18–75%` wet within 12 h across all 6 uncertain signs) and in blind readings: **Yes.**
  - Every observed contradiction is explained: **Yes.**
- **Recommendation:** **Accept Phase 2 and proceed to T1/T2 planning**, stopping here for the owner's decision (accept, revise, or defer). Two optional choices before T1:
  1. Keep current front frequency for T1/T2 (recommended, so live play informs any retune) or revisit the on-hold [front-variety proposal](front-variety-proposal.md) first.
  2. Defer breaking up the 3.7-day `disturbance` cadence and adding the grazing-low `wf > cf` air-jump clamp to T1/4A (or fix before T1).

T1 retains its existing prerequisites: Planetsmith-only runtime reader behind a developer switch, neutral `WorldInput` contract, and confirming the seasonal curve in game code.

## 8. Owner Gate B Decisions & Post-2D Revision · 27 December 2026

- **4-day `disturbance` rhythm:** Accepted as-is for play.
- **Front variety (Option 1) & ±18% yearly rainfall variation (Option 3) & grazing-low `cf < wf` clamp:** Approved, implemented as opt-in (`weather_2b.FRONTS` + `sky_2c` `fronts_v2`), and **passed every mark** ([results](front-variety-proposal.md#gate-b-revision-fronts_v2-results--27-december-2026--dec9a8b), `.local/atmosphere/2c/fronts_v2/`). Recorded 2A pacing note: `earth30` median interval `70.4 h` (1.6 h below 72 h).
- **Day–night temperature cycle:** Items #1/#2 (sunrise/sunset timing, seasonal day length) are left to *Realistic Axial Tilt* / *Tilt the Planet!*. Items #3/#4/#5 (clear winter night cooling, cloud-cover dampening, polar fallback) stay deferred to Phase 4.
- **Selected T1/T2 trial colony:** **Beijing twin** (`11-dev-earth30`, `tile 314338`, `40.1°N, +27.6°`, `277 m`, `526.4 mm/yr`, `−11.8..+38.7 °C`, `18%` snow, `6.7` fronts/yr, `30%` dry fronts; previews in `.local/atmosphere/2c/fronts_v2/trial_beijing/`).
