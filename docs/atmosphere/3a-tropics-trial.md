# 3A-2 · Tropical temperature trial

## Registration · 28 December 2026

One offline round on 661e7f8, as [approved](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-tropics). Run by Claude Code in Codex's place at the owner's request. Committed before any trial wind, heading or track was computed. The [wind check](3a-tropics.md) had already shown the size of the problem, and both Earth year splits were seen in earlier rounds.

**The slope separates cleanly.** Temperature enters each level's pressure as one added term, `alpha × smooth(T)`. Smoothing keeps the average around a latitude, and the wind solution is linear. So the wind from the average slope is

`term = SCALE × solve(0, d/dlat [alpha × smooth(row average of T)])`

with that level's own drag. Lower: `alpha` 0.25, 10° smoothing, `T` = the date's temperature after the frozen ocean step. Upper: `alpha` 1.15, 12°, `T` = annual + 0.4 × (date − annual). Checked on Earth and all three worlds, four dates each:

| Check | Largest difference |
|---|---:|
| Rebuilt winds against the saved lower and upper winds, three worlds | 0 |
| Row average of pressure with `alpha` minus pressure without it, against the term | 3.6e−14 hPa |
| Lower wind against a fresh solution of its own pressure | 0 |

The second check runs the model with the term switched off, so a wrong term would fail it. Belts, east–west contrasts, monsoon troughs, the overturning wind and drag are outside the term.

**Versions.** With `s = min(1, |sin lat| / sin 30°)` on grid rows. The runner asserts zero change on every row from 30° poleward. Values between the rows at 28.75° and 31.25° are interpolated as usual.

| Version | Lower | Upper |
|---|---|---|
| T0 (current band) | saved | saved, `FZ` already keeps `s` |
| T1 | saved − (1 − s) × term | saved |
| T2 | saved − (1 − s²) × term | saved − (s − s²) × term |

`FZ` scales the whole upper slope, so only its average-temperature part is reduced further. Each runs without UV and with UV applied to the sampled lower wind afterwards. The current version is T0 + UV.

**Fixed.** The 15 hashed inputs from revision_3a2.inputs, 425 births, 16 prior tails, physical speed, six-hour steps, 12-hour inertia, 2 m/s drift, 1× wobble, band weights and seasonal water. Seeds −1401110502 and 1–20. Births repeat in years 0–2 as in [Path A](3a-trades.md#path-a-registration--28-december-2026).

**Pass marks.**

1. **Direction.** World seed, 425 births on their actual dates, each world separately. Of storms still active at hour 48, at least 50% have a net longitude change below zero.
2. **Earth.** Path A's grouping and weights, zero mean wobble. Original sample, all seasons, even and odd years each: Australia 110–<155°E, SW Indian and NW Pacific ≥64 kt rise by no more than 0.10 m/s over T0 + UV. Trial fields are rebuilt on the Earth grid and sampled at the same points. The full share must first return the saved columns within 1e−9.
3. **Movement.** On all 21 seeds: no crossing through hour 336, including after expiry. Median day-five separation of at least 4° over births alive in all three years under all six versions. In each world, at least 20 five-day storms, 15–85% turning and at least 6° spread. Active speed below 30 m/s. The seed 17 exception applies to T0 + UV in 11-dev only.

**Choice.** First to pass all three, in this order: T1, T1 + UV, T2, T2 + UV. If none passes, report and stop.

**Integrity.** T0 with and without UV must match Path A's saved W1 and UV rows exactly on every seed. This may be run first to test the runner. World-seed tracks must repeat exactly in reverse order with fresh winds, and the seam must agree within 1e−8. The six versions are then scored once.

**Maps.** One page per world, 1.1, T0 + UV and the chosen version side by side. Top row: 20 births from one birthplace. Bottom row: year 0. Birthplace rule, from 1.1 alone: among sources with at least 20 accepted births in years 20–59, take each source's first 20 and choose the one with the most lasting five days in 1.1. Ties go to more births, then the lower tile. If no version passes, the third column shows the one meeting the most requirements, in the order above, marked as not recommended.

The saved schedule holds too few births per source for this. The runner builds a copy of the [exporter](../../tools/atmosphere/reference_3a/Program.cs) under `.local` with only that selection line changed. The tracked exporter is untouched.

**Also reported.** Five-day storms by direction, net movement at 48 and 120 hours beside 1.1 and real storms, ocean wind at 5–20°, stalls, fast storms and every basin and season.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.tropics_3a2
```

Rows go to `.local/atmosphere/3a/tropics/`, tables and maps to `3a2/tropics/`. No refit, second round, calendar replay, game run or 3B work.
