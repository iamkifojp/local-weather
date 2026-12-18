# Typhoon outlook · 11g-1

This is an internal trial. No production caller, setting, map effect, moving world object or public API has been added. The older Cyclone bit describes a possible tropical coast. It is **not** a filter for these tracks. Islands, inland tiles and temperate coasts can see a storm from another region.

## Query contract

Use `TileTyphoons.Between(tile, from, to)` on the game thread for a dated list whose warning or passage intersects the half-open absolute tick window. `TileTyphoons.Outlook(tile, tick)` returns the current passage or nearest warning. Call `pass.At(tick)` for the phase. A missing result means no forecast is available or nothing is due. The caller must check eligibility before promising clear weather. Query at calendar refresh or on demand, never per tick. The first lookup scans the surface once. A weak world key and climate array and track identities scope the source catalogue and up to 32 years of tracks. Projected lists are caller-owned.

A pass warns 12 hours before arrival. Outer bands occupy hours 0–5. Strength at least 0.4 gives a core from 5–10, otherwise rear rain starts at 5. Within one degree of the centre at strength 0.7 or above, an eye interrupts the core from 7–8. Rear bands end at 15, recovery at 18. Departure is exclusive. The strongest simultaneous passage wins, then lowest ID. A live passage precedes an upcoming warning. No cooldown. Local vetoes must leave these times intact.

## Trial choices for review

- In each hemisphere, choose the closest qualifying ocean tile to the centre of each 10° longitude by 6° belt cell in the 8–20° trades. Break ties by lower tile ID. Use Planetsmith's saved belt and half-precision winter and summer air temperatures over water. These are a proxy for ocean warmth.
- Sample the source's local seasonal phase at the midpoint of each absolute day. Require cooling, phase between −0.8 and 0.95, and interpolated temperature at least 26 °C. Daily chance scales from 0.875% at 26 °C to 3.5% at 29 °C. The existing stable generator uses a separate type byte, world seed, source cell and absolute day. The roll fixes genesis time, reach, width and peak. No target rolls.
- Measure distance in belt coordinates with longitude scaled by the cosine of each leg's mean latitude. The track moves west to 21°, turns at 29°, then curves east through 36° to 44°. Each leg takes six hours. Longitude wraps around the source. Nearest point determines the local clock. Strength falls quadratically across the 5–8° swath radius, by up to 30% down the track and up to 90% with continentality. Ignore strengths below 0.15. This models local exposure, not accumulated travel over land.

## Save decision for Claude and Gate E

Reconstruct notices from absolute dates on both sides of the year boundary. Display the warning again when queried. Nothing is issued or serialized. Disabling this reader requires no migration. This does not establish removal safety for later effects. Keep warnings separate from one-time flood or tornado actions. Before adding any persistence, demonstrate a duplicate that vanilla state cannot prevent, then review event and map IDs, effect flags, expiry, migration and removal on copies. The setting tooltip and Workshop copy still need the owner's removal caveat.

## Development evidence · 19 December 2026

[Windowed scenario](../Mod/Pickle/Features/typhoon-outlook.feature) and [steps](../tests/Pickle.Steps/TyphoonSteps.cs), run `pickle-_rx_y1yf` under `.local/11a/pickle`. [Development fixtures and load order](STORM_FIXTURES.md), all-dlcs, seed 5122, local-weather-11-dev 50%, Balanced. Years 2–21 gave 35 passages at river site 7 and zero at site 1. Save at first warning, reverse query order on reload, identical calendars. First arrival 12226830, source 206946, strength 0.875. Adjacent unloaded land shared its ID with different timing. The synthetic southern track checked seam, centre, eye, miss, inland attenuation, rollover and turn. Logs include unrelated mod metadata, pawn relation and shutdown allocation warnings.

First 16 moist east-ocean tiles per belt by ID, 320 site-autumns each. Hourly midpoints in the northern third and southern first quadrum. Count rain, foggy rain and wet thunder from the resolved ordinary calendar. Assume wet outer, core and rear hours. Add only previously dry hours, with no subtraction for eye or recovery. These are schedule estimates before vetoes, transitions and background weather.

| Absolute belt | Front starts | Typhoon arrivals | Ordinary wet hours | Shared wet hours | Extra wet hours | Combined wet share |
|---|---:|---:|---:|---:|---:|---:|
| 28–30° | 0 | 131 | 4092 | 66 | 1886 | 5.19% |
| 30–32° | 1097 | 149 | 19330 | 378 | 1871 | 18.40% |
| 32–40° | 1155 | 228 | 18869 | 755 | 2693 | 18.72% |

Typhoons add 1.64, 1.62 and 2.34 percentage points respectively. They cross the boundary smoothly in this sample but do little to soften the front cutoff. Retain Gate C tuning pending review. The samples are geographically clustered, not independent world estimates.
