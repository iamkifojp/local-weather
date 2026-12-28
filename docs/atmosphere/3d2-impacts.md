# 3D-2: do impacts and cost hold up?

Registered 28 December 2026, before scoring. Claude Code, substituting for Codex. Offline only: no frozen model, `src/` or `Mod/` file changes.

This registers **part 1 (passage)** and **part 3 (cost)**, which use Earth only. **Part 2 (rain and floods) is not registered.** The plan names 81 site-years on generated worlds, while the owner later moved storm runs there to 6C. The owner still has to choose its sites.

## Inputs

The accepted 3D-1 tracks and `extrapolate_systems` issues for years 0–19, seed −1401110502, and the 12 colonies of 3D-1. Hashes are in [inputs.sha256](3d2/inputs.sha256).

## Part 1: passage

- **Between fixes** the centre follows the frozen six-hour step. Size, wind, front phase, land share and moisture change evenly between fixes. No frozen rule covers this, so it is an assumption registered here.
- **Zones** come from the 3B footprint: rain, winds, core (50 kt winds) and eye. A boundary is the first tick inside or outside.
- **Passage** runs from first rain to last rain plus 1.1's 3 h recovery. 1.1 always takes 18 h and always warns 12 h ahead.
- **Stages.** Rain is outer before the first core, or before the closest approach when there is no core. After the last core it is rear.
- **Warning lead** is measured from the first issue whose track reaches the colony to the first wind. It is reported, not marked.

Required marks:

1. 6,000 random ticks agree exactly with the frozen scalar functions, computed separately from the array code.
2. Boundaries of 400 random events are right to within one tick.
3. No warning before formation.
4. No eye below typhoon strength.
5. One event per storm and colony.
6. Reverse order with a cold rebuild gives identical events.
7. At least one event crosses a year boundary.

Reported without a pass level: share of direct hits lasting 12–28 h, eyes of at least 4,000 ticks, formation and death on site, overlaps, and five made-up storms (compact intense, broad moderate, typical, stalled, fast). Geometry will not be stretched to improve any of these.

## Part 3: cost

- **Port.** Movement, size, wind, trails, births, spacing, meetings and the chosen forecast are in C#.
- **Read from files, so not in the timings:** wind, sea and pressure fields, the passing lows, all birth draws, and each storm's random traits and wobble. These use numpy and BLAKE2b random numbers that the port does not reproduce. Making them in C# belongs to 4A, and **that cost is unknown**.
- **1.1** runs its own unchanged source on the same Earth tiles, seed and 20 years. It makes its random draws while timed, which the new model does not.

The port must match first, over 20 years:

| Measure | Required |
|---|---|
| Storms and meetings | same set, no mismatch |
| Track length | same for at least 99.5% |
| Track position | 99.9% within 1e-6°, worst within 0.05° |
| Forecast issues | same count, same length for at least 99.5% |
| Forecast position | 99.9% within 1e-6°, worst within 0.05° |

Timing then runs alone on the machine, in Release: five cold starts, and 30 warm repeats after five discarded. It reports the median, p95, allocations and retained memory for fields, the 20-year outlook, movement, structure, place lookup and the twelve-hour refresh at usual and highest storm counts. It also checks the cache limit, that a new world empties it, and that a year rebuilt from a checkpoint matches. The 50 ms track-only target is provisional, so a miss is explained with a bounded remedy and does not stop the stage.

## Seen before registering

- Year 0 was used to develop the port. It exposed two port bugs: storms that met during warm-up were not treated as dead, and forecasts read the lows of the wrong hour. Both are fixed, and year 0 then agreed to about 1e-12. The position limit was tightened from 0.001° to 1e-6° because of that.
- A debugging run printed one cold 20-year time of about 0.9 s. The 50 ms target is therefore expected to be missed.
- Passage code has run on made-up tracks only.

## Commands

```bash
python3 -B -m tools.atmosphere.passage_3d2 test
python3 -B -m tools.atmosphere.passage_3d2 run
python3 -B -m tools.atmosphere.cost_3d2 export
python3 -B -m tools.atmosphere.cost_3d2 match
python3 -B -m tools.atmosphere.cost_3d2 time
```
