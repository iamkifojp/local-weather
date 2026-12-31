# 4D · Clouds, shadows and wind-blown rain

Plan written 29 December 2026 by Claude Code. **Approved by the owner on 29 December 2026**, with clouds on the world map moved to 5D and blowing dust left out. Dust storms came back in 4D-3b.

**Closed by the owner on 29 December 2026.** All steps are built and checked, and the owner approved the looks. Handoff to 4E in the [plan](../../IMPLEMENTATION_PLAN.md).

## Goal

Looking at the colony map alone, a player should be able to tell what kind of sky is overhead, which way it is moving, and which way the wind is driving the rain or snow. The owner asked for clearly visible cloud shadows after the [T2 trial](../../IMPLEMENTATION_PLAN.md#t2-owner-review).

**Not in 4D:** the HUD's own sky picture and tooltips (5A), typhoon eye and storm stages (5C), turbines and gusts (4F), fog, and any change to when or how much it rains. Light level stays the game's, so crops, solar panels and moods are unaffected.

## The clouds we show

Revised 29 December 2026 at the owner's direction, to use the ten official types from [NOAA](https://www.noaa.gov/jetstream/clouds/ten-basic-clouds). The shadows follow from the list.

| Level | Official type | Suggested low-tech name | In the sky | On the ground | Look |
|---|---|---|---|---|---|
| High | **Cirrus** | Mares' tails | Thin white threads | Normal sun | A |
| High | **Cirrocumulus** | Mackerel sky | Fine white ripples | Normal sun | A |
| High | **Cirrostratus** | Milky veil | Thin sheet, often a halo round the sun | Slightly paler. Things still cast shadows | A |
| Middle | **Altocumulus** | Sheep clouds | Rows of small rounded clouds | Hazy, with faint mottling | B |
| Middle | **Altostratus** | Watery sun | Grey sheet, sun as if through ground glass | Hazy overcast. Things cast no clear shadow | B |
| Middle | **Nimbostratus** | Rain blanket | Thick dark layer that hides the sun, with steady rain or snow | Evenly dark | E |
| Low | **Cumulus** | Heap clouds | Separate white mounds with flat bases | Distinct moving patches with sun between | C |
| Low | **Stratocumulus** | Rolling grey cloud | Patches and rolls with darker parts | Broad, soft, patterned patches with thin gaps | D |
| Low | **Stratus** | Low grey sheet | Even grey layer, sometimes drizzle | Evenly dull | E |
| Low | **Cumulonimbus** | Thunderhead | Towering storm cloud with a dark base | Very dark, with a clear edge as it arrives and leaves | F |

NOAA's page mentions shadows only for cirrostratus (things still cast them) and altostratus (they do not). The rest follow from its descriptions of thickness and shape. NOAA counts nimbostratus as a middle cloud and cumulonimbus as a low one, though both can reach higher.

**Typhoons** are not an eleventh type. Their cloud is mostly thick rain cloud and uses look F without gaps. **At night** no shadows are drawn, so the map stays readable.

### Can players tell them apart?

Not all ten from the ground alone, and they should not have to. The map has **six looks**, and the HUD names the type.

| Look | Clouds | What the player should notice |
|---|---|---|
| A · Clear light | Cirrus, cirrocumulus, cirrostratus | An ordinary sunny map |
| B · Hazy | Altocumulus, altostratus | Pale light, weak or missing shadows |
| C · Patches | Cumulus | Clear islands of shade drifting by |
| D · Patterned | Stratocumulus | Mostly shade, with moving gaps of sun |
| E · Dull | Stratus, nimbostratus | No sun anywhere. Nimbostratus is darker and brings rain or snow |
| F · Storm | Cumulonimbus | A dark edge sweeps in, then deep gloom |

A real thunderstorm cloud is far wider than a colony, so its shadow is not a shape on the map. Players see its edge arrive and leave. A little light still gets through.

Several types can be up at once, such as cirrostratus above cumulus. The lowest thick layer decides the look, and looks blend as the weather changes.

### What the weather model can tell apart today

Trial rules, run over 2,121 daytime hours at the dry Beijing twin (three years). An hour can count for more than one type.

| Type | Hours | Notes |
|---|---|---|
| Stratocumulus | 216 | The most common here, so look D matters most |
| Cumulonimbus | 145 | **Too many.** This rule catches ordinary heavy showers and must be stricter |
| Nimbostratus | 135 | Clear from steady rain or snow |
| Altocumulus / altostratus | 96 / 34 | Split only by how much middle cloud there is |
| Stratus | 74 | Split from stratocumulus only by how full the sky is |
| Cirrostratus / cirrus | 53 / 41 | Split only by how much high cloud there is |
| Cumulus | 46 | Half of them with a shower |
| Cirrocumulus | 0 | **The model cannot tell it apart.** It needs one small extra rule, such as thin high cloud breaking up |

### How each type is chosen

Owner direction, 29 December 2026: simple rules from the weather are enough, because most types are there for flavour. They change only the look and the name, never rain, temperature, wind or light level.

The model already works out moisture, pressure, rising air, daytime heating, ground temperature and wind at two heights for every hour. Moisture says whether there is cloud. **How the air rises** says which kind, so it matters more than temperature or pressure alone.

| Conditions | Type |
|---|---|
| Moist, heated ground, weak rise | Cumulus |
| Moist, heated ground, very strong rise and heavy rain | Cumulonimbus |
| Moist, gentle rise over a wide area, broken cover | Stratocumulus |
| Moist, gentle rise, full cover, light wind | Stratus |
| Wide steady rise with lasting rain or snow, usually low pressure or a front | Nimbostratus |
| Middle cloud, thick and even / thin or broken | Altostratus / altocumulus |
| High cloud, widespread / scattered | Cirrostratus / cirrus |
| Thin high cloud with strong upper wind, for a short time | Cirrocumulus |

The limits are set once from saved hours at a few different places, so that every type appears somewhere and cumulonimbus stays uncommon. No Earth scoring round is needed.

4D-2 adds one shared rule that names the cloud types for each hour. The shadows use it now, and the HUD uses the same rule in 5A, so the two can never disagree.

### Clear sky and variety

Owner direction, 29 December 2026: clear sky must be common, cloud must match the weather, and no type may fill a quadrum unless the weather calls for it.

The planet's average winds are seasonal, but moving highs, lows and fronts change the weather hour by hour. Trial rules over three years at ten places on the Earth test world already show this:

| Measure, daytime | Result |
|---|---|
| Clear sky | 64-74% at seven places, 49% in the tropics, 41% on an island, 14% on a very wet coast |
| Changes of cloud type | 1 to 2 a day at every place |
| Longest unbroken cloud type | 53 daylight hours of nimbostratus, on the wet coast |
| Longest clear spell | 111 daylight hours |
| Largest share of a quadrum | 69% for one cloud type, nimbostratus on the wet coast. 93% for clear sky |

4D-2 checks this again with the final rules at the same ten places.

### One sky for the planet and the colony

Owner direction, 29 December 2026: the cloud a tile gets must tie in with the cloud shown on the planet. This is a firm rule for 5D.

- Both are drawn from the same moving highs, lows, fronts and typhoons. Neither adds its own random variety.
- A colony under a front, a low or a typhoon on the planet view has that cloud in its own sky at the same hour, and a colony under open sky there has no wide cloud sheet.
- Small local heaps and showers are too fine to show from space. They may appear in a colony's sky without a mark on the planet.
- 5D checks this by comparing the planet's cloud at several colonies with `CloudTypes` for the same hours.

### Names in the HUD (5A)

- The HUD can list all ten types. Official names are the default, for industrial colonies and later.
- Neolithic and medieval colonies see the everyday names. The low-tech names above are suggestions for the owner to change.
- Chinese and Japanese have their own official names and folk names. Those are translated in 6B, not copied from English.

## Phase gate · 29 December 2026

**Nothing is open.** 4C was reviewed, fixed and closed at `46481d7`. The tree is clean and there are no open pull requests.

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

1. **Moving.** Shadows drift with the region's wind. At true speed they would cross the map in a second or two of play, so it is slowed. Start at 1 cell a second for each m/s, between 0.5 and 8 cells a second at normal game speed. (The first draft said 0.4, which is hard to see at the usual 2 m/s.) They pause with the game and never jump when the wind changes.
2. **Coverage.** The share of ground in shadow follows the amount of low cloud. More cloud means wider patches and fewer gaps.
3. **Brightness.** Sunny gaps are as bright as a clear day, and shaded ground is clearly darker.
4. **Before rain.** As cloud thickens, its gaps close and the map darkens over the hours before rain that 4A already builds in.
5. **Dawn, dusk and night.** Shadows fade out as the sun gets low.
6. **Rain and snow.** They lean and move with the local wind, more in stronger wind. Rain leans at most 35°, or 50° in a typhoon. Snow drifts further than rain. In calm air both fall almost straight.
7. **When the game takes over.** While 4C reports `Yielding`, shadows fade out and rain returns to the game's own look. While `Held`, shadows continue.
8. **New weather off.** Nothing is drawn or changed, and 1.1 looks exactly as before.

All numbers are starting points for the owner to judge by eye.

## Steps

| Step | Work | Done when |
|---|---|---|
| **4D-1** Shadow look | One cloud picture and the shadow sheet, with fixed test skies for looks A–F. One windowed launch at a mountain-edge colony, saving a screenshot of each look and one short raw clip | The rock edge and indoor questions are answered. **The owner approves the look before 4D-2** |
| **4D-2** Live weather | One shared rule that names the ten cloud types, then rules for coverage, softness and strength. Smooth wind turning, typhoon wind direction, 4C authority | `Climate.Tests` passes with checks for the rules. Rain, snow, temperature and wind speed are unchanged from before |
| **4D-3** Rain and snow | Lean and speed from the local wind, for the colony on screen | Release builds have no warnings |
| **4D-4** Check in the game | One windowed scenario on two colonies: a building sky, sunshower, front, night, forced weather and switching off | All marks below pass. The owner sees the raw clips |

If the copied fog material cannot darken the ground, or stops badly at rock, 4D-1 tries our own map sheet with a standard transparent material and cells left out under roofs. If neither looks right, stop and report.

## Marks

| Check | Pass mark |
|---|---|
| Telling skies apart | In screenshots without the HUD, the six looks can be told apart. The owner decides |
| Clear sky and variety | Clear sky at all ten places, and most common where rain is low. No cloud type fills over 70% of a quadrum's daylight, unless it is a rain cloud in a wet season |
| Weather match | Rain or snow only under nimbostratus, cumulus or cumulonimbus. Cumulonimbus only with heavy rain |
| Average brightness | Sunny gaps are never brighter than a clear day, and no patchy sky is darker on average than full rain cloud. (Changed before the first launch. The first draft kept the average within 3% of today, but that would make cumulus shadows too faint to see) |
| Direction | Shadow drift within 5° of `WindFrom`. Rain and snow lean to the correct side for `LocalFrom` |
| No jumps | At a change of hour, shadows move no more than in an ordinary frame, and lean changes by at most 1° a frame |
| Indoors | No cloud shadow in roofed rooms. No hard line at mountain edges that the owner objects to |
| Night and `Yielding` | No shadow drawn. Rain has its original lean |
| Two colonies | Switching between them shows each colony's own sky and lean |
| Gameplay | Sky glow identical with 4D on and off |
| Cost | At most 0.1 ms a frame and 1 µs a tick for each colony. 0 logged errors |
| Off | Clearing the new weather box removes everything and restores the game's rain and snow |

Testing stays within the project limits: `Climate.Tests` and the two launches above. No full suite.

## 4D-1 results · 29 December 2026

**Approved by the owner.** In this step the shadows only drew with a test sky.

- **Looks:** clear, patches, patterned, dull and storm are easy to tell apart. Hazy is subtle, mainly paler light with weaker object shadows.
- **Rooms and rock:** a roofed room gets no moving shadow and an open one does. At rock the shadow ends along the visible rock face, which looks natural.
- **Method:** the copied fog material works, so the fallback was not needed. It must have its `_TuningColor` and `_ColorScale` reset, or shadows come out about five times too faint.
- **Movement:** 12.7 cells in 4 s at 3.2 m/s, away from the wind, and three times that at triple speed.
- **Cost:** 0.1 to 0.4 microseconds a frame on the processor. Graphics card time was not measured. Working out a pattern takes 20 to 32 ms once, so 4D-2 should do it while loading.
- **Light level:** unchanged in every look. 0 logged errors.

Three windowed launches, not the one planned. All passed, and the pictures decided what came next:

| Run | Finding |
|---|---|
| `pickle-s7swi78_` | Shadows too faint, and the scene was built inside a mountain |
| `pickle-ijoxranu` | Strength right. Patterned looked like round discs, and storm left roofs and rock brighter than the ground |
| `pickle-drxi1lk_` | Both corrected. These are the pictures for the owner |

After the last run, only an unused comparison sheet was removed. The code was rebuilt but not launched again.

### After the owner's first look

- **Softer edges.** The owner found the shadows too sharp. The first blur then hid the difference between cumulus and stratocumulus, so it was about halved. The owner then asked for a little more. In cells, it is now 6 for cumulus, 5 for stratocumulus, 5 for hazy cloud and 11 for storms.
- **Lighter overall.** Every cloud takes away about a quarter less light than before.
- **Cumulus spaced out**, so it is not mistaken for stratocumulus. Cover went from 35% to 22%, then to 13% for more open sky, in fewer, separate heaps.
- **Gentle fade.** The owner found the shadows flat grey with feathered edges. Cumulus and stratocumulus now deepen all the way to the middle, so small pieces stay pale. Stratocumulus pieces under 250 cells peak at 37-54% of full shadow, and the largest clump at 97%.
- **Cumulonimbus contrast.** Its lighter areas are brighter again, and its darkest parts are unchanged.
- **No seams.** `Climate.Tests` checks that every sky joins itself on both sides. A clip with the join placed on the middle of the map shows no line. The pattern repeats every 256 cells, so maps larger than that show the same clouds twice.
- **Stratocumulus after a photo.** The owner asked for more blur and spacing, after a photo of broken stratocumulus. Even rows of rolls were tried first. It now has soft rolls that join into clumps or thin out to scraps, with wider openings, cover down from 70% to 54%, then 38%, and centres slightly darker than cumulus so the softer edges still show.
- **Nimbostratus has its own look**, darker than stratus. Test skies also allow for the grey RimWorld already gives rain.
- **Runs:** `pickle-qls9uag6` (rain clouds), `pickle-gut8j93x` (first blur), `pickle-xsn2z6bj` (less blur, large rolls), `pickle-8lgswaev` (small even rolls), `pickle-jtmen3c8` (stratocumulus after the photo) and `pickle-4fe3jfue` (lighter, cumulus spaced out) all passed with 0 logged errors.

| Cloud on flat desert | Darkest 5% of the view | Middle | Lightest 5% |
|---|---|---|---|
| Cumulus | 81% | 98% | 100% |
| Stratocumulus | 73% | 88% | 100% |
| Nimbostratus, raining | 75% | 77% | 86% |
| Cumulonimbus, before rain | 58% | 62% | 77% |

Brightness of the ground, with clear sky = 100%. Stratus was 83% in the valley.

**Flat ground:** `pickle-mj2ydai4` captured cumulus, stratocumulus, nimbostratus and cumulonimbus on a flat temperate forest and a flat desert (`cloud-biomes.feature`), with 0 logged errors. `pickle-g2sbb7k5` repeated it with the final settings above. Shadows darken both grounds by the same share.

Not tested: snowy ground, dusk, a second colony, or other visual mods.

## 4D-2 results · 29 December 2026

The owner approved the looks. The live weather now draws them.

- **Rules.** `CloudTypes` names the ten types and `CloudSky` picks the look, in three amounts for cumulus and stratocumulus. The HUD can use the same rules in 5A.
- **Changes of sky** take one game hour. A darker sky comes in the hour before its own, a lighter one in the hour after, so rain keeps its cloud. Checked every tick over 400 random hours: no jump.
- **Storm edge.** A cumulonimbus crosses the map as a dark edge, with the wind. The model's heavy storms always grow out of a cumulus shower, so at all ten places some rain falls before the edge arrives.
- **Wind.** Direction turns smoothly between hours. In still air shadows creep on the way they last went. Typhoons now give their direction: anticlockwise in the north, clockwise in the south, leaning 20 degrees in. `LocalFrom` has it too, for 4D-3.
- **When the game takes over,** shadows fade out over 300 ticks and fade back afterwards.
- **Unchanged.** Rain, snow, temperature, wind speeds and cover are bit for bit the same as before over three years at ten places. Glow is the same with the hooks on and off.

| Daylight over three years at ten places | Result |
|---|---|
| Clear sky | Most common at eight. The exceptions are a very wet coast (14%) and a tropical island (41%, against 46% cumulus) |
| Changes of type | 1.0 to 2.1 a day |
| Largest share of a quadrum | 69% nimbostratus, on the wet coast. No other type passes 55% |
| Cumulonimbus | 0-2% outside the wet tropics, 5% on the island, 9% in the tropics. Only with at least 12 mm an hour |
| Rain or snow without a rain cloud | 0 hours |
| All ten types | Each appears somewhere. Cirrocumulus is the rarest, at up to 0.3% |

**In the game:** `pickle-8ntwb3os` passed 1/1 with 0 logged errors (`cloud-live.feature`), windowed. It filmed a real storm and a morning of growing cumulus, and checked drift (0.0 degrees from the wind), still air, glow, fading, two colonies and switching off. Drawing takes 0.001 ms a frame. Graphics card time was not measured.

**Launches:** seven. `pickle-w9okldjt`, `pickle-6taulkth` and `pickle-u5icw137` failed on mistakes in the test. `pickle-k8dw3456` found shadows frozen in still air. `pickle-rttvssrj` and `pickle-pubclrzf` found the storm edge too slow (0.24 and 0.27 ms a frame), because it was repainted every frame. It is now painted once and slides. `Climate.Tests` 13,820 passed, 0 failed.

**Memory:** the new weather kept 98 to 108 MiB in these runs. Runs from 4A to 4C, before any cloud code, ranged from 94 to 107 (one early run 136), so this is ordinary variation between runs. (Corrected on 29 December. The first version of this note said "94 to 100 before".)

Not tested in the game: a typhoon's sky and wind direction (checked by calculation only), snow, dusk, save and reload, other visual mods.

## 4D-3 results · 29 December 2026

Rain and snow now slant with the wind on the ground at the colony on screen (`LocalMs`, `LocalFrom`). Approved with the whole of 4D.

- **How.** The whole sheet is turned, so the streaks and their movement agree. Only the game's normal rain, light snow and heavy snow are touched, which are the only ones the new weather uses.
- **Amount.** Rain leans at most 35 degrees, rising to 50 as the wind goes from 12 to 20 m/s. Snow leans at most 60. A north wind speeds the fall down the screen and a south wind slows it. Changes are at most 1 degree a frame.
- **When the game takes over,** its own fixed slant comes back over about 50 frames.
- **Several colonies** share one picture. Only the colony on screen moves it now. Not yet tested with rain at two colonies.

Measured from the filmed frames on the stormy coast (degrees from straight down, positive to the east):

| Hour | Wind | Wanted | Streaks | Movement |
|---|---|---|---|---|
| Rain, calm | 0.5 m/s | 0 | -1.5 | 0 |
| Rain | 12.8 m/s from the west | 35 | 35 | 35 |
| Typhoon rain | 22.0 m/s from the east | -50 | -50.5 | -50 |
| Light snow, light wind | 1.9 m/s | -9 | - | 0 (flakes move too slowly to measure closely) |
| Light snow, gale | 18.9 m/s from the south-west | 60 | - | 63 |

The game moves its rain at 14 degrees, but the streaks in its picture lean 9.5. Ours moves along the streaks. Light snow has tiny, faint flakes, as in the game, so its slant is hard to see.

**Checks:** `Climate.Tests` 13,820 passed, 0 failed. `pickle-870x3uym` passed 1/1 with 0 logged errors (`falling-wind.feature`), windowed. Drawing takes 0.0004 ms. Five launches: `pickle-p2fgcz6k` and `pickle-s9y7s9u9` failed on mistakes in the test, `pickle-4ite3wbd` ran an old test build, and `pickle-w7z3bu90` passed but showed the 4.5 degree mismatch, since fixed.

## 4D-3b results · 1.1's storm looks · 29 December 2026

The owner asked whether 1.1's rain, thunderstorm, dust, dry lightning and snow looks are used here. **None were.** The new weather only asked for clear, rain, light snow or heavy snow, and it switched 1.1's looks off. No later step had thunder in it. All of them are now connected. Approved with the whole of 4D.

One rule, [`StormLooks`](../../src/Climate/StormLooks.cs), picks both the game's weather and the look. The amount and hours of rain and snow are unchanged. Hours a year are for the ten saved places (a year has 1,440 hours).

| Look | When | Hours a year |
|---|---|---|
| Thunderstorm | Rain of 8 mm/h or more from a tall heaped cloud | Beijing twin 7, interior 24, tropics about 100 |
| Squall | The same with a region wind of 5 m/s or more | Island 11 |
| Monsoon | 4 mm/h or more where the monsoon is strong | 166 to 264 at two monsoon places |
| Coastal rain | Rain from layered cloud near the sea, 25 degrees or more from the equator | Coast 480 |
| Typhoon | Rain inside a typhoon. Lightning from 17 m/s | Coast 13 |
| Light and heavy snow | Heavy from 2 mm/h (was 6) | 18 to 201 |
| Whiteout | Heavy snow with 6 m/s or more on the ground | Coast 19, slopes 1 to 3 |
| Dust storm | Dry place, 10 C or more, 6 to 11 m/s on the ground. The drier, the less wind | Desert 9 |
| Dry lightning | Dry place, 15 C or more, a tower that does not rain | Desert 19 |

- **Cloud and thunder agree.** Outside typhoons, lightning needs a cumulonimbus. Its limit fell from 12 to 8 mm/h, because the Beijing twin had under one such hour a year. A dry tower also counts.
- **Fades.** Looks blend over the hour around each change. They go when the game takes the weather over or rain is banned.
- **Wind.** Extra rain and snow lean like the rest. Dust and storm cloud blow with the wind.
- **Snow.** The game's flakes are too small to see at normal zoom, so ours are drawn 1.6 to 2.2 times as large, and heavy snow has one more layer. 1.1 itself is unchanged.
- **Object shadows.** 1.1's dark shadow tint gave hard shadows under thick cloud, so the new weather leaves it out.
- **New colonies** get no lightning or heavy snow for 8 days, as before. A typhoon's snow stays heavy. Sandstorms need Odyssey.
- **Settings.** 1.1's checkboxes for storm colours, dimming and heavier thunder rain apply.

**Effects on play, to balance in 4F:** lightning can start fires. Sandstorms and thunderstorms slow walking to 80% and raise the wind. Heavy snow slows walking to 80% and settles faster. Storm dimming lowers light for crops and solar panels, as in 1.1.

**Checks:** `Climate.Tests` 13,820 passed, 0 failed, with new checks of every situation and every fade. `pickle-u8egaauh` passed 1/1 with 0 logged errors (`storm-looks.feature`), windowed, nine looks on real hours, at most 0.0011 ms added a frame. `atmosphere-authority` (`pickle-3o9h4xkr`) and `falling-wind` (`pickle-phmrlndc`) still pass. Six launches: `pickle-_gnp46y6`, `pickle-y_id7ixt` and `pickle-cfg2l1ks` failed because the test looked for hours those colonies did not have, or snow above 1 C.

**Not tested in the game:** squalls, the extreme desert's orange sandstorm, looks at night, fades over a real change of weather, the player's checkboxes one at a time. Not used: the game's blizzard, torrential rain and foggy rain.

**Memory** ranged from 98.6 to 112.6 MiB, the most since the first 4A runs. The looks are not part of what that figure measures when the box is ticked, but it stays on watch.

### After the owner's first look · 29 December 2026

- **Rain colours.** The owner found the rain looks too dark and coastal rain too green. `StormLooks.Lighten` halves their tint in the new weather only, and coastal rain is grey. Brightness against the same scene without storm colours: coastal rain 77 to 96%, monsoon 66 to 88%, thunderstorm 62 to 86%, typhoon 56 to 90%. The typhoon's own scene is darker to begin with, because its cloud is.
- **Still snow.** The owner saw that the larger flakes did not fall. The clip was at fault: our layers move when a frame is drawn, and the game was paused between ticks. It is now filmed running, and the test fails if our rain or snow stands still. This also showed that at high game speed our layers moved once a frame while the game's moved every tick. They now keep up in the new weather. High speed itself was not filmed.
- **Checks:** `Climate.Tests` 13,820 passed. `pickle-7ugnweij` passed 1/1, 0 logged errors, one launch.
- **Rain levels.** Ordinary rain looked the same at any strength. See the next section.

### Rain levels, coast and dry lightning · 29 December 2026

- **Dry lightning** looked flat, because its cloud layer was faint and even. The owner saw a uniformly dark scene. It now has large drifting cloud shadows with gaps and half the tint. They move as in a 7 m/s wind at least, or they would hang still in calm desert air. **Owner approved.**
- **Coastal rain** is slightly green again, well under half of 1.1's. 94% of the brightness without storm colours. **Owner approved.**
- **Rain levels**, looks only: light under 2.5 mm/h as a drizzle of the game's small streaks alone, normal, and heavy over 8 mm/h with two extra layers and no lightning. They fade into each other. Streaks cover 5.2, 9.6 and 12.1% of the picture, 5.7% in light coastal rain and 5.9% halfway from light to normal. Thunderstorms, monsoon and typhoons keep their own rain. Light rain also applies on the coast.
- **One layer alone.** The game adds two pictures of streaks, small and large. The owner found both at half strength too busy and suggested one layer with a blank for the other. The blank must be white and clear. The game's own clear picture is black, which darkens the other streaks until they cannot be seen, and led to a wrong note here that neither layer shows alone. The owner chose the small streaks for a drizzle.
- **The test had passed both times**, because it checked settings. `rain-levels.feature` now measures streaks in the picture.
- **Checks:** `Climate.Tests` 13,820 passed, before the drizzle, which changed only drawing. `pickle-dk2psdzk` (final rain levels and coast) passed 1/1. `pickle-_kmu5m3n` (all looks, before the final light and heavy rain) passed 1/1. 0 logged errors. Seven launches in all, with `pickle-bkaum_z3`, `pickle-nu80md7m` and the comparisons `pickle-ryd_1iec`, `pickle-pgri6tw3` and `pickle-0vijyshs`.

## 4D-4 results · 29 December 2026

`cloud-final.feature`, `pickle-u0vp08bj`: 1/1 passed, windowed, 0 logged errors. A tropical colony, the stormy coast and the Beijing twin in one game. Approved by the owner.

- **Whole storms.** One opens as a drizzle (mm: 1.0, 1.9, 2.4, 2.7, 2.8, 2.9, 6.1, then thunder up to 15.4) and stops at 6.2. One opens as normal rain (3.9, 6.5, 8.3, thunder up to 10.6) and thins out at 1.8. In 25 ticks the looks change by at most 3% of a rain layer, .7% of the rain and .5% of the tint.
- **How rain begins and ends is left to the model.** The owner does not want every rain to open or close with a drizzle. Of 125 spells with thunder in three years at ten places, 1 in 100 opens at full strength and 37 have drizzle and normal rain on both sides. No code was changed for this.
- **Skies.** Sunshower, a front arriving, late sun, night without shadows, rain before dawn.
- **Two raining colonies**, switched back and forth: each keeps its own lean (-13.8 and 29.2 degrees, both exact), rain and sky.
- **Forced rain** gives the game its own rain, lean and light back, and ours returns after it.
- **Reload** in a thunderstorm: same weather, layers, tint and sky. **Switching off** removes the hooks.
- **Launches:** three. `pickle-5inl6swd` failed because the test's colony had no storm of the wanted length, and `pickle-rqc580w1` because the test drew no frames while the shadows should fade.
- **Memory** 100.0 MiB, inside the mark this time.

**Not seen in the game:** the shadows' fade at dusk itself (light between 30 and 60%), squalls, the extreme desert's orange sandstorm, looks at high game speed, other visual mods.

## Owner decisions

1. **The cloud list and its shadows.** Approve the ten types, the six looks and the low-tech names, or change them.
2. **Clouds on the world map.** The [27 December idea](../../IMPLEMENTATION_PLAN.md) was pencilled in for 4D. **Recommended: move it to 5D**, where the world map gets its storms and forecasts. It needs cloud for the whole planet, which has not been timed, and whether colonies may see distant cloud is still open. The alternative is a fifth step here, starting with a cost measurement.
3. **Blowing dust.** *Reversed on 29 December 2026: dust storms are back, see 4D-3b.* The 4B plan left drifting dust to 4D. **Recommended: leave it out for now**, because the new weather has no dust yet.

## Risks

- **Too busy.** Constant movement could tire the eye or hide small items. Strength is judged at normal zoom and fully zoomed out, and a checkbox to turn shadows off can join the settings in 6B.
- **Fast game speed.** Shadows move three times as fast at triple speed. The clip in 4D-1 includes it.
- **Repeating pattern.** One picture over a large map can look tiled. Two copies sliding at slightly different speeds hide this, as the game does for rain.
- **Other visual mods.** Mods that replace the rain picture may already lean it. If ours cannot read the material, it leaves rain alone.
