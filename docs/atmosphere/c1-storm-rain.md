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

## Results · 28 December 2026

Scored once. **All nine marks passed, some only narrowly or on few storms.**

[Marks](c1/marks.csv) · [cities](c1/cities.csv) · [every storm at every city](c1/passes.csv) · [yearly shares](c1/shares.csv)

| Mark | Result | Confidence |
|---|---|---|
| Deep passes at least twice a weak one | 1,202 against 203 mm | Four deep passes, two of them lucky draws. The measured average gave about three times, so do not read this as six |
| 15–60% of storms near 980 hPa are light | 58% | 12 storms, close to the upper limit |
| Deep passes set the year's wettest day | 3 of 4 | Very few storms |
| Yearly share: Taiwan, Hainan, eastern Kyushu | 19%, 23%, 8% | All below measured. Kyushu only just inside its limit of 7.5% |
| 3D-2 marks | All passed | 24 cities |

- Numazu's wettest 24 hours rose from 387 to 714 mm, Darwin's from 318 to 797 mm and Sapporo's from 133 to 261 mm. Ordinary rain is on the same six-times clock, so these are not real-world daily totals.
- Light ones exist: a 961 hPa storm passing 1.7° from Numazu brought 102 mm in its wettest 24 hours, against 238 mm on a heavy ordinary day.
- **Karachi:** storms bring 51% of its rain, and in one year leave only 7% for ordinary showers. Its storm count is too high, which is deferred.
- Flood chances do not change, because they use wind and moisture.

## Why storms take so long to pass

A read-only look at the saved storms, asked for by the owner. No mark was registered. Scripts: [speed](c1/speed_check.py), [width](c1/width_check.py).

**Speed is right on average** (*but storms that directly hit Japan are slower than recorded, see [C2a](c2-storm-width.md#miss-1-gales-last-26-hours-in-japan-against-818)*). Middle speed near Japan (30–42°N) is 8.2 m/s against 8.4 recorded. South of Japan it is 5.1 against 5.2. The fastest real storms near Japan are faster (17 against 11 m/s in the top tenth).

**Storms are too wide.** Middle reach from the centre, against IBTrACS 2004–2019 (US agency wind radii, average of four quarters):

| Strongest wind | Gales, game | Gales, real | 50 kt winds, game | 50 kt winds, real |
|---|---|---|---|---|
| 26–33 m/s | 3.5° | 1.3° | 1.6° | 0.5° |
| 33–43 m/s | 3.9° | 1.6° | 2.4° | 0.7° |
| 43–55 m/s | 4.0° | 1.8° | 2.9° | 0.9° |
| 55 m/s and over | 4.2° | 2.1° | 3.3° | 1.1° |

Gales reach two to three times too far and the destructive core about three times. The spread is too narrow as well: in the 33–43 m/s class real gales run from 1.0° to 2.8° between the bottom and top tenth, and the game's from 3.4° to 4.3°.

At Tokyo, Numazu and Kagoshima, a direct hit now gives about 25–29 hours of gales and 12–18 hours of core. The earlier 63 hours counted from first to last rain at 12 mostly tropical colonies.

**Consequences.** Wind fields, core hours, warnings, the share of direct hits, central pressure and rain all depend on this width. It belongs in C2 with the variety in size, and C1 must be rescored after it.

## Splitting the year's rain between ordinary weather and storms

Owner's suggestion, 28 December 2026: lower ordinary rain so typhoons, and later cold cyclones, have room. Looked at on the saved storms with [split_check.py](c1/split_check.py), no marks registered. [All cities](c1/split.csv).

**Today** every year is forced to its own total. A year with typhoons squeezes ordinary rain, and a year without them gets the typhoon share back as ordinary rain.

**Set aside** lowers ordinary rain by the place's average typhoon share every year, and lets storms add on top.

| Lowest to highest year, mm | Set aside | Today | Set aside instead |
|---|---|---|---|
| Numazu | 9% | 1,862–2,067 | 1,700–2,770 |
| Sapporo | 5% | 1,132–1,286 | 1,070–1,436 |
| Mumbai | 27% | 1,932–2,467 | 1,485–2,977 |
| Darwin | 21% | 1,503–2,162 | 1,194–5,377 |
| Karachi | 60% (limit) | 156–187 | 68–617 |

The long-run average stays within 2.5% in every city except Mumbai (7% lower). Quiet years become drier and stormy years wetter. Twelve of the 24 cities had no storm rain, or almost none, and do not change.

Open points: one storm gives Darwin 3,800 mm, so a yearly ceiling is needed. This look did not apply the hourly limit. The game would also need each place's average typhoon share in advance.

**Cold cyclones are partly there already.** Ordinary weather has moving lows and fronts. Fronts bring 64% of cold-half rain in Numazu and 63% in New York, 35% in Halifax and 14% in London, where light rain from weak lows brings most of the rest. Setting aside more rain for cold cyclones would count this twice. What is missing is strength: the lows are 9–18 hPa deep in cities outside the tropics and deserts (Fairbanks 4), and add at most about 4 m/s of wind. The better route is to let some of these lows grow into real storms, and move their rain from the frontal and light-low share.
