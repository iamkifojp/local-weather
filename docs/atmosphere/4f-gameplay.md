# 4F · Wind power and storm effects

**Proposed 29 December 2026 by Codex. Awaiting owner approval.** Can a colony rely on wind and solar power, and what does a storm cost it in fires, growing time and travel?

## Entry check

Clear through `d4c1d83`. The 4E diff was documentation only. The owner deferred [visual review](4e-readability.md) to colony play and player feedback. No open PRs or statuses on the tracked remote commit. The 4D checkbox fix passed its Tier 0 build. Regression and live checks were skipped per Tier 0.

Status only. Earlier accepted calibration, speed, memory and rain fade misses stand. The isolated 674 ms tick remains on watch. Narrower storm floods and the typhoon eye stay in 5C, world clouds in 5D, visual mod compatibility in 6D and planet tuning in 6C. Earlier release and research deferrals are unchanged.

## 4F-1 · Establish the baseline

Codex starts with source and saved data. Trace RimWorld 1.7’s wind, turbine output, solar generation, plant growth, lightning and snow rules in the installed code and XML. Record the game version, units, update intervals and caps. No runtime edits in this step.

[SetWind](../../src/Patches/AtmospherePatches.cs) mixes local speed with the game's wind noise and clamps the result to 0.04–2. [The 1.1 patch](../../src/Patches/WindSpeedPatch.cs) steps aside on controlled maps. RimWorld then applies weather factors, offsets, conditions and local wind sources. Trace a calm hour, thunderstorm, sandstorm and typhoon from local m/s to watts. Check for duplicate storm boosts before changing gusts.

Use the saved 4B coast (72375), mountain edge (34166), an open plain and a sheltered valley. Record the last two tile IDs before scoring. Compare one full 1,440-hour year per site with identical wind noise, turbine clearance and load. Use Planetsmith without Local Weather as control, 1.1 as the existing player experience and current 1.2 as the candidate. Separate estimates from observed game values. Map wind noise changes on reload, so use a common saved noise series for paired calculations.

**Done when** the report shows annual and seasonal energy, hours at the cap, longest run below 10% of rated output, battery depletion and unmet cooling hours during heat waves. State the battery capacity, starting charge and load. Show the valley separately. Publish missing inputs and proposed balance limits before tuning.

## 4F-2 · Compare gusts and turbine direction

Use 4F-1’s same inputs. Compare the current gust mix with sustained wind alone. If a storm boost is duplicated, compare a single application while retaining game conditions and local wind sources. Keep the underlying weather and storm tracks fixed.

Evaluate [directional efficiency](../DYNAMIC_WIND_PROPOSAL.md) separately on unobstructed vanilla turbines. Compare both build orientations against direction off. The proposed multiplier is `1 − 0.5 × sin²(angle)`. Require 100% along either end of the axis, 75% at 45° and 50% across it. Unknown direction leaves output unchanged. Report the annual cost of a poor orientation and seasonal reversals. Keep the rule optional and show prevailing and seasonal wind at placement before enabling it for players.

**Done when** the owner can choose a speed and gust rule independently of direction from the same energy and outage table. Recommend retaining the current behavior unless the comparison identifies a concrete problem. Leave modded turbines outside this experiment.

## 4F-3 · Check the consequences of storms

Use [4D’s storm rules](4d-clouds-shadows.md) and the saved weather hours. Change one input at a time. Report both the annual exposure and the worst spell.

| Question | Comparison and decision |
|---|---|
| Does lightning overwhelm fire relief? | Separate wet and dry thunder, count exposed hours and estimate strikes from game rules. Check the first eight days and 4C large-fire protection. Distinguish possible strikes from observed ignitions and losses. |
| Does dimming jeopardize food or power? | Compare identical daylight hours with Darker storms on and off. Report solar energy and light-limited growth hours at fixed temperature. With dimming off, visual tint alone must leave glow unchanged. |
| How much extra snow accumulates? | Compare 2 and 6 mm/h heavy snow thresholds on the same cold hours. Report heavy hours, depth change and walking cost, separating weather slowdown from snow on the ground. Preserve early-colony protection and its typhoon exception. |

**Done when** each effect has a paired result or a clearly identified measurement gap for an owner decision. Present any proposed tuning with its expected benefit and cost. No changes to 1.1, API-only behavior or unrelated weather systems.

## Evidence and Gate D

Save inputs, commands and tables under `.local/atmosphere/4f/` and summarize results here. If source and saved data lack runtime values, use at most one windowed read-only calibration probe for raw values. Ask before a second probe or full map simulation. Use the [standard colony](../DEVELOPMENT.md#standard-colony) if a base is needed. Apply repository verification tiers to approved changes only.

At each handoff review the preceding diff and gate. Codex owns 4F, with Claude Code preferred for placement UI and Antigravity for visual review if needed. Bring the balance table, unresolved trade-offs and proposed defaults to the owner for Gate D before Phase 5.
