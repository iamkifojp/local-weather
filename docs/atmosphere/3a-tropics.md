# 3A-2 · Why tropical winds differ on generated worlds

Read-only check by Claude Code, 28 December 2026, approved by the owner after the [calendar review](3a-calendar.md#claude-review). No tuning, tracks or changes to the wind model.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.diagnose_tropics_3a
```

**Planetsmith's tropics cool much faster away from the equator than Earth's do. Our wind model turns that slope into eastward wind at both levels, so storms on generated worlds are pushed east.**

## Were the trades not too strong?

On Earth, in places. The [trade wind round](3a-trades.md) compared the model with real wind using Earth's temperatures and coastlines. It found excess westward wind in the southwest Pacific and too much flow toward the equator. Generated worlds have the opposite problem, and no Earth score could show it. Average wind over ocean at 5–20°, both hemispheres and all seasons, in m/s, west negative:

| | Lower | Upper |
|---|---:|---:|
| Real Earth (ERA5) | −4.0 | +5.1 |
| Our model, Earth input | −4.3 | +3.6 |
| Our model, 11-dev | −0.7 | +10.5 |
| Our model, Earth30 | −2.1 | +11.8 |
| Our model, Earth40 | −1.7 | +11.3 |

The retained UV correction weakens trades that are already weak on these worlds. Its effect on the first direction of storms is small, 55% east with it and 54% without.

## The cause

Yearly sea-level temperature averaged around each latitude, °C:

| | 0–5° | 5–10° | 10–15° | 15–20° | 20–30° | 30–40° |
|---|---:|---:|---:|---:|---:|---:|
| Earth, observed | 26.3 | 26.5 | 26.2 | 25.4 | 23.0 | 17.7 |
| Earth, usual test input | 25.3 | 25.1 | 24.7 | 24.1 | 22.1 | 17.9 |
| Generated worlds | 29.6 | 28.9–29.0 | 26.8 | 23.7–23.8 | 19.5 | 13.6 |

From the equator to 15–20° Earth cools by about 1°C and the generated worlds by 6°C. Swapping one input at a time shows what each does:

| Change | 11-dev, lower / upper | Earth30 | Earth40 | Storms first steered east |
|---|---:|---:|---:|---:|
| As built | −0.7 / +10.5 | −2.1 / +11.8 | −1.7 / +11.3 | 55% |
| Earth's average temperature by latitude | −1.9 / +2.5 | −3.2 / +3.3 | −2.8 / +2.9 | 14% |
| Straight wind belts | −1.3 / +10.5 | −2.6 / +11.7 | −2.3 / +11.3 | 49% |
| Both | −2.5 / +2.4 | −3.8 / +3.1 | −3.4 / +2.8 | 20% |

The last column is the first direction at the 425 births, with UV, wobble and drift. Real storms at 5–20° move east in 16–23% of six-hour steps. The reverse swap agrees: Earth given the generated temperatures averages −3.1 / +12.

- **Temperature** explains nearly all of the upper wind difference and about half of the lower one.
- **Bent wind belts** add about 0.5 m/s to the lower wind difference. They are a feature of these worlds.
- **Land** probably explains most of the rest. 11-dev has the most land in the tropics and stays weakest after both swaps. This was not tested separately.

The [assumptions review](assumptions-review.md) had already found that Planetsmith's pattern makes upper winds 1.36 times too strong. That average over the world hid a much larger effect in the tropics, where the upper wind here is two to three times the Earth-input value.

## Suggested correction

**Approved as [one trial](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-tropics), 28 December 2026.**

Keep the planet's temperatures as they are. Real tropical air mixes well above the ground, so its temperature stays nearly even there whatever the surface does. The model assumes the air aloft copies the surface slope. The lower wind has no allowance for this and the upper wind only a partial one, the `FZ` flattening inside 30°.

One registered trial could reduce the effect of the average temperature slope in the tropics, inside the typhoon band only. The strength should be fixed beforehand, not taken from these results. It must leave the Earth scores nearly unchanged, since Earth's slope is already small, and keep the crossing, separation and turning checks. It should also report storms that never move west. Then ask whether UV is still needed.

The swaps above are a test of cause. They are not a proposed fix, and full tracks, crossings and variety are unknown until a trial runs.

The same wind also feeds the everyday weather. Whether that needs attention is a separate question, and the frozen winds stay closed unless the owner reopens them.
