# Typhoon outlook · 11g-1 and 11g-2

Typhoons have been on by default since Task 11i-1, with their own setting. This page records the 11g trials behind them. The Weather tab counts 20 years of these tracks to say whether typhoons reach a site. The `Cyclone` climate flag describes a possible tropical coast. It is **not** a filter for these tracks. Islands, inland tiles and temperate coasts can see a storm from another region.

## Current map symbols · 21 December 2026

The solid white dot marks the circulation centre even in a weak system. Its size follows strength. The red disc also depends on the storm’s own width. Dashed white circles show possible future centre positions at 6, 12 and 24 hours, then daily and at forecast end where space permits. Crowded marks can be skipped. Their radius grows with lead time in days as 0.55 + 0.55 × days + 0.07 × days² degrees. Solid outer tangents join the symbols. The circles are illustrative and carry no probability estimate. The red outline shows possible rain.

## Formation rate and forecast window · 21 December 2026

The annual target counts every formation, including storms that never develop a core. Each calendar totals the daily chances across warm open sea. Scale those chances down proportionally if they exceed 63 expected candidates per full planet, adjusted for the area of partial planets. The existing separation rule then removes nearby candidates. Cold and landlocked planets can still have few or no storms.

Offline replay of 50 years per full planet using the saved climate exports, counting formations after separation and before any colony-specific exclusions.

| Planet | Previous annual mean | Revised annual mean |
|---|---:|---:|
| 11-dev | 56.36 | 44.08 |
| parity-beta | 53.48 | 43.34 |
| 11-dev Earth40 | 88.18 | 46.80 |
| parity-beta Earth40 | 84.78 | 47.08 |
| Overall | 70.70 | 45.33 |

The ship forecasts up to five days. A colony sees projected rain and possible centre positions only until it loses contact. If multiple colonies are already tracking the same storm, use the latest of their contact end times. The API can shorten the forecast.

## Tracking and lifetime · 21 December 2026

The ship shows up to 120 hours of each active track. The same limit applies to the landing text. An existing storm can still arrive later. The first eight days continue to exclude newly forming storms that would hit the starting site.

Each colony starts tracking at warning time. After the local passage (including three hours of recovery), it loses the storm at the first half-hour sample farther away than the centre was at the warning. An earlier end to the storm also ends tracking once any remaining local passage and trailing rain have cleared. Coordinates use the actual surface after undoing belt displacement. Reloading reconstructs contact times from the calendar. No range ring or new save fields.

Saved full-planet climates, 20 years each, spacing and meetings included. The earlier trials further down this page predate this revision. Values are mean lifetimes in days except for the count and maximum columns.

| Climate | Prior | Extended track only | New pacing | New count | Longest (days) |
|---|---:|---:|---:|---:|---:|
| 11-dev | 3.41 | 3.45 | 4.54 | 1,143 | 7.79 |
| parity-beta | 3.42 | 3.52 | 4.68 | 1,075 | 8.73 |
| 11-dev Earth40 | 3.99 | 4.15 | 5.39 | 1,763 | 8.60 |
| parity-beta Earth40 | 3.93 | 4.19 | 5.49 | 1,701 | 9.75 |

Before the subsequent formation adjustment, unchanged formation and separation rules yielded fewer storms as longer-lived centres occupied more space. These are offline estimates from rounded planet exports, not a live frequency guarantee.

## Query contract

Use `TileTyphoons.Between(tile, from, to)` on the game thread for a dated list whose warning or passage intersects the half-open absolute tick window. `TileTyphoons.Outlook(tile, tick)` returns the current passage and the next warned passage separately, so neither hides the other. Call `pass.At(tick)` for the phase. A missing result means no forecast is available or nothing is due. The caller must check eligibility before promising clear weather. Query at calendar refresh or on demand, never per tick. The first lookup scans the surface once. A weak world key and climate array and track identities scope the source catalogue and up to 32 years of tracks. Projected lists are caller-owned.

A pass warns 12 hours before arrival, but never before the storm has formed. Outer bands occupy hours 0–5. Strength at least 0.4 gives a core from 5–10, otherwise rear rain starts at 5. Within 2° of the centre at strength 0.55 or above, an eye interrupts the core from 7–9 and the core then lasts to 12. Rear bands end at 15, recovery at 18. Departure is exclusive. When passages overlap, the heaviest stage is current (core or eye, then outer or rear bands, then recovery), then the stronger storm, then the lowest ID. No cooldown. Local vetoes must leave these times intact.

