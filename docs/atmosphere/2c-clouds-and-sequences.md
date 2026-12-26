# 2C · Sea temperature, clouds and ten-day sequences

27 December 2026 · Claude Code. Offline only, on the three development worlds. No game code, saves or settings change.

**Entry check.** 2A and 2B are complete and reviewed. No open pull requests. Status only: the [front proposal](front-variety-proposal.md) and day–night cycle are on hold by the owner, and earlier accepted limits stand. Baseline is [2B pass 3](2b-rain-temperature.md).

2C has two registered runs. The first changes sea temperature only. The second adds clouds to its result, and is registered further down before it runs.

## Run 1 · Sea temperature through the year · registration

2B used the nearest of four sample dates, so sea temperature jumped four times a year. Interpolate between days 5, 20, 35 and 50, including 50 to the next year's 5, with the same smooth weights 2A uses for wind. The nearest-date lookup stays as the default so pass 3 can be reproduced. No constant changes.

Run once per world in parallel, then merge:

```bash
python3 -B -m tools.atmosphere.sea_2c 0
python3 -B -m tools.atmosphere.sea_2c 1
python3 -B -m tools.atmosphere.sea_2c 2
python3 -B -m tools.atmosphere.sea_2c earth
python3 -B -m tools.atmosphere.sea_2c merge
```

**Marks.** Stop for the owner on a miss.

1. Every 2B mark on all 81 site-years, with 2B's own scoring code.
2. The four sample values are kept within 1e−12 °C, and the last and first steps of the year are no larger than the largest hourly step elsewhere.
3. Crossing IDs, kinds and hours equal pass 3 exactly.
4. Cold and shuffled replay of the 11-dev coast pass at 2B's tolerances.

**Report without a mark.** Changes from pass 3 in supply, moisture, rain and temperature. West and east thirds of every equatorial ocean at least 40° wide, with ERA5 beside Earth. Isolated warm or cold patches trimmed by 2B's neighbour rule.

```
2bc669c9f77dd704225e7226cc77683516cf34cfe422dcdf2334f992a20bd95d  tools/atmosphere/weather_2b.py
7f8aa814b13fa9eed210bf370f255cb67e307b25bd740b222e99f1f338f6c289  tools/atmosphere/trace_2b.py
44cb233e67f7912edb5ad63253686b41ad31f69e5780aeb5e7d8dce7d0ef0067  tools/atmosphere/run_2b.py
c65eab6db784687e58e84a5f1c1d1661519704f5068af5d2656a5dc8784823ab  tools/atmosphere/sea_2c.py
27f138d7ea0ee4441520ba54fc9ac072618602bc1b5ec6dc5fdc079974cfed8a  tools/atmosphere/test_2c.py
511b820fb71095d1764a1b708ec01abe3a658450de788fcff912d5b0d1847d0f  .local/atmosphere/2b/pass3/audit.csv
9d19a0712ca8a5ab3779ed25045c3f9bd86c5ebf9044c067dca096dc1d6ffd78  .local/atmosphere/2b/pass3/crossings.csv
```

## Run 1 · results · 91e8ef3

**Every mark passed.** 81/81 site-years, all four sample values kept exactly, a smooth year end, crossings identical to pass 3 and matching cold and shuffled replays. Pass 3 also still reproduces from the default lookup.

- **Small effect on weather.** At most 1.6% of a site's rain moved to other hours. Supply changed by up to 0.16 and moisture by up to 0.07. The largest temperature change was 0.42 °C. Mountain-edge sites barely changed, and the two 11-dev ones not at all, because no sea lies within reach upwind.
- **The generated worlds have a warm pool, the Earth test input does not.** The widest equatorial ocean is 3.6–4.2 °C warmer in the west on earth30 and earth40. On Earth the Pacific contrast is 0.1–0.2 °C, against 2.3–5.4 °C in ERA5. Other equatorial oceans are nearly even, and one is 0.5 °C cooler in the west. Conclusions about equatorial Pacific rain must not rest on the Earth input.
- **Isolated warm or cold patches are rare.** 2B's neighbour rule trims at most 6 of about 5,300 open sea cells on a generated world, by up to 0.30 °C. On Earth it trims up to 17, by up to 1.2 °C.

