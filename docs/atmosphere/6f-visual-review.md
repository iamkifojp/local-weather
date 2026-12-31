# 6F · Final visual review

**Brief for Antigravity · 31 December 2026 · Written by Claude Code. Deferred by the owner the same day, not started.** 1.2 goes to [staging](6g-staging.md) without it. The last look at 1.2 before Codex packages it in 6G.

## Goal

The owner accepts how 1.2 looks in ordinary play. Antigravity captures and reads the scenes nobody has seen yet and reports what a player would notice. The owner then plays for comfort and mouse handling, which no capture can judge.

**This is a review of looks, not of the weather.** The wind, typhoon, winter storm and turbine numbers are accepted and frozen. Do not tune them.

## Phase gate

Report this first. Nothing below blocks 6F.

- 6A to 6E, 6B-3 and 6H are complete. The owner accepted the Chinese on 31 December 2026.
- Deferred by the owner: [strong wind near the equator](6e-presentation.md#open-strong-everyday-wind-near-the-equator) until after 1.2. The live turbine test is not needed.
- [4E comfort](4e-readability.md) and the HUD mouse checks belong to the owner's part of this stage.

## Rules

- Work on `main` in the main checkout. One writer at a time. Do not push.
- One game at a time, **windowed only**. Before each launch check that RimWorld is not running and that `Mods/LocalWeather` does not exist. Remove only your own link afterwards.
- Copy a profile before using it, with `cp -cR`. Never change the originals or the saves in them, and never run `git clean`. `.local` holds captures that cannot be made again.
- The older profiles have a stored choice of 1.1 for new games. Colonies keep the version in their save.
- Use real storms and hours. Do not force weather to get a picture. If a scene cannot be found in a reasonable search, say so and leave it out.
- **At most three launches.** Combine scenes. Rerun a failed launch once at most. If more are needed, stop and ask.

## What to look at

### Launch 1 · Colony at normal speed

Use a copy of `.local/showcase/profiles/v12`. **Turn Weather Reimagined off** in the copy: `505e313` changed cloud shadows, storm mist and wind streaks to draw once a frame, and that has only been seen with it on.

1. Cloud shadows moving, then fading at dusk while the light falls from about 60% to 30%. No jump, flicker or hard edge.
2. A squall or thunderstorm arriving, passing and clearing. Sky, rain and panel should agree.
3. A sandstorm. The extreme desert's orange one has never been seen.
4. Wind streaks and mist in a strong typhoon or winter storm. Neither should look doubled or missing.
5. The same moving clouds at the fastest speed for a short while.

### Launch 2 · Japanese, with the site filters

Copy `.local/atmosphere/6b3/ja` for the language and take the mod list from `.local/atmosphere/6d/filters`.

1. The landing screen on a new game: a storm due after landing, the red L and fronts, and their explanation.
2. **A new game starts with 1.2** when the settings have no stored choice. Remove `newWeather` from the copied settings first. This default has not been seen in the game.
3. The weather choices inside Rim Embark and Landing Tile Filter.
4. Drawn tooltips, not only their text: one Sky Panel icon, the storm damage button, and a typhoon slider.

### Launch 3 · Chinese colony

Copy `.local/atmosphere/6b3/zh`.

1. A typhoon alert and a winter storm alert, with their tooltips.
2. The early signs: ring around the sun, red sunrise or red sunset, whichever the date allows.
3. The one-time letter about 1.2 in a 1.1 colony.
4. The Weather tab where it names a quadrum, such as 主要在素象前后. The wording was corrected after the last look.

## What to report

A table with one row for each item: what was seen, the picture, and one of **fine**, **a player would notice**, or **not seen**. Judge from the pictures, not from a passed test. Say plainly what was not seen.

- **Fix directly:** cut-off or overlapping text, a wrong word, a missing label. Build after it.
- **Report and wait:** anything that changes drawing code, colours, timing or the weather. Propose at most three fixes, with the cost of each.

Record the result here, add a 3 to 5 line handoff to [the plan](../../IMPLEMENTATION_PLAN.md) and a line to [CHANGELOG.md](../../CHANGELOG.md), then commit locally. Before committing, follow the owner's privacy rules: no usernames, home folders or email addresses.

## The owner's part

Ordinary play for a quarter of an hour or so, in a colony of their choice:

- Do moving shadows, squalls or the orange sandstorm tire the eyes?
- Can a colonist still be followed through a storm?
- Drag the Sky Panel, right-click to put it back, change its size, and point at each icon.
- Does the panel get in the way of anything?

**Done when** the owner accepts the look. **Next:** 6G, Codex.
