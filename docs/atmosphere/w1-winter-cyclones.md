# W1 · Winter cyclone model

**Marks registered 31 December 2026 · Claude Code · before any model code.** The owner approved the four-stage plan and its defaults on 31 December 2026, and asked for the [site filter fixes](6c6-final-values.md#5-site-filter-corrections-after-review--31-december-2026) first.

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