Run 1's ledger replaces pass 3 as the weather under the clouds.

## Run 2 · Clouds and sky signs · registration

[sky_2c.py](../../tools/atmosphere/sky_2c.py) turns run 1's hourly weather into clouds. It draws no random numbers and adds no wave of its own.

**How clouds form**

- **One decision for rain and cloud.** Ascent is 2B's lift times the square root of moisture, divided by 2B's rain threshold. At 1 it rains. Low cloud starts at about a third of that, so rain cannot fall from a clear sky. The yearly rain scale is not used, which avoids a jump at year end.
- **Heaps or layers.** Daytime heating makes heaped cloud. Fronts, monsoon and slopes make layers. Highs thin only cloud that is not raining.
- **Three layers, each with its own wind.** Every hour looks back along the wind of its own layer to 2A's moving fronts, for up to 3 hours (low), 8 (middle) and 14 (high), fading with age. High cloud should therefore arrive ahead of a front without being scripted.
- **Speeds.** Low cloud uses 2A's 850 hPa scale. High cloud uses the 250 hPa wind with its 1.36 inflation removed, capped at 3° per hour. Middle cloud uses the average of the two motions.
- **Mist** needs moist, slow air around dawn. **Sunlight** follows the sun's height, reduced by cloud.
- 2A drops lift below 0.05 at the edges of a system. The cloud code keeps it, and matches 2A's `active` guard on `core`. `carried()` also takes the maximum over all overlapping lows rather than 2A's single primary system (`14` hours on `11-dev` differ by `0.06–0.38`).

**Where high cloud is withheld.** Within 10° of the equator. Between 5° and 30° where at least 60% of the 25° to the east is sea at 26 °C or warmer, which stands in for the tropical northwest Pacific. Anywhere the 250 hPa wind is below 8 m/s after correction. These follow [1U](1u-upper-wind.md). Lower cloud stays visible.

**What the player view may use.** Cloud, sunlight, mist, surface wind and falling rain or snow, from the current and earlier hours only. High cloud is hidden at night and behind low cloud. No pressure, IDs, amounts, temperature or crossing phase. Player pictures are numbered, and `key.json` holds the site names for use after a blind reading.

**Marks.** Score once. Stop for the owner on a miss.

1. On all 27 sites, run 1's amounts and phases are unchanged, every wet hour and only wet hours show rain or snow, low cloud covers at least half the sky in every wet hour, and values are finite and between 0 and 1.
2. High cloud is never seen where withheld, and at least one site has cloud that was withheld.
3. At coasts, at interiors and at mountain edges separately, at least half of wet fronts show streaks, a veil or a dark bank at least 3 hours before the first rain or snow, looking back at most 24 hours.
4. Each uncertain sign (dark bank, growing heaps, veil, streaks, change of wind, small heaps) is followed by rain or snow within 12 hours in 10–90% of cases, pooled over the 12 coast, interior and slope sites.
5. Cold replay after a world switch is exact and shuffled replay agrees within 1e−6 on the 11-dev coast.
6. Every scene below exists.

**Scenes.** First match in time order over the nine main sites.

- Fair: 96 dry hours with cloud below a fifth on average.
- Dry change of wind: a system passes without a drop and the wind visibly turns by day. A front is preferred.
- One front, two colonies: the same front is wet at a coast and later at its paired interior.
- Interruption: that coast again, with 36 dry hours forced from 3 hours before the first rain. It changes the pictures only and is logged apart from the rain budget.
- Clearing: four daylight hours of breaking cloud within a day of a wet front.
- Same sign, two endings: the same sign at one site, once followed by rain and once not.

**How it was tuned.** Thresholds were set on 15 tiles outside the 27 locked sites, and the pipeline was rehearsed on 12 more. No locked site was run through the cloud code. These are design choices with no comparison against observed cloud. Fixes to drawing or wording alone do not count as a second scoring.

