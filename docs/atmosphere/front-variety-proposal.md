# Proposal · More fronts, and some dry ones

**Status: approved and registered at Gate B, 27 December 2026.** Owner approved Option 1 (front variety calibrated against London, Numazu, and Beijing within ±50%, Singapore = 0) and Option 3 (±18% seeded year-to-year rainfall variation), plus the grazing-low `cf < wf` air-jump fix from 2D. Day–night cycle #1/#2 are left to *Realistic Axial Tilt* / *Tilt the Planet!*; #3/#4/#5 stay deferred to Phase 4. **Trial colony for T1/T2:** Beijing twin (`11-dev-earth30`, `tile 314338`).

## What a player would notice today

- A colony on a coast or in an interior sees about 2.5 fronts in a 60-day year. Sites range from 1.3 to 4.0.
- Only three of the nine main ten-day strips contain a front.
- Almost every front brings rain or snow (129 of 131), so seeing one approach leaves little doubt about what comes next.

## Why

Counts are from 2B pass 3, over three years at the 12 coast, interior and slope sites.

| What passed the site | Count | Share |
|---|---:|---:|
| High | 142 | 43% |
| Low, but its front missed the site | 81 | 25% |
| Low with a front | 107 | 32% |

**Rare.** The approved pace of one passage every 3–5 days counts all three rows. Fronts reach only the equatorward side of a low and end at its edge.

**Wet.** Every front lifts air with nearly the same strength. Half have a peak lift above 0.67. Rain needs about 0.32 in fairly moist air (moisture 0.5) and 0.58 in dry air (0.15), so ordinary fronts clear the bar almost everywhere.

## Proposed change

Suggested targets, for the owner to confirm before any work:

- About 4 fronts a year at middle-latitude coasts and interiors, or one every two weeks.
- Roughly one front in four passes dry, more often inland and seldom on moist coasts.
- The approved pace, passage length and quiet tropics stay the same.

1. **Longer cold fronts.** Let the cold front trail beyond the edge of its low, so it reaches more of the sites that now see only the pressure change. This is the main change. If every low that now passes a coast or interior brought its front, those sites would average 4.1 a year. Fronts reaching past the low's edge could add a few more. Crossings are currently detected from pressure, so sites beyond the low's edge need a new rule.
2. **Slightly more lows than highs**, only if step 1 falls short. Moving from 60% to 70% lows adds about one sixth. Fewer highs also means less settled fair weather.
3. **Strong and weak fronts.** Give each low its own front strength, drawn last from its existing seed key so that births and tracks do not change. Weak fronts would still shift the wind and temperature but often stay dry. Moisture would still decide the outcome, never a separate rain roll.

**Not proposed:** more systems overall. That would break the approved pace. Equal yearly rain totals are a separate question, noted in the [2B results](2b-rain-temperature.md).

## Cost and checks

- Steps 1 and 2 change 2A, so 2A, 2B and any finished 2C strips must be rerun. Step 3 alone leaves tracks and crossing times unchanged, but changes rain and temperatures.
- Register one round before scoring, with the same sites and every existing 2A and 2B mark, plus the confirmed front targets. Save it beside the earlier passes.
- Fronts would claim a larger share of a fixed yearly total, so report how much afternoon shower rain they displace.
- Check that a longer front still reaches paired sites in the right order.

## When to revisit

Suggested point: **Gate B**, after 2D has judged the finished strips. The owner can then see whether fronts feel too rare, and it is still before any game code. Later than that, the change would also touch the T1 and T2 trial.

Until then 2C uses the existing fronts. Its dry examples can come from the two dry fronts (11-dev coast, hour 3748, and earth30 interior, hour 723) and from lows that pass dry without a front, shown as labelled supplements.

## Decisions needed then

1. Are about 4 fronts a year and one dry in four the right targets?
2. Is a little less fair weather acceptable if step 2 is needed?

## Gate B revision (`FRONTS`), registered · 27 December 2026 · Antigravity

Implemented as opt-in (`front_variety=True` in `systems_2a`, `quiet=weather_2b.FRONTS`), keeping all earlier runs and rules (`None`, `QUIET`, `BALANCED`, `COLD`, `SEEDED`, `CLEAN`) reproducible.

**Parameters**

- **Longer fronts (`systems_2a.py`):** warm front `1.00 × R` (was `0.90 × R`), cold front `1.35 × R` (was `1.00 × R`), poleward occluded cold-front tail `0.45 × R` (lift tapers `1.0 → 0.65` on `(R, 1.35R]` and `0.55 → 1.0` on `[-0.45R, 0)`). Smooth extended cold-front trough outside the compact core (`-2.2 hPa`, `σ = 2.5°`).
- **Variable front strength (`systems_2a.py`):** drawn LAST from each low's existing seed RNG (births and tracks stay identical to 2A Pass 2): `front_strength = 0.15 + 1.05 × u^1.5` (`[0.15, 1.20]`); `LOW_PROB` stays `0.60`.
- **Grazing-low `cf < wf` air-jump fix (`weather_2b.py`):** skip `warm_front_hour` warming when `warm_front_hour >= cold_front_hour`.
- **Year-to-year rainfall variation (`weather_2b.py`):** stateless, spatially smooth multiplier in `[0.82, 1.18]` (`±18%`) per world seed and year.
- **Earth front-frequency training targets (±50% band on 60-day year):** London `5–14 / yr`, Numazu `3.5–10.5 / yr`, Beijing `2.5–7.5 / yr`, Singapore `0 / yr`.

