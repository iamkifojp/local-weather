# 6E · Workshop page and media

**31 December 2026 · Claude Code · Page, GIFs and turbine picture approved by the owner.** The live page is unchanged. 1.2 is the default for new games. The first draft is in commit `20e5646`.

- [Draft page](../workshop/description-1.2.draft.en.txt)
- [Japanese](../workshop/description-1.2.draft.ja.txt) and [Chinese](../workshop/description-1.2.draft.zh-Hans.txt) pages
- [Draft update note](../workshop/update-1.2.0.draft.txt)

## Owner direction, 31 December 2026

Lead with what is new: the wind and cloud simulation, fronts, typhoons that act on their own, wind damage and winter storms. Highlight the Sky Panel and cloud shadows. **Most important: wind direction and speed matter for turbines, and a location can now shape a whole game.** Point players who want a challenge to Realistic settings in difficult places. No story. Henry may appear here and there.

**Third draft, same day.** The owner asked for the tone of a WMO or NOAA climate report, the header "Challenges in the mod" with turbine speed and direction covered there only, and more on winds made from each planet's own land and sea, then how the mod fits its calculations to the planet. The gravship clip is dropped.

**Fourth draft, same day.** Planetsmith named at the top. Two wind maps, one Earth-like and one Real Earth. The cloud section is now about the colony screen: shadows, and how the Sky Panel works. Steam does not allow the same link twice (owner), so Planetsmith is linked only under "Before you subscribe". No mention of clouds from orbit, since players would expect them on a gravship. Header "Challenges for you in Local Weather". Winter storms named as bomb cyclones: the median fastest deepening is 22.7 hPa in 24 hours ([W1](w1-winter-cyclones.md)), about the usual limit for that name. Map and colony pictures for winter storms and typhoons. A note that site searches are estimates.

The page is new apart from the subscribe section, credits and other mods. The old opening, chart guide, monsoon, plains and "How it works" are gone. GIFs 1 to 6 all go.

## Decisions

