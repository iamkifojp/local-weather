# 3A-2 · Tropical temperature trial

## Registration · 28 December 2026

One offline round on 2445e62, as [approved](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-tropics). Run by Claude Code in Codex's place at the owner's request. Committed before any trial wind, heading or track was computed. The [wind check](3a-tropics.md) had already shown the size of the problem, and both Earth year splits were seen in earlier rounds.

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

## Result · 28 December 2026

**No version passed all three requirements, so none is recommended.** T1 is too weak to send enough storms west. T2 sends them west but brings back equator crossings and fails the Earth limits. UV is still needed: without it, every version crossed the equator on some seeds.

| Version | West at 48 h: 11-dev / Earth30 / Earth40 | Direction | Earth | Crossings, 21 seeds | Movement |
|---|---:|---|---|---:|---|
| T0 | 32 / 49 / 40% | miss | miss | 12 | miss |
| **T0 + UV, current** | 32 / 47 / 39% | miss | control | 0 | pass |
| T1 | 36 / 53 / 47% | miss | miss | 41 | miss |
| T1 + UV | 35 / 53 / 45% | miss | pass | 0 | pass |
| T2 | 65 / 73 / 71% | pass | miss | 978 | miss |
| T2 + UV | 65 / 73 / 71% | pass | miss | 82 | miss |

1.1 sends every storm west and real storms 81%. [Marks](3a2/tropics/marks.csv), [direction](3a2/tropics/direction.csv), [21 seeds](3a2/tropics/seeds.csv), [crossings](3a2/tropics/crossings.csv). Each version ran 27,111 paths. Separation (at least 4.20°) and speed (at most 19.68 m/s) passed everywhere. Turn spread missed only on 11-dev seed 17, for T0 and the excused T0 + UV.

### Direction

Fixed births on the world seed, storms lasting five days. Each cell reads 11-dev / Earth30 / Earth40:

| Version | West, then east | Always east | Always west | East, then west |
|---|---:|---:|---:|---:|
| T0 + UV | 39 / 71 / 58 | 62 / 56 / 55 | 0 / 1 / 2 | 1 / 0 / 0 |
| T1 + UV | 47 / 81 / 66 | 53 / 46 / 48 | 1 / 1 / 2 | 0 / 0 / 0 |
| T2 + UV | 74 / 103 / 98 | 28 / 22 / 18 | 8 / 6 / 5 | 0 / 0 / 2 |

| Median net movement, east positive | 48 h | 120 h |
|---|---:|---:|
| 1.1 | −3.6° | −11.2° |
| Real storms first recorded at 5–20° | −4.6° | −11.4° |
| T0 + UV, by world | +2.1 / +0.2 / +1.2° | +7.2 / +4.8 / +5.5° |
| T1 + UV | +1.4 / −0.4 / +0.4° | +5.5 / +3.7 / +4.7° |
| T2 + UV | −1.6 / −3.1 / −2.7° | −1.8 / −4.9 / −4.3° |

T1 changes only the lower wind, so the strong upper wind still pushes storms east. Across all 21 seeds T1 + UV gave 30–40% west in 11-dev, so the miss there is not one seed's luck.

### Wind over ocean at 5–20°

East positive, m/s, lower / upper, before UV. Earth rows for T1 and T2 were read from the same fields after scoring.

| | 11-dev | Earth30 | Earth40 | Earth input |
|---|---:|---:|---:|---:|
| T0 | −0.7 / +10.5 | −2.1 / +11.8 | −1.7 / +11.3 | −4.3 / +3.6 |
| T1 | −1.7 / +10.5 | −3.1 / +11.8 | −2.7 / +11.3 | −4.6 / +3.6 |
| T2 | −2.1 / +4.5 | −3.5 / +5.6 | −3.1 / +5.2 | −4.8 / +0.9 |

Real Earth is −4.0 / +5.1. **T2 brings the generated worlds close to real Earth but takes the Earth input well below it.** The share depends on latitude alone, so it treats a gentle slope like a steep one. The plan expected little change on Earth because its slope is small at the surface. That was wrong for the upper wind.

### Earth motion

Even / odd errors in m/s, original sample. [Every basin, season and the bend](3a2/tropics/scores.csv), [combined](3a2/tropics/combined.csv).

