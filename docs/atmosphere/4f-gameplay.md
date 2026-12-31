# 4F · Wind power and storm effects

**Gate D passed by owner on 29 December 2026.** The owner approved the start, the shared ±45° placement margin, keeping lightning and storm dimming as-is, and raising `HeavySnowMm` to `3.0 mm/h`. Can a colony rely on wind and solar power, and what does a storm cost it in fires, growing time and travel?

## Entry check

Clear through `20f445a`. The 4E deferral and 4F planning diffs were documentation only. The owner deferred [visual review](4e-readability.md) to colony play and player feedback. No open PRs or statuses on the tracked remote commit. The 4D checkbox fix passed its Tier 0 build. Regression and live checks were skipped per Tier 0.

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

`CompPowerPlantWind` samples every 250 ticks. Core and Odyssey WeatherDefs supply the values below. The 1.1 wind hook skips controlled maps. The extra effect is native weather scaling on top of modeled wind. See 4F-2 for the effect on annual generation.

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

**Historical Balanced placement estimate before the direction-only revision.** The 50% penalty is a perpendicular limit. Replaying the saved 1.2 climate against the measured turbine output gives 1,549 kWh east–west (3.3% loss) and 1,193 kWh north–south (25.5% loss). The 1.2 baseline was already 15.9% below vanilla before direction. A perpendicular pair would yield about 2,742 kWh, 14.4% below two unpenalized 1.2 machines, 44% above one vanilla machine and 28% below two. These are estimates assuming equal unobstructed exposure. No placement penalty was active in the runs. Reconstructed speeds agreed with measured map wind within 0.000148 over 12,853 fully clear samples. Direction itself was reconstructed. Leave placement strategy to players.

**Excluded attempts.** Initial setup caught tick drift and station damage. The first three complete traces had four abrupt charge losses and 1.1 lacked a terminal verdict. Those data are archived in `initial/`. The owner authorized repeats. Switched from regular conduits to hidden ones and enclosed both battery cells under a supported roof. Incomplete repeats `pickle-_ttjzn7l` and `pickle-n51jtope` stopped on a charge loss before recording the cause. RimWorld also drains a battery on mechanical breakdown. The observer now distinguishes a confirmed breakdown before repair. No cause was inferred for the earlier losses. The completed 1.2 repeat used the stricter unconditional drop check and passed.

## 4F-2 · Wind turbine settings · 29 December 2026

Gate clear through `19ac383`. The three final 4F-1 runs passed. Previous deferrals and skips stand. Following the solar discussion, the proposed separate solar selector is deferred. Panels keep using RimWorld sky glow, including existing Darker storms dimming when enabled. The separate crop question stays in 4F-3.

**Balanced is the default** when no turbine preference is saved. The selector appears under New weather outside API only. Presets and resets preserve it. Only the stock WindTurbine on live 1.2 maps uses the change. The game still handles the 250-tick refresh, obstruction losses, orbit and breakdowns. Placement shows the most frequent wind origin for the model year and current model quadrum.

**Direction-only revision.** The owner chose RimWorld wind speed in all three modes. Vanilla uses the native noise, weather, condition minimum and wind sources. Balanced and Realistic use that same output capped at 3,450 W, then apply only the angle rule below. Local speed continues to drive map wind. The initial Realistic speed curve produced only 39 kWh even with perfect alignment because 78.5% of samples were at or below its starting speed. That curve and the Balanced local speed adjustment have been removed from stock turbine generation.

| Mode | North–south kWh | East–west kWh | Perpendicular pair kWh |
|---|---:|---:|---:|
| Vanilla | 1,839 | 1,839 | 3,677 |
| Balanced | 1,503 (−18.2%) | 1,718 (−6.6%) | 3,221 (−12.4%) |
| Realistic | 1,041 (−43.4%) | 1,560 (−15.2%) | 2,601 (−29.3%) |

Offline estimates from 14,400 samples over 60 days. Run `python3 tools/atmosphere/power_4f/placement.py` from the repository root. See the direction-only section of `.local/atmosphere/4f/direction-only.txt`. The comparison uses the saved 1.2 noise, Clear/Rain transitions and reconstructed local directions. It assumes unobstructed turbines, no forced wind and no downtime. Losses are relative to the same number of Vanilla turbines on that trace. The separate vanilla map measured 1,904 kWh with different weather. Pair totals use unrounded values.

