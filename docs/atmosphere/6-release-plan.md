# Phase 6 · Compatibility and release

**Proposed 30 December 2026 by Claude Code, awaiting owner approval.** Planning only. No Phase 6 code or game runs. Each stage still needs its own short plan and phase check before work begins.

At the end of this phase, a 1.1 player can update without losing anything, turn on the new weather knowing what it does, and get sensible weather on any Planetsmith planet, in English, Japanese and Simplified Chinese.

## Entry gate

Reviewed 5E, `24f4cf4..f16d9dc`, including the 5D fixes in `92d815c`, against the code, raw timings, logs and pictures. No mod defect found. The Release build is clean, both 5E runs passed 1/1, and neither log shows the new weather stopping or falling back to 1.1. No pull requests or remote check runs exist. `main` is 408 commits ahead of `origin/main` at `f16d9dc`.

**Needs the owner's word**

1. **The Sky HUD clearing after a typhoon has not been seen.** `clearing.png` still shows the typhoon icon and north wind. The test jumped through the last hours without drawing, then took the picture on the first frame of the HUD's 0.8 s fade. It is the same picture timing fault that 5E corrected for the tornado, and the results do not mention it. The fault is in the test. `funnel-ended.png` shows the same box dropping a tornado warning correctly. Recommended: fix the test's timing and rerun the one 5E scenario in a window before 6A. The alternative is to record it as deferred and take the picture during 6A's windowed run.
2. **The 5C-5 pictures are still marked "awaiting owner review".** Gate E closed Phase 5 but does not mention them. Recommended: confirm that Gate E covers them.

**Status only**

- **Tick cost is inconclusive.** The new weather's median was 0.05 ms in one 5E run and 0.18 ms in the next. 1.1 stayed at 0.20–0.21 ms. Something outside the comparison matters more than the model, and 1.1 always ran first. The window was one calm game hour. The owner accepted these limits. 6D takes this up.
- The hourly cloud fade was judged from stills, and motion has not been filmed. The storm pictures say "Cloudy" in the rain because the test jumped into the middle of a weather change. That label only replaces "Clear".
- 5E also reorganised the 5D test steps in `Forecast5D5Steps.cs`. They build, but `forecast-5d5.feature` was not run again.
- The summary at the top of the implementation plan still ends at Gate D.
- Approved deferrals stand: 4E comfort review, HUD mouse checks, cold cyclones, storm birthplaces and Japan's autumn. Memory (up to 112.6 MiB) and the single 674 ms tick stay on watch.

## Order of work

Two changes from the roadmap. Harness turns are the same.

- **Split 6B.** The settings and upgrade screen come early. Translation waits until 6C has settled the English, because the owner translates last.
- **Move the typhoon path, frequency and strength settings after the checker.** They act on 6C's results.

| Stage | Turn | Work | Done when |
|---|---|---|---|
| 6A | Codex | Saves, fallback, flood history, API | A 1.1 colony updates unchanged, and a save keeps its weather after a reload |
| 6B-1 | Claude Code | Settings layout and upgrade notice, in English | A 1.1 player can tell what the new weather is and what turning it on changes |
| 6C | Antigravity | Wind review, recalibration, value checker, site filters | Default Planetsmith worlds give believable weather, and calm and volatile places both remain |
| 6B-2 | Claude Code | Storm settings and preview, checker note, Japanese and Chinese | No missing text, and the layout fits in all three languages |
| 6D | Codex | Performance and compatibility | Costs are measured under fair conditions, and the supported mod list is current |
| 6E | Claude Code | Workshop text and art | The owner approves the raw clips, then the finished media |
| 6F | Antigravity | Final visual review | The owner accepts the look in ordinary play |
| 6G | Codex | Package and handoff | The staged package loads by itself. **Gate F:** the owner approves and uploads |

On 28 December the owner kept one choice for when all stages are done: refine the wind model or add cold cyclones. Making it right after 6C is proposed here, so that nothing is translated twice.

## 6A · Codex · Saves, fallback and API

### Three decisions before code

**1. Should each save remember which weather it uses?**

Today one checkbox covers every save. A player who turns on 1.2 for a new colony also changes the old 1.1 colony the next time it loads. Local Weather currently promises that it saves nothing.

| Choice | Result |
|---|---|
| **A. Remember it in each save (recommended)** | Old colonies stay on 1.1 until the player switches them. New games use the checkbox. The mod now saves one small record, so removing it must be tested again and the save safety page rewritten |
| **B. Keep one checkbox** | Nothing is saved. Changing it affects every colony, and the option must say so |

The record would hold the model version only, never the weather itself. It cannot preserve old weather if a later update changes the calculation. It only lets us tell the player.

**2. How should flood history survive a reload?**

After a reload the mod rebuilds the past few hours of typhoon rain from its own forecast. It cannot know that a drought or another event stopped the rain, so one flood can be gained or lost.

- With **A**, also save the recent rain and whether that typhoon has used its flood chance. Drop both when the storm leaves. This fixes the problem.
- With **B**, accept the limit and document it.