## Model · owner direction · 19 December 2026

The owner asked for storms seeded by warm low-latitude sea, strengthened or weakened by what they cross, losing a share of their strength on every land tile, with temperature and not season deciding when they start. All numbers are trial values.

- **Formation.** In each hemisphere, take the deep, open ocean tile closest to the centre of each 10° longitude by 6° belt cell in the 8–20° trades (ties to the lower ID). [Open and deep](#open-sea) were added on 20 December 2026. A cell without such a tile forms no storms. Planetsmith's saved winter and summer air temperatures over water stand in for the sea, delayed by seven days. At 26 °C or above, the daily chance rises from 1.6% to 6.6% at 32 °C. Then it is scaled by how open the sea is within about four degrees: nothing below 40% water, all of it from 80%. Without that rule a lagoon could form a typhoon. No storm forms within 1,500 km (13.5°) of a living storm's centre, by owner decision. There is no season rule, so a warm spring sea can start early and a planet without seasons can have storms all year. Moisture is not used: Planetsmith treats open water as unlimited.
- **Path.** West to 21°, poleward to 29°, then curving back east through 36° to 44°, turning 2–20° west of the source. The winds east of a dip in the belts draw storms poleward, so a turn there is likelier (weight exp(5 × the belts' poleward climb per degree east)). Straight belts make every distance equally likely. Both hemispheres curve poleward, which is where spin is accounted for. Updated 21 December 2026. The centre gathers speed over the first 3.5 days, slows through the turn at day 5 and accelerates again toward 36°. A surviving storm moves through 44° at day 6.5, then toward 52° and east along 56°. These are climate-belt coordinates. The saved wind belts bias where storms turn. A shared clock approximates the speed pattern without sampling local winds. Land weakens a storm but does not steer it.
- **Growth.** A storm forms at strength 0.18, barely more than ordinary rain. It cannot reach 0.4, where a core and torrential rain begin, until it is 1.5–2.5 days old (each storm draws its own). Real storms usually take 3–5 days, sometimes 2. The owner asked for at least one RimWorld day and preferred slower, so players can watch it build.
- **Over sea.** Strength moves with time over warm water towards a limit set by the sea below it (40% of the storm's own maximum at 26 °C, all of it at 32 °C). Below 26 °C it fades, faster over colder water.
- **Over land.** Each tile crossed takes 7%. A tile is about 0.29° (32 km), so about 48% is left after 10 tiles and 23% after 20. One scan of the world fills a 1° grid of land share and sea temperature. Coast cells lose in proportion to their land.
- **End.** A storm stops where its strength falls below 0.1, and a tile that would feel less than 0.15 gets nothing, so strength usually decides how far it travels. A storm also ends on leaving mapped climate, losing a meeting, or reaching day 14.
- **At a tile.** The storm reaches 6–10° each side at full strength and about half that when weak, growing and shrinking with its power. A tile's passage is timed to the centre's closest approach while it can be felt, so the weather matches the centre on the world map. Strength falls quadratically to that edge, then by up to 35% with continentality for land between the centre and the tile.

<a id="open-sea"></a>
## Open sea for every birthplace · owner request · 20 December 2026

**Why.** The owner saw typhoons starting over very narrow seas. One in the picture formed 65 km from land. About half of all birthplaces on two full planets were within 55 km of a shore, because a cell centred on land gave its beach tile. The older openness rule averages a wide box, so a strait near a big ocean passed.

**Rule.** No more than 2% of the area within 300 km (2.7°) of a birthplace may be land, counted tile by tile on true latitude, and the tile must be at least 50 m deep. That allows a small island or the tip of a headland, not a coast. Openness still scales the chance, so a storm also needs a larger sea nearby. The 300 km is the owner's figure. Claude's two searches found no source for a distance. The 50 m is the usual rule of thumb for the depth of warm water. Planetsmith has no water temperature below the surface, so sea floor depth stands in for it.

**Effect, offline over 20 years, with the built code.** Full planets. East coasts in passages a year, cores in brackets:

| Planet | Birthplaces | Storms a year | 8–20° | 20–30° | 30–36° | 36–44° |
|---|---:|---:|---:|---:|---:|---:|
| 11-dev, before | 114 | 54 | 0.63 (0.03) | 0.58 (0.18) | 0.32 (0.10) | 0.43 (0.04) |
| 11-dev, after | 78 | 61 | 0.71 (0.03) | 0.61 (0.20) | 0.31 (0.10) | 0.42 (0.04) |
| parity, before | 97 | 50 | 0.78 (0.03) | 0.69 (0.15) | 0.16 (0.05) | 0.05 (0) |
| parity, after | 63 | 57 | 1.04 (0.04) | 0.76 (0.20) | 0.18 (0.05) | 0.05 (0) |
| 11-dev Earth-like, before | 139 | 88 | 0.73 (0.05) | 1.14 (0.37) | 0.62 (0.16) | 0.48 (0.04) |
| 11-dev Earth-like, after | 125 | 96 | 0.76 (0.06) | 1.21 (0.39) | 0.65 (0.17) | 0.49 (0.04) |
| parity Earth-like, before | 125 | 80 | 0.89 (0.07) | 0.85 (0.26) | 0.51 (0.07) | 0.21 (0.03) |
| parity Earth-like, after | 102 | 92 | 1.17 (0.07) | 1.07 (0.30) | 0.65 (0.12) | 0.27 (0.03) |

- Full planets gain about 10–15% more storms, because birthplaces moved to more open water where the chance is higher. No birthplace has more than 1.8% land within 300 km. Before, the worst had 90–97%.
- Smaller planets: 42 → 46, 38 → 41 and 47 → 50 a year, before storms are spaced apart. Depth wasn't saved for these three, so it isn't applied there.
- Coasts on narrow seas get fewer typhoons. Site 7 of the development world went from 29 in 20 years (replay) to 9 (in game).
- Strong storms spend 1–2% of their time at sea in narrow water, before and after, so no separate survival rule was added.
- On a partial planet, anything beyond the edge counts as open sea, so a storm can still form near the rim.
- A planet without wide warm seas can now have no typhoons.
- The tables further down this page were measured before this change. Site 7 counts and the named best sites no longer hold.

Replays: `.local/11g-typhoon/seabuilt` and `.local/11g-typhoon/sea50`.

## Typhoons on loaded maps · 11g-2 trial · 19 December 2026

Off in every build (`ScheduledWeather.TyphoonTrial`). A typhoon takes over from any ordinary storm for as long as it lasts. The ordinary storm resumes if it still has time left.

| Hours from arrival | Stage | Weather | Wind |
|---|---|---|---|
| 0–5 | Outer bands | Rain | Builds |
| 5–10 (to 12 with an eye) | Core, strength 0.4 or more | Torrential rain, or a rainy thunderstorm where the biome has no torrential rain. After an eye, a rainy thunderstorm | Gale that cannot lull |
| 7–9 | Eye, about one core in eight | Clear | Almost still |
| To 15 | Rear bands | Rain | Fades |
| 15–18 | Recovery | Foggy rain | Fades to normal |

- **Eye.** Within 2° at strength 0.55 or more. About 11–13% of cores have one on two full planets.
- **Floods.** Floods use the [11f rule](STORM_FLOODING.md) with a weight of 0.25 and no season factor. The river rises one hour into the core, about 36 minutes before Odyssey's own torrential floodwater starts.
- **Save.** Nothing new is saved. Two colonies, a save just before the warning and a save inside the core all gave one flood per colony and the same stages.
- **Gravships.** The game never grounds a gravship for weather, so typhoons don't either. A map opened before, during or after a passage starts in the right stage. Landing does not restart the game's 8-day ban on thunderstorms after settling, though using the game's option to move the colony does.
- **First 8 days, changed on 20 December 2026.** For a first landing, see [typhoons on the starting screen](archive/IMPLEMENTATION_PLAN_1.0.0.md#landing-typhoons). The older rule that follows now applies only after moving the colony. By owner decision, no typhoon or warning reaches a colony if the storm would arrive in the first 8 days after settling, the same period in which the game allows no thunderstorms. Raw calendar counts still include those storms.
- **The gale is a least wind.** On a naturally windy day the outer bands can blow harder than the core.
- **Torrential rain.** Only the first core stage uses it, and only in the six biomes where the game allows it (tropical rainforest, tropical swamp, temperate swamp, boreal forest, cold bog and glowforest) plus temperate forest, which the owner added. There our own storms bring it under the same conditions as ordinary rain. The biome's list and the game's random weather are unchanged. The [strongest rainy-season storms](STORM_SCHEDULE.md#torrential-rainy-season) use it too, and the game's own random weather still can. Task 11e covered its wind numbers but not its look. Our storm colours, dimming and extra rain layers draw on top of Odyssey's own. Only the brightness and volume boost of ordinary thunderstorms is left out. Eight 4-second clips (`.local/11g-typhoon/clips/rain-clips.html`, run `pickle-r8v8g089`) await the owner. In them the torrential typhoon core looks paler than the thunderstorm core, because Odyssey's cloud layer is bright.
- **Letters.** Torrential rain sends the game's own letter. With a flood, that makes two letters per typhoon.

Measured before slow growth at two tropical river colonies in one typhoon (strengths 0.61 and 0.55). The rerun at two temperate forest rivers (0.63 and 0.57, `pickle-98_fnsa5`) gave core winds of 1.63 at both, with torrential rain:

| Stage | Average wind | Same hours without the storm | Daylight left |
|---|---|---|---|
| Outer | 0.67, 0.70 | 0.12, 0.38 | 0.18 (night) |
| Core | 1.63, 1.55 | 0.30, 0.42 | 0.72, 0.74 |
| Eye | 0.17, 0.21 | 0.46, 0.56 | 1.00 |
| Rear | 1.16, 1.14 | 0.33, 0.13 | 0.86 |
| Recovery | 1.01, 0.72 | 0.67, 0.48 | 0.81 |

Wind turbines were at full power for about four hours and made 2.2–2.7 times their calm output over the passage.

## Counts after slow growth · 19 December 2026

Offline replay of 20 years. Typhoons per tile per year, with cores in brackets.

| Coast | Earth-like, before | Earth-like, now | Normal planet, before | Normal planet, now |
|---|---|---|---|---|
| East, 8–20° | 1.33 (0.54) | 0.89 (0.07) | 1.06 (0.43) | 0.63 (0.03) |
| East, 20–30° | 0.83 (0.28) | 0.85 (0.26) | 0.51 (0.16) | 0.58 (0.18) |
| East, 30–36° | 0.43 (0.09) | 0.51 (0.07) | 0.28 (0.09) | 0.32 (0.10) |
| East, 36–44° | 0.20 (0.02) | 0.21 (0.03) | 0.46 (0.07) | 0.43 (0.04) |
| Temperate tiles with one every two years | 33% | 28% | 19% | 26% |

Storms now need time to grow, so tropical coasts near their birthplace see mostly weak ones, and the strongest hits move to 20–30°. About half of storms on the Earth-like planet (80 a year), and 36% on the normal one (54 a year), grow enough for a core. On the half-size development planet, no typhoon reached a river with a core in 25 years (measured before the spacing rule).

**Spacing.** Each stretch of sea rolls for storms on its own. Without a rule, 45–56% came within 1,500 km of another at some point and about a fifth within 670 km. With it, 6% come within 1,500 km, because two storms can still drift closer after forming, and almost none within 670 km. The chance of forming was raised to make up for the dropped storms. Where the rain of two storms still overlaps, a tile gets the heavier one. A year checks only the storms rolled in the last days of the year before, so nothing is saved and no long chain of years is needed.

**Meeting.** When two centres come within 1,000 km (9°), about where their rain areas overlap, the weaker storm dies out there and the stronger goes on unchanged, by owner decision. Equal storms are settled by their random IDs, so a reload gives the same answer. A storm that has already died cannot end another. This ends 3–5 storms in 20 years on two full planets, about 0.3%. Storms do not steer each other.

**Short notice.** A storm can form right beside an island and reach it at once, with less than 12 hours' warning or none. It is then at its weakest, like a local tropical depression. The owner accepts this.

## World map trial · 19 December 2026

Off in every build (`TyphoonWorldLayer.TrialEnabled`). Pink translucent diagonal stripes mark the tiles a typhoon rains on now, and fainter ones the tiles it reaches in the next 6 hours. They are dense where the core is or will be. A round hole with a thin rim marks the eye and moves every half hour. It grows with strength, and also marks the centre of storms too weak for a real eye. It is drawn smaller than the 2° in which a tile can have calm eye weather. Only formed storms are shown, so the rest of the path stays unknown. `HoursAhead` can extend it for a later forecasting add-on. The stripes come from the same dated list as the weather and match it on a sample of land tiles. They include weather a colony in its first 8 days would be spared. The first scan took 45–91 ms on a full planet and later ones up to 39 ms. Nothing is added to a Def or a save.

Screenshots of one storm on a full Earth-like planet are in `.local/11g-typhoon/map` (run `pickle-qui40ipo`).

## Tornado trial · 11g-2 · 19 December 2026

A separate switch, off (`TyphoonTornado.TrialEnabled`). About 35% of cores send one of the game's own tornadoes, 6.5 hours after arrival. It steers around mountains and thick roofs and fades when the core ends. Its saved heading marks it as ours, so it survives a reload and leaves nothing behind if the mod is removed. A quest tag was tried first and rejected: it sent a signal for every object hit and reached the game's limit of 3,000 per frame.

- **Mountains.** 24 tornadoes on a map that is 48% mountain never touched any of it, in each of four sweeps.
- **Damage.** On a normal 250 × 250 map, 3 of 24 tornadoes hit a test base of 294 walls. (Corrected: nine other “scratches” came from [the test itself](archive/IMPLEMENTATION_PLAN_1.0.0.md#review-11g3).) The three took 7.1%, 12.5% and 15.5%, with at most 35 walls lost. 2 of 120 colonists were hurt and none died.
- **Small maps.** On a 75 × 75 map all 16 hit, with a mean loss of 14.3%, a worst loss of 54.5% and one death.
- **Control.** The core without a tornado did no damage.

## A real warmer planet · 19 December 2026

Earth-like parity planet, 40% land, generated with Planetsmith's Global temperature at +4 °C (`pickle-ozyqqcan`). The earlier offline replay held up: tile `21933` had the predicted 61 typhoons and 40 cores in 20 years. Tile `328429` (35° N, temperate forest) had 62, with 34 cores, 2 eyes and 28 in autumn. Its strongest autumn typhoon (0.76) averaged wind 2.37 in the core with a 26% flood chance. At the time temperate forest had no torrential rain, so the core was a rainy thunderstorm. These counts predate slow growth. Compared with the normal planet, temperate forest falls from 16% to 12% of land, and arid shrubland (2% to 6%) and extreme desert (1% to 4%) grow.

## Save decision for Claude and Gate E

Reconstruct notices from absolute dates on both sides of the year boundary. Display the warning again when queried. Nothing is issued or serialized. Disabling this reader requires no migration. This does not establish removal safety for later effects. Keep warnings separate from one-time flood or tornado actions. Before adding any persistence, demonstrate a duplicate that vanilla state cannot prevent, then review event and map IDs, effect flags, expiry, migration and removal on copies. The setting tooltip and Workshop copy still need the owner's removal caveat.

## Development evidence · 19 December 2026

[Windowed scenario](../Mod/Pickle/Features/typhoon-outlook.feature) and [steps](../tests/Pickle.Steps/TyphoonSteps.cs), run `pickle-8jx5ljnd` under `.local/11a/pickle`. The typhoon scenario passed. Two temporary full-planet samplers in the same run wrote complete data and then failed on base-game errors from ticking a world without a colony. [Development fixtures and load order](STORM_FIXTURES.md), all-dlcs, seed 5122. Years 2–21 gave 44 passages at river site 7 and none at site 1, unchanged after a reload. The synthetic checks cover the dip pull, the seam, a near miss, recurvature, stage boundaries, land and cool-sea loss, an island, formation by temperature alone, and overlapping storms. The first 20-year query took 27 ms and a later outlook 0.005 ms, one sample.

**Three-world replay, before the dip pull.** One read-only probe (`pickle-ld4gbkpo`) saved every tile's position, sea temperature and continentality. `.local/11g-typhoon/go.sh` replays the model code over them and reproduces the site 7 count and first arrival. Passages per year, cores in brackets, over 20 years:

| Belt, coast | 11-dev | parity-beta | 10a-south |
|---|---:|---:|---:|
| 8–20° east | 1.39 (0.68) | 1.34 (0.65) | 1.06 (0.47) |
| 20–30° east | 1.22 (0.44) | 1.93 (0.98) | 2.02 (1.17) |
| 20–30° west | 0.46 (0.08) | 0.71 (0.29) | 0.56 (0.16) |
| 30–36° east | 0.34 (0.11) | 0.74 (0.43) | 0.29 (0.05) |
| 30–36° island | 0.98 (0.31) | 1.55 (0.59) | — |
| 36–44° east | 0 | 0.28 (0.07) | 0.02 (0) |
| 36–44° island | 1.04 (0.41) | — | — |

Storms form from mid-spring to late autumn, most in mid to late summer. East coasts at 20–30° get 0.05–0.28 a year in spring and 0.45–0.70 in autumn. Deep inland coverage is close to zero.

**Dip pull trial.** On parity-beta, whose belts climb poleward near its east coast, the pull raised east coasts at 30–36° from 0.74 to 1.09 a year and at 36–44° from 0.28 to 0.58. Tropical coasts and the other two worlds changed little.

**Full planets.** Seeds 11-dev and parity-beta at 100% (590,492 tiles, about 5 seconds to generate), every twelfth low-continentality land tile from 8–48°, queried through `TileTyphoons` before landing. Passages per year, cores in brackets:

| Belt, coast | 11-dev north | 11-dev south | parity north | parity south |
|---|---:|---:|---:|---:|
| 8–20° east | 1.24 (0.55) | 1.01 (0.42) | 1.65 (0.76) | 1.07 (0.40) |
| 20–30° east | 0.69 (0.24) | 0.37 (0.04) | 0.73 (0.17) | 0.61 (0.13) |
| 20–30° west | 0.32 (0.08) | 0.28 (0.03) | 0.36 (0.13) | 0.53 (0.14) |
| 30–36° east | 0.40 (0.11) | 0.16 (0.03) | 0.29 (0.09) | 0.25 (0.03) |
| 36–44° east | 0.05 (0) | 0.54 (0.08) | 0.03 (0.01) | 0.09 (0.01) |

Good sites on the full planets, totals over 20 years:

| Planet, tile | Latitude, biome | Passages | Cores | Spring / summer / autumn / winter |
|---|---|---:|---:|---|
| 11-dev, 250291 | 13.0° N, temperate forest | 66 | 46 | 7 / 29 / 30 / 0 |
| 11-dev, 272668 | 40.4° N, temperate forest | 23 | 14 | 1 / 10 / 12 / 0 |
| 11-dev, 189804 | 20.3° S, tropical rainforest | 48 | 36 | 4 / 22 / 22 / 0 |
| 11-dev, 94338 | 30.0° S, temperate forest | 16 | 11 | 0 / 10 / 6 / 0 |
| parity, 433967 | 11.0° N, tropical rainforest | 60 | 41 | 14 / 15 / 22 / 9 |
| parity, 359450 | 32.2° N, temperate forest | 16 | 11 | 1 / 6 / 9 / 0 |
| parity, 22233 | 23.1° S, grassland | 39 | 24 | 2 / 21 / 15 / 1 |
| parity, 229911 | 35.2° S, temperate forest | 16 | 9 | 0 / 11 / 5 / 0 |

**A full planet gives more places, not more storms per coast.** Average temperate east coasts stay quiet there too, so map edges were not the main reason. Cool sea and land on the way are. Both hemispheres still have temperate sites with a typhoon in most years, many in autumn. Nothing beyond the edge of a partial planet can form a storm.

**Earth-like planets.** The same seeds at 100% with the [Earth-like planet](COMPATIBILITY.md) mod, alone (40% land) and with Planetsmith's sea level control at 30% (`pickle-y0dv187z`, rerun of one scenario after correcting its check in `pickle-9pdmbetk`). Coasts are grouped slightly more loosely than in the table above. Passages per year, cores in brackets:

| Planet | Land | 20–30° east | 30–36° east | 36–44° east | Coast tiles at 30–44° with a typhoon at least every 2 years |
|---|---:|---:|---:|---:|---:|
| 11-dev, normal | 65% | 0.51 (0.14) | 0.31 (0.09) | 0.46 (0.07) | 20% |
| 11-dev, Earth-like | 40% | 0.94 (0.43) | 0.47 (0.14) | 0.47 (0.06) | 37% |
| 11-dev, Earth-like and 30% | 30% | 1.20 (0.52) | 0.55 (0.12) | 0.45 (0.07) | 51% |
| parity, normal | 59% | 0.67 (0.17) | 0.28 (0.06) | 0.10 (0.02) | 18% |
| parity, Earth-like | 40% | 0.86 (0.28) | 0.33 (0.07) | 0.22 (0.03) | 34% |
| parity, Earth-like and 30% | 30% | 1.04 (0.38) | 0.43 (0.06) | 0.27 (0.05) | 30% |

Less land brings more typhoons to subtropical and temperate coasts. Storms at 36–44° stay mostly weak. The summer sea there averages about 22 °C whatever the land share, because Planetsmith sets open-sea temperature by latitude and models no warm currents along eastern coasts. West-facing coasts gain as much as east-facing ones at 30–44°. The best temperate site found is parity Earth-like tile `328429`, an island at 35.0° N with 43 passages and 19 cores in 20 years, 21 of them in autumn.

**Warmer planets.** Planetsmith's Global temperature dial (climate tuning on the world creation page, ±20 °C) shifts the whole planet before biomes are chosen. `.local/11g-typhoon/warm` replays the model on the two Earth-like 40% planets with that shift added to the saved temperatures. Unshifted, 97% and 98% of about 2,400 sampled tiles give the game's own counts. No warmer planet was generated. East-facing coasts, passages per year with cores in brackets:

| Planet, shift | 20–30° | 30–36° | 36–44° | 30–44° tiles with one at least every 2 years | Median temperate coast, winter / summer °C | Median tropical coast, summer °C |
|---|---:|---:|---:|---:|---:|---:|
| parity, 0 | 0.83 (0.28) | 0.43 (0.09) | 0.20 (0.02) | 33% | −1 / 23 | 34 |
| parity, +2 | 1.15 (0.48) | 0.66 (0.22) | 0.35 (0.05) | 43% | 1 / 25 | 36 |
| parity, +4 | 1.50 (0.66) | 0.87 (0.33) | 0.48 (0.09) | 48% | 3 / 27 | 38 |
| parity, +6 | 1.92 (0.87) | 1.20 (0.44) | 0.63 (0.14) | 52% | 5 / 29 | 40 |
| 11-dev, 0 | 0.97 (0.43) | 0.54 (0.18) | 0.50 (0.05) | 37% | −1 / 23 | 33 |
| 11-dev, +2 | 1.31 (0.65) | 0.72 (0.30) | 0.70 (0.18) | 57% | 1 / 25 | 35 |
| 11-dev, +4 | 1.72 (0.88) | 0.96 (0.42) | 0.94 (0.33) | 61% | 3 / 27 | 37 |
| 11-dev, +6 | 2.11 (1.13) | 1.21 (0.54) | 1.15 (0.47) | 67% | 5 / 29 | 39 |

One step of the game's own temperature setting adds 7 °C at the equator and 10 °C at the poles under Planetsmith and goes a little beyond the +6 row. Warmth also lengthens the season. Spring's share of storms rises from 6–11% to 15–19% at +4. West-facing coasts gain too.

**Dips and oceans.** At 22–38° latitude, the ocean share 15° east of the deepest dips against 15° west was 9% and 0% on 11-dev north, 46% and 24% on 11-dev south, 73% and 58% on parity south, but 20% and 27% on parity north. Planetsmith bends its belts partly by high ground and partly at random, so a dip often has sea to its east but not always.

**Autumn rain** on the same 16 moist east-coast tiles per belt as before, scheduled hours only:

| Absolute belt | Front starts | Typhoon arrivals | Ordinary wet hours | Shared | Extra | Combined wet share |
|---|---:|---:|---:|---:|---:|---:|
| 28–30° | 0 | 25 | 4092 | 0 | 375 | 3.88% |
| 30–32° | 1097 | 10 | 19330 | 1 | 152 | 16.91% |
| 32–40° | 1155 | 44 | 18869 | 86 | 554 | 16.86% |

Typhoons now add 0.1–0.5 points there, down from 1.6–2.3, because most of the earlier storms had crossed land. They do not soften the front edge at 30°. Retain Gate C tuning.
