# 4F · Wind power and storm effects

**Proposed 29 December 2026 by Codex. Awaiting owner approval.** Can a colony rely on wind and solar power, and what does a storm cost it in fires, growing time and travel?

## Entry check

Clear through `d4c1d83`. The 4E diff was documentation only. The owner deferred [visual review](4e-readability.md) to colony play and player feedback. No open PRs or statuses on the tracked remote commit. The 4D checkbox fix passed its Tier 0 build. Regression and live checks were skipped per Tier 0.

Status only. Earlier accepted calibration, speed, memory and rain fade misses stand. The isolated 674 ms tick remains on watch. Narrower storm floods and the typhoon eye stay in 5C, world clouds in 5D, visual mod compatibility in 6D and planet tuning in 6C. Earlier release and research deferrals are unchanged.

## 4F-1 · Establish the baseline

Codex starts with source and saved data. Trace RimWorld 1.7’s wind, turbine output, solar generation, plant growth, lightning and snow rules in the installed code and XML. Record the game version, units, update intervals and caps. No runtime edits in this step.

[SetWind](../../src/Patches/AtmospherePatches.cs) mixes local speed with the game's wind noise and clamps the result to 0.04–2. [The 1.1 patch](../../src/Patches/WindSpeedPatch.cs) steps aside on controlled maps. RimWorld then applies weather factors, offsets, conditions and local wind sources. Trace a calm hour, thunderstorm, sandstorm and typhoon from local m/s to watts. Check for duplicate storm boosts before changing gusts.

### Three test setups

Use one flat mid-latitude coastal grassland site per setup. Keep Core and Odyssey in all three because Odyssey supplies Grasslands. Use unmodded RimWorld, Planetsmith with released Local Weather 1.1 (`v1.1.0`), and the same Planetsmith version with 1.2 enabled. Record versions, seeds, latitude, elevation, coast orientation and start date. Match the two Planetsmith tiles exactly and choose the closest vanilla site. Different world generators limit causal comparisons.

Use one stock wind turbine and one stock solar generator. Keep both wind corridors clear and the entire panel unroofed. Shelter batteries and any rain-sensitive electrical equipment outside the wind corridors. Record generation separately from breakdowns, faults and storage losses. Match load, battery capacity and starting charge.

Compare one 60-day year per setup, including energy by quadrum, peak output, time below 10% of peak, longest lull and hours of unmet cooling load. Sample turbine updates every 250 ticks where available. Label offline estimates separately. Use the same saved wind noise for paired calculations because reloads change it. Reuse saved valley and storm hours for a sensitivity check if the coastal year misses extremes. Avoid extra live locations. Follow the approval limits below before simulations.

**Done when** the three results show typical production, outages and missing conditions. Publish limits before tuning. A single coast cannot establish global balance.

## 4F-2 · Player settings for wind and solar

The owner requested Vanilla, Balanced and Realistic. Propose independent 1.2 controls for turbine power and solar power, separate from the overall weather preset. Compare the settings offline on identical 1.2 hours. Keep 1.1 and API-only behavior intact.

| Setting | Wind turbine | Solar generator |
|---|---|---|
| Vanilla | Use the game's base wind noise and native weather modifiers for generation. No Local Weather local-speed adjustment, extra gusts or direction penalty. | Use the game's sky glow before extra Local Weather dimming. No extra panel multiplier. |
| Balanced | Use local wind and bounded gusts. Compare the earlier 100/75/50% placement rule at 0/45/90° with direction off. | Apply half the additional storm dimming loss once. |
| Realistic | Compare a small turbine power curve with local speed and temporary misalignment as the rotor turns toward the wind. | Use the full storm dimming estimate once. Treat this as a weather approximation pending irradiance calibration. |

Vanilla means zero direct adjustment at the generator for the same game weather. Changed weather frequency can still change annual totals. Verify against vanilla calculations for the same inputs. Bypass only the generator effects so wind visuals and crops retain their own rules. Confirm access to unmodified wind and glow before choosing hooks. Respect other mods, roof coverage, obstacles, conditions and existing player opt-outs. Never divide final output by a guessed multiplier.

### Wind reference

The installed default turbine produces `2300 × min(game wind, 1.5)` W before obstructions, up to 3,450 W. It loses 20% per blocked cell. Compare the current gust mix with sustained wind alone and check weather amplification once. Keep storms and tracks fixed.

A [3 kW turbine with passive yaw](https://riamwind.co.jp/english/3kw/) turns toward the wind. Building rotation alone does not establish rotor misalignment. For a fixed rotor below rated speed, [the cosine-cubed approximation](https://wes.copernicus.org/articles/9/1547/2024/wes-9-1547-2024.html) gives the following examples. These are idealized, especially at large angles. Obtain a documented speed curve and yaw response before claiming measured realism.

| Residual angle | 0° | 15° | 30° | 45° | 60° | 90° |
|---|---:|---:|---:|---:|---:|---:|
| Fraction of aligned power | 100% | 90.1% | 65.0% | 35.4% | 12.5% | 0% |
| At 2,300 W aligned | 2,300 | 2,073 | 1,494 | 813 | 288 | 0 |

For the [Balanced placement option](../DYNAMIC_WIND_PROPOSAL.md), compare both axes with `1 − 0.5 × sin²(angle)`. Unknown direction leaves output unchanged. Show seasonal and prevailing wind during placement before enabling a permanent placement penalty. Report the effect of poor orientation and calm spells separately.

### Solar reference

Leave day length, solar elevation and seasons to RimWorld in every mode. The stock generator produces up to 1,700 W times clamped sky glow and unroofed fraction. [StormSkyPatch](../../src/Patches/StormSkyPatch.cs) already changes glow when Darker storms is enabled. Record the same weather with and without that change, including transitions. For example, if the undimmed panel gives 1,000 W and full storm dimming yields 680 W, the three targets are 1,000, 840 and 680 W. With dimming disabled, preserve that opt-out. Keep the separate crop comparison in 4F-3.

**Proposed defaults** are Balanced wind and Vanilla solar for new 1.2 games. Preserve existing saves' choices. Present the results and implementation trade-offs before selecting defaults or adding settings.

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
