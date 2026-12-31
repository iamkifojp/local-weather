# 6E · Workshop page and media

**31 December 2026 · Claude Code · Draft, awaiting owner approval.** Nothing captured yet. The live page is unchanged.

- [Draft page](../workshop/description-1.2.draft.en.txt), based on the [live page](../workshop/description.en.txt)
- [Draft update note](../workshop/update-1.2.0.draft.txt)

## Changes to the page

| | What |
|---|---|
| **Kept** | Opening, the chart guide, pinning, mountains, monsoons, plains, credits, other mods, AI note |
| **Moved up** | Storms due after landing, now the first thing under "Before you land" |
| **Added** | Moving weather, clouds and shadows, the sky panel, winter storms, wind damage and shelter, the typhoon eye, unusual planets, typhoon settings, 1.1 and 1.2 in saves, Real Earth |
| **Corrected** | "Several" tornadoes in a typhoon is now one or two. Darker storm sections of the bars are gone from the 1.2 chart |
| **Cut** | Coastal fog, Odyssey blizzards and torrential rain, the four presets, regional storms, the monsoon share of rainfall, the Earth-like planet link |

The cuts follow the code. [StormLooks](../../src/Climate/StormLooks.cs) never chooses fog, the game's blizzard or torrential rain. [ResolveStage](../../src/Climate/WeatherTransitions.cs) gives plain rain, gentle snow or hard snow, and dry hours are clear. A 1.2 blizzard is hard snow with strong wind and works without Odyssey. The [settings window](../../src/UI/WeatherSettingsWindow.cs) shows presets only for 1.1.

## The version note

The draft assumes new games start with 1.2. The mod still starts them with 1.1 and calls 1.2 "in testing". The owner decides at release. **The page is only true if 1.2 becomes the default.** Otherwise a new subscriber gets 1.1, with fog, presets and regional storms that the page no longer describes. In that case use this note and add back a short 1.1 section, trimming elsewhere, because the page is already close to Steam's 8,000 characters:

> [b]New in 1.2, still in testing:[/b] weather that moves across the whole planet. This page describes it. New games start with 1.1 weather, so before you begin, open Mod options, then Local Weather, and choose 1.2.

## GIFs on the page

Files are in `.local/showcase/gifs/`, matched to the live links by SHA-1.

| Live GIF | Shows | For 1.2 |
|---|---|---|
| 1 | Typhoon over the rice harvest | Keep. Filmed in 1.1 |
| 2 | Monsoon, wet and dry | Keep if its chart still matches the site in 1.2. Check first |
| 3 | Tornado at Flatiron | Keep. Filmed in 1.1 |
| 4 | Foggy coast, then inland seasons | **Remove.** 1.2 has no fog |
| 5 | Hunting for a landing site | **Replace with shot A.** The Weather tab has changed |
| 6 | Gravship leaving a typhoon | Keep. Filmed in 1.1 |

## Shot list

Four new GIFs, each 10 seconds, 640 × 360 and under 5 MB, with the same visual mods as before. Only storms the mod makes by itself, never wind or snow set by a test. Colonist names stay visible.

| | What the viewer sees | Where | Main risk |
|---|---|---|---|
| **A · Choosing a site** | Clouds over the globe. Click a pretty coast: "A strong typhoon will arrive about 2 days after landing". Click a cold coast: a winter storm with its L and fronts. Click a calm valley, pin it, done | Landing screen, `local-weather-11-dev`, 100% planet | Finding three good sites on one landing date |
| **B · The sky moves** | Sunny village. Cloud shadows slide over the garden, the sky panel changes, light rain starts | Quiet Hollow | Enough change within 10 seconds |
| **C · Winter storm** | Ring around the sun in the sky panel, the alert, the L and fronts on the world map, then the blizzard with Henry still playing horseshoes | Last Lantern | Many storms give no ring, and a full-strength blizzard may hide the people |
| **D · Wind damage** | Thin streaks of wind cross the exposed wall and it gives way. The houses behind the rock stand | Port Kestrel | A typhoon strong enough to break walls |

The last beat of A is the joke: the search ends at the dullest place on the planet.

**Saves.** The showcase colonies were saved in 1.1 on a planet generated at 50%, so they open with 1.1 weather. Use copies and switch them to 1.2. Their storm dates will change. If a site has no suitable storm, choose another site and rebuild the colony there on a 100% planet.

**Order**

1. Merge `main` into `showcase-capture`, which is 537 commits behind.
2. Search storm dates and sites by calculation, without the game.
3. One still for each shot, in a window. **Owner approves.**
4. One raw clip for each shot. **Owner approves.**
5. GIFs, then Chinese and Japanese versions for any with words, in 6B-3.

**Not planned.** `Preview.png` stays unless the owner wants its Weather tab clip renewed with shot A. The 1.1 video is not part of this list. The showcase notes last record its final edit and music as undecided, and it includes fog at Greyhaven.

## About.xml, after the page is approved

Shorten the in-game description to match the page. Remove the fog, preset and blizzard filter lines, also from [README](../../README.md), and add winter storms, wind damage, the typhoon settings, unusual planets and Real Earth. 6G changes the version number.

## In-game English to fix before translation

- `TurbineSpeedTip` ends with "Local speeds are still being calibrated". Calibration is finished.
- `NewWeatherTip` says "Site filters cannot search for its storms yet". They can find typhoon coasts, but not blizzards or heavy snow.
- "In testing" in three places, if the owner drops it at release.
