# Trial C3: ordinary rain makes room for typhoons

Registered 28 December 2026 by Claude Code, before scoring. Offline, on Earth, with the [C2b](c2b-starting-strength.md) storms and [C2a](c2-storm-width.md) widths and rain.

Owner's direction: set aside only what the game's own storms bring. **Aim for a rough match.** A player on an Earth planet should see about the same ratio of typhoon to ordinary rain as in reality, not exact figures.

## Rule

1. **Expected typhoon share** for each place: rain from 20 years of storms, averaged over a 4° square with each storm's luck taken out, so one freak storm does not set it. Never more than half the year. Where storms would bring more, their rain is scaled down to fit.
2. **Ordinary rain** falls by that share every year, storms or not.
3. **Typhoons add on top.** Where both rain in one hour, the heavier counts.
4. **Yearly ceiling:** 1.8 times the average in wet places, rising to 3 times where yearly rain is under 200 mm. Only typhoon rain is cut to fit. These two numbers are my choice.

The rain scale stays at 0.77.

## Marks

Scored once.

1. Average over 20 years within 10% of normal in all 24 cities.
2. No year over its ceiling, and the hourly limit kept.
3. Where the share is over 3%, years differ more than before.
4. **Roughly Earth-like:** at all nine benchmark places, the game's typhoon share lies between half the measured low and twice the measured high.
5. At least half of close passes under 970 hPa (Karachi aside) bring most of the year's wettest 24 hours.
6. The wettest-day, monsoon and desert marks again (Yakutsk excepted by the owner).

**Seen before registering:** the first look in [C1](c1-storm-rain.md#splitting-the-years-rain-between-ordinary-weather-and-storms) and the shares in C2b, which suggest mark 4 will pass. The averaged shares and the ceiling have not been run.

```bash
python3 -B -m tools.atmosphere.split_c3 test
python3 -B -m tools.atmosphere.split_c3 run
```
