# 4F · Wind power and storm effects

**4F-1 baseline complete 29 December 2026 by Codex.** The owner approved the start and the shared ±45° placement margin. Can a colony rely on wind and solar power, and what does a storm cost it in fires, growing time and travel?

## Entry check

Clear through `654312a`. The 4E deferral and 4F planning diffs were documentation only. The owner deferred [visual review](4e-readability.md) to colony play and player feedback. No open PRs or statuses on the tracked remote commit. The 4D checkbox fix passed its Tier 0 build. Regression and live checks were skipped per Tier 0.

Status only. Earlier accepted calibration, speed, memory and rain fade misses stand. The isolated 674 ms tick remains on watch. Narrower storm floods and the typhoon eye stay in 5C, world clouds in 5D, visual mod compatibility in 6D and planet tuning in 6C. Earlier release and research deferrals are unchanged.

## 4F-1 · Establish the baseline

Codex starts with source and saved data. Trace RimWorld 1.7’s wind, turbine output, solar generation, plant growth, lightning and snow rules in the installed code and XML. Record the game version, units, update intervals and caps. No runtime edits in this step.

[SetWind](../../src/Patches/AtmospherePatches.cs) mixes local speed with the game's wind noise and clamps the result to 0.04–2. [The 1.1 patch](../../src/Patches/WindSpeedPatch.cs) steps aside on controlled maps. RimWorld then applies weather factors, offsets, conditions and local wind sources. Trace a calm hour, thunderstorm, sandstorm and typhoon from local m/s to watts. Check for duplicate storm boosts before changing gusts.

### Three test setups

Use one flat mid-latitude coastal grassland site per setup. Keep Core and Odyssey in all three because Odyssey supplies Grasslands. Use unmodded RimWorld, Planetsmith with released Local Weather 1.1 (`v1.1.0`), and the same Planetsmith version with 1.2 enabled. Record versions, seeds, latitude, elevation, coast orientation and start date. Match the two Planetsmith tiles exactly and choose the closest vanilla site. Different world generators limit causal comparisons.

Use one stock wind turbine and one stock solar generator. Keep both wind corridors clear and the entire panel unroofed. Shelter batteries and any rain-sensitive electrical equipment outside the wind corridors. Record generation separately from breakdowns, faults and storage losses. Match load, battery capacity and starting charge.

Compare one 60-day year per setup, including energy by quadrum, peak output, time below 10% of peak, longest lull and hours of unmet cooling load. Sample turbine updates every 250 ticks where available. Label offline estimates separately. Use the same saved wind noise for paired calculations because reloads change it. Reuse saved valley and storm hours for a sensitivity check if the coastal year misses extremes. Avoid extra live locations. Follow the approval limits below before simulations.

**Done when** the three results show typical production, outages and missing conditions. Publish limits before tuning. A single coast cannot establish global balance.

### 4F-1 source findings · 29 December 2026

**The game can drive a turbine close to maximum even during a weak local wind.** In RimWorld 1.7.5041 rev1065, `Verse.WindManager` updates every tick. For base noise n, 1.2 sets `b = clamp(LocalMs / 4 × (0.7 + 0.3n), 0.04, 2)`. Weather factor f and offset m blend across transitions. With no other wind sources or game conditions, final wind is `bf` when m is zero, otherwise `m + (b − 0.04) / 1.96 × (2f − m)`. Conditions can raise the minimum and a local wind source can raise the result further.

`CompPowerPlantWind` samples every 250 ticks. Core and Odyssey WeatherDefs supply the values below. The 1.1 wind hook skips controlled maps. The extra effect is native weather scaling on top of modeled wind. 4F-2 should isolate this effect before choosing gust strength.

| Weather | Local m/s | f | m | Base W | With weather W |
|---|---:|---:|---:|---:|---:|
| Calm clear example | 0 | 1 | 0 | 92 | 92 |
| Coastal rain | 3.8 | 1.5 | 0 | 1,890 | 2,835 |
| Rainy thunderstorm | 0.7 | 1.5 | 1.25 | 348 | 3,104 |
| Sandstorm | 13.9 | 1.5 | 1.25 | 3,450 | 3,450 |
| Typhoon with thunder | 17.3 | 1.5 | 1.25 | 3,450 | 3,450 |