**Checked before registering**

- `python3 -B -m unittest -v tools.atmosphere.test_2a tools.atmosphere.test_2b tools.atmosphere.test_2c`: **21/21 OK**.
- `python3 -B -m tools.atmosphere.screen_2c 0|1|2 30 FRONTS`: **510 unscored tiles**, **0 years short of rain** in 1,530 tile-years, **5 tiles (1.0%)** too concentrated (`11-dev`: 2, `earth30`: 1, `earth40`: 2).

**The single run.** `python3 -B -m tools.atmosphere.rain_2c 0|1|2`, then `merge`, writing to `.local/atmosphere/2c/fronts` (plus `cities_2c` to `.local/atmosphere/2c/fronts/cities`). Marks: `81/81` ledger (per-year target budget within 1%, `year_factor` in `[0.82, 1.18]`), `27/27` concentration, `27/27` cloud sites, all 5 cloud marks, `0` skipped boundaries, paired coast→interior arrival order, and `0` grazing-low `cf < wf` warming reversals.

```
0e9dff0f0e7471a41a6ed7659c43cc73e8af282831dfcfd31723f7fecaeaaad0  tools/atmosphere/systems_2a.py
5dbef5a862afe27ee9aa4505570cd7c23d7172d0a51a2016a17c1cfffcf58226  tools/atmosphere/weather_2b.py
4bd285fc65993ecd8012e8383b0670bc0ba18845aa3171ab27df9ec78175ac72  tools/atmosphere/run_2b.py
3deff5da98e19033a53269b302b419bd5ed34b92a571b2a3ed0824b514d7807b  tools/atmosphere/sea_2c.py
4011f8ba102e69d2db62fdb1645c511964c806f5a3b0a4096d3a6d156ab430d3  tools/atmosphere/run_2c.py
f3f367b96099d6e260f6633d80b01b6979da998595e7b0c726358449ab59f9f8  tools/atmosphere/rain_2c.py
e44f093773d3cd70bac641ce2e6bce1f0df90afdef7b0bc701e109e5d5cee482  tools/atmosphere/cities_2c.py
6ae871a06115c7f1f0ffc5b20cf52a25fe6f9304ae9e43e7ad71b428f54a0ac0  tools/atmosphere/screen_2c.py
db44e5e0078b6cb1548fdceb272157e268874f8c31c99be8e4e13470fa6738c9  tools/atmosphere/sky_2c.py
```

## Gate B revision (`FRONTS`) run 1 results · 27 December 2026 · `1de8c15`

Passed `81/81` ledger (`±18%` `year_factor`), `27/27` concentration, `27/27` sky sites, `both_endings`, `masks_used`, `scenes`, `52/52` paired coast→interior arrivals (`+10.1` to `+21.5 h`, 18 wet/dry splits), `0` cold-front warming reversals, and legacy `RUN1` parity. Front counts: coast `66` (`18.2%` dry), interior `65` (`40.0%` dry), mountain edge `150` (`22.7%` dry). Earth cities (seed 0): London `4.7/yr` (`21%` dry; 3-seed mean `5.4`), Numazu `7.3/yr` (`32%` dry), Beijing `8.7/yr` (`42%` dry; 3-seed mean `7.3`), Singapore `0.0/yr`. 2A pacing: `11-dev` `17.0 h / 81.7 h`, `earth30` `16.0 h / 70.4 h` (1.6 h below 72 h), `earth40` `16.0 h / 76.0 h`, tropical ratios `0.041–0.046`.

**Missed mark:** `marks.notice` on `interior` wet fronts (`17/39 = 43.6%`, median `1.0 h` vs `50%` mark; coast `28/54 = 51.9%`, mountain edge `69/116 = 59.5%`). Of 22 interior misses: 9 night-masked (`high` `0.15–0.89` hidden at `sun <= 0.02`), 8 shield-early (rain started `5–17 h` ahead of crossing), and 5 weak-high (`high < 0.12`).

## Gate B upper-cloud adjustment (`fronts_v2`), registered · 27 December 2026 · Antigravity

Owner selected Option B: decouple upper/mid cloud advection from `front_strength` in `sky_2c.py` (`use_strength=(k == 'low')`), keeping `low` cloud and rain (`weather_2b.FRONTS`) unchanged. Preserves `.local/atmosphere/2c/fronts/` untouched and writes to `.local/atmosphere/2c/fronts_v2/`.