```bash
python3 -B -m tools.atmosphere.run_2c 0
python3 -B -m tools.atmosphere.run_2c 1
python3 -B -m tools.atmosphere.run_2c 2
python3 -B -m tools.atmosphere.run_2c merge
```

```
2f88a5f5c43646e49d2a9499f5e5c3b1764661fff86a021f987e81f9ea2c95c9  tools/atmosphere/sky_2c.py
2565a8e17f9948fbc404a806597acdb442b26de31bb2ce5f029054a3ef86fac7  tools/atmosphere/words_2c.py
db1aee5a08dc064c72506a26b1f0a3b39ed6db9e9cf5b09d761e27fc66402fb0  tools/atmosphere/render_2c.py
5eb803c7c1d3bf7b6155e4c37503284c5674ed072e3d0a017d00073945732032  tools/atmosphere/run_2c.py
aefe12b8cf532c9537d97e1d4d0df28cdfba6f758331687b8942f7e1824b8025  tools/atmosphere/hud_2c.html
c89b83e85853d774860841bba8fef1c35f6b51c3038cf0577279d9a057b823db  tools/atmosphere/test_2c.py
a9b013530e4095bab3c70b88eb8e1bd7d9f91cd5a7144fa33b386c0ff7fdbbef  .local/atmosphere/2c/sea/audit.csv
```

## Run 2 · results · c6f5983

**Every mark passed on the single scoring.** All 27 sites kept run 1's rain, and every wet hour has cloud. Cold, world-switch and shuffled replays agree on the 11-dev coast. An independent check matched system IDs and front hours to 2B pass 3 at all 25 sites with crossings, and matched the mockup's rain and snow to run 1 for all nine colonies.

**Visible warning at least 3 hours before a wet front**

| Place | Fronts with warning | Typical warning |
|---|---:|---:|
| Mountain edge | 35 of 62 | 5.5 hours |
| Coast | 13 of 21 | 4 hours |
| Interior | 14 of 22 | 5 hours |

Mountain edges are closest to the mark of one half. Typical warning is the median and counts fronts without any as zero.

**Is that better than chance?** Checked after scoring, not a mark. The same look back was made from every hour at least 36 hours away from a front.

| Place | Streaks or veil before a wet front | Same, ordinary hours | Any warning before a wet front | Same, ordinary hours |
|---|---:|---:|---:|---:|
| Mountain edge, main sites | 13 of 33 (39%) | 5% | 58% | 40% |
| Mountain edge, opposite slopes | 14 of 29 (48%) | 5% | 55% | 28% |
| Coast | 13 of 21 (62%) | 4% | 62% | 20% |
| Interior | 12 of 22 (55%) | 4% | 64% | 20% |

Streaks and veils are real front warnings. Low cloud over most of the sky is a weak one at mountain edges, where it is common anyway. Counting only streaks and veils, mountain edges would fall below one half.

**What followed each sign within 12 hours** (coast, interior and slopes, three years)

| Sign | Seen | Then rain or snow |
|---|---:|---:|
| Growing heaps | 256 | 74% |
| Veil | 122 | 72% |
| Low cloud over most of the sky | 602 | 63% |
| High streaks | 105 | 59% |
| Small heaps | 689 | 39% |
| Change of wind | 181 | 28% |

High cloud is withheld all year at the three tropical sites and two of the three islands, and for part of the year at three monsoon sites.

**Pictures.** All 70 were opened and read, and the player views were read again after the wording changed. Each main site has two ten-day windows. Six also have a supplement around their first later front, because no front crossed on days 15–25. The scenes add 22, four of them from the pair added after scoring.

**Changed after scoring, wording and examples only.** The marks file is byte-identical before and after. The pictures as first drawn are in `.local/atmosphere/2c/sky/as_registered/`.

- About three quarters of "dark bank" hours were pale. They now read "Pale low cloud covers most of the sky".
- "Clear sky" sometimes showed cloud. It now reads "A few low clouds", or "Stars between drifting clouds" at night.
- The registered "same sign" scene picked two moments five hours apart under one system. It stays as "Same sign, same day". A clearer pair at least five days apart was added by a rule written after seeing the results. It now carries the title "Same sign, two endings": at the earth30 interior one veil brings snow and another passes dry.

