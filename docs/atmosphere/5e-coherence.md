# 5E · Gameplay and visual coherence

**Proposed 30 December 2026 · awaiting owner approval.** Codex leads. No 5E runs yet.

Can a player use the Weather tab, clouds and warning to anticipate what happens at the colony? Follow one storm through a reload, then check the remaining tornado and tick-cost questions. Reuse [5D's evidence](5d-presentation.md#5d-5-results-30-december-2026) for the ship, first signs and 1.1 fallback.

## Entry gate

Clear through `92d815c`. Both 5D findings fixed. Release build clean and the windowed colony visibility check passed. No open PRs. Earlier approved exceptions and policy skips stand. The owner authorized 5D while the 5C-5 screenshot review was still marked pending.

## Proposed checks

Use a disposable windowed profile with the local build. Reuse the 5D coast and 5C storm setup where possible. Keep logs, saves and raw pictures under ignored local storage. Record build, mod list, seed, tile, settings, tick and report ID with each result.

### 5E-1 · Codex · Same colony, same time

- **Typhoon continuity.** Record the storm ID, warning time, arrival, local wind, rain, HUD and map position. Advance into the storm and reload a mid-passage save. After initialization, compare at the saved tick and follow through departure. Pass if the same storm resumes, the warning does not repeat and the map, outlook and colony agree on passage and clearing. Use 5D's approximate rain outline as a guide.
- **Tick cost.** Load the same pre-storm save independently with new weather on and off. Verify the active model and equal starting tick, map and pawn counts. With the world map closed, warm up 600 ticks and time the next 2,500 whole ticks in each branch. Exclude initialization and screenshots. Report median, p95, maximum and paired difference in milliseconds. Explain any unequal conditions. The 5D medians of 0.19 and 0.05 ms were taken at different times and set no pass threshold.

Hand off the save, timeline and timing table. An unmatched comparison stays open. Flag a persistent cost increase for owner judgment before tuning.

### 5E-2 · Claude Code · What the player sees

- **Weather tab.** Pin a contrasting site, switch selection and inspect chart and card hover text. Both columns must keep their own values and fit without overlap or clipping.
- **Cloud motion and reach.** Follow the same colony through an hourly change at close and distant zoom. Save frames before, during and after the fade. Check for a brightness pulse, abrupt jumps or obscured terrain. Compare drift and storm position with the local sky and weather. Check two separate home circles and a crewed gravship in space, then return to local sight. Verify each home keeps its own coverage and global coverage ends when space observation ends.
- **Supercell.** Use a qualifying rainy thunderstorm outside a typhoon. Record trigger, visible funnel after spin-up, continued activity when wind drops below 5 m/s during the thunderstorm and fade when the storm ends. Label any forced setup. This checks lifetime and appearance only.

Hand off timestamped pictures and observations. Mark any unavailable setup explicitly and ask the owner before reducing scope.

### 5E-3 · Antigravity · Gate E review

Review the preceding diff, pictures and timeline together. For each check, report pass, issue or unseen with an evidence link. Send the owner the comparison, raw pictures and any unresolved decisions. Gate E requires owner acceptance of the evidence and explicit disposition of open findings before 6A.

## Limits

Default turns can rotate on quota limits. Check the phase gate at each handoff. Build the Release steps and run only the approved focused scenarios. No full suite. Record unrelated failures and follow the repository retry limits.

Leave flood history after reload to 6A, Japanese and Chinese to 6B, wind, tornado rates, planet calibration and site filters to 6C. HUD mouse checks and the deferred 4E comfort review stay with the owner after development.
