# W1 · Winter cyclone model

**Changed in W3:** storms now stay 2,000 km apart, which [moves some of these scores](w3-in-the-game.md#w1-and-w2-scores-with-the-rule).

**Scored 31 December 2026 · Claude Code · accepted by the owner with [four marks not fully met](#result) and a quiet far north.** Do not retune. Marks were registered before any model code. The owner approved the four-stage plan and its defaults on 31 December 2026, and asked for the [site filter fixes](6c6-final-values.md#5-site-filter-corrections-after-review--31-december-2026) first.

## Approved plan

| Stage | Turn | Work | Done when |
|---|---|---|---|
| W1 Model | Claude Code | Some existing cold-season lows deepen quickly, widen, then fade, mostly where cold land meets warm sea | Typhoons, and hours away from these storms, are identical to before. Earth cities scored, then a default Planetsmith world |
| W2 Local weather | Codex | Warm front, mild break, cold front and squall on one side, long snow and wind on the other. The centre is tracked even offshore | Yearly rain unchanged, no double counting with typhoons that turn into winter storms |
| W3 In the game | Claude Code | Own name and identity, warning, map symbol, the unused `deep_low` icon, Weather tab line, wind damage | One windowed storm at a test colony, including reload and clearing |
| W4 Recheck | Antigravity | Visual check, then `WhiteoutMs`, `HeavySnowMm` and the snow filters held back in 6C-6 | The owner approves the final values |

**Defaults.** About 1–3 a year on stormy mid-latitude coasts, fewer inland, none in the tropics, and some years with none. Gales on exposed coasts, only rarely 25 m/s. Mountains shelter colonies as they do now. New York is the test site. No sting jet or warm centre. The far north has few lows to deepen and stays quiet unless the owner decides otherwise after W1.

## Rule

- A low is picked by its own draw, separate from every existing one. Its birth, path, radius, ordinary strength and fronts stay as they are, because typhoons read them.
- The chance follows the coldness of the season, the temperature contrast around the low and the share of sea below it. No region or city settings.
- A picked low gains extra depth over a wider area, in the surface, 850 hPa and 250 hPa winds and the pressure. It grows in 18–36 h, holds, then fills over 1.5–3 days.
- W1 leaves rain, snow, fronts and cloud lift alone. They read the wind without the extra depth, as with the drifting background. W2 connects them.

## Marks

An event is a passage where the extra depth at a site reaches 5 hPa. Forty model years, no typhoon hours in wind figures.

| Mark | Limit |
|---|---|
| Typhoons over 20 years | Every track and wind identical |
| Rain and snow, every hour | Identical |
| Wind in hours beyond a storm's reach | Identical |
| New York, Halifax, Sapporo | 1–3 events a year each |
| London, Hamburg, Numazu | 0.3–3 |
| Beijing, Ulaanbaatar | Below New York |
| Mumbai, Singapore, Darwin | 0 |
| Variety at New York | At least one year with none and one with 4 or more |
| Time at a site with 5 hPa or more | Median 18–60 h |
| Event peak wind at New York, Halifax and Sapporo | Median at least 1.3 times that of ordinary cold-season lows |
| Gales, 17.5 m/s | In 5–40% of events on those coasts |
| 25 m/s | In fewer than 5% of events at every city, none above 35 |
| Ten-year mean wind | Within 0.15 m/s of today at every city |
| Fastest deepening in 24 h | Median 15–30 hPa, ordinary depth included |
| Default Planetsmith world, coasts at 30–60° | Average 0.5–3 events a year, none within 15° of the equator, nothing above 35 m/s |

If two rounds of general corrections leave a mark unmet, stop and report it.

## Round 1 · placed over the sea

Seed-separate deepening worked: typhoons, rain and wind beyond reach stayed identical in every run. Four sizes of the first rule all failed the same marks. Storms were as common inland as on coasts, passed too quickly, and brought 25 m/s too often to Cape Town and Buenos Aires.

A diagnostic of the first rule showed why. Lows passed New York with almost none of their extra depth and reached it 23–26 h later, about 25° east.

## Round 2 · registered before running

The marks are unchanged. Three general corrections: coasts favoured over open sea and inland, growth starting earlier so that most of the depth is there at the best place, and depth scaled down towards the equator, whose storms also start farther from it. One set of four variants, then stop.

| Variant | Chance | Reach, in ordinary radii | Extra depth hPa |
|---|---:|---:|---|
| D | 0.8 | 1.6 | 10–30 |
| E | 0.5 | 1.6 | 10–30 |
| F | 0.8 | 1.9 | 12–32 |
| G | 0.5 | 1.9 | 12–32 |

Choose the variant that meets the most marks, the lower chance if tied.

## Result

**G meets the most marks and is in the code.** Tuning stopped here as registered. Forty model years on Earth, ten on `11-dev`.

| Mark | G | |
|---|---|---|
| Typhoons over 20 years, three planets | 1,388, 1,339 and 1,001 tracks identical | Met |
| Rain, snow and wind beyond reach, 24 sites | Identical | Met |
| New York, Halifax, Sapporo, 1–3 a year | 1.18 (1.43 on the older map), 1.93, 2.50 | Met |
| London, Hamburg, Numazu, 0.3–3 | 0.30, 0.40, 1.60 | Met, London only just |
| Below New York | Ulaanbaatar 0.15. **Beijing ties at 1.18** (1.30 against 1.43 on the older map) | Missed by a tie |
| Mumbai, Singapore, Darwin | 0 | Met |
| Variety at New York | 14 years with none, 2 with four or more | Met |
| Time at a site, median 18–60 h | New York 18, Sapporo 26, Halifax 24, London 24, Hamburg 32. Beijing 13, Ulaanbaatar 14, Buenos Aires 15, Sydney 16, Cape Town 11 and Miami 9 are shorter | Missed outside the main coasts |
| Peak against ordinary lows, at least 1.3 | 1.52, 1.43, 1.61 | Met |
| Gales in 5–40% of events | New York 15%, Halifax 14%, **Sapporo 41%** | Missed by a point |
| 25 m/s in under 5% of events, none above 35 | Most is Sapporo, 4%. Highest at any city 27.1 | Met |
| Mean wind within 0.15 m/s | **Sapporo +0.25.** Halifax +0.149, all others lower | Missed |
| Fastest deepening in 24 h, median 15–30 hPa | 22.7 | Met |
| Default Planetsmith world | Coasts 1.03 a year, none within 15°, highest 28.1 | Met |

- **Sapporo** lies where cold Asia meets the sea, so it gets the most storms and carries both misses. The extra wind comes from those storms alone.
- **Flat land beside mountains** on the Planetsmith world gets 1.22 a year with a typical peak of 5.6 m/s, against 10.7 on its coasts.
- **"Fewer inland" holds only partly.** Inland sites on the Planetsmith world get 0.89 a year against 1.03 on its 18 coastal sites. Harbin gets 1.93, more than New York's 1.43 on the same map, but its storms are only 1.18 times as windy as ordinary lows.
- **On the limit:** New York's 18 h, London's 0.30 a year and Halifax's +0.149 m/s.
- **Pressure** at the site shows the storms, by up to 29 hPa at Sapporo and 26 at New York. W3 can use it for the warning and icon.
- **Typhoon overlap** is under an hour a year at every city. The strongest such hour is 14.7 m/s, from 13.0 without the winter storm.
- **Tromsø** gets one every six years. It stays quiet unless new lows are added there.
- **Peaks at the site** leave out typhoon hours. They do not measure snow, which W2 connects.

Checks: Release build clean, `site-climate` passed. Not run in the game, and loading and per-tile cost were not timed. Repeat with `tools/atmosphere/study_w1`. Outputs of all eight runs are in `.local/atmosphere/w1/`.
