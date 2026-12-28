# Trial C2a: storms as wide as real ones

Registered 28 December 2026 by Claude Code, before scoring. Offline, on Earth. Tracks, births and strengths are the saved 3D runs and do not move, because the new width affects only winds, pressure and rain. `structure_3b` is not edited.

## Why

[C1](c1-storm-rain.md#why-storms-take-so-long-to-pass) found gales reaching two to three times too far. The owner approved narrowing first, and asked for obvious typhoon places such as Taiwan and Puerto Rico to set the rain benchmark.

## Rule

- **Wind falls off with distance** along a curve fitted to IBTrACS wind radii (US agencies, average of four quarters, even years 2004–2018). Stronger storms have tighter centres.
- **Own size.** The records show each storm keeps its own size: storms differ by about ±40%, and one storm varies by only ±14% over its life. Each storm gets one lasting draw, with its own seed.
- **Growth** of 22% for every 10° further from the equator, times how the 3B size has grown against its usual value.
- **Pressure** follows from the winds. The ratio between surface wind and wind aloft is fitted on the same even years.
- **Rain** is the C1 rule, stretched by the storm's own size, with one scale number.

**Rain scale, 0.77.** Set by running 2,779 recorded storms (1990–2019) through the rule, so the game's storm counts cannot bias it. At 1.0 Taiwan came out too wet and Puerto Rico about right. 0.77 is the middle of the two.

## Marks

Scored once, against odd years 2005–2019, which the fit never saw.

1. Middle reach of gales and of 50 kt winds within 20%, in each of four strength classes.
2. Gale reach in the 33–43 m/s class varies from small to large as much as recorded, within 30%.
3. Middle central pressure within 8 hPa in each class, taking 1010 hPa outside.
4. A direct hit on Tokyo, Numazu or Kagoshima brings 8–18 hours of gales in the middle case. The owner's experience is half to three-quarters of a day.
5. The C1 marks again.

Reported without a pass level: rain share at nine benchmark places, with recorded and with game storms, and the same for the 24 cities.

**Seen before registering:** the recorded-storm shares at all nine places, and the even-year fit. Those shares are a benchmark, not a test.

**Not in this trial:** different starting strengths (C2b). That moves tracks and needs the forecasts redone.

```bash
python3 -B -m tools.atmosphere.width_c2 test
python3 -B -m tools.atmosphere.width_c2 look
python3 -B -m tools.atmosphere.width_c2 run
```

## Results · 28 December 2026

Scored once. **The owner accepted the two misses on 28 December 2026.** **All 13 width, spread and pressure marks passed. Two others missed:** gale hours in Japan, and light storms near 980 hPa. Nothing was retuned.

[Marks](c2/marks.csv) · [widths](c2/widths.csv) · [hours felt](c2/felt.csv) · [benchmarks](c2/benchmarks.csv) · [cities](c2/cities-share.csv) · [C1 marks again](c2/rain/marks.csv)

### Width

| Strongest wind | Gales, game / real | 50 kt winds, game / real | Central pressure, game / real |
|---|---|---|---|
| 26–33 m/s | 1.15° / 1.23° | 0.50° / 0.48° | 988 / 983 hPa |
| 33–43 m/s | 1.58° / 1.58° | 0.68° / 0.71° | 975 / 974 hPa |
| 43–55 m/s | 1.97° / 1.80° | 0.84° / 0.87° | 955 / 956 hPa |
| 55 m/s and over | 2.32° / 2.00° | 0.96° / 1.04° | 926 / 933 hPa |

Sizes now vary as widely as recorded: the largest tenth reach about three times as far as the smallest.

### Miss 1: gales last 26 hours in Japan, against 8–18

Only six hits at three places, two of them one storm. A [wider look](c2/hits_check.py) at 16 points along Japan's coast, made after scoring:

| Direct hits on Japan's coast | Game | Recorded |
|---|---|---|
| Storms a year | 0.8 | 2.9 |
| Gale hours, middle storm | 15.5 | 11 |
| Speed at the closest point | 9.0 m/s | 12.6 m/s |
| Strongest wind then | 44 m/s | 34 m/s |

So the usual hit is inside the owner's half to three-quarters of a day, but still longer than recorded, because storms that hit Japan are slower and stronger than real ones. The C1 note that speed is right holds for all storms in the area, not for those that hit. Speed and strength near Japan belong to the wind model, which the owner has deferred.

### Miss 2: 81% of storms near 980 hPa are light, against 15–60%

13 of 16. The mark counts storms passing within 3°, which was close when storms were wide. Now many of those only brush past. It errs toward the light storms the owner described.

### Rain benchmarks

Share of yearly rain from typhoons:

| Place | Measured | Recorded storms, our rule | Game storms, our rule |
|---|---|---|---|
| Taiwan (set the scale) | 20–35% | 35% | 10% |
| Puerto Rico (set the scale) | 9–25% | 13% | 13% |
| Luzon | 30–45% | 39% | 22% |
| Hainan | 30–40% | 38% | 19% |
| Hong Kong | 20–30% | 28% | 16% |
| Eastern Kyushu | 12–20% | 23% | 8% |
| Port Hedland | 35–50% | 61% | 54% |
| Southern Baja California | 35–50% | 75% | 19% |
| US Gulf Coast | 6–10% | 15% | 7% |

**The rain rule is about right in wet places.** It is too wet on dry coasts, partly because recorded storms were given moist air throughout. **Low game shares come from too few storms**, mainly in the northwest Pacific.

Measured shares come from search extracts of published studies that use different periods and definitions: [Jiang and Zipser 2010](https://www.inscc.utah.edu/~u0180931/hjiang/Jiang_and_Zipser_JC_2010.pdf), [Khouakhi and others 2017](https://collaborate.princeton.edu/en/publications/contribution-of-tropical-cyclones-to-rainfall-at-the-global-scale/), [Luzon and Hong Kong](https://centaur.reading.ac.uk/100722/23/joc.7416.pdf), [Japan and Taiwan](https://confit.atlas.jp/guide/event/jpgu2018/subject/AAS05-01/date), [Puerto Rico](https://mdpi.com/2673-4931/4/1/30). The yearly totals for the benchmark places are round figures from general knowledge.

### Which places would be too dry, and can cold cyclones help?

If ordinary rain is lowered by the real typhoon share, the game's missing storms leave a gap:

| Place | Gap, share of the year | Can cold cyclones fill it? |
|---|---|---|
| Sapporo | 14% (155 mm) | Yes |
| Numazu | 13% (236 mm) | Yes, but in winter and spring, not typhoon season |
| Eastern Kyushu | 15% (400 mm) | Partly |
| Vladivostok, Harbin | 9% | Yes |
| Halifax, New York | 8–9% | Yes, both have real winter storms |
| US Gulf Coast | 8% (131 mm) | Partly |
| Taiwan, Luzon, Hainan, Hong Kong | 12–24% (283–608 mm) | No, too far south. They need more typhoons |
| Southern Baja California | 57% (142 mm) | No |

The last column is a judgement from latitude and climate. No cold cyclone has been run.

Recommended: outside the tropics, set aside the real share and let cold cyclones fill the gap. In the tropics, set aside only the share the game's own storms bring, until the storm counts are fixed.
