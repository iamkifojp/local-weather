# 3A-2 · Independent components in the typhoon band

Registered on 8d56d7e, 27 December 2026. The owner authorized one experiment with the 11-dev variety miss still open. Prior fixed and latitude results, including the NW Pacific westward deficit, informed the choice. This is exploratory. No refitting.

## Protocol

Inherit [latitude trial](3a-latitude.md#protocol), [hashes and seed](3a-steering-revision.md#inputs-and-command), [observational conventions](3a-steering.md) and all §5 safeguards. Run from the root

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.band_3a2
```

- One shared world/time/position sampler for every storm, including formation and every six-hour step through day 14. The synthetic 600 hPa band uses 25% upper wind for east–west motion. For north–south use 37.5% + 12.5% cos(π clamp((|geographic latitude|−10)/10, 0, 1)). The remainder comes from 850 hPa. Apply drift and relaxation once downstream. Keep all other inputs fixed, including the two speeds, 425 births, 16 prior tails and independent lifetime marker. No geographic exclusions, equator cutoff or intensity coupling.
- Verify the component identities and symmetry to 1e−12, seam and year to 1e−8, cold reverse replay, six versus twelve hours, persistent IDs and unrestricted crossings. Require zero crossings, invalid paths, seam jumps, all-land gains and oscillations. Require ≥15% west-to-east and ≥15% never turning among five-day survivors per world at both speeds, 10th–90th belt latitude spread ≥6°, groups under 20 inconclusive. Count eastward starts, stalls, loops, fast paths and survivors. No tuning on a miss.
- Score the same six IBTrACS samples and parity splits with identical group eligibility and drift. Compare to fixed 1/4, 3/8, nominal 5/12, the previous latitude blend and direct ERA5 600 hPa. Repeat the component rule on ERA5 lower and upper winds. Report basin, season, vector and heading errors and average east/north components for NW Pacific typhoons ≥64 kt. Flag regressions against 1/4 and latitude separately on original/bend mean and NW Pacific. These are observed mean motions, not track forecasts.
- Save hashes, timing, coverage, grouped and basin scores, track audit, summary and timestamped paths with band velocities and weight in .local/atmosphere/3a/band. Keep controls unchanged. Stop for owner decision on a required miss or before another trial. No game changes.