Calculated at full weather strength with fixed n = 0.55 from [WindSurveyModel](../../tests/Pickle.Steps/WindSurveyModel.cs), unobstructed, using rounded speeds logged in `pickle-u8egaauh` except the calm example. The wattages are estimates. At full thunder strength even minimum base wind gives 2,875 W.

**Saved data.** Ran `python3 .local/atmosphere/4f/survey.py` and saved `survey.txt` alongside it. With fixed n = 0.55 and weather scaling omitted, 1,440 hourly samples per site from 4B's LocalWind export imply 1,917 W mean at coast 72375 and 783 W at mountain edge 34166. The coast is temperate forest. Neither result counts toward the three matched runs.

**Site search.** Matched all 8,629 Grasslands records from the earth30 export to the biome code in the 4D save. Of 6,837 flat grassland tiles, the two above 30° absolute latitude were surrounded by ocean. Closest non-island candidate by the six nearest centers is 93220 at 29.77° N, 130.24° E, elevation 50 m, ocean to the north. That world used extra mods and 30% land. Prefer 35–45° in the actual profiles, then the closest non-island match to 40°. Record any latitude shortfall.

**Other systems.** The installed `CompPowerPlantSolar` follows current sky glow each powered tick. A full-strength typhoon multiplier of 0.55 would reduce an otherwise full 1,700 W to 935 W before other effects. Growth uses cell light between each plant's minimum and optimum, updated in 2,000-tick batches. Both thunder definitions separately schedule strikes and flashes at strength / 1,200 per tick. A strike need not ignite a fire. Gentle and heavy snow rates are 0.8 and 1.2. SteadyEnvironmentEffects samples about 0.06% of cells per tick and passes 0.046 times the blended rate to snow deposition before local adjustments and melt.

### 4F-1 measured results · 29 December 2026

All three owner-approved repeats passed 1/1 in windowed RimWorld 1.7.5041 rev1065 with no logged errors, skips or flakes. The [observer and commands](../../tests/PowerBaseline/README.md) record setup, profiles, analysis and replay. Raw data, energy.csv, quadrums.csv, results.json, placement.txt and Pickle reports are under `.local/atmosphere/4f/`. No gameplay code changed.

| Core + Odyssey, with test tooling | Vanilla | Planetsmith 2.3.1 + 1.1.0 | Planetsmith 2.3.1 + 1.2 |
|---|---:|---:|---:|
| Pickle | pickle-gea00ahr | pickle-y2yetec_ | pickle-ih7ayvbg |
| Tile | 111869 | 27296 | 27296 |
| Latitude, longitude | 25.31 N, 21.97 E | 31.07 N, 137.48 E | 31.07 N, 137.48 E |
| Elevation, ocean side | 16 m, west | 2 m, east | 2 m, east |
| Start tick, summer | 972757 | 952757 | 952756 |
| Turbine mean W | 1,322 | 1,509 | 1,112 |
| Solar mean W | 898 | 908 | 904 |
| Wind kWh in 60 days | 1,904 | 2,173 | 1,602 |
| Solar kWh in 60 days | 1,293 | 1,308 | 1,302 |
| Wind at cap | 11.7% | 14.8% | 0.8% |
| Wind below 345 W, total / longest hours | 351.4 / 21.0 | 285.3 / 9.0 | 91.4 / 6.8 |
| Solar below 170 W, total / longest hours | 530.8 / 31.6 | 509.1 / 18.4 | 512.7 / 22.0 |
| Offline shortage hours / during cooling demand | 39.6 / 10.2 | 0 / 0 | 0 / 0 |

Each generator reached its stock peak of 3,450 W or 1,700 W. Every trace has 14,400 samples at exactly 250 ticks. Planetsmith starts differed by one tick, with maximum absolute noise difference 0.000390. Both used the same map and equipment positions. Vanilla's closest qualifying grassland lay below the target latitude. Climate and weather incidents differ, so use vanilla as context. This one site and year cannot predict all colonies.

The enclosed, roofed battery and hidden conduits had zero exposed readings or unexplained discharges. Largest observed drop was 0.0153 Wd, within normal 5 W self-discharge. One 1.2 turbine breakdown was repaired and included. Offline demand used 1,000 W plus 200 W above 30 °C with a 600 Wd battery initially half full. The owner prioritized annual generation over storage tuning. No further charging runs planned.

