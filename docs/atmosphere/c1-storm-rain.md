# Trial C1: how much rain a typhoon brings

Registered 28 December 2026 by Claude Code, before scoring. Offline, on Earth. Tracks, winds and sizes are the saved 3D runs and do not change. `structure_3b` is not edited.

## Why

The owner accepted [Gate C](gate-c.md) with typhoon rain fixed first, and asked for rain that follows pressure and size, with a random part. Some 980 hPa typhoons in Japan bring little more than slightly heavier rain.

A look at the saved storms over 24 cities and three extra places found two separate faults:

| Closest pass within 1.5°, total rain | 995 hPa and weaker | 975–985 hPa | Under 960 hPa |
|---|---|---|---|
| Present rule | 174 mm | 228 mm | 243 mm |
| Measured average (below) | 48 mm | 104 mm | 146 mm |

1. **Shape.** Present rain hardly depends on strength.
2. **Scale.** Ordinary rain packs a real year into 60 days, about six times as hard as in reality. Storm rain does not.

## Rule

Rain in game mm/h = measured average × 365/60 × moisture × luck.

- **Measured average:** R-CLIPER, the satellite-based formula of Tuleya and others (2007), with coefficients read from the [CLIMADA source](https://climada-petals.readthedocs.io/en/v3.2.0/_modules/climada_petals/hazard/tc_rainfield.html). The paper itself could not be opened.
- **Pressure:** the formula takes wind. Here it takes the wind that a middle-sized storm (4.8°) would need for this storm's pressure drop, so a deeper storm rains more.
- **Size:** the rain pattern stretches with the reach of the winds.
- **Moisture:** 1 at the usual 0.8, less in dry air.
- **Luck:** one draw per storm, averaging 1. Two in three storms fall between 0.54 and 1.47. It uses its own seed, so no track moves.
- **Clock:** 365/60 is the year's length ratio, not a fitted number.

Assumed, not sourced: the size stretch, the moisture factor, the amount of luck, and the eye and outer-edge fades. Hills and coasts add nothing.

## Marks

Scored once on 24 cities over 20 years.

1. Close passes (1.5°) under 970 hPa bring at least twice the middle rain of those at 995 hPa or weaker.
2. Of storms at 970–990 hPa within 3°, 15–60% are light: their wettest 24 hours stay under the city's heavy ordinary day (one wet day in ten).
3. At least half of close passes under 970 hPa bring most of the year's wettest 24 hours and make it wetter than without them.
4. Estimated yearly storm share within a factor of two of measured: Taiwan 20–30%, Hainan 30–40%, eastern Kyushu about 15%.
5. The 3D-2 marks again: yearly totals, hourly limit, wettest-day share (Yakutsk excepted by the owner), monsoon season, desert wet days.

Marks 2 and 3 leave out Karachi, whose storm count is a known, deferred excess. Every other mark includes it.

**Seen before registering:** the table above, and that six times the measured average puts the three places in mark 4 near their measured shares. So mark 4 is a check on the build, not a fresh test. Marks 1–3 were not computed with the new rule.

Sources for mark 4: [Jiang and Zipser 2010](https://www.inscc.utah.edu/~u0180931/hjiang/Jiang_and_Zipser_JC_2010.pdf), [Kamahori and Arakawa 2018](https://www.jstage.jst.go.jp/article/sola/14/0/14_2018-029/_article/-char/en), both read from search extracts.

Flood chances use wind and moisture, not rain, so they will not change here. On a miss, the result goes to the owner without retuning.

```bash
python3 -B -m tools.atmosphere.rain_c1 test
python3 -B -m tools.atmosphere.rain_c1 run
```
