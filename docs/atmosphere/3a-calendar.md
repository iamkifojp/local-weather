# 3A-2 · Natural storms and ocean exposure

## Registration · 28 December 2026

Base 447559a. Use the [Path A](3a-trades.md) 15 SHA-256 inputs verified by revision_3a2.inputs, three full exports, seed −1401110502, UV only, 1× wobble, physical speed, original [integration](3a-tracks.md) and fixed steering. Earth wind comparisons stand unchanged. No intensity feedback until 3B. No changes to the game.

- Compare the existing seasonal control and 2C on identical six-hour positions, first with the 1.1 calendar. Use trace_2b.prepare water states (one anomaly, wet-neighbour trim), containing geographic grid cell, raised cosine over days 5/20/35/50 at absolute time. Keep fine land fractions. Require wet support on both grids for heat. Report equatorial west/east pools, isolated trims, short land crossings (island proxy, ≤12 h), land loss, water re-entry and mixed coasts at 36–44° absolute latitude. Check wrap and knots within 1e−8 °C.
- Then start from raw 1.1 rolls. Use the 1.1 distance rules in belt coordinates, spherical interpolation of geographic position followed by belt conversion and linear strength. Space at birth below 13.5° against kept storms and all prior-year rolls. Resolve encounters below 9° at whole hours in time and start/ID order, weaker ends, larger ID loses ties. Settle each year with adjacent spaced years as in 1.1. Include rolls −2 through 3 for buffers. Report formation years 0–2, follow tails to expiry and retain prior survivors. Compare IDs with actual 1.1 spacing and meeting outcomes.
- Apply [exit marks](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2) to both water versions on fixed and settled births. Report unclipped crossings through 336 h separately, no cap contact, pooled turns 15–85%, spread ≥6°, flag groups below 20. Use existing latitude bins and 1.1 speed maxima. Inspect all 24 h displacements below 2.5° and returns within 10% via speed, opposing vectors and path length. Cold reverse replay, seam tolerance 1e−8, exact deterministic decisions. Stop for owner on misses, no refit.
- Maps only, outside development and 3C years. From 1.1 years 20–59 choose most frequent source per world (lowest tile breaks ties), first 20 natural accepted births chronologically, same IDs for fixed UV with 2C. Pair with complete year 0 birth tracks after interactions. No selection on survival or shape.

Run from root

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tools/atmosphere/reference_3a -c Release
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.calendar_3a2
```

Save raw rolls, steps (world, variant, ID, tick, centre, winds, velocity, drift, strength, land, water, end), decisions, hashes, timing and SVGs in .local/atmosphere/3a/calendar/. Publish maps, source IDs, exposure, movement and turn tables in 3a2/calendar/.