Release build passed with zero warnings and errors. The focused `dotnet run --project tests/Climate.Tests -c Release --no-restore -- turbine` check passed for both axes, reversals, unknown direction, five wind inputs spanning the cap and native weather scaling. Three translation sets parsed. No new game launches, live Harmony, save round-trip or visual checks.

### Placement rule approved 29 December 2026

RimWorld only allows cardinal placement. Measure the smallest angle `a` to **either end** of the turbine axis, from 0° to 90°. A 180° wind reversal therefore leaves efficiency unchanged. For unknown direction use 100%. Otherwise set `θ = 2 × max(0°, a − 45°)`. Convert θ to radians for trigonometry. Apply the multiplier once after capping aligned output. The baseline had no placement penalty.

| Angle from axis | 0–45° inclusive | 60° | 75° | 90° |
|---|---:|---:|---:|---:|
| Vanilla | 100% | 100% | 100% | 100% |
| Balanced · `1 − 0.5 × sin²(θ)` | 100% | 87.5% | 62.5% | 50% |
| Realistic · `cos³(θ)` | 100% | 64.95% | 12.5% | 0% |

The compressed angle adapts the [cosine-cubed model](https://wes.copernicus.org/articles/9/1547/2024/wes-9-1547-2024.html) for play. Real [passive-yaw turbines](https://riamwind.co.jp/english/3kw/) can turn into the wind. Do not stack a separate yaw penalty. Show prevailing and seasonal wind during placement. Compare both axes and direction off at the same site.

## 4F-2B · Wind resource and generation calibration · 29 December 2026

**Owner decisions.** Give speed and direction separate three-position sliders. Allow genuinely windless or sheltered locations to produce too little energy to justify a turbine. The Weather tab must make that risk visible alongside temperature before settling. The owner deferred the full wind review to 6C. Local speed modes are provisional and opt-in.

| Choice | Speed | Direction |
|---|---|---|
| Vanilla | Native RimWorld wind, weather and sources | Ignore direction |
| Balanced | Local speed scaled for play | 45° tolerance, 50% minimum |
| Realistic | Provisional turbine curve with no guaranteed output | 45° tolerance, zero at 90° |

Keep Vanilla speed and Balanced direction as defaults. Preserve the stored `turbinePower` choice as direction on upgrade. All nine combinations must apply speed once, cap output, then apply direction once. Keep choices outside presets, 1.1 and API only.

### Offline findings

Gate clear through `b30209e`. Run `python3 -B -m tools.atmosphere.power_4f.resource` from the project root. Results in `.local/atmosphere/4f/resource.csv` and console output saved as `resource.txt`. No game launch. Compared the 24 Earth city fixtures from 4A/4B at their land tile centres. Each has 4,320 simulated hourly winds over three game years. Reference is the 4B WeatherBench2 ERA5 1990–2019 10 m speed sample, bilinearly interpolated and equally weighted across four seasonal windows and four UTC hours. It contains climatological means. It cannot validate individual gusts, calm spells or the full speed distribution. The fixtures omit the live typhoon overlay and only approximate the site at a tile centre.

| Wind source | Site mean m/s | Mean absolute error m/s | Sites below reference |
|---|---:|---:|---:|
| ERA5 sample | 3.18 | — | — |
| Regional | 1.79 | 1.45 | 22/24 |
| Local after terrain and breezes | 1.78 | 1.50 | 22/24 |

The local and reference site means have Pearson correlation 0.17. Scaling every tile by the same factor would leave that weak correlation unchanged. Most of the mean gap precedes local shelter. This is a new generation calibration question. The earlier owner-accepted terrain trade-off in 4B stands.

### Regional wind diagnosis

`SiteAir.Read` adds moving systems to interpolated seasonal east and north components, then converts their magnitude to m/s with `AtmosphereWinds.SurfaceMs` (3.7923). A wind that reverses still generates power even when its mean vector cancels. For each site, average the vectors within each season before taking their magnitudes. The reference averages 1.25 m/s by this measure, regional winds 1.53 and local winds 1.42. Simulated seasons use 15-day windows centred on days 5, 20, 35 and 50, with unknown directions contributing zero vector. The ERA5 reference samples selected dates over 30 years versus three simulated years.

The regional prevailing component is already stronger on average even though mean speed is weaker. Investigate missing variability and directional persistence before increasing any multiplier. This diagnostic alone cannot distinguish sub-hourly gusts from day-to-day or year-to-year changes.

### Illustrative energy over 60 days

| Saved site | Mean m/s | 1 kW | 2 kW | 3 kW |
|---|---:|---:|---:|---:|
| Mountain edge 34166 | 1.57 | 0.9 kWh | 1.2 kWh | 5.3 kWh |
| Coastal grassland 27296 | 2.14 | 28 kWh | 34 kWh | 90 kWh |
| Forest coast 72375 | 4.13 | 158 kWh | 233 kWh | 473 kWh |

These are sensitivity estimates with perfect alignment and no downtime. Interpolate the [Aeolos-H generator wattages](https://www.windturbinestar.com/uploads/pdf/aeolos-output.pdf) from 3 to 10 m/s, assume zero at and below 2.5 m/s, hold the 10 m/s value above that speed and cap at nameplate. These assumptions are for screening only. The manufacturer's constant-speed annual figures cannot substitute for a variable-speed trace. The grassland uses 14,400 saved intervals, the other two use 1,440 hourly values each.

For the grassland 3 kW example, changing every speed by −10% or +10% gives 60 or 126 kWh. Splitting each sample equally between 80% and 120% of its speed gives 101 kWh at the original mean. Neither experiment establishes actual mast height or turbulence. Use the [Ryse E-3 annual estimates](https://framerusercontent.com/images/FLP5srBXkFdJBOojM3exZ7V9Ft0.webp) only as a separate model comparison. Its website's instantaneous chart labels other machines.

### Later Weather Tech add-on

Consider 1 kW and 2 kW turbines as smaller alternatives to the stock generator, plus vertical-axis designs. A vertical-axis rotor should accept wind from every bearing without a placement penalty. Give each model its own measured cut-in and power curve. Compare materials, footprint, clearance, energy and downtime on the same sites. Keep uneconomic sites possible even for small turbines. These are future candidates, with no new buildings or dependencies in Local Weather.

### Provisional turbine settings and 6C review

**29 December 2026.** The owner wants to see the finished weather system before revisiting Phase 1. See the [6C review checklist](../../IMPLEMENTATION_PLAN.md#planet-calibration-last). No changes to wind physics, terrain, solar or the Value Checker. This supersedes the initial direction-only design above.

**Five-city evidence.** London, New York, Beijing, Cape Town and Sydney averaged 3.88 m/s in hourly 2010–2019 ERA5 land cells, 2.48 with the Worldbuilder inputs and 2.47 with ERA5 seasonal air and sea temperatures. Only the temperature fields were replaced in the second run. Feeding the local rules four surrounding ERA5 wind vectors averaged hourly gave 3.86 m/s incoming, 3.66 after terrain and 3.72 after breezes at half cloud cover. Hourly mean absolute error went from 0.78 to 0.82 m/s. The aggregate conceals differences between sites. The grid already includes some terrain. No individual mechanism has been established as the cause. Saved methods and tables are under `.local/atmosphere/4f/cities/`, including `corrected/paired.csv` and `terrain/results.csv`.

**Controls.** Existing `turbinePower` stores direction. New `turbineSpeed` defaults to Vanilla. Balanced speed uses local m/s divided by four in game units, reaching the stock cap at 6 m/s. Realistic interpolates [provisional power samples](../../src/Climate/TurbinePower.cs) above 2 m/s, scaled from 3,000 to 3,450 W. This is a game approximation designed to reproduce the [E-3 annual table](https://framerusercontent.com/images/FLP5srBXkFdJBOojM3exZ7V9Ft0.webp) under assumed Rayleigh winds. The estimated reference output is within 2.9% at the nine mean speeds from 2 through 10 m/s before game scaling. This is a fit to annual totals, not validation of instantaneous power or the high-wind tail. Neither local option adds weather boosts a second time. Condition minima and artificial wind sources remain available. Cap before applying direction.

**East–west turbine, saved 60-day coastal trace, kWh.** No faults, obstacles or artificial sources assumed. These offline estimates from `.local/atmosphere/4f/provisional.py` are illustrative only. No generated world was used to choose the curve.

| Speed ↓ / Direction → | Vanilla | Balanced | Realistic |
|---|---:|---:|---:|
| Vanilla | 1,839 | 1,718 | 1,560 |
| Balanced | 1,758 | 1,701 | 1,625 |
| Realistic | 99 | 94 | 89 |

Realistic speed was below or at cut-in 50.6% of the time. Keep this trade-off visible. Release build passed with zero warnings or errors. The focused turbine check covered all nine pairs, cut-in, interpolation, forced wind, native weather, unknown values and angle limits. Translation XML parsed in all three languages. No live settings migration or UI check.

### Weather tab wind summary · 29 December 2026

Wind is the second of the six cards after daytime temperature, including pinned comparisons. The Wind access rule still applies. The 1.1 card shows prevailing direction and the regional wind modifier when available. The 1.2 card shows prevailing origin, mean speed and a wind description. Displayed speeds enter Light, Moderate, Strong and Very strong winds at 0.5, 3, 6 and 10 m/s respectively, with Calm below 0.5. The tooltip lists four quadrum means, then estimates for the vanilla turbine only, including both axes when orientation matters.

- **Vanilla speed** ignores local speed. The percentage is the mean directional efficiency for the better axis, with equal weight per hour. Native wind noise is unavailable before landing. This is not an energy forecast.
- **Balanced and Realistic speeds** show estimated mean watts for an unobstructed stock turbine on the better axis. The tooltip gives the share of hours under 345 W. The card no longer shows a site rating. The internal calibration flag means the estimated mean is below 10% of peak (345 W) or at least 75% of hours fall below that threshold. Revisit this rule with the 6C calibration.
- **Preview scope.** Sample all 1,440 hours of model year zero with local terrain and breezes. Exclude the separate typhoon overlay, obstructions, breakdowns and forced wind. World data is copied in batches of up to 16,384 tiles per frame before landing. In play the preview shares the existing wind fields. Only one site calculation runs at once per tab. Cache up to 32 tile and settings combinations. Missing inputs yield no estimate.

The release build passed without warnings or errors. The [focused preview check](../../tools/atmosphere/parity_4a/Program.cs) passed with `dotnet run --project tools/atmosphere/parity_4a/Parity.csproj -c Release --no-restore -- wind-preview .local/atmosphere/4a/profile/LocalWind`. Both archived colony traces agreed on prevailing sector and the poor-site flag across all nine combinations. Synthetic checks covered still air, missing hours and east wind. Three language sets parsed. No new game launches, live layout, frame timing or memory checks.

| Saved colony | Preview / saved mean m/s | Balanced speed and direction, preview / saved W | Realistic speed and Balanced direction, preview / saved W |
|---|---:|---:|---:|
| Mountain edge 34166 | 1.57 / 1.57 | 832 / 832 | 8 / 8 |
| Coast 72375 | 3.90 / 4.13 | 2,097 / 2,125 | 260 / 307 |

Saved watts above are calculated from the archived hourly wind series. Omitting typhoons can understate production on a stormy coast.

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

## 4F-3 results · 29 December 2026

**Recommendation for Gate D.** Keep the current storm settings. Dimming matters most on the wet coast. Heavy snow affects travel even where the ground would eventually reach the same depth. There is no observed fire-loss evidence to justify reducing lightning. The owner decides whether to accept these limits. No gameplay changes.

The entry review through `380b49e` found no blockers, open PRs or reported remote checks. The latest change moved the vanilla turbine estimate to the tooltip and left the weather calculations intact. Earlier skips, accepted misses and deferrals stand, including 4E and the 6C wind review.

### Exposure over one 60-day year per site

Reconstructed 1,440 hours each from two saved LocalWind sites and three 11-dev-earth30 controls. Settlement starts at hour zero. Columns with a slash give total hours / longest uninterrupted spell in hours. Expected strikes use full-strength hours × 2,500 ticks / 1,200 ticks per strike, excluding flashes.

| Site | Wet thunder | Dry thunder | Expected strikes | Dimmed daylight | Solar off → on (kWh) | Equivalent growth hours off → on | Hours losing all growth light |
|---|---:|---:|---:|---:|---:|---:|---:|
| Mountain edge 34166 | 0 | 0 | 0 | 7 / 3 | 1335.25 → 1334.57 | 689.0 → 688.3 | 0 |
| Coast 72375 | 7 / 7 | 0 | 14.6 | 456 / 16 | 1335.41 → 1263.94 | 689.0 → 609.5 | 2 |
| Desert | 0 | 16 / 1 | 33.3 | 16 / 1 | 1331.27 → 1328.44 | 689.6 → 686.3 | 0 |
| Northern monsoon | 0 | 0 | 0 | 189 / 16 | 1331.99 → 1283.28 | 688.9 → 633.5 | 1 |
| Tropical | 98 / 10 | 0 | 204.2 | 110 / 10 | 1336.66 → 1286.79 | 679.7 → 623.3 | 11 |

**Lightning.** The first eight days suppressed three dry thunder hours in the desert and 15 wet hours in the tropics. None remained at any site during that period. The longest tropical spell implies about 21 potential strikes in rain. With large-fire protection enabled, [4C](../../src/Game/AtmosphereAuthority.cs) yields dry hours to RimWorld when fire danger exceeds 90 and lets planned precipitation proceed. This does not prevent ignition. Weather transitions, actual fires, relief timing and losses were not measured.

**Dimming.** To isolate Darker storms, use a common clear-day profile from 4F-1 vanilla median sky glow in 250-tick local-time bins, sampled at each site's local mid-hour. Apply the [1.2 look](../../src/Climate/StormLooks.cs) and [glow rule](../../src/Climate/StormPresentation.cs) with colours on. Dimming off gave a multiplier of 1 in all 7,200 hours. Sum 1.7 kW × glow for one unroofed panel. For a sunlit crop at ideal temperature, sum the light factor clamped from zero at 51% glow to one at 100%. Every complete loss of growth light lasted a single hour. Reduced growth during brighter hours accounts for most of the coastal effect. This comparison omits seasonal daylight variation, native weather darkening, transitions, plant rest and tick batching. It estimates sensitivity, not harvests or actual colony energy.

### Snow on identical cold hours

| Site | Snow hours / longest | Heavy at 2 mm/h | Heavy at 6 mm/h | Peak depth 2 → 6 | Hours with ground cost 2 → 6 | Extra cost hours / longest at 2 |
|---|---:|---:|---:|---:|---:|---:|
| Mountain edge | 17 / 9 | 8 / 4 | 0 | 0.454 → 0.343 | 62 → 40 | 22 / 20 |
| Coast | 239 / 57 | 70 / 15 | 0 | 1 → 1 | 489 → 485 | 21 / 13 |

Other sites had no snow. Heavy snow sets outdoor movement speed to 80% while falling. Separately, ground buildup adds 4, 8 or 12 movement ticks at depths 0.25, 0.50 and 0.75. The lower threshold added at most 4 ticks per cell relative to 6 mm/h. Both thresholds retain [eight-day protection except in typhoons](../../src/Climate/WeatherTransitions.cs). No early heavy snow qualified in these samples.

Estimate one exposed snow-holding cell starting empty, with 1.5 expected visits/hour, fixed deposition noise factor 0.5, and depth capped at 1. Each hour subtract temperature melt first (0.0058 × positive °C × min(1, positive °C / 10) per visit), then add 0.046 × noise × snow rate (0.8 gentle or 1.2 heavy) per visit. This is a low-deposition example. Local noise, roofs, path clearing, weather blending and live outdoor temperature can change the results.

**Evidence.** Local files in `.local/atmosphere/4f/storms/` include the offline extractor adapted from [4A](../../tools/atmosphere/parity_4a/Program.cs), five hourly CSVs, `effects.py` and `effects.txt`. Run the local Hours project with arguments `game .local/atmosphere/4a/profile/LocalWind` from repository root, then run the Python calculation from the output directory. Both archived colonies matched falling type, amount and local speed for every hour. Coastal wind bearing differed in 36 hours after 4D's typhoon direction change in `36cdb5c`. These comparisons do not use bearing. No game launch, regression suite or runtime edits.

## 4F review fixes and live verification · 29 December 2026

Three scoped defects found before Gate D were fixed:

- **Placement banner (`src/UI/TurbinePlacement.cs`):** saved, set (`GameFont.Small`, `TextAnchor.MiddleCenter`), and restored `Text.Font` and `Text.Anchor` in `try/finally`, clamped width to screen bounds, and moved the banner from `y = 44f` to `y = 112f` below the colonist bar.
- **Transpiler guard (`src/Patches/AtmospherePatches.cs`):** `TurbineWind` now checks non-null `getter`/`adjust` and throws `InvalidOperationException` if zero `WindManager.WindSpeed` reads match in `CompPowerPlantWind.CompTick`.
- **Localization (`Mod/Languages/*/Keyed/LocalWeather.xml`):** added missing `LocalWeather_WindFrom` in Japanese and Simplified Chinese so the 1.2 Wind tooltip is no longer mixed with English.

**Verification.** Release builds of `LocalWeather`, `LocalWeather.Steps`, and `LocalWeather.Climate.Tests` passed with 0 warnings and 0 errors; `Climate.Tests -- turbine`, `Parity -- wind-preview`, and all 10 translation XML files passed (`LocalWeather_WindFrom` present in all three languages). One windowed Pickle run (`atmosphere-turbines.feature`, `pickle-nsvsjir0`, `1/1 passed`, `0` failed/skipped/flaky, game exit `0`, `14.1 s`, memory watch `107.2 MiB`) confirmed live `CompPowerPlantWind` output on the Beijing twin (`tile 314338`, hour `946`, `3.41 m/s` from `275.7°`) across all five tested pairs within `0.4 W` (`Vanilla/Vanilla` N `2593.1` / E `2593.1` vs `2593.4 W`; `Vanilla/Balanced` N `1347.9` / E `2593.8` vs `1348.2`/`2594.2 W`; `Vanilla/Realistic` N `20.3` / E `2594.5` vs `20.4`/`2594.9 W`; `Balanced/Balanced` N `1020.9` / E `1963.9` vs `1021.0`/`1964.0 W`; `Realistic/Realistic` N `1.2` / E `156.1` vs `1.2`/`156.1 W`), settings `ExposeData` round-trip and legacy `turbinePower` migration, and both screenshots: `.local/atmosphere/4f/verify/turbine-placement.png` (banner centered below colonist bar, no overlap) and `.local/atmosphere/4f/verify/weather-tab-wind.png` (`SW · 1.2 m/s` / `Light winds` in slot 2 beside `1–27C`, `mean=1.20 m/s`, `best=618 W`). Earlier harness-only attempts (`pickle-0ip4t76l` screenshot flush timing; `pickle-cnkn1l5r` absolute wattage gap at random noise floor `0.04`) were fixed in `AtmosphereTurbineSteps.cs` without changing mod code. The temporary `LocalWeatherT1` link was removed after exit.

## Gate D decision · 29 December 2026

**Gate D passed by owner.** Phase 4 is closed and Phase 5 (`5A · Claude Code`) may begin.

- **Storm dimming:** Accepted as designed (`7aa5fa9`).
- **Lightning:** Accepted as-is under current 4C/4D rules (unmeasured live fire losses accepted unless playtesting shows unmanageable fires).
- **Heavy snow cutoff raised from `2.0` to `3.0 mm/h`:** Updated `WeatherTransitions.HeavySnowMm = 3f`, aligned `StormLooks` whiteout intensity range (`Part(m.Mm, WeatherTransitions.HeavySnowMm, 6f)`), and updated `WeatherTransitionsChecks`. Grounded in the offline 6-city comparison (`.local/atmosphere/4f/snow/`: 1.2 on ERA5-adjusted `corrected.bin` over 10 model years vs 2010–2019 hourly Open-Meteo ERA5 across Sapporo, Halifax, Berlin, Harbin, Beijing, New York): `2.0 mm/h` classified `32.9%` of pooled snow hours as `SnowHard` (`9.0%` whiteout at `1.0×` wind, `16.1–18.9%` at `1.5–1.8×`), whereas `3.0 mm/h` yields `22.4%` (`11.9%` Sapporo, `20.2%` Beijing, `2.3%` Berlin, `6.1%` whiteout now / `11.1–12.9%` at `1.5–1.8×`). Tier 0 verification: Release builds of `LocalWeather` and `LocalWeather.Climate.Tests` (`0` warnings/errors) and `Climate.Tests` (`13,820 passed, 0 failed`). No game launch. Revisit both `HeavySnowMm` and `WhiteoutMs` in **6C** once base wind is retuned.
