# W2 · Winter cyclone local weather

**Changed in W3:** storms now stay 2,000 km apart, which [moves some of these scores](w3-in-the-game.md#w1-and-w2-scores-with-the-rule).

**Scored 31 December 2026 · accepted by the owner with [two recorded misses](#residual-misses--notes).** Do not retune. Builds on the owner-accepted [W1 winter cyclone model](w1-winter-cyclones.md) (`WindRules.Current.Winter = 0.5`). Do not retune W1 wind parameters (`Deepen`, `Favour`, `Winter`). Limit tuning to at most two general rounds (Round 1 plus one optional pre-registered Round 2); then stop and report for owner acceptance before W3.

## Rules

- **Extended fronts and wrap-around shield.** For any low with `WinterDepth` (`Winter != null`), compute hemisphere-mirrored storm-relative coordinates `(Ahead, Equatorward)` where `Equatorward > 0` is the warm/equatorward side (south in NH, north in SH) and `Equatorward <= 0` is the cold/poleward side:
  - Extended warm front ahead of the centre (`WarmAlong` in `[0, 0.85 * R]`): broad 6–12 h+ stratiform rain or wet snow.
  - Warm-sector mild break on the equatorward wedge between warm and cold fronts (`Equatorward > 0.06 * R`).
  - Extended cold front (`ColdAlong` in `[-0.25 * R, 0.95 * R]`) with a narrow convective squall line (`σ = 0.75°`, 1–3 h peak) on the equatorward side only, producing `StormType.Squall` when `> 1 °C` or heavy snow squall (`>= 3 mm/h`) when `<= 1 °C`.
  - Post-cold-front dry slot on the equatorward trailing side (`Equatorward > 0.06 * R`) for rapid clearing.
  - Poleward comma-head / wrap-around shield (`Equatorward <= 0.16 * R`) reaching offshore centres out to ~`0.70 * R`, bringing prolonged rain or snow with no warm-sector break.
- **No `SiteSky.Wide` divergence.** Winter cyclone frontal lift, squall, warm-sector break, and dry slot are computed outside `if (background)` in `SiteAir.Read` so `PlanetClouds` (which calls `SiteAir.Read(..., background: false)`) agrees with colony skies.
- **Offshore reach.** `MovingSystem.ReachDeg` widens for winter cyclones to cover `winter.RadiusDeg + 2 * WarmHalfWidth` (unchanged when `Winter == null`), and `Passings` and `SiteSky.Carried` include extended winter fronts and wrap-around lift.
- **Yearly precipitation budget.** `raw[i]` concentrates storm weight on squalls and winter shields, and `Amounts(...)` still normalizes every year to the exact `AnnualRainMm * YearFactor(...)` budget.
- **Temperature balance.** `AirChangeC` scales modestly with peak winter depth (`+0%` to `+35%`), `WarmFront` remains strictly equatorward (`WarmAlong >= 0`), and `Centre(change)` keeps 15-day means unchanged.
- **No double counting with typhoons.** `WeatherMoment.InWinter` is `false` during `InTyphoon` hours and when a transitioning typhoon (`Northern >= 0.25`) is within `15°` of the site; `Combine` keeps `Max(usual, storm)` and `Math.Max(wind, stormMs)`.

## Registered marks

Forty model years on Earth (`6c1` 18 cities + `4f` 6 snow cities), ten years on `11-dev`, and twenty years of typhoons on `6c1`, `4f`, and `11-dev`.

| # | Mark | Limit |
|---|---|---|
| 1 | Typhoon tracks & winds (20 yr, 3 planets) | `6c1` (`1,388`), `4f` (`1,339`), `11-dev` (`1,001`) tracks and `StormFix` paths byte-for-byte identical to W1 |
| 2 | Yearly precipitation total | Ordinary `AtmosphereWeather.Year` yearly sum matches W1 within `0.01 mm/yr` in every year at all 24 Earth sites and `11-dev`; combined `AtmosphereWorld.Year` 40-yr mean within `1%` of W1 at every city |
| 3 | Outside winter-cyclone reach & non-storm rain | Wind speed and direction identical outside winter-cyclone hours; seasonal ordinary wet-hour count within `15%` of W1 at every city |
| 4 | Equatorward side sequence (`New York`, `Halifax`, `Numazu`, `London` combined) | Warm-front rain precedes cold front; warm sector median rise `>= +1.5 °C` above pre-warm-front baseline AND warm-sector median `mm/h` `< 50%` of passage warm- or cold-front peak; post-cold-front drop median `>= 2.0 °C` within `6 h`; narrow cold-front squall (`StormType.Squall` when `> 1 °C` or `>= 3 mm/h` when `<= 1 °C`) in `>= 25%` of equatorward passages at `New York` + `Numazu` |
| 5 | Poleward side sequence (`New York`, `Halifax`, `Sapporo`) | No warm-sector break (median warm-front jump `< 0.5 °C`); prolonged wrap-around shield median wet hours `>= 10 h` per passage; heavy snow (`>= 3 mm/h`) in `>= 30%` of freezing poleward passages; whiteout hours (`SnowHard` + `LocalMs >= 8 m/s`) increase over W1 while staying `< 15%` of winter hours at each of the three cities |
| 6 | Offshore centre tracking (`New York`, `Halifax`, `Sapporo`, `Numazu`) | Passages with closest centre approach `4°–14°` offshore deliver `>= 5 mm` total precipitation in `>= 50%` of passages and preserve side asymmetry |
| 7 | Southern Hemisphere mirror (`Sydney`, `Buenos Aires`, `Cape Town`) | Equatorward (north of track) side shows warmer break + frontal sequence; poleward (south of track) side stays colder with longer wrap-around precipitation |
| 8 | No double counting with transitioning typhoons | Zero double-counted rain in overlap hours; zero `InWinter` during `InTyphoon` hours; zero double-counted events when a winter low overlaps a transitioning typhoon (`Northern >= 0.25` within `15°`) |
| 9 | Planet clouds & frozen parity | `WindRules.Frozen` (`Winter = 0`) unchanged; `planet-clouds` (`>= 98%` colony/world agreement), `site-climate`, `planet-check`, `orbital-filter`, `sky-readout`, and `live-tornado` all pass |
| 10 | Default Planetsmith world (`11-dev`, 10 yr) | Finite weather everywhere, yearly totals unchanged, zero winter-cyclone precipitation effects within `15°` of the equator, and poleward/equatorward contrast holds on mid-latitude coasts (`30–60°`) |

## Round 1 results · 31 December 2026

Output saved to `.local/atmosphere/w2/round1.txt` (`16.8 s`). Marks 1, 2, 4, 5, 6, 7, 8, and 9 all passed; two marks missed:

- **Mark 3 (`wetHrs <= ±15%`):** `4f Harbin` reached `+20.0%` (all other 23 cities stayed within `±14%`, e.g. `Beijing +14.0%`, `NY +13.3%`, `Halifax +10.7%`, `Sapporo +4.9%`, `Numazu +4.2%`).
- **Mark 10 (`11-dev` `|lat| < 15°`):** `33,671` tropical site-hours differed from W1 because outer winter-cyclone frontal/wrap tails extend past `15°`.

## Round 2 · registered before applying

Two general adjustments (zero city-specific rules, W1 wind parameters untouched):

1. **Tighter winter-cyclone precipitation footprint:** narrow the warm-front taper from `(.55 * r, .85 * r)` to `(.45 * r, .72 * r)` and comma-head wrap-around axes from `(.62 * r, .48 * r)` to `(.52 * r, .40 * r)`, and trim the `raw[i]` storm-weight boost from `(1 + 2.5 * squall + 1.2 * shield)` to `(1 + 2.0 * squall + 0.9 * shield)`.
2. **Smooth tropical precipitation cutoff:** scale `WinterAt` output by `Ramp(|siteLat|, 15, 22)` (applied identically in `SiteAir.Read` and `SiteSky.LiftAt`) so winter-cyclone precipitation effects vanish smoothly before `15°` latitude.

Score once and save to `.local/atmosphere/w2/round2.txt`, then stop regardless of remaining misses.

## Round 2 results · 31 December 2026

Output saved to `.local/atmosphere/w2/round2.txt` (`17.1 s`), with New York traces in `ny_equatorward_trace.txt` and `ny_poleward_trace.txt`. Tuning stopped here as registered; **accepted by the owner on 31 December 2026** with the two recorded misses below. Do not retune.

| # | Mark | Round 2 result | Status |
|---|---|---|---|
| 1 | Typhoon tracks (20 yr, 3 planets) | `6c1` `1,388`, `4f` `1,339`, `11-dev` `1,001`, all identical | Met |
| 2 | Yearly precipitation total | Ordinary `max diff 0.000000 mm/yr` at all 24; combined 40-yr mean max diff `0.0196%` | Met |
| 3 | Outside reach wind & wet hours | Wind identical outside reach at all 24. Wet hours within `±11.1%` at 23 cities; **`4f Harbin +15.3%`** (`Beijing +10.6%`, `NY +11.1%`, `Halifax +8.8%`, `Sapporo +4.1%`, `Numazu +3.5%`, `Sydney +1.4%`) | Missed by `0.3 pt` |
| 4 | Equatorward side sequence (NY, Halifax, Numazu, London) | `n=162`, `warm<cold 65%`, `warmRise +4.70 °C`, `breakRatio 0.00`, `coldDrop 3.28 °C`; NY+Numazu squalls `65.3%` | Met |
| 5 | Poleward side sequence (NY, Halifax, Sapporo) | `n=129`, `warmJump +0.00 °C`, `wetHrs 34.0 h`, `heavySnow 97.5%`; whiteouts `Sapporo 0.79% → 3.19%`, `Halifax 0.98% → 2.30%`, `NY 0.14% → 0.62%` (all `< 15%`) | Met |
| 6 | Offshore centre tracking (`4°–14°`) | `n=250`, `>= 5 mm` in `96.8%`; eq `16.0 h / 135.4 mm` vs pol `32.0 h / 179.8 mm` | Met |
| 7 | SH mirror (Sydney, Buenos Aires, Cape Town) | Eq `n=57` (`warmRise +4.47 °C`, `breakRatio 0.00`, `coldDrop 3.27 °C`, squalls `36.8%`, `10.0 h / 28.9 mm`) vs pol `n=2` (`warmJump +0.00 °C`, `22.0 h / 176.3 mm`) | Met |
| 8 | Typhoon overlap & double counting | `0` `InWinter && InTyphoon` violations across `48` overlap hours (`Numazu 36`, `Sapporo 5`, `Sydney 5`, `Halifax 2`) | Met |
| 9 | Planet clouds & frozen parity | `planet-clouds` (`257/257` sheets, `484/484` open skies), `site-climate`, `planet-check`, `orbital-filter`, `sky-readout`, `live-tornado` all passed | Met |
| 10 | Default Planetsmith world (`11-dev`, 10 yr) | `0` non-finite, `0.000000 mm/yr` ord yearly diff, coasts eq `13.0 h / +5.82 °C` vs pol `29.0 h`; **`17,555` tropical `|lat| < 15°` site-hours differ from W1** | Missed (indirect wind tail) |

### Correction after review · 31 December 2026 · Claude Code

- **Upper wind.** W2 added winter cyclones' upper wind to the wrong component (`highV` started from `highU`). Fixed with the owner's approval. Before the fix, hours with 5 hPa or more of extra drop were off by about 6 m/s on average and 53 m/s at most, which misplaced some high and middle cloud and sky signs. Rain, surface wind, low cloud type and every Round 2 score are the same with the fix.
- **Mark 4, cold drop.** The `3.28 °C` includes normal cooling from day to night. Against the same hours ten days earlier, the front itself adds a median of about `0.8 °C` (157 passages, 103 of them colder), so a `2 °C` drop from the front is not shown. The model stays as accepted.
- **Mark 4, warm rise.** The `4.70 °C` used the warmest hour. The registered median is `2.55 °C` (115 passages), still above the `1.5 °C` limit.
- **For W3.** 643 of 1,294 strong squall hours fall where the extra drop is under 5 hPa, so `InWinter` is off there.
- **For W4.** The whiteout figures marked `W1` were made with winter cyclones switched off, so the increase includes W1's wind.

### Residual misses & notes

- **Mark 3 (`4f Harbin +15.3%` vs `<= 15%`):** dry inland winter has few ordinary wet hours, so narrowed winter-cyclone shields still add `15.3%` light wet hours (down from `+20.0%` in Round 1). Every other city is within `±11.1%`.
- **Mark 10 (`11-dev` `|lat| < 15°` `17,555` site-hours):** `WinterAt` is strictly `0` below `15°`, so no winter-cyclone frontal/wrap lift or squall reaches the tropics. The remaining hourly diffs come from the outer bowl of W1's `lowWind` (from deepening lows centered near `27°`) feeding `rainU`/`rainV` between `~2°` and `14.9°`, with yearly totals unchanged (`0.000000 mm/yr`).
- **Verification (offline only, no game launch, no full suite):** Release builds clean (`0` warnings / `0` errors) for `src/LocalWeather.csproj`, `tests/Climate.Tests/LocalWeather.Climate.Tests.csproj`, `tools/atmosphere/study_w1/Study.csproj`, and `tools/atmosphere/study_w2/StudyW2.csproj`. Targeted `Climate.Tests` (`planet-clouds`, `site-climate`, `planet-check`, `orbital-filter`, `sky-readout`, `live-tornado`) all passed.
- **Not tested:** in-game rendering, warnings, HUD, Weather tab, and reload/clearing (W3), plus W4 recheck of `WhiteoutMs`, `HeavySnowMm`, and `Windy`/`Calm`/snow filters.
- **Next:** **W3 (Claude Code, fresh session)** — winter cyclones in the game (name, warning, map symbol, `deep_low` icon, Weather tab line, wind damage, one windowed storm with reload and clearing).
