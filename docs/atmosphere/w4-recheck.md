# W4 · Winter snow and site filters

31 December 2026 · Codex · Owner decision pending. No gameplay values changed.

## Recommendation

Keep heavy snow at 3 mm/h and whiteout wind at 8 m/s. Keep Snow, Windy and Calm available. Leave Heavy snow and Blizzard out of the 1.2 site search. The estimates below use the [same fixtures as 6C-6](6c6-final-values.md) with W3 storms and spacing.

## Snow hours per year

Ten years per city. Heavy includes whiteout hours. The wind columns all use 3 mm/h. The 4 mm/h column shows the effect of raising only the heavy snow threshold.

| Site | All snow | Heavy at 3 | Heavy at 4 | Whiteout at 8 before W1 | Now at 8 | Now at 9 |
|---|---:|---:|---:|---:|---:|---:|
| New York (4f) | 26.7 | 22.0 | 20.2 | 1.3 | 10.6 | 8.0 |
| New York (6c1) | 14.9 | 11.9 | 10.7 | 0.6 | 3.8 | 3.0 |
| Halifax (4f) | 66.6 | 48.9 | 38.9 | 5.1 | 19.6 | 15.3 |
| Sapporo (4f) | 113.2 | 31.2 | 24.0 | 6.5 | 20.6 | 18.2 |
| Harbin (4f) | 51.2 | 1.6 | 0.2 | 0 | 0 | 0 |
| Berlin (4f) | 34.3 | 5.4 | 3.7 | 0.1 | 1.4 | 0.5 |

Whiteouts now account for 39.7% of snow hours in 4f New York. Even if all 10.6 hours fell in W2's 721-hour winter, that would be 1.5% of winter hours. The same upper bound is 2.9% at Sapporo and 2.7% at Halifax, below W2's 15% ceiling. These are ten-year comparisons against 6C-6. W2's forty-year control had winter cyclones off.

On cold 11-dev (−15 °C, eased by 5.38 °C), 200 sites over four years average 48.5 snow hours, 10.5 heavy and 1.3 whiteout per year. Whiteouts rise from 1.4% to 2.8% of snow hours. Raising the wind threshold to 9 would reduce coastal whiteouts. Keeping 8 preserves the distinction between exposed coasts and sheltered sites. Raising heavy snow to 4 would remove most of Harbin's already rare heavy snow while barely changing New York's.

The W2 New York trace shows 20.83–29.11 mm/h for four hours at −3.6 to −4.9 °C with wind above 10 m/s. Both proposed wind limits give the same result there. The trace records ordinary precipitation before the typhoon rain budget. In W4's combined hours, 4f New York has 28 snow hours at or above 20 mm/h over ten years, 22 during winter storms. The peak of 50.1 mm/h occurs outside one. These are model precipitation rates. The game selects a snow stage and caps the blizzard intensity at 6 mm/h, so changing the heavy snow cutoff does not reduce those peaks.

## Site search

400 held-out 11-dev sites, ten years each. The other 200 fitted the existing wind line. The old severe-weather rules from `c8cdd47^` were evaluated offline only. The truth for each snow category is at least one day per year on average. Snow includes all types, while heavy snow and blizzard are separate categories here.

| Filter | Actual | Selected | True positives | Accuracy | Always no |
|---|---:|---:|---:|---:|---:|
| Snow | 183 | 177 | 172 | 96.0% | 54.25% |
| Windy | 77 | 47 | 39 | 88.5% | 80.75% |
| Calm | 109 | 101 | 89 | 92.0% | 72.75% |
| Heavy snow | 37 | 24 | 11 | 90.25% | 90.75% |
| Blizzard | 13 | 14 | 7 | 96.75% | 96.75% |

Windy finds only 39 of 77 windy sites. Of the 47 sites it recommends, 39 are windy. Calm is unchanged. The two retired filters make as many or more mistakes than always saying no.

Run `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tools/atmosphere/measure_6c6 -c Release --no-restore -- w4` from the repository root. Outputs in `.local/atmosphere/w4/` are `snow.csv`, `extremes.csv`, `filters_sample.csv` and `severe.csv`. The game can resolve rain or snow differently using actual outdoor temperature.

## Visual check passed

Release runtime and steps built cleanly. Two launches found only Pickle's built-in scenarios. The approved retry used a temporary link in `RimWorld.app/Mods` and a separate windowed profile. It found all 80 local features. The link was removed on exit.

`winter-w4.feature`, Pickle seed 42, Core and Planetsmith, `local-weather-11-dev`, 100% coverage, normal temperature and rain. Report `.local/test-runs/pickle-8ysrezsp/` records a setup failure. The search required visible daylight cirrus before the same storm as a daylight hour with at least 6 mm/h, 10 m/s and a forecast at or below −5 °C. No qualifying coast was found. No colony was launched and no screenshots were taken.

### Two storms at the same colony · 31 December 2026

The owner approved one revised windowed check. The scenario searched 60 site-years, settled tile 2768 on the same seed and jumped to the two natural events. No clouds, wind or precipitation were forced. Pickle passed 1/1 on its first attempt, exit 0, in `.local/test-runs/pickle-yd3el149/`.

| Event | Storm | Live observation |
|---|---|---|
| Cirrus, tick 49803721 | `C01D00000006794B` | −9.3 °C, dry, 2.4 m/s. Streaks 1, Cirrus icon confirmed in the sky panel. |
| Blizzard, tick 53276222 | `C01D00000006E84A` | −8.9 °C, 14.18 mm/h, 14.2 m/s. SnowHard with positive snowfall, InlandSnow strength and level both 1, Nimbostratus panel. |

The first image is in `.local/atmosphere/w4/20261231-054757/cirrus.png`. The second did not persist. Pickle logged its exit 61 ms after the last observation. The scenario now waits for the PNG end chunk before continuing.

### Blizzard screenshot verified · 31 December 2026

One further owner-approved windowed run with the PNG wait passed 1/1, exit 0, no skips or flakes (`.local/test-runs/pickle-eq2vxjzx/`). Both PNGs saved in `.local/atmosphere/w4/20261231-055049/`. The temporary mod link was removed on exit.

The 5120 × 2764 blizzard screenshot shows blowing snow over the shore and forest, reduced visibility with colony labels still readable, the winter storm icon and the game's “Hard snow” readout at −9 °C. The same storm at tile 2768 reached InlandSnow strength and level 1 at tick 53276223, −8.9 °C, 14.18 mm/h, wind 14.2 m/s, panel Nimbostratus. This closes the visual check. Final values still await owner approval.
