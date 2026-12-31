# 5E · Gameplay and visual coherence

**Approved 30 December 2026.** The owner assigned all of 5E to Codex. Combine the checks below into one windowed scenario and review its evidence before Gate E.

Can a player use the Weather tab, clouds and warning to anticipate what happens at the colony? Follow one storm through a reload, then check the remaining tornado and tick-cost questions. Reuse [5D's evidence](5d-presentation.md#5d-5-results-30-december-2026) for the ship, first signs and 1.1 fallback.

## Entry gate

Clear through `923a47d`. Both 5D findings fixed. Release build clean and the windowed colony visibility check passed. No open PRs. Earlier approved exceptions and policy skips stand. The owner authorized 5D while the 5C-5 screenshot review was still marked pending.

## Combined check

Use a disposable windowed profile with the local build. Reuse the 5D coast and 5C storm setup where possible. Keep logs, saves and raw pictures under ignored local storage. Record build, mod list, seed, tile, settings, tick and report ID with each result.

### 5E-1 · Codex · Same colony, same time

- **Typhoon continuity.** Record the storm ID, warning time, arrival, local wind, rain, HUD and map position. Advance into the storm and reload a mid-passage save. After initialization, compare at the saved tick and follow through departure. Pass if the same storm resumes, the warning does not repeat and the map, outlook and colony agree on passage and clearing. Use 5D's approximate rain outline as a guide.
- **Tick cost.** Load the same pre-storm save independently with new weather on and off. Verify the active model and equal starting tick, map and pawn counts. With the world map closed, warm up 600 ticks and time the next 2,500 whole ticks in each branch. Exclude initialization and screenshots. Report median, p95, maximum and paired difference in milliseconds. Explain any unequal conditions. The 5D medians of 0.19 and 0.05 ms were taken at different times and set no pass threshold.

Hand off the save, timeline and timing table. An unmatched comparison stays open. Flag a persistent cost increase for owner judgment before tuning.

### 5E-2 · Codex · What the player sees

- **Weather tab.** Pin a contrasting site, switch selection and inspect chart and card hover text. Both columns must keep their own values and fit without overlap or clipping.
- **Cloud motion and reach.** Follow the same colony through an hourly change at close and distant zoom. Save frames before, during and after the fade. Check for a brightness pulse, abrupt jumps or obscured terrain. Compare drift and storm position with the local sky and weather. Check two separate home circles and a crewed gravship in space, then return to local sight. Verify each home keeps its own coverage and global coverage ends when space observation ends.
- **Supercell.** Use a qualifying rainy thunderstorm outside a typhoon. Record trigger, visible funnel after spin-up, continued activity when wind drops below 5 m/s during the thunderstorm and fade when the storm ends. Label any forced setup. This checks lifetime and appearance only.

Hand off timestamped pictures and observations. Mark any unavailable setup explicitly and ask the owner before reducing scope.

### 5E-3 · Codex · Gate E review

Review the preceding diff, pictures and timeline together. For each check, report pass, issue or unseen with an evidence link. Send the owner the comparison, raw pictures and any unresolved decisions. Gate E requires owner acceptance of the evidence and explicit disposition of open findings before 6A.

## Limits

Default turns can rotate on quota limits. Check the phase gate at each handoff. Build the Release steps and run only the approved focused scenarios. No full suite. Record unrelated failures and follow the repository retry limits.

Leave flood history after reload to 6A, Japanese and Chinese to 6B, wind, tornado rates, planet calibration and site filters to 6C. HUD mouse checks and the deferred 4E comfort review stay with the owner after development.

## Results · 30 December 2026

[Combined scenario](../../Mod/Pickle/Features/coherence-5e.feature) and [steps](../../tests/Pickle.Steps/Coherence5ESteps.cs). Windowed `pickle-lp4pi3jc` passed 1/1 in 67.6 s, exit 0, no skips, flakes or game errors. Only test code changed. No full suite.

### Same colony and time

At tick 2,763,103 the coast had one map and 18 spawned pawns. Both loads started there. Each ran 600 warmup ticks and then 2,500 timed ticks, ending at 2,766,203. The world map stayed closed. Each measurement covers one call to `DoSingleTick`.

| Milliseconds per tick | Median | p95 | Maximum |
|---|---:|---:|---:|
| 1.1, box off | 0.2106 | 0.3088 | 6.1692 |
| New weather, box on | 0.1792 | 0.2503 | 0.9786 |
| On minus off | −0.0314 | −0.0585 | −5.1906 |

The apparent 5D slowdown did not recur. Both attempts that reached timing ran 1.1 first. The earlier pair gave 0.2023 and 0.0506 ms medians. Run order and variability limit any claim of a speedup. Keep current settings.

### Storm timeline

- The ship found storm `11869821242093776659` 56 hours ahead of tile 189560 (29.21°S, 79.77°E). The warning appeared at tick 2,872,500 for arrival at 2,902,500. The outlook named the approaching core.
- At tick 2,990,400, before and after loading `LW-5E-storm`, the same track had centre (0.8521404, −0.4854481, −0.1954401), 17.597 m/s from 24.4°, 0.898 mm/h and rain. Both HUD readings showed nimbostratus. Both outlooks described the passing core. The map marker was offshore with the colony inside the rain circle.
- The last local hour began at 3,037,500. At 3,042,620 the outlook mentioned only tomorrow's rain. No repeat warning at the hourly samples. The scenario jumps between samples.

### Picture review

- Pinning arid shrubland kept its 16% rain, quarterly values and typhoon card as the left column changed from extreme desert (5%) to boreal forest (10%). Both charts and both rows of cards fit. The chart and card tooltip text registered for the correct sites. Read the registered text directly, without moving the owner's pointer or judging popup placement.
- Three frames at each of two zooms show readable terrain with no obvious flash or hard cloud jump. The marker moved offshore under thick cloud. Regional wind was from 22° then 19°. These stills show broad agreement with the sky, but cannot measure cloud velocity. Day/night shading was off for the fade frames.
- Both 230 km views were present together at tiles 189560 and 107. One colonist on a spawned Odyssey gravship deck at orbital tile 0 opened planet-wide coverage. Removing the crew restored both local circles while paused. The ship was placed directly in orbit. No launch or flight was exercised.
- One staged supercell formed at tile 107, tick 3,060,000. It remained visible when regional wind dropped from 8 to 2 m/s and the squall became ordinary thunder. Clearing started the 120-tick fade and the tornado despawned. The test supplied rainy hours, warmth, colony age and a favourable roll, then jumped between hours. It measures persistence across weather changes, not natural incidence or travel distance.
- The combined run's final tornado picture still showed the previous frame. After allowing rendered frames between manual ticks and screenshots, a focused windowed capture on the 5C river plains (tile 391, `pickle-4wwoskwn`, 1/1, exit 0) showed the funnel active, weaker wind, partial fade and empty ground. Use that sequence for the fade.

### Reproduction and limits

RimWorld 1.7.5041 rev1065, local developer build (manifest 1.1.0). Windowed profile `.local/atmosphere/4a/profile` loads Harmony, Core, Royalty, Ideology, Biotech, Anomaly, Odyssey, Earth-like planet, Planetsmith, its settlements addon, RimLogging, Pickle and Local Weather in that order. Full planet `local-weather-11-dev`, 30% land, normal rainfall, temperature, population and landmarks, Crashlanded, Cassandra Easy, summer start, 150-square coast. See the profile's Config and save headers for exact mod metadata.

```sh
/opt/homebrew/opt/dotnet@10/bin/dotnet build tests/Pickle.Steps/LocalWeather.Steps.csproj -c Release --no-restore -p:UseSharedCompilation=false
sh .local/atmosphere/5d/clouds/run.sh coherence-5e.feature '5E'
```

Both projects built cleanly. Two earlier attempts stopped in the fixture. `pickle-bfs0o188` advanced eight ticks before pausing, fixed by pausing at the end of load. `pickle-m0l0n2hq` could not verify a grav engine, fixed by placing the sketch parts on substructure and checking the spawned engine directly. Startup asset warnings already present in 5D remain unchanged.

Local evidence under `.local/atmosphere/5e/` includes `20261230-111019/` (combined pictures, tooltip text and tick samples) and `20261230-111228/` (corrected fade and local feature). Reports and logs are under `.local/test-runs/<run ID>/`. Saves `LW-5E-start` and `LW-5E-storm` are in the isolated profile.

**Clearing picture corrected · 30 December 2026.** The first `clearing.png` caught the Sky HUD at the start of its fade and still showed the typhoon icon. With a wait added to the test, windowed `pickle-25um9edg` passed 1/1 and the HUD shows ordinary weather after the storm. That run's medians were 0.1874 ms with the box off and 0.0485 ms with it on, so the new weather's figure varies between runs.

**Gate E passed · 30 December 2026.** The owner accepted the 5E results and measurement limits at `ea553dd`. Phase 5 is closed with no outstanding mod defect found.