**Balanced placement estimate.** The 50% penalty is a perpendicular limit. Replaying the saved 1.2 climate against the measured turbine output gives 1,549 kWh east–west (3.3% loss) and 1,193 kWh north–south (25.5% loss). The 1.2 baseline was already 15.9% below vanilla before direction. A perpendicular pair would yield about 2,742 kWh, 14.4% below two unpenalized 1.2 machines, 44% above one vanilla machine and 28% below two. These are estimates assuming equal unobstructed exposure. No placement penalty was active in the runs. Reconstructed speeds agreed with measured map wind within 0.000148 over 12,853 fully clear samples. Direction itself was reconstructed. Leave placement strategy to players.

**Excluded attempts.** Initial setup caught tick drift and station damage. The first three complete traces had four abrupt charge losses and 1.1 lacked a terminal verdict. Those data are archived in `initial/`. The owner authorized repeats. Switched from regular conduits to hidden ones and enclosed both battery cells under a supported roof. Incomplete repeats `pickle-_ttjzn7l` and `pickle-n51jtope` stopped on a charge loss before recording the cause. RimWorld also drains a battery on mechanical breakdown. The observer now distinguishes a confirmed breakdown before repair. No cause was inferred for the earlier losses. The completed 1.2 repeat used the stricter unconditional drop check and passed.

## 4F-2 · Player settings for wind and solar

The owner requested Vanilla, Balanced and Realistic. Propose independent 1.2 controls for turbine power and solar power, separate from the overall weather preset. Compare the settings offline on identical 1.2 hours. Keep 1.1 and API-only behavior intact.

| Setting | Wind turbine | Solar generator |
|---|---|---|
| Vanilla | Use the game's base wind noise and native weather modifiers for generation. No Local Weather local-speed adjustment, extra gusts or direction penalty. | Use the game's sky glow before extra Local Weather dimming. No extra panel multiplier. |
| Balanced | Use local wind and bounded gusts. Use the approved ±45° margin and a 50% floor. | Apply half the additional storm dimming loss once. |
| Realistic | Compare a small turbine power curve using local speed and the approved ±45° margin with a 0% floor. | Use the full storm dimming estimate once. Treat this as a weather approximation pending irradiance calibration. |

Vanilla means zero direct adjustment at the generator for the same game weather. Changed weather frequency can still change annual totals. Verify against vanilla calculations for the same inputs. Bypass only the generator effects so wind visuals and crops retain their own rules. Confirm access to unmodified wind and glow before choosing hooks. Respect other mods, roof coverage, obstacles, conditions and existing player opt-outs. Never divide final output by a guessed multiplier.

### Wind reference

The installed default turbine produces `2300 × min(game wind, 1.5)` W before obstructions, up to 3,450 W. It loses 20% per blocked cell. Compare the current gust mix with sustained wind alone and check weather amplification once. Keep storms and tracks fixed.

### Placement rule approved 29 December 2026

RimWorld only allows cardinal placement. Measure the smallest angle `a` to **either end** of the turbine axis, from 0° to 90°. A 180° wind reversal therefore leaves efficiency unchanged. For unknown direction use 100%. Otherwise set `θ = 2 × max(0°, a − 45°)`. Convert θ to radians for trigonometry. Apply the multiplier once to aligned output in 4F-2. Keep 4F-1 free of placement penalties.

| Angle from axis | 0–45° inclusive | 60° | 75° | 90° |
|---|---:|---:|---:|---:|
| Vanilla | 100% | 100% | 100% | 100% |
| Balanced · `1 − 0.5 × sin²(θ)` | 100% | 87.5% | 62.5% | 50% |
| Realistic · `cos³(θ)` | 100% | 64.95% | 12.5% | 0% |

The compressed angle adapts the [cosine-cubed model](https://wes.copernicus.org/articles/9/1547/2024/wes-9-1547-2024.html) for play. Real [passive-yaw turbines](https://riamwind.co.jp/english/3kw/) can turn into the wind. Do not stack a separate yaw penalty. Show prevailing and seasonal wind during placement. Compare both axes and direction off at the same site.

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
