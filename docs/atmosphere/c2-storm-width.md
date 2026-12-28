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
