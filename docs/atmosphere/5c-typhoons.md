# 5C · Typhoons and storm damage

Approved by the owner on 30 December 2026. Keep the 1.2 track physics and the existing 1.1 path when the new weather is off. Damage settings never weaken the simulated storm.

## Entry review

Reviewed `5d5703c^..98ac1f8`. The 5B fixes, saved 1/1 report and owner approval of both clips close 5B. No open PRs or unresolved earlier gates. The Learning Helper overlap was accepted. Prior calibration misses, memory and isolated tick watches stand. Long-play 4E and real mouse checks remain deferred. World clouds and forecast presentation stay in 5D, translations in 6B and planet tuning in 6C.

## 5C-1 · Deferred by owner

Return to dedicated front integration and testing with extratropical cyclones. Preserve existing fronts and squalls.

## 5C-2a · Codex · Complete

Use the existing track, intensification, decay and local wind direction. Carry the storm identity through the approach, first eyewall, calm eye, returning winds and departure. Apply the [3D-2 eye rule](3d2-impacts.md) to the current narrower wind profile. A glancing hit must not give a false all-clear. Keep the typhoon warning during calm. Respect weather overrides. Scope covers the climate passage and weather source, live sky and storm consumers and one focused climate check. Exit after Release builds and a direct passage check including a miss. In-game evidence belongs to 5C-5.

### Evidence · 30 December 2026

[TyphoonPassage](../../src/Climate/TyphoonPassage.cs) uses the existing track and current wind radius. The storm must reach 33 m/s, with transition below 0.55 and land fraction below 0.5. Inside 55% of the radius of maximum wind, precipitation stops and the sky and wind ease towards calm by 35%. The latter is a new presentation choice. The HUD retains the typhoon warning. The hourly rain budget is unchanged, so rain suppressed in the eye is not redistributed.

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release` built runtime and steps with zero warnings and errors.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release --no-restore -p:UseSharedCompilation=false -- typhoon-passage` passed. [Synthetic track](../../tests/Climate.Tests/TyphoonPassageChecks.cs) crosses between hours, with two near-50 m/s eyewalls, calm centre, reversed wind, persistent warning and four negative cases.
- No game launch, visual review, performance run or full suite. Check the actual fade in 5C-5. For 5C-4, the passage's hourly peak can miss a compact eyewall. Include the between-hour maximum when determining tornado odds. Translate the three eye lines in 6B.

### 5C-2a review follow-up · 30 December 2026

Owner approved correcting the compass. [LiveSkyHud](../../src/UI/LiveSkyHud.cs) now takes local speed and incoming bearing from `source.At(tick)`, matching the wind used by falling precipitation. Keep the resolved hourly sky, precipitation and eye alert. Wind damage should use that same live input. The existing track already reverses circulation between hemispheres.

- `/opt/homebrew/opt/dotnet@10/bin/dotnet build src/LocalWeather.csproj -c Release --no-restore -p:UseSharedCompilation=false` passed with zero warnings and errors.
- `/opt/homebrew/opt/dotnet@10/bin/dotnet run --project tests/Climate.Tests -c Release --no-restore -p:UseSharedCompilation=false -- sky-readout` passed. This covers the compass rules. Observe the live arrow during reversal in 5C-5.

## 5C-2b · Claude Code · Wind damage

Use local wind speed and direction to damage exposed walls, doors, outdoor equipment, crops and trees. Re-evaluate cover as wind turns or walls fail. Rock and solid walls shelter downwind cells, mature trees give partial shelter. Ignore young trees and fences as windbreaks. Protect enclosed interiors. No direct pawn damage. Skip wild grass, flowers and bushes.

| Setting | Effect |
|---|---|
| Realistic | Full exposure damage, including independent loss of constructed roofs. Never strip overhead mountain. |
| Balanced (default) | Reduced damage and stronger structural resistance. Severe winds can breach walls. Roofs fall through normal loss of support. |
| No damage | No direct wind damage. Tornadoes and storm flooding remain independent options. |

Spread work over ticks only during damaging winds. Start with 25 scattered cells per tick on a 250 × 250 map, one pass per game hour. Bound destruction work and use existing hit points without new per-plant save data. Exit when reversed winds change exposed faces and the settings govern damage independently.

### Fixed damage pattern · owner decision

Select susceptible cells once per typhoon and colony. Derive the same selection on demand from the storm ID, world tile and map cell coordinates. Keep it through gusts, the eye, wind reversal, year boundaries and reloads. A new typhoon gets a new pattern. No saved grid is needed.

Recheck shelter as the wind turns or a wall breaks. A breach can expose an interior object, but only a selected cell can take direct wind damage. A newly exposed wall end outside the pattern stays exempt. Repeated hits concentrate on the same susceptible locations.

### Hourly damage

Visit each selected location once per game hour during damaging winds, spreading the work across ticks. Use the current local wind and exposure at each visit to determine a fixed hit point loss. Do not roll again for a hit. A newly built windbreak can protect a target at its next check. Repairing restores hit points and leaves susceptibility unchanged.

Recheck the current windward edge of walls and constructed roofs. After a section breaks, the next connected section becomes an edge and gets edge weighting if selected. This lets a breach progress until it encounters shelter or an unselected cell. Count a multi-cell target at most once per pass. Keep direct roof removal exclusive to Realistic.

**Still proposed.** The 20% Balanced and 40% Realistic values refer to the approximate share of eligible map cells over a whole passage. Selection density, wind thresholds, damage amounts and edge multipliers are open for owner review.

## 5C-3 · Antigravity · Flood trigger

Owner narrowed the carried flood review to a working trigger check. Feed the existing chance and eligibility rules from the heaviest wet band of the 1.2 passage. Allow one opportunity per storm and tile. Verify an eligible Odyssey river flood and no duplicate. No recalibration or new survey.

## 5C-4 · Codex · Tornadoes

Preserve 1.1 supercell behaviour for 1.2 squalls. For typhoons use peak local wind, interpolate between the following knots and clamp above 70 m/s. Each second chance is conditional on the first tornado forming.

| m/s | First | Second given first |
|---:|---:|---:|
| Below 33 | 0% | 0% |
| 33 | 2% | 0% |
| 43 | 5% | 5% |
| 50 | 10% | 10% |
| 59 | 20% | 20% |
| 70 | 30% | 30% |

At most two per tile per typhoon, outside the eye. Resolve once per passage, including across reloads and year boundaries. Exit when both tornado types respect the switch and cap.

## 5C-5 · Antigravity · One combined windowed check

Show a direct passage and wind reversal, the same susceptible cells before and after a breach, exposed and sheltered structures and vegetation, roof rules, disabled damage, flooding and both tornado paths at least once. Use controlled triggers for rare outcomes. Measure tick cost during the same run. No separate performance study, statistical survey or full suite. Record evidence and review with the owner before 5D.