**What a player would notice**

- **Rain on many days.** The nine main sites have rain or snow on 5–8 of the ten days from day 15, and on 20–47 of 60 days a year. The earth30 coast once has 29 such days in a row.
- **Rain often starts around midday.** At the 11-dev coast and the earth40 interior, about three quarters of wet spells begin between 10:00 and 14:00. This is 2B's daytime heating, now visible as similar days in a row.
- **Quiet wind between systems.** Direction barely changes for days when no system passes.
- **Fair and dry-wind scenes overlap.** The fair scene includes one grey afternoon and a change of wind. Both come from the earth40 interior in the first four days. The dry system had no front, as only two fronts in three years are dry.

**Limits.** Where high cloud is withheld, a veil can still form from middle cloud, which moves partly with the upper wind. That happened in one hour, at the 11-dev southern monsoon site. The clouds are design choices and were not compared with observed cloud. Speeds and fade times are not calibrated. The interruption is a drawn example, not game behaviour.

**For 2D.** Read `player/` and the nine colonies in `hud.html` first. Open the example situations, `diagnostic/` and `key.json` only afterwards.

```
ac23654335cd01fe687371a46619d7b2b8a8766bcdeb8c7dfebd6d70cf78aa0d  tools/atmosphere/words_2c.py
c56e0f2e225475d9ef99132619216b98db095d4836673a63f5857053397758a6  tools/atmosphere/run_2c.py
e9c9379c288399f0fa7e3f6b7f17c374c9dba94a30f060730142c86afff4533d  .local/atmosphere/2c/sky/result.json
bfdab6e1d1682041c1ca8737e0597f53876ecab9c0f7572b41c91263df2d06db  .local/atmosphere/2c/sky/key.json
49359ece293d3080998627bacd59288dbce2f1f1f3fed008250c2160a794a62a  .local/atmosphere/2c/sky/hud.html
ded4d13e350fa7f0f61fb84a0bb1280a5303e97c07e5ad19614836ced6dbb257  .local/atmosphere/2c/sky/sites.csv
465aeeb1a869b56bf765659374adc75d1e45c3b352a644e1eeb336b21e4fe6f1  .local/atmosphere/2c/sky/fronts.csv
2dbdedcba7e665485b70586e2fc686f6311512117172c9d9fde098f3faba752d  .local/atmosphere/2c/sky/spells.csv
```

## Three real places · 27 December 2026

The owner could not judge the rain without knowing the place and asked for Singapore, Numazu and Beijing. [cities_2c.py](../../tools/atmosphere/cities_2c.py) runs the unchanged weather there on the Earth test grid. Outputs are in `.local/atmosphere/2c/cities/`, with a whole-year mockup in `hud_cities.html`.

**It rains far too often, in every season and all three places.** Share of days with rain or snow:

| | Year, real | Year, model | Dec–Feb, real | Dec–Feb, model | Jun–Aug, real | Jun–Aug, model |
|---|---:|---:|---:|---:|---:|---:|
| Singapore | 47% | 66% | 45% | 67% | 44% | 64% |
| Numazu | 29% | 71% | 20% | 78% | 33% | 67% |
| Beijing | 18% | 47% | 6% | 24% | 35% | 65% |

- **Seasonal amounts are closer.** Beijing gets 62% of its rain in June–August against 67% in the records. Singapore's wet November–January is missing (25% against 38%). Numazu's autumn is too light (25% against 31%) and its dry winter is wet nearly every day.
- **Time of day suits Singapore, less so Numazu.** Daytime heating causes 75–89% of the rain in all three. At Numazu fronts bring only 10%.
- **Records.** 1991–2020 normals from NEA, CMA and JMA, read from the Wikipedia climate tables. Numazu uses Mishima, the nearest JMA station. Its yearly rain was also checked on the JMA page. A rain day means at least 0.2 mm in Singapore, 1 mm at Mishima and 0.1 mm in Beijing, and the model was counted the same way.
- **Limits.** One seed and three model years, so each month has about 15 days. Dampness, distance inland and monsoon strength are medians of the 60 generated tiles nearest in climate. The Earth grid lacks the Pacific warm pool. A game year puts a whole year of rain into 60 days, so fewer rain days will mean heavier ones.

