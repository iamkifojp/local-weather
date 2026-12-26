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
- 2A drops lift below 0.05 at the edges of a system. The cloud code keeps it. Otherwise the two agree (44 systems checked at a point outside the sites).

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
