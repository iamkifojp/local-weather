# 3A-2 · Latitude-dependent steering

Registered 27 December 2026 on 2cc727f. Owner approved one comparison after [the steering revision](3a-steering-revision.md). Two persistent crossings, the three fixed controls, their split errors and the 79 shared outer fixes were already known. This is exploratory. The crossing stop remains open.

## Protocol

Use the [revision hashes, seed, calendar and masks](3a-steering-revision.md#inputs-and-command), [original controls](3a-tracks.md) and [observational conventions](3a-steering.md). From root run

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.latitude_3a2
```

- At each centre use physical latitude. Set x = clamp((abs(lat) − 10)/10, 0, 1), w = 0.375 + 0.125 cos(πx). Blend the local 850 and 250 hPa vectors with upper fraction w before adding the same 2 m/s drift. No other corrections, changes to intensity, exclusions or equator cutoff. Verify symmetry, endpoints and midpoint to 1e−12.
- Use both previous speeds and all 425 births plus 16 prior tails. Continue six-hour centres through 336 h independently of the same lifetime marker. Compare candidate against saved paired controls 1/4, 3/8 and 5/12. Repeat cold reverse order, seam and year checks (1e−8), compare 12 h separation on matched fixes. Require all original safety checks, zero crossings including unrestricted paths, and original pooled variety per world (≥15% both turn and never turn, ≥6° belt spread, under 20 inconclusive). Report both persistent IDs, fast tracks, loops, stalls and survival.
- Compare to 1990–2019 IBTrACS offshore six-hour motions with the original group rules (≥10 pairs from ≥3 storms, count weighted within each basin then equal basins, even and odd separately). Report original boxes, 5–<10°, 10–<20°, 20–35° bend, deduplicated 25–35° and separately NW Pacific typhoons starting at ≥64 kt USA_WIND in the original boxes. Report sample sizes, vector and speed error, heading, basin and season flags. Keep subsets separate. Compare model weights and repeat with ERA5 blends and direct ERA5 600 hPa, all with identical drift. No real-weather fields enter generated-world integration. Retain the combined original/bend score. Flag deterioration against fixed 1/4 on either split and report basin trade-offs. No score can waive a safety failure.
- Save under .local/atmosphere/3a/latitude. CSVs for groups, basin-season scores, coverage, world/hemisphere variety, ID audits and timestamped paths with sampled winds, weights and lifetime markers. JSON manifest with hashes and timings. Stop for owner decision on a required miss before further tuning. No 3B coupling.
