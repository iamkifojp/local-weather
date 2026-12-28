# 4D · Clouds, shadows and wind-blown rain

Plan written 29 December 2026 by Claude Code. **Waiting for the owner's approval. No code before that.**

## Goal

Looking at the colony map alone, a player should be able to tell what kind of sky is overhead, which way it is moving, and which way the wind is driving the rain or snow. The owner asked for clearly visible cloud shadows after the [T2 trial](../../IMPLEMENTATION_PLAN.md#t2-owner-review).

**Not in 4D:** the HUD's own sky picture and tooltips (5A), typhoon eye and storm stages (5C), turbines and gusts (4F), fog, and any change to when or how much it rains. Light level stays the game's, so crops, solar panels and moods are unaffected.

## The clouds we show

This list comes first. The shadows follow from it. Every kind already exists in the weather model (`Low`, `Mid`, `High`, `Heaped`, `Dark`, `Depth`), so nothing new is rolled.

Hours are daytime hours at the Beijing twin over three years (2,121 in all). They show what is common at one dry inland place, not everywhere. Open sky takes the other 1,449.

| # | Cloud | What the player should think | Hours | Shadow on the ground | Strength |
|---|---|---|---|---|---|
| 1 | **Small heaps** (fair-weather puffs) | A nice day with passing clouds | 18 | **Yes.** Separate patches with fairly crisp edges and sun between them | Medium |
| 2 | **Growing towers** | A shower may be building | 5 | **Yes.** Fewer, larger and darker patches | Strong |
| 3 | **Broken low cloud** (scraps before or after a front) | Mixed sky, clearing or closing in | 216 | **Yes.** Broad patches with soft edges, more gaps when there is less cloud | Light to medium |
| 4 | **Grey layer** | Dull day | 30 | **No patches.** The whole map is evenly dull, with faint slow variation | Even, light |
| 5 | **Dark bank** | Rain is likely soon | 44 | **Yes, as a sheet.** Broad dark areas join up until the map is covered | Strong |
| 6 | **Full rain or snow cloud** | It is raining under a solid sky | 225 | **No patches.** Evenly dark, as now | Even, strong |
| 7 | **Broken rain cloud** (sunshower) | Rain, with the sun getting through | 78 | **Yes.** Moving sunny gaps in a dark sheet | Strong, with bright gaps |
| 8 | **Middle veil** | A front may be coming | 13 | **No patches.** Slightly paler light and softer object shadows | Even, faint |
| 9 | **High streaks and veil** | Fair now, change possible | 43 | **None.** Real high ice cloud barely shades the ground | None |
| 10 | **Typhoon cloud** | Serious storm | not at this place | **No patches.** Evenly very dark. Bands and the eye are 5C | Even, strongest |
| 11 | **Any cloud at night** | | | **None.** The map must stay readable | None |

Kinds 1, 2, 3, 5 and 7 cast moving shadows. The others change only the light over the whole map. Kinds blend into each other as the weather changes, so a sky never jumps from one row to another.

The table also shows that small heaps and towers are rare here, and broken low cloud is the common case. Broken low cloud must therefore look good, not only the textbook puffs.

## Phase gate · 29 December 2026

**Nothing is open.** 4C was reviewed, fixed and closed at `0e0c5e4`. The tree is clean and there are no open pull requests.

Status only:

- **Accepted:** 4A and 4B misses and memory readings. The 4C rain fade miss is recorded as harmless.
- **Deferred:** 4F, 5A, 5C, 6C, and cold cyclones after the mod.
- **Watch:** one unexplained 674 ms tick, not repeated.

## What was found

Read from RimWorld's decompiled drawing code and our own source. Nothing was launched.

| Fact | Effect on the plan |
|---|---|
| `ShadeSky` dulls the whole map evenly. No shadow is drawn on the ground | Patches replace part of that dulling. Added on top, cloudy days would become too dark, a fault already fixed once in T2 |
| The game draws rain, snow and fog as one large sheet over the map, sliding a repeating picture. An indoor mask hides them in rooms | Draw cloud shadow the same way, by copying the fog material with our own cloud picture. No custom shader |
| That mask also covers natural rock | Shadows may stop in a hard line at mountain edges, where most colonies are. Checked first, in 4D-1 |
| Rain always leans about 14° to the left, whatever the wind. Turning only the sliding direction may not turn the streaks drawn in the picture | Slant the sheet itself, so streaks and movement agree |
| One rain picture is shared by every colony, and each raining colony moves it | Only the colony on screen may set lean and speed |
| Gentle and hard snow share one material | Set both from the same rule |
| Clouds follow the region's wind and the ground has the local wind (4B) | Shadows use `WindFrom`. Rain and snow use `LocalFrom` and `LocalMs` |
| Wind direction is held for each hour and then jumps. Most hours turn under 5°, but one in a hundred turns over 30° | Turn smoothly between hours, the short way round |
| Typhoons pass on wind speed but no direction. A storm would drive its rain along with the ordinary wind | Add the storm wind's direction in 4D-2, turning the right way in each hemisphere |
| Middle and high cloud are set to zero at night, and mist is calculated but not passed to the game | Fine for shadows. Mist stays out of 4D |

## How it will behave

1. **Moving.** Shadows drift with the region's wind. At true speed they would cross the map in a second or two of play, so it is slowed. Start at 0.4 cells a second for each m/s, between 0.5 and 5 cells a second at normal game speed. They pause with the game and never jump when the wind changes.
2. **Coverage.** The share of ground in shadow follows the amount of low cloud. More cloud means wider patches and fewer gaps.
3. **Brightness.** Sunny gaps are brighter than now and shaded ground is darker, but the average stays where `ShadeSky` puts it.
4. **Before rain.** As a dark bank thickens, its patches join up and darken over the hours before rain that 4A already builds in.
5. **Dawn, dusk and night.** Shadows fade out as the sun gets low.
6. **Rain and snow.** They lean and move with the local wind, more in stronger wind. Rain leans at most 35°, or 50° in a typhoon. Snow drifts further than rain. In calm air both fall almost straight.
7. **When the game takes over.** While 4C reports `Yielding`, shadows fade out and rain returns to the game's own look. While `Held`, shadows continue.
8. **New weather off.** Nothing is drawn or changed, and 1.1 looks exactly as before.

All numbers are starting points for the owner to judge by eye.

## Steps

| Step | Work | Done when |
|---|---|---|
| **4D-1** Shadow look | One cloud picture and the shadow sheet, with fixed test skies for rows 1–8. One windowed launch at a mountain-edge colony, saving a screenshot of each row and one short raw clip | The rock edge and indoor questions are answered. **The owner approves the look before 4D-2** |
| **4D-2** Live weather | Pure rules from cloud to coverage, softness and strength. Smooth wind turning, typhoon wind direction, 4C authority | `Climate.Tests` passes with checks for the rules. Rain, snow, temperature and wind speed are unchanged from before |
| **4D-3** Rain and snow | Lean and speed from the local wind, for the colony on screen | Release builds have no warnings |
| **4D-4** Check in the game | One windowed scenario on two colonies: a building sky, sunshower, front, night, forced weather and switching off | All marks below pass. The owner sees the raw clips |

If the copied fog material cannot darken the ground, or stops badly at rock, 4D-1 tries our own map sheet with a standard transparent material and cells left out under roofs. If neither looks right, stop and report.

## Marks

| Check | Pass mark |
|---|---|
| Telling skies apart | In screenshots without the HUD, rows 1, 3, 4, 5 and 7 can be told apart. The owner decides |
| Average brightness | Shaded and sunny ground together stay within 3% of today's `ShadeSky` for the same hour |
| Direction | Shadow drift within 5° of `WindFrom`. Rain and snow lean to the correct side for `LocalFrom` |
| No jumps | At a change of hour, shadows move no more than in an ordinary frame, and lean changes by at most 1° a frame |
| Indoors | No cloud shadow in roofed rooms. No hard line at mountain edges that the owner objects to |
| Night and `Yielding` | No shadow drawn. Rain has its original lean |
| Two colonies | Switching between them shows each colony's own sky and lean |
| Gameplay | Sky glow identical with 4D on and off |
| Cost | At most 0.1 ms a frame and 1 µs a tick for each colony. 0 logged errors |
| Off | Clearing the new weather box removes everything and restores the game's rain and snow |

Testing stays within the project limits: `Climate.Tests` and the two launches above. No full suite.

## Owner decisions

1. **The cloud list and its shadows.** Approve the table, or change which kinds cast shadows and how strongly.
2. **Clouds on the world map.** The [27 December idea](../../IMPLEMENTATION_PLAN.md) was pencilled in for 4D. **Recommended: move it to 5D**, where the world map gets its storms and forecasts. It needs cloud for the whole planet, which has not been timed, and whether colonies may see distant cloud is still open. The alternative is a fifth step here, starting with a cost measurement.
3. **Blowing dust.** The 4B plan left drifting dust to 4D. **Recommended: leave it out for now**, because the new weather has no dust yet.

## Risks

- **Too busy.** Constant movement could tire the eye or hide small items. Strength is judged at normal zoom and fully zoomed out, and a checkbox to turn shadows off can join the settings in 6B.
- **Fast game speed.** Shadows move three times as fast at triple speed. The clip in 4D-1 includes it.
- **Repeating pattern.** One picture over a large map can look tiled. Two copies sliding at slightly different speeds hide this, as the game does for rain.
- **Other visual mods.** Mods that replace the rain picture may already lean it. If ours cannot read the material, it leaves rain alone.