- Also commits the 1-line indentation fix in `cities_2c.py` (`fronts_in`).
- `python3 -B -m unittest -v tools.atmosphere.test_2a tools.atmosphere.test_2b tools.atmosphere.test_2c`: **21/21 OK**.
- **The single run:** `python3 -B -m tools.atmosphere.rain_2c 0|1|2`, then `merge`, plus `cities_2c`, writing to `.local/atmosphere/2c/fronts_v2/`. All marks unchanged.

```
a8b94dddaf5679118215c2894ba1a651512fd6dd32804f562e85ca63a9a15c9e  tools/atmosphere/sky_2c.py
40ec772babaaf78507afa53254fae22f672d1e53bbd67845686995fdf3cab284  tools/atmosphere/rain_2c.py
b67e24b99de1b0183c2bdaeb891836a09338fff129e01b71d8cd87440792146b  tools/atmosphere/cities_2c.py
0e9dff0f0e7471a41a6ed7659c43cc73e8af282831dfcfd31723f7fecaeaaad0  tools/atmosphere/systems_2a.py
5dbef5a862afe27ee9aa4505570cd7c23d7172d0a51a2016a17c1cfffcf58226  tools/atmosphere/weather_2b.py
```

## Gate B revision (`fronts_v2`) results · 27 December 2026 · `dec9a8b`

**Every registered mark passed on the single run:** **`81/81`** ledger (`±18%` `year_factor`, `samples_kept: true`, `year_end_smooth: true`), **`27/27`** concentration, **`27/27`** cloud sites, and **`5/5`** cloud marks (`ledger_and_rain`, `notice`, `both_endings`, `masks_used`, `scenes`). This is now the accepted Phase 2 weather (`.local/atmosphere/2c/fronts_v2/`).

**Front warnings (`≥ 3 h` lead before first rain/snow) and ordinary-hour base rates**

| Place | `fronts` (`1de8c15`) any | `fronts_v2` (`dec9a8b`) any (vs ordinary) | `fronts_v2` `streaks`/`veil` (vs ordinary) |
|---|---:|---:|---:|
| Coast | 28/54 (52%, med 3.0 h) | **31/54 (57%, med 3.0 h)** vs 18.6% | 20/54 (37%) vs 1.6% |
| Interior | 17/39 (44%, med 1.0 h) — *miss* | **24/39 (62%, med 6.0 h)** vs 8.9% | 20/39 (51%) vs 0.6% |
| Mountain edge, main | 69/116 combined (60%, med 6.0 h) | **46/58 (79%)** vs 20.4% | 43/58 (74%) vs 4.2% |
| Mountain edge, opposite | *(combined above)* | **44/58 (76%)** vs 12.0% | 42/58 (72%) vs 3.4% |

*(Combined mountain edge: `90/116 = 77.6%`, median `12.0 h`.)*

**Uncertainty (`both_endings`, wet within 12 h):** `streaks` `65/198` (`32.8%`), `veil` `115/246` (`46.7%`), `dark_bank` `236/405` (`58.3%`), `towers` `68/91` (`74.7%`), `puffs` `90/205` (`43.9%`), `wind_turn` `53/239` (`22.2%`).

**Front variety, paired arrivals, cities, and grazing-low fix (unchanged from `fronts`):**
- Locked sites: coast `66` fronts (`18.2%` dry), interior `65` fronts (`40.0%` dry), mountain edge `150` fronts (`22.7%` dry).
- Paired coast → interior arrivals: **`52/52` in order** (`+10.1` to `+21.5 h` lag, 18 wet/dry splits).
- Grazing-low `cf < wf`: **`0`** cold-front warming reversals.
- Earth cities (seed 0): London `4.7/yr` (`21%` dry; 3-seed mean `5.4`, band `5–14`), Numazu `7.3/yr` (`32%` dry; band `3.5–10.5`), Beijing `8.7/yr` (`42%` dry; 3-seed mean `7.3`, band `2.5–7.5`), Singapore `0.0/yr`.
- 2A pacing note (recorded): `11-dev` `17.0 h / 81.7 h`, `earth30` `16.0 h / 70.4 h` (1.6 h below 72 h), `earth40` `16.0 h / 76.0 h`, tropical ratios `0.041–0.046`.

**Beijing-twin T1/T2 trial colony (`11-dev-earth30`, `tile 314338`):** world normal `526.4 mm/yr` → 3-year totals `476.1` (`0.90×`), `533.1` (`1.01×`), `621.1 mm` (`1.18×`); `−11.8` to `+38.7 °C`; `18%` snow; `15–21` wet days/yr (`≥ 1 mm`); `6.7` fronts/yr (`30%` dry, `6/20`).

**Visuals inspected:** `fronts_v2/sky/scenes/dry_shift_player.png` (textbook dry front: high streaks → spreading veil → pale low clouds + wind shift, staying dry), `fronts_v2/trial_beijing/beijing_twin_d15_25_player.png`, and `fronts_v2/trial_beijing/beijing_twin_d55_65_player.png`.