| | T0 | T0 + UV | T1 | T1 + UV | T2 | T2 + UV |
|---|---:|---:|---:|---:|---:|---:|
| Australia 110–<155°E, protected | 1.13 / 1.42 | 1.09 / 1.37 | 1.13 / 1.40 | 1.09 / 1.36 | 1.44 / 1.76 | 1.39 / 1.70 |
| SW Indian, protected | 2.14 / 2.43 | 2.09 / 2.30 | 2.17 / 2.42 | 2.08 / 2.29 | 2.77 / 2.98 | 2.54 / 2.80 |
| NW Pacific ≥64 kt, protected | 0.80 / 0.87 | 0.74 / 0.87 | 0.80 / 0.84 | 0.74 / 0.83 | 0.93 / 0.87 | 0.70 / 0.69 |
| SW Pacific 155–180°E | 4.69 / 5.18 | 4.57 / 5.02 | 4.71 / 5.20 | 4.60 / 5.04 | 5.32 / 5.81 | 5.19 / 5.62 |
| NW Pacific | 0.84 / 0.83 | 0.78 / 0.77 | 0.87 / 0.89 | 0.79 / 0.79 | 1.15 / 1.10 | 0.91 / 0.86 |
| NE Pacific | 1.46 / 1.32 | 1.34 / 1.19 | 1.55 / 1.42 | 1.43 / 1.30 | 1.75 / 1.62 | 1.61 / 1.49 |
| N Atlantic | 1.60 / 1.33 | 1.33 / 1.05 | 1.65 / 1.37 | 1.39 / 1.12 | 1.71 / 1.45 | 1.42 / 1.15 |
| N Indian | 1.59 / 2.20 | 1.47 / 2.05 | 1.79 / 2.44 | 1.62 / 2.25 | 2.26 / 2.92 | 2.01 / 2.67 |
| NW Pacific, December–February | 1.02 / 1.32 | 1.64 / 1.64 | 1.41 / 1.73 | 1.60 / 1.79 | 2.90 / 3.26 | 2.22 / 2.54 |
| SW Indian, September–November | 1.36 / 1.74 | 1.76 / 1.97 | 1.81 / 2.29 | 1.96 / 2.36 | 3.00 / 3.65 | 2.52 / 3.32 |
| Original and bend combined | 2.09 / 2.10 | 2.00 / 2.01 | 2.13 / 2.14 | 2.03 / 2.04 | 2.40 / 2.35 | 2.26 / 2.22 |

T1 and T0 without UV miss on odd SW Indian years alone, by +0.116 and +0.122 against a limit of +0.10. Dropping UV costs the SW Pacific 0.12–0.16 m/s at T0 and T1, and 0.14–0.18 at T2. T1 + UV is slightly worse than the current version outside the protected basins.

### Crossings and movement

- **T2 + UV crossed on all 21 seeds**, 2–8 times each, from nine births at 6–13° latitude. One Earth30 birth supplied 48 of the 82. Weaker eastward flow leaves these storms longer in the low latitudes, where the model still pushes them toward the equator. That reading was not tested.
- **T1 without UV** crossed 41 times from five births, 40 of them in Earth30.
- **Slow storms** over the 425 births: 223 current, 238 for T1 + UV, 324 for T2 + UV. **Fast:** 48, 49 and 48. No loops, oscillation or strength gain on land.
- T2 + UV turned up to 84% of long-lived storms on one seed, close to the 85% ceiling.

### Maps

[11-dev](3a2/tropics/11-dev.svg) · [Earth30](3a2/tropics/11-dev-earth30.svg) · [Earth40](3a2/tropics/11-dev-earth40.svg). The third column is T1 + UV, which met the most requirements, and is marked as not recommended. It looks almost the same as the current band. The [open-water birthplaces](3a2/tropics/births.csv) worked: 19 or 20 of 20 storms lasted five days in every panel. At the Earth40 birthplace only 1 of 20 was west of its start after 48 hours, in both versions.

### Evidence and limits

[Runner](../../tools/atmosphere/tropics_3a2.py), registration 3fd91fc. `--check` first matched Path A's saved W1 and UV rows exactly on all 21 seeds. The registered command then ran once in 56 seconds. Input hashes, saved winds, no change from 30° poleward, saved Earth columns and scores, seams and cold reverse replay all passed. The patched exporter reproduced the saved years −2 to 3 exactly. The runner's independent parts were set to run together before scoring, which does not affect results. All three pages were viewed. After scoring, the grid settings used by the runner were confirmed equal to those in the registered separation check, on Earth and all three worlds. The registration above is unchanged since 3fd91fc.

The three worlds share a seed. No calendar, spacing, meetings, ocean, game or regression checks ran.

### For the owner