This was not a mark, and nothing was tuned. The 2B marks never compared the number of rain days with records.

**Update · 27 December 2026.** A [rain correction](2b-rain-temperature.md#third-correction-results--27-december-2026--72e7194) for these cities missed its marks and stays off. The results above still describe the accepted weather. `sea_2c`, `run_2c` and `cities_2c` gained an opt-in switch in 72e7194, so their hashes here match 10ce634. `cities_2c` now runs ten cities with the correction on and writes to `.local/atmosphere/2c/rain/cities`.

**Update · 27 December 2026, later.** The [fifth rain correction](2b-rain-temperature.md#fifth-correction-results--27-december-2026--8c0625e) passed, so the accepted weather, pictures and mockups are now in `.local/atmosphere/2c/cold`. Use `sky/player`, `sky/hud.html`, `sky/scenes` and `sky/key.json` there for 2D. `cities_2c` writes to `cold/cities`.

**Update · 27 December 2026, seeded spells.** The [accepted weather](2b-rain-temperature.md#seeded-rain-spells-results--27-december-2026--a97e356) and the files for 2D are now in `.local/atmosphere/2c/seeded`, replacing `cold`. `cities_2c` writes to `seeded/cities`.

## Independent review · 27 December 2026 · Antigravity

Reviewed `b3127e7..526fa7c` (both the original 2C commits and the subsequent rain-correction commits). All 7 seeded source hashes and all 7 Run 1/Run 2 output hashes matched byte-for-byte, synthetic tests passed (`7/7`), runtime mod code was untouched, and player views / `hud.html` contained no leaked ledger fields or numbers. Visually inspected 11 PNGs under `.local/atmosphere/2c/seeded/sky/`.

Findings carried into the [`CLEAN` follow-up](2b-rain-temperature.md#2c-review-fixes-clean-registered--27-december-2026--antigravity):

1. Frontal rain `shield` was merged into `belt_lows` (`disturbance`) instead of `frontal`, mislabelling 521 wet hours (`740.3 mm`) across the 27 seeded sites and letting `sky_2c` treat 102 shield hours (65 wet) and 562/7,349 `disturbance` wet hours as heaped/convective.
2. `sea_snow` took `sea_c.max(axis=0)` across unmasked land cells (16 hours on `11-dev` coast, max delta `0.012`).
3. `render_2c.strip` printed `rain` instead of `held` in the `Player sign` row during blocked interruption hours.
4. `words_2c.describe` appended `"with the sun still shining"` during overcast rain (`low >= 0.80` in 53 of 966 hours).
5. `sky_2c.lift_at` omitted the `active` guard on `core`, and the `lift_at` doc note overstated parity with 2A's primary-system selector.
6. The seeded rain-day sentence omitted the daily threshold (`≥ 1 mm` vs `> 0 mm`).

**Update · 27 December 2026, review fixes (`CLEAN`).** The [`CLEAN` run](2b-rain-temperature.md#2c-review-fixes-clean-results--27-december-2026--285a85d) passed every mark (`81/81` ledger, `27/27` concentration, `27/27` cloud sites, all 5 cloud marks). The accepted weather, pictures, and mockups for 2D are now in `.local/atmosphere/2c/clean` (`sky/player`, `sky/hud.html`, `sky/scenes`, `sky/key.json`, and `clean/cities`), replacing `seeded`.

**Update · 27 December 2026, Gate B revision (`fronts_v2`).** Following the [2D review](2d-review.md) and owner Gate B direction, the [front-variety and ±18% annual-rainfall revision](front-variety-proposal.md#gate-b-revision-fronts_v2-results--27-december-2026--cb9abe5) passed every mark in `.local/atmosphere/2c/fronts_v2/` (`81/81` ledger, `27/27` concentration, `27/27` cloud sites, `5/5` cloud marks, `52/52` paired arrivals, `0` grazing-low warming reversals). This is now the accepted Phase 2 baseline for T1.
