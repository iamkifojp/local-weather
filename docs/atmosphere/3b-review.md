# 3B corrections · 28 December 2026

The owner authorized five corrections and a replay of the affected checks. The original [structure](3b-structure.md) and [trail](3b-trail.md) tables remain available under their original paths. Use the results below for the handoff. Both runners use the ten pinned 3B-1 inputs, seeds, masks, physical constants and thresholds from those registrations. No parameters were fitted.

## What changed

1. The eleven structure comparisons share each birth's original 3A-2 UV path. The frozen integrator uses fixed drift and latitude-dependent weights. Its 2C strength replay sets the active endpoint. The independent 3B-1 intensity and radius feed back into motion only in the subsequent coupled replay.
2. Measure great-circle distance between consecutive positions. Flag distances over 30 m/s × 0.0324 degrees per hour per m/s × elapsed hours + 1e−8 degrees. This includes fractional meeting steps and the unrestricted rows in the fixed-seed audit.
3. For every matched control, recompute peak wind and central pressure deficit with the separate 3B-1 fixed-path evaluator. Require both absolute differences below 1e−12.
4. The continuous trail run includes all settled year −1 paths. The independent year 0 replay starts with an empty ledger and reconstructs only year −1 storms ending after hour −576. Require identical birth IDs, survival decisions and peak values. Count the omitted paths to check that the histories differ.
5. Initialize coupled replay with 3B-1 spacing and meeting decisions. In birth order, deposit only six-hour samples of admitted storms up to contact. Recompute spacing and meetings from the resulting paths, rebuilding the ledger from scratch until both decision dictionaries match exactly. Stop with an error after 16 passes. Check every final deposit against the resulting calendar. Prior year −2 rolls inform spacing only, consistent with the frozen calendar.

## Reproduction

```sh
export PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages
python3 -B -m tools.atmosphere.run_3b
python3 -B -m tools.atmosphere.run_3b2
```

Local manifests use the directories `.local/atmosphere/3b-review/` and `.local/atmosphere/3b2-review/`. Published CSV and SVG files use the same directory names under `docs/atmosphere/`.

## Structure and steering

Across [483 matched births](3b-review/ablations.csv), peak wind and peak outer radius have correlation 0.424 with independent growth and 0.999 with intensity-only scaling. The original coupled-path estimate was 0.391. [All four classes](3b-review/classes.csv) occur on the frozen paths, with 182 compact moderate, 13 compact intense, 212 broad moderate and 76 broad intense storms.

[Settled checks](3b-review/coupled_marks.csv) passed with zero jumps, crossings or other safeguards triggered, 11.64 m/s peak speed and 3/3 pooled variety. [All 21 fixed seeds](3b-review/coupled_seeds.csv) recorded zero jumps. Every pre-existing column matched the original run exactly. The 17/21 overall score retains the owner-accepted oscillation flags on seeds 3, 6 and 12 and spread miss on 15. Minimum median separation was 4.096°. Cold reverse replay and seam checks passed.

## Trail

[Parity](3b2-review/parity.csv) was exact for the 349 control storms and for 117 year 0 births after dropping 58 prior storms from the bounded replay. The [matched results](3b2-review/summary.csv) are unchanged, including three prevented births and mean loss of 0.82 m/s for 106 wake crossers. The [cost comparison](3b2-review/cost.csv) measured 330 versus 1,469 µs/query. Both scan the ledger, so this timing does not establish constant query cost as history grows.

[Coupled replay](3b2-review/coupled.csv) converged in two passes per world. Among 483 warm rolls, wake suppression before spacing fell from 24 to 17. Spacing blocked 119 more, leaving 347 births plus 13 prior survivors in the audit, up from 354 total tracks to 360. Two scored storms ended at meetings. Zero jumps, crossings or safeguard flags, peak 11.64 m/s, pooled variety 3/3 and spread 7.86–11.41°. Retain both trails with the no-trail control.

Both runs matched all ten input hashes. SVG checks were XML-only. No physics retuning, unrelated tests, game launch or release work.
