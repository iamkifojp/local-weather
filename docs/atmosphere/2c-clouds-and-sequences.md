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