1. **Turbine wind speed starts on Balanced. Decided and done.** New settings, and settings files without a stored speed, use Balanced. A stored choice is kept, so a test profile that already saved Vanilla stays on Vanilla. This replaces the [4F](4f-gameplay.md) default. The average site makes about 1,280 W and mountain sites about 590 W, before direction ([6C-6](6c6-final-values.md#1-turbines)).
2. **1.2 is the default for new games. Decided and done, 31 December 2026.** Also for players updating from 1.1, whose settings files have no stored choice. A stored choice is kept. Saves without a recorded model stay on 1.1, including a save that adds the mod later.
3. **Clouds behind a ship in orbit. Dropped.** RimWorld already draws its own clouds there, so our clouds would not stand out. No code change. Ours still show on the world map from orbit.

## Realistic is hard

On `11-dev`, 94% of 600 sites were rated poor for Realistic turbines, averaging 136 W, and all mountain sites were poor ([6C-6](6c6-final-values.md#1-turbines)). The page says so in plain words, so nobody takes a dead turbine for a bug.

## Media

Eight pictures or clips to capture and two wind maps. D1 with D2, and E1 with E2, are joined side by side, so the page has ten captures in eight images. That also keeps it about 100 characters under Steam's limit of 8,000 with real image links. Clips run up to 10 seconds, 640 × 360, about 5 MB each. Real weather only, never wind, snow or damage set by a test. The camera may be staged.

| | Shows | Where | Main risk |
|---|---|---|---|
| **A · Planet**, clip | The whole globe with time running: cloud banks move and typhoons turn | World map, 100% planet. The landing screen shows it too, but time stands still there | Clouds change once a game hour, so the motion must be sped up smoothly |
| **B1, B2 · Wind maps** | Four winter days on an Earth-like planet and on Real Earth | **Trials made**, see below | GIF size |
| **C1 · Cloud shadows**, clip | Shadows cross the fields as a front arrives, with the Sky Panel in view | Quiet Hollow, or a site with a front due | Enough change in 10 seconds |
| **C2 · Sky Panel**, still | Real panels side by side: clear, high cloud, rain, snow, night, storm warning | Cropped from the other shots where possible | Needs varied weather |
| **D1 · Winter storm map**, still | The L, with a front reaching the colony | Last Lantern | The front must be at the colony at the same hour as D2. Joined side by side, so the Sky Panel needs an enlarged inset to be readable |
| **D2 · Blizzard**, still | The blizzard, with the warning in the Sky Panel | Last Lantern | Snow may hide the people |
| **E1 · Typhoon map**, still | The typhoon's circle and track reaching the colony | Port Kestrel | As D1 |
| **E2 · Typhoon damage**, clip | Wind streaks cross an exposed wall, it breaks, and the sheltered house stands. The Sky Panel shows the typhoon | Port Kestrel | Needs a real typhoon of at least 43 m/s for walls on Balanced |
| **F · Turbines**, clip | Placing a turbine with the wind banner, then two turbines side by side, one facing the wind and one across it, with their power | Windy coast | Both must have clear wind paths |

Winter storms rarely blow hard enough to break anything. The strongest at 18 Earth cities was 23 m/s ([W3](w3-in-the-game.md#earth-cities-20-years)). So the damage clip uses a typhoon.

The showcase colonies were saved in 1.1 on a half-generated planet. Use copies switched to 1.2, or rebuild them on a full planet if no suitable storm comes.

### Wind map trials

In `.local/atmosphere/6e/windmap/`: `earthlike/` and `real/`, each with `winter-wide.mp4` and `summer-wide.mp4`, 10 seconds. `Program.cs` reads the game's own climate code, and `draw.py` draws it.

- **Earth-like** is the test planet `11-dev-earth30`. **Real Earth** is `real.bin` with the sea table the mod ships.
- 100 hours from hour 4,032 (Earth-like) and 4,050 (Real Earth) in winter, 3,534 and 3,570 in summer. Surface wind from highs, lows, winter storms and typhoons, combined as the game does. Shelter from hills is left out.
- The hours were chosen for the most storms, among those without the [equator spikes](#open-strong-everyday-wind-near-the-equator).
- **Not a screen in the game.** The caption says the maps are drawn from the mod's data.
- **Northern winter for both**, so they can be compared. On Real Earth it shows the trade winds, the southern westerlies and the north-easterly monsoon over the Arabian Sea, Bay of Bengal and South China Sea. In summer the monsoon turns south-westerly over the first two, but far weaker than the real one, so the page does not call the model accurate.

**6H is merged**, so B2 and the Real Earth line stay. B2 is drawn from `real.bin` with the mod's own sea table.

### Open: strong everyday wind near the equator

Found while making the maps. Outside typhoons, the wind over open sea near the equator can pass 20 m/s and peaks at 37 to 38. Two years at 5° spacing:

| | Sea, 0–5° | Sea, 7.5–12.5° | Land, 0–12.5° |
|---|---:|---:|---:|
| `11-dev`, hours over 20 m/s | 0.34% | 0.27% | 0.005% or less |
| Real Earth, same | 0.48% | 0.36% | 0.005% or less |

**Coasts feel it a little.** Raw wind at about 650 coastal land tiles within 12.5° of the equator, before shelter, passes 20 m/s in 0.02% of hours on `11-dev` and 0.09% on Real Earth, up to 31 and 35 m/s. The land column above counts mostly-land cells only.

Winter storms are not the cause: with them off (33 and 32 of them, then none) the figures are identical. The cause is not known. It cannot break anything by itself, because `TyphoonWindDamage` needs a typhoon or winter storm at the colony. Turbines and the panel's wind icon do follow it. The wind model is accepted and frozen, so nothing was changed. **Deferred by the owner, 31 December 2026,** until after 1.2.

### Order

1. Merge `main` into `showcase-capture`, which is over 530 commits behind.
2. Search storm dates and sites by calculation, without the game.
3. One windowed still for each shot in the game. **Owner approves.**
4. One raw clip for each shot. **Owner approves.**
5. GIFs, then Chinese and Japanese versions of any with words, in 6B-3.

`Preview.png` was replaced on 31 December 2026, see [below](#new-preview-31-december-2026). The 1.1 video is not part of this list. The showcase notes last record its final edit and music as undecided, and it includes fog at Greyhaven.

## What 1.2 no longer has

[StormLooks](../../src/Climate/StormLooks.cs) and [ResolveStage](../../src/Climate/WeatherTransitions.cs) never choose fog, foggy rain, torrential rain or the game's blizzard. A 1.2 blizzard is hard snow with strong wind and works without Odyssey. Presets apply only to 1.1. The page and update note follow this.

## About.xml, after the page is approved

**Done.** The description and [README](../../README.md) follow the page. Fog, presets, blizzard searches and typhoon tracking from orbit are gone. The last was not confirmed for 1.2. 6G changes the version number.

## In-game English to fix before translation

- `TurbineSpeedTip` said speeds were still being calibrated. Removed in all three languages.
- `NewWeatherTip` said site filters could not search for 1.2 storms. **Fixed in English.** Chinese and Japanese follow in 6B-3, done.
- "In testing" is **removed** from the settings and the letter for 1.1 players.

## First stills, 31 December 2026

Taken in a windowed game from copies of the 1.1 colonies, running 1.2 weather with real storms. Waiting for the owner's approval.

| Shot | Colony | Hour | Notes |
|---|---|---:|---|
| A | Planet | 3592 | Two typhoons in view, settlement icons hidden for the picture |
| C1 | Flatiron | 4762.5 | A cloud edge over the fields, light wind. Replaces Quiet Hollow, where two searches found no suitable hour |
| C2 | Several | | Six real panels: fair, high cloud, night, thunderstorm, winter storm, typhoon |
| D | Last Lantern | 6107.6 | Snow, -37 C, the front beside the colony |
| E | Port Kestrel | about 2962 | Copy of the colony moved about 450 km to a coast that a 62 m/s typhoon crosses. Its own coast stays below 17 m/s in 60 years |
| F | Flatiron | 7404.5 | 10.3 m/s from the west: 3,450 W facing the wind, 1,757 W across it |

**E uses Realistic wind damage.** On Balanced the same storm cracked walls but broke none. On Realistic it broke seven of the walls listed and took constructed roof from 530 to 289 cells. The caption must say Realistic.

### People in the clips (owner, 31 December 2026)

Everyone in view must be doing something sensible. Check each person's job before and during a take, and reject a take with anyone standing idle.

| Clip | Activity |
|---|---|
| C1 | Henry and others harvest and haul the crop while the shadow crosses |
| D2 | Luge carries firewood home, Henry plays horseshoes |
| E2 | People haul rice in or run for shelter. Nobody stands in the kitchen |
| F | Henry builds the turbine, others work the fields |

## Raw clips, 31 December 2026

Filmed inside the game in a window, frame by frame, at 1920 x 1080 and 30 frames a second. Raw files stay in ignored local storage. **Awaiting the owner's approval. No GIFs made yet.**

| Clip | Length | Shows |
|---|---:|---|
| A | 8.9 s | Three days of clouds from hour 3556, 8 hours a second, two typhoons. Day and night off |
| C | 9.8 s | Flatiron, hour 4762.28. A shadow crosses the fields during the harvest |
| D | 9.8 s | Last Lantern. Luge brings firewood, Henry plays horseshoes |
| E | 9.8 s | Port Kestrel (moved copy), **Realistic** damage. Rice hauled in while walls and roofs go. The caption must name the setting |
| F | 15 s | Flatiron. Placing a turbine, Henry building it, then 1,735-1,744 W across the wind and 3,450 W facing it |

- **Checked:** each final take passed 1/1. Nobody in view was idle at any logged check. People facing the wrong way appeared only on the first frame, which is trimmed.
- **Facing fault (owner's report):** the capture's own frame stepping skipped the game's turning step. It was never in the mod.
- **Mod fault found:** Weather Reimagined makes the game's weather drawing pass through our hook twice a frame. Cloud shadows, storm mist and wind streaks were drawn twice, so shadows were too dark and streaks ran at double speed. Fixed in `505e313`. The streak clock now gains 2 s per 60 frames.
- **Effect on the approved stills:** C1, D and E were taken before the fix. Use frames from these clips where the page needs a still.
- **Not tested:** the fix without Weather Reimagined, where the game draws once and nothing should change.

### Owner review of the raw clips

- **Cloud shadows:** the owner asked for a wider view so the shape shows. Flatiron at that width reached the map edge, and its mottled grass hid the outlines. Now filmed at **Red Basin**, hour 6585.1, broken stratocumulus, 52 cells tall. Henry and Volga carry steel in, Blonde harvests indoors. A second hour, 6616, was a sandstorm and is rejected. The sun is low in the chosen hour, so the shadows are soft. **Awaiting approval.**
- **Turbines:** the clip was too slow to compare. Replaced by one side-by-side picture made from frames of clip F, with the power output written large. Both turbines stand in the same west wind on the Balanced setting.
- Clips A, D and E: no comments yet.

## Final media, 31 December 2026

**Approved by the owner.** Files are in ignored `.local/showcase/gifs12/`. All GIFs loop, are 640 wide and under 5 MB. The page names each file where it goes, and the owner uploads them.

| File | Length | Size |
|---|---:|---:|
| `gif-A-planet.gif` | 8.9 s | 4.7 MB |
| `gif-B1-wind-earthlike.gif` | 7.7 s | 4.5 MB |
| `gif-B2-wind-real-earth.gif` | 7.7 s | 4.6 MB |
| `gif-C-cloud-shadows.gif` | 9.8 s | 4.4 MB |
| `gif-D-winter-storm.gif` | 8.2 s | 4.8 MB |
| `gif-E-typhoon.gif` | 8.2 s | 4.0 MB |
| `F-turbines-compare.png` | still | 2.3 MB |
| `C2-sky-panels.jpg` | still | 0.2 MB |

- D and E open with about two seconds of the world map, then fade to the colony.
- The typhoon caption names the Realistic setting. The page is 7931 characters with links of the usual length, against a limit of 8,000.
- `F-turbines-compare-ja.png` and `F-turbines-compare-zh.png` are the Japanese and Chinese versions, made in 6B-3. The other pictures are shared.

## New preview (31 December 2026)

**Approved by the owner.** `Mod/About/Preview.png` is an 18-second loop, 640 x 360 and 1,027,498 bytes.

- Left: the English, Chinese and Japanese titles, 6 seconds each. Right: a typhoon at sea with its forecast path, then a bomb cyclone crossing land with its fronts, 9 seconds each.
- Both are real storms on seed `local-weather-11-dev`, from hours 6340 and 7018. The camera is turned to show the horizon, with day and night on.
- The storm symbols were drawn larger for filming only. The patch is in ignored `.local/showcase/preview/v12/` and is not in either branch.
- The winter storm GIF has a new map opening, with the fronts as the game now draws them. The colony part is unchanged. 4,720,320 bytes.