**Owner decision · 28 December 2026.** No further round. A [world value checker](../../IMPLEMENTATION_PLAN.md#world-value-checker) replaces tuning toward Earth. The suggestion below is kept as a record.

The registered round is spent and the current version stays. The cause found by the [wind check](3a-tropics.md) stands, since T2 did turn storms west. What failed is a fixed share by latitude.

**Suggested after seeing these results, not approved:** one more round in which the correction depends on each world's own slope. It would remove only the part of the average slope steeper than Earth's, at both levels, keep UV, and leave the Earth input nearly unchanged by design. Crossings are the main risk, because T2 + UV shows that storms freed from the eastward push can drift over the equator. The alternative is to accept eastward storms on generated worlds and go on to 3B.

## Antigravity review · 28 December 2026

**Verdict: agree — no blocking defects.** The negative result (`chosen = None`, keep `T0+UV`) stands, and 3A-2 is clear to close into 3B. No frozen Phase 1/2/3A modules, runtime files, or tracked exporter code were modified.

### Checks reproduced

- **Registration and scope:** `git diff 3fd91fc..44e1874` confirms the registered formulas, thresholds, seeds, and selection order above were not altered after `3fd91fc`, and zero edits landed in `src/`, `Mod/`, `tests/`, `tools/atmosphere/reference_3a/`, or frozen Phase 1/2/3A modules.
- **Hashes and thermal-slope separation:** All `15/15` input SHA-256 hashes match `.local/atmosphere/3a/tropics/manifest.json`. Independent `alpha_low = alpha_upp = 0` runs across Earth and all three dev worlds matched the row-mean pressure term within `≤ 8.88e−15 hPa` (lower) and `≤ 4.26e−14 hPa` (upper), with `dt_sl = 0.000e+00`. Direct `FZ` recomputation using `s²` on the zonal-mean upper thermal slope matched `versions()['T2']` within `≤ 2.13e−14 m/s`. Recomputed `versions(grid)` matched all three cached `.npz` files to `0.000e+00`.
- **Replay check (`--check`):** Ran `PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.tropics_3a2 --check` (22 s, without rerunning the trial). All `21` seeds × `2,582` rows (`54,222` rows) matched Path A `W1`/`UV` exactly, seam and cold reverse replay passed, and all three `.npz` SHA-256 hashes remained bit-for-bit identical.
- **Tables and SVGs:** Independently verified Earth `T0` interpolation (`0.000e+00` vs saved `pairs.csv`/`bend.csv`), protected basin deltas (`T0`/`T1` fail odd SW Indian at `+0.122`/`+0.116`; `T1+UV` passes at `≤ −0.001`; `T2`/`T2+UV` fail Australia and SW Indian), SW Pacific UV-drop costs (`+0.116–0.184 m/s`), Earth and dev ocean winds, `425`-birth audit counts (`223/48`, `238/49`, `324/48`; zero loops, oscillations, or all-land gains), `T1+UV` `11-dev` `west48` across all 21 seeds (`30.3%–40.2%`), and `T2+UV` max pooled turn share (`83.6%`). Structurally verified all three SVGs (`6` panels each, `20` top-row polylines, valid headers/viewBoxes, zero broken relative links). *Not raster-viewed: no SVG rasterizer is installed in this sandbox.*

### Crossing cause and World Value Checker implication

The untested explanation under *Crossings and movement* above suggested that weaker eastward flow leaves `T2+UV` storms longer in low latitudes *"where the model still pushes them toward the equator."* Sampling the steering band at birth shows a different primary mechanism:

- In `T0+UV`, all `9` crossing births actually have **poleward** net meridional steering (`pole_v(band + drift)` = `+0.82` to `+2.86 m/s`), because the strong thermal upper-level cross-isobar poleward wind (`+5.0` to `+6.8 m/s` at `6–9°`) offsets the remaining lower-level equatorward inflow through `w_north = 0.45–0.50`.
- Because `term()` subtracts the full damped-wind vector `(u, v)` of the zonal-mean thermal slope, `T2+UV` removes `2.2–3.6 m/s` of poleward upper `v` (plus `0.3–1.5 m/s` lower `v`), directly flipping `pole_v(band + drift)` to **equatorward (`−0.15` to `−0.29 m/s`)** at birth on 7 of the 9 crossing births (`79/82` crossings; all `82/82` crossings are live before expiry).
- **Implication for the [world value checker](../../IMPLEMENTATION_PLAN.md#world-value-checker):** easing tropical `dT/dlat` upstream of the wind solver reduces that same poleward thermal `v` at both levels. Before 3C freezes tracks, the checker's offline ranges must be checked against equator crossings and meridional balance (`v` / `V_ek_rf` / `w_north`), not just westward `u`.

### Minor non-blocking notes

- Commit `3fd91fc` locked the registration text here while [tropics_3a2.py](../../tools/atmosphere/tropics_3a2.py) was committed alongside the results at `be4d5f4` (all formulas and thresholds match `3fd91fc` verbatim).
- [CHANGELOG.md](../../CHANGELOG.md) still ended the trial bullet with `"Awaiting owner decision."`; updated in the same commit as this review.
