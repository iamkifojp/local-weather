# Typhoon outlook · 11g-1

This is an internal trial. No production caller, setting, map effect, moving world object or public API has been added. The older Cyclone bit describes a possible tropical coast. It is **not** a filter for these tracks. Islands, inland tiles and temperate coasts can see a storm from another region.

## Query contract

Use `TileTyphoons.Between(tile, from, to)` on the game thread for a dated list whose warning or passage intersects the half-open absolute tick window. `TileTyphoons.Outlook(tile, tick)` returns the current passage and the next warned passage separately, so neither hides the other. Call `pass.At(tick)` for the phase. A missing result means no forecast is available or nothing is due. The caller must check eligibility before promising clear weather. Query at calendar refresh or on demand, never per tick. The first lookup scans the surface once. A weak world key and climate array and track identities scope the source catalogue and up to 32 years of tracks. Projected lists are caller-owned.

A pass warns 12 hours before arrival. Outer bands occupy hours 0–5. Strength at least 0.4 gives a core from 5–10, otherwise rear rain starts at 5. Within one degree of the centre at strength 0.7 or above, an eye interrupts the core from 7–8. Rear bands end at 15, recovery at 18. Departure is exclusive. When passages overlap, the heaviest stage is current (core or eye, then outer or rear bands, then recovery), then the stronger storm, then the lowest ID. No cooldown. Local vetoes must leave these times intact.

## Model · owner direction · 19 December 2026

The owner asked for storms seeded by warm low-latitude sea, strengthened or weakened by what they cross, losing a share of their strength on every land tile, with temperature and not season deciding when they start. All numbers are trial values.

- **Formation.** In each hemisphere, take the ocean tile closest to the centre of each 10° longitude by 6° belt cell in the 8–20° trades (ties to the lower ID). Planetsmith's saved winter and summer air temperatures over water stand in for the sea, delayed by seven days. At 26 °C or above, the daily chance rises from 0.6% to 2.4% at 32 °C. There is no season rule, so a warm spring sea can start early and a planet without seasons can have storms all year. Moisture is not used: Planetsmith treats open water as unlimited.
- **Path.** West to 21°, poleward to 29°, then curving back east through 36° to 44°, turning 2–20° west of the source. Both hemispheres curve poleward, which is where spin is accounted for. The full path takes a day. Land weakens a storm but does not steer it.
- **Over sea.** Strength moves towards a limit set by the sea below it (40% of the storm's own maximum at 26 °C, all of it at 32 °C). Below 26 °C it fades, faster over colder water.
- **Over land.** Each tile crossed takes 7%. A tile is about 0.29° (32 km), so about 48% is left after 10 tiles and 23% after 20. One scan of the world fills a 1° grid of land share and sea temperature. Coast cells lose in proportion to their land.
- **End.** A storm stops where its strength falls below 0.15, so strength decides how far it travels.
- **At a tile.** Strength falls quadratically across the 5–8° swath, then by up to 35% with continentality for land between the centre and the tile.

## Save decision for Claude and Gate E

Reconstruct notices from absolute dates on both sides of the year boundary. Display the warning again when queried. Nothing is issued or serialized. Disabling this reader requires no migration. This does not establish removal safety for later effects. Keep warnings separate from one-time flood or tornado actions. Before adding any persistence, demonstrate a duplicate that vanilla state cannot prevent, then review event and map IDs, effect flags, expiry, migration and removal on copies. The setting tooltip and Workshop copy still need the owner's removal caveat.

## Development evidence · 19 December 2026

[Windowed scenario](../Mod/Pickle/Features/typhoon-outlook.feature) and [steps](../tests/Pickle.Steps/TyphoonSteps.cs), run `pickle-gymcb3k2` under `.local/11a/pickle`, 1/1. [Development fixtures and load order](STORM_FIXTURES.md), all-dlcs, seed 5122. Years 2–21 gave 44 passages at river site 7 and none at site 1, unchanged after a reload. The synthetic checks cover the seam, a near miss, recurvature, stage boundaries, land and cool-sea loss, an island, formation by temperature alone, and overlapping storms. The first 20-year query took 27 ms and a later outlook 0.005 ms, one sample.

**Three-world replay.** One read-only probe (`pickle-ld4gbkpo`) saved every tile's position, sea temperature and continentality. `.local/11g-typhoon/go.sh` replays the model code over them and reproduces the site 7 count and first arrival. Passages per year, cores in brackets, over 20 years:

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

**Temperate east coasts are quiet on these worlds.** The development planet is nearly one supercontinent and the two 30% planets end 20–30° east of their land, so few storms can arrive over sea. Storms that would have crossed a continent now die. Nothing beyond the edge of a partial planet can form a storm.

**Autumn rain** on the same 16 moist east-coast tiles per belt as before, scheduled hours only:

| Absolute belt | Front starts | Typhoon arrivals | Ordinary wet hours | Shared | Extra | Combined wet share |
|---|---:|---:|---:|---:|---:|---:|
| 28–30° | 0 | 13 | 4092 | 0 | 195 | 3.72% |
| 30–32° | 1097 | 8 | 19330 | 0 | 125 | 16.89% |
| 32–40° | 1155 | 40 | 18869 | 84 | 507 | 16.82% |

Typhoons now add 0.1–0.4 points there, down from 1.6–2.3, because most of the earlier storms had crossed land. They do not soften the front edge at 30°. Retain Gate C tuning.
