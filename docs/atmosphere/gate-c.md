# Gate C: is the new typhoon model ready for the game?

Prepared 28 December 2026 by Claude Code for the owner's decision. Everything is offline and on Earth. Pictures draw saved runs with [gate_c.py](../../tools/atmosphere/gate_c.py). No model was changed or rerun for this page.

**Recommendation: accept the model, on condition that typhoon rain is fixed in a short offline trial before Phase 4 starts.** Movement, strength and forecasts are much closer to real storms than 1.1. Rain is the one part players would find wrong.

## Storms from one birthplace

![Storms from one birthplace in 1.1, the new model and reality](gate-c/birthplace.png)

1.1 repeats one bent curve from one point. New storms start in different places, wander, turn at different times and sometimes hit land. That looks like the real set.

## One full year

![A full year of storms in 1.1, the new model and reality](gate-c/year.png)

| Share of births, 20 years | 1.1 | New | Real 2000–2019 |
|---|---|---|---|
| Births a year | 50.5 | 67.3 | 78.2 |
| Northwest Pacific | 19% | 19% | **30%** |
| Northeast and central Pacific | 16% | 14% | **25%** |
| North Atlantic | 12% | 11% | 14% |
| North Indian Ocean | 11% | **15%** | 5% |
| South Indian Ocean, west of 90°E | 8% | 9% | 9% |
| Around Australia | 13% | 13% | 10% |
| South Pacific, east of 160°E | 19% | **17%** | 7% |
| South Atlantic | 2% | 3% | 0% |

Paths improved. **Where storms start did not:** the balance between oceans is about the same as in 1.1. The ocean boxes here are rough and differ slightly from the ones used in calibration.

## One storm at four moments

![Rain, wind, core and eye at four moments](gate-c/storm.png)

| At their strongest | Weakest tenth | Middle | Strongest tenth | Highest |
|---|---|---|---|---|
| New, wind m/s | 17 | 30 | 55 | 88 |
| Real, wind m/s | 18 | 33 | 64 | 95 |
| New, reach of winds | 4.0° | 4.8° | 5.3° | 6.1° |

**Storms are nearly all the same size.** Eight in ten reach between 4.0° and 5.3°, so small intense storms and huge moderate ones hardly occur. This was noticed while preparing this page and has no registered check behind it.

## Five-day forecasts

![One storm forecast on four successive days](gate-c/forecasts.png)

| Hours ahead | 24 | 48 | 72 | 96 | 120 |
|---|---|---|---|---|---|
| Typical miss | 0.7° | 2.0° | 3.2° | 4.3° | 5.5° |
| One in ten misses by more than | 1.4° | 3.7° | 6.0° | 8.4° | 10.9° |

Up to 48 hours suits colony warnings, with about one in five false. From 48 to 72 hours is a watch, and beyond that only an outlook. [Details](3d1-forecasts.md).

## What a colony lives through, and what it costs

| | 1.1 | New |
|---|---|---|
| Direct hit, first rain to recovery | 18 h always | 63 h typical, shortest 33 h |
| Destructive core | 5–7 h | 19 h typical |
| Colonies that see an eye | not counted | 9 times in 240 colony-years |
| Expected river floods, 24 cities over 20 years | 30 | 41, nearly all the rise at Mumbai |
| Storm set the year's wettest hour | not counted | 3 of 99 storm years, leaving out Karachi |
| Twenty years of storms, warm / cold | 114 / 310 ms | 749 / 873 ms |
| Forecast refresh | none | under 2 ms |

[Passage and cost](3d2-impacts.md#results) · [Rain and floods](3d2-impacts.md#results-2)

## What to freeze

| Part | Recommended rule | Tried and dropped |
|---|---|---|
| Steering | Low-level wind, plus a share of the upper wind: 20–32% east-west by strength, and north-south from half near the equator to a quarter past 20° | One fixed share everywhere |
| Own motion | Drift by size, a gentle poleward push past 17°, and a wobble that fades out near the equator | No wobble (too smooth), full wobble (five equator crossings) |
| Ocean | Tropical sea and wind corrections for Earth, with cooling and drying trails behind each storm | No trails, or either trail alone |
| Births | 8–25° from the equator, none within 13.5° of a living storm | 20°, 26° and 30° limits |
| Size and strength | Separate, with real decay over land and cool water | 1.1's single strength |
| Forecast | `extrapolate_systems` | Straight-line, frozen-winds and seasonal-only |

These are already frozen from 3C-6 and 3D-1. Accepting Gate C confirms them for Phase 4.

## Misses and doubts, with consequences

| Item | Consequence | Suggested handling |
|---|---|---|
| **Typhoon rain rarely beats ordinary rain** | A direct hit may feel like an ordinary wet day | Fix before Phase 4 (below) |
| Storms nearly all one size | Less variety between hits | Look at it in the same trial, report first |
| Too many North Indian Ocean storms | Karachi gets 44% of its rain from storms, Mumbai about six times 1.1's floods | Known when the Earth rules were accepted. Leave |
| Too few in the northern Pacific, too many in the South Pacific | Japan and Mexico see fewer storms than in reality | Known. Leave |
| 14% fewer births than real, 8–10° share too high (accepted) | Slightly quieter world | Leave |
| No wind samples inside 5° of the equator (accepted) | Unverified there, though no game storm goes that close | Leave |
| About half of storms reach land, against 39% in reality | More landfalls | Known. Leave |
| Direct hits last over three times 1.1's length | Events, warnings and pacing built for 18 h need redesign | Phase 5 |
| 749 ms against a provisional 50 ms | A pause per world if done all at once | Build year by year in 4A, and skip distant trails |
| Yakutsk's wettest day 0.5 points over the limit | None from storms | Owner skipped it |
| Not tested: generated worlds, RimWorld's own runtime, wind-field cost in C# | Cost and balance may change | 6C and 4A |

## The rain condition

Ordinary rain squeezes a year into 60 days, so it falls about six times as hard as in reality. Storm rain keeps its real rate. The proposed trial puts both on the same clock and compares it with today's rule, on the same 24 cities and saved storms. It would check that the yearly total still holds, that storms can set the year's extremes, that deserts are not swamped, and what happens to floods. Movement and strength would not change. If it fails, it comes back to the owner without further tuning.

## Choices

1. **Accept with the rain trial first** (recommended).
2. Accept as it stands and leave rain for Phase 5.
3. Revise something else first, such as storm sizes or where storms start. That reopens the frozen model, and scores after it would need rerunning.