**3. Does the API stay at version 1?**

The [4C plan](4c-storyteller-authority.md) expected version 2 here. The changes in step 4 are corrections and one addition, so version 1 is recommended. First check whether any published mod uses the API.

### Steps

1. **Save record**, if A is chosen. Cover new games, untagged saves, switching a colony, two saves with different models, and a missing or unreadable record.
2. **Flood history**, following decision 2.
3. **Fallback.** If the new weather cannot run, the game returns to 1.1 and only the log says so. Show the player one short message as well.
4. **API answers.** With the new weather on, `TryGetWind` still reports the 1.1 regional factor and `TryGetModifiers` the 1.1 rain and fog factors, although neither drives the weather. Return neutral values and add a flag for the new weather. Check the daily temperature flag too. Leave new forecast or live wind queries for a mod that needs them.

**Checks.** Release build and one offline check of the saved record. One windowed scenario: load a 1.1 save, switch it, reload in a typhoon after suppressed rain, let the storm pass, then load without the mod. Existing API consumer test. No full suite.

## 6B-1 · Claude Code · Settings and upgrade

- Show only the options that affect the chosen weather. Today 1.1's rain, fog, temperature, wind and storm switches sit together with the new ones.
- Tell existing players once that the new weather exists, without turning it on.
- **Owner decision:** whether new players start with 1.2 on, and when the label drops "in testing". The current decision is off by default.

**Checks.** Build, XML syntax and one look at the settings window.

## 6C · Antigravity · Calibration

Follow the [existing 6C order](../../IMPLEMENTATION_PLAN.md#planet-calibration-last). It is the largest stage, so split it and stop for the owner at each point below. Judge mountain and hill edges first.

1. **Wind review.** Report the Phase 1 audit and hourly speed comparison before changing any frozen rule. **Stop.**
2. **Wind-dependent rules, provisional until step 5.** Turbine curves, heavy snow, whiteouts and tornado rates. The worst tornado site has 0.88 a year against 0.45 in 1.1, and 3% are the strongest kind against 14%.
3. **Default Planetsmith planet.** Test the finished model without tuning, then set the birth rate and yearly cap. **Stop.**
4. **Value checker.** Register ranges and sources first, then build it behind the neutral input. Eased values must leave no visible edge.
5. **Several Planetsmith worlds.** No equator crossings or runaway speeds, and typhoon paths that differ. Repeat the step 2 comparisons after any checker change, then fix those values.
6. **Site filters.** Find a cheap way to answer for the whole planet, since ten years for every land tile takes about 100 minutes. Compare a sample with the Weather tab. **Stop.**

**Checks.** Offline calculations on saved data where possible. One read-only game probe per task under the repository rules.

## 6B-2 · Claude Code · Storm settings and translation

- Typhoon paths, westward push, frequency, storm strength and wind strength, with a year of tracks on the world map. Changes affect future storms only.
- One plain line when the checker has adjusted a planet.
- Japanese and Simplified Chinese. 184 of 533 text keys are missing in each today. "Cloudy" is written directly in [the code](../../src/Patches/AtmospherePatches.cs), so it needs a key first. The old tornado tooltips still say squall lines. Use the game's own terms. The owner reviews the Chinese.

**Checks.** Compare keys across languages, XML syntax, and one windowed look at the Weather tab, HUD and settings in each language.

## 6D · Codex · Performance and compatibility

- **Tick cost.** Alternate which model runs first and repeat each. Cover a calm hour, a typhoon hour and late in the year, when the next year is prepared. Report the hidden 0.05 and 0.2 ms split and any repeat of the 674 ms tick.
- **Memory and loading.** One and three colonies, and the open world map with clouds.
- **Mods.** Supported visual mods, both filter mods, Location Matters and another mod that controls weather. Update the [compatibility page](../COMPATIBILITY.md).
- **Real gravship flight.** 5E placed the ship directly in orbit.

Agree the exact list with the owner first. The full suite runs only if the owner says "release check".

## 6E to 6G

- **6E · Claude Code.** Lead with what a player sees when choosing a site and living through a storm. State that Local Weather moderates planets outside its normal range. Send raw clips before making any GIF. Capture on `showcase-capture`. The Japanese page follows the final English.
- **6F · Antigravity.** Ordinary play at normal speed: cloud motion, moving shadows, squalls, dusk and sandstorms. This is also the time for the owner's 4E comfort review and HUD mouse checks.
- **6G · Codex.** Version number, changelog, NumPy licence notice (missing from [NOTICE.txt](../../Mod/NOTICE.txt)), package without test files, and one clean load of that package.

## Not in this release

Standalone planets, the day–night temperature cycle, extra front types, Weather Tech and modded turbines.

## Main risks

- **6C can reopen finished work.** New wind speeds affect rain, snow, damage, turbines and text. The stops keep each change small.
- **A saved record is new for this mod.** Test removal before anything else depends on it.
- **Worlds may shift during development.** Any 6C change alters the weather in existing 1.2 test colonies.
