# W2 · Winter cyclone local weather

**Marks registered 31 December 2026 · before any W2 model code.** Builds on the owner-accepted [W1 winter cyclone model](w1-winter-cyclones.md) (`WindRules.Current.Winter = 0.5`). Do not retune W1 wind parameters (`Deepen`, `Favour`, `Winter`). Limit tuning to at most two general rounds (Round 1 plus one optional pre-registered Round 2); then stop and report for owner acceptance before W3.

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
