# 6E · Workshop page and media

**31 December 2026 · Claude Code · Second draft, awaiting owner approval.** The live page is unchanged and nothing has been filmed in the game. The first draft is in commit `c7a07ee`.

- [Draft page](../workshop/description-1.2.draft.en.txt)
- [Draft update note](../workshop/update-1.2.0.draft.txt)

## Owner direction, 31 December 2026

Lead with what is new: the wind and cloud simulation, fronts, typhoons that act on their own, wind damage and winter storms. Highlight the Sky Panel and cloud shadows. **Most important: wind direction and speed matter for turbines, and a location can now shape a whole game.** Point players who want a challenge to Realistic settings in difficult places. No story. Henry may appear here and there.

The page is new apart from the subscribe section, credits and other mods. The old opening, chart guide, monsoon, plains and "How it works" are gone. GIFs 1 to 6 all go.

## Decisions for the owner

1. **Turbine wind speed starts on Vanilla.** Out of the box, only a turbine's direction matters. Its strength still follows RimWorld's own wind. [Decided in 4F](4f-gameplay.md) while speeds were provisional, and [6C-6](6c6-final-values.md#1-turbines) has since kept both curves. **Recommended: start on Balanced in 1.2.** The average site makes about 1,280 W, and mountain sites about 590 W, before direction. The page now says to choose Balanced or Realistic, and would need one line changed.
2. **1.2 for new games.** The page assumes this. The code still starts new games with 1.1 and says "in testing". Otherwise use: "[b]1.2 is still in testing.[/b] New games start with 1.1 weather, so choose 1.2 in Mod options, Local Weather, before you begin. This page describes 1.2."
3. **Our clouds behind a ship in orbit.** They show on the world map from orbit, but the picture behind the ship's own map still has RimWorld's generic clouds. [WorldCloudLayer](../../src/Game/WorldCloudLayer.cs) draws only while the world map is open. Shot G in one view needs a small code change and one windowed check. Without it, G cuts from the ship to the world map.

## Realistic is hard

On `11-dev`, 94% of 600 sites were rated poor for Realistic turbines, averaging 136 W, and all mountain sites were poor ([6C-6](6c6-final-values.md#1-turbines)). The page says so in plain words, so nobody takes a dead turbine for a bug.

## Media

Seven clips of up to 10 seconds, 640 × 360, about 5 MB each. Real weather only, never wind, snow or damage set by a test. The camera may be staged.

| | Shows | Where | Main risk |
|---|---|---|---|
| **A · Planet** | The whole globe with time running: cloud banks move and typhoons turn | World map from a crewed gravship in orbit, 100% planet. The landing screen shows it too, but time stands still there | Clouds change once a game hour, so the motion must be sped up smoothly |
| **B · Wind map** | Four winter days of wind, with winter lows and typhoons | **Trial made**, see below | GIF size |
| **C · Turbines** | Placing a turbine with the wind banner, then two turbines side by side, one facing the wind and one across it, with their power | Windy coast | Both must have clear wind paths |
| **D · Sky Panel** | Cloud shadows cross the fields as a front arrives and the panel changes | Quiet Hollow, or a site with a front due | Enough change in 10 seconds |
| **E · Winter storm** | The L and its fronts on the world map, the alert, then the blizzard | Last Lantern | Snow may hide the people |
| **F · Typhoon damage** | Wind streaks cross an exposed wall, it breaks, and the sheltered house stands | Port Kestrel | Needs a real typhoon of at least 33 m/s on Balanced, or 25 on Realistic |
| **G · Henry leaves** | Henry aboard the gravship, with the planet and its clouds below | Orbit | Decision 3 |

Winter storms rarely blow hard enough to break anything. The strongest at 18 Earth cities was 23 m/s ([W3](w3-in-the-game.md#earth-cities-20-years)). So the damage clip uses a typhoon.

The showcase colonies were saved in 1.1 on a half-generated planet. Use copies switched to 1.2, or rebuild them on a full planet if no suitable storm comes.

### Wind map trial

`.local/showcase/review/windmap-winter.mp4` and `windmap-summer.mp4`, 10 seconds each. `.local/atmosphere/6e/windmap/Program.cs` reads the game's own climate code, and `draw.py` draws it.

- Planet `11-dev`, 100 hours from hour 2,784 (winter) and 3,498 (summer). Surface wind from highs, lows, winter storms and typhoons, combined as the game does. Shelter from hills around a colony is left out.
- The hours were chosen for the most winter storms and the strongest typhoons, so they are busier than usual. The strongest wind is 54 m/s in winter and 63 in summer.
- **It is not a screen in the game.** The caption says it is drawn from the mod's numbers.
- Cropped to about three quarters of the planet. As a GIF it is 5.7 MB at 560 pixels wide, so it needs a little trimming.
- **Winter recommended.** It shows winter lows in the north and typhoons in the south together.

### Order

1. Merge `main` into `showcase-capture`, which is over 530 commits behind.
2. Search storm dates and sites by calculation, without the game.
3. One windowed still for each shot. **Owner approves.**
4. One raw clip for each shot. **Owner approves.**
5. GIFs, then Chinese and Japanese versions of any with words, in 6B-3.

`Preview.png` stays for now. The 1.1 video is not part of this list. The showcase notes last record its final edit and music as undecided, and it includes fog at Greyhaven.

## What 1.2 no longer has

[StormLooks](../../src/Climate/StormLooks.cs) and [ResolveStage](../../src/Climate/WeatherTransitions.cs) never choose fog, foggy rain, torrential rain or the game's blizzard. A 1.2 blizzard is hard snow with strong wind and works without Odyssey. Presets apply only to 1.1. The page and update note follow this.

## About.xml, after the page is approved

Shorten the in-game description to match the page. Remove the fog, preset and blizzard filter lines, also from [README](../../README.md). 6G changes the version number.

## In-game English to fix before translation

- `TurbineSpeedTip` ends with "Local speeds are still being calibrated". Calibration is finished.
- `NewWeatherTip` says "Site filters cannot search for its storms yet". They can find typhoon coasts, but not blizzards or heavy snow.
- "In testing" in three places, if the owner drops it at release.
