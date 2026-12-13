# Steam Workshop Presentation & Media Proposal

**Project:** Planetsmith Local Weather (`iamkifojp.planetsmithlocalweather`)

**Target Release:** RimWorld 1.7 · v1.0

**Design Inspiration:** *World Map in Motion* (Workshop ID `3852466589`) + TV Weather Broadcast Telemetry

**Purpose:** Complete blueprint for Workshop copy, animated `Preview.png`, broadcast-style chart + live footage GIFs (hosted via Steam Community Artwork), and high-resolution static gallery screenshots so the coding harness can generate and composite all assets reproducibly on the `showcase-capture` branch.

## 1. Rationale & Objectives

### Bridging Casual Survival Drama & Geo-Nerd Telemetry

* **Lived-in survival drama over dry meteorology lectures:** Most RimWorld players do not track technical terms like *continentality*, *coastal upwelling*, or *monsoon share*—and often think of a "monsoon" as a single storm rather than a seasonal wet/dry regime. Following *World Map in Motion*, every description section uses a short, concrete colony scene (3–4 lines, plain English) paired directly with an auto-playing looping GIF.

* **TV weather report visual grammar:** Weather news graphics—climographs, 24-hour temperature curves, and coastal synoptic diagrams paired alongside live footage with a station location bug and lower-third forecast chyron—are immediately familiar to every viewer. They let casual players grasp survival stakes at a glance while giving geography enthusiasts real empirical charts proving the simulation isn't arbitrary RNG.

* **Honest v1.0 telemetry only:** Every chart and label must strictly reflect v1.0 mechanics (seasonal rain redistribution, upwelling coastal fog, and mean-preserving diurnal temperature swings) without implying deferred v1.1+ features such as wind speed or relative humidity.

### Storefront Architecture (Avoiding Gallery/Description Duplication)

1. **Animated `Preview.png` (Browse Grid & Hero Thumbnail):** Export a compact looping GIF (`≤ 900 KB`, `640×360`) and save/rename it as `Mod/About/Preview.png` so it animates directly in Steam's search grid and primary thumbnail slot.

2. **Inline Broadcast GIFs via Steam Community Artwork (Zero Duplication):** Composite 65% live RimWorld weather footage + 35% animated meteorological chart panels, upload them to **Steam Profile → Artwork** (Public, `images.steamusercontent.com/ugc/...`), and embed them with `[img]...[/img]` beneath each matching description heading. They auto-play inline on Valve's CDN without duplicating the top gallery carousel.

3. **Top Workshop Gallery (Static UI Proof + Optional YouTube):** Reserve the Workshop item's **"Add/edit images & videos"** manager strictly for **4 crisp static `1920×1080` PNGs** (where small UI text stays razor-sharp without Steam's `637×358` GIF downscale) plus an optional 45-second YouTube broadcast-style showcase video.

## 2. Steam Workshop Description (Copy-Ready BBCode)

> **Note for harness / release:** Replace the `https://images.steamusercontent.com/ugc/.../` placeholders below with the direct full-size URLs from Steam Community Artwork after uploading the 4 feature GIFs.

```
[b]Make where you land actually matter once your colonists step out of the drop pods.[/b]

Planetsmith simulates monsoons, coastal currents, and continentality to build your world—but in vanilla RimWorld, a seasonal coast and a deep inland jungle roll the exact same flat weather all year, and a parched interior swings no more between afternoon heat and midnight frost than a damp shoreline. [b]Planetsmith Local Weather[/b] connects Planetsmith's climate data directly to your colony's day-to-day weather and temperatures without touching biome placement or save files.

[h1]Wet and Dry Seasons[/h1]
Regions with seasonal rainfall get drenched in summer and dry out in winter. On a seasonal coast or tropical interior, summer brings frequent downpours while winter stretches into long dry spells where brushfires spread faster—all while keeping overall yearly rainfall close to baseline.
[img]https://images.steamusercontent.com/ugc/PLACEHOLDER_SEASONAL_RAIN/[/img]

[h1]Coastal Sea Fog[/h1]
Coastlines cooled by chilly offshore currents see marine fog roll in far more often than warm shores or inland valleys, cutting visibility and shifting mood and combat sightlines on eligible coastal maps.
[img]https://images.steamusercontent.com/ugc/PLACEHOLDER_COASTAL_FOG/[/img]

[h1]Hotter Days and Colder Nights Inland[/h1]
Dry continental interiors heat up sharper in the afternoon and drop colder after midnight, while humid coasts stay buffered. Monthly averages, growing periods, and faction settlement placement stay identical to vanilla—only the daily swing between highs and lows responds to local geography.
[img]https://images.steamusercontent.com/ugc/PLACEHOLDER_DIURNAL_SWING/[/img]

[h1]Plain-English Landing Previews[/h1]
No climate degree required. Click any tile on the world map and open the [b]Terrain[/b] tab to see what your colony should expect before you land (such as [i]"Wetter summers, longer dry spells in winter"[/i] or wider day–night swings). In play, hover over the bottom-right weather readout anytime to see which local effects are active.
[img]https://images.steamusercontent.com/ugc/PLACEHOLDER_TERRAIN_PREVIEW/[/img]

[h1]What Changes Gameplay (and How to Tune It)[/h1]
[list]
[*][b]5 Built-In Presets:[/b] Switch between [i]Gentle[/i], [i]Balanced[/i] (default), [i]Realistic[/i], [i]Extreme[/i], or [i]API Only[/i] in Mod Options. Coming from heavier weather overhauls? [i]Realistic[/i] and [i]Extreme[/i] push sharper seasonal and day–night contrasts.
[*][b]Independent Toggles:[/b] Enable or disable seasonal rain, coastal fog, daily temperature swings, and UI previews separately at any time without restarting.
[*][b]Built-In Colony Safeguards:[/b] Dry-season rain reduction automatically backs off when a large wildfire breaks out or during active droughts. Forced quest weather and storyteller incidents work normally.
[*][b]Unchanged Worldgen:[/b] Biome borders, annual rainfall totals, growing-period labels, and NPC settlement locations are never altered.
[/list]

[h1]FAQ[/h1]
[b]Is it safe to add or remove mid-save?[/b]
Yes. The mod writes zero custom components or data to your save file. You can drop it into an existing Planetsmith 1.7 save or remove it later cleanly.

[b]How is performance?[/b]
Negligible overhead with zero per-tick memory allocations. Weather weights are only evaluated when RimWorld rolls a weather transition, and daily temperature lookups take ~110–190 nanoseconds per query.

[b]Does it work with Location Matters, Dubs Bad Hygiene, and Odyssey?[/b]
Yes. Tested alongside [i]Location Matters[/i] (settlement desirability and biome weights match 100%), [i]Dubs Bad Hygiene[/i] (rain-fed irrigation responds naturally to seasonal rain), and [i]Odyssey[/i] (droughts and pocket maps handled safely).

[b]Is there a modder API?[/b]
Yes. Other mods can query read-only tile climate, seasonal phase, current conditions, and active modifiers—or players can run [i]API Only[/i] mode to expose the data without altering weather.

[h1]Load Order (RimWorld 1.7)[/h1]
[olist]
[*]Harmony
[*]Core (and official DLCs)
[*]Planetsmith
[*]Planetsmith Local Weather
[/olist]

[url=https://github.com/iamkifojp/planetsmith-local-weather]Source Code (GitHub)[/url] | Licensed under GPL-3.0-or-later.

```

## 3. Broadcast-Style Visual Design System

All animated GIFs borrow familiar **TV weather report motifs** styled to match RimWorld's dark slate UI palette so charts and footage feel native to the game:

* **Color Palette:** Dark slate chart panel `#15191E` (`92%` opacity), panel border `#2F3944`, primary text `#F2F5F8`, muted axis labels `#9AA7B5`, rain/cold accent `#3BA4F8` (cyan-blue), heat/dry-spell accent `#F57C3A` (amber-coral), vanilla baseline dashed line `#7D8996`.

* **Typography:** Bold sans-serif (`Inter` / `Roboto` / `DejaVu Sans`), minimum `18pt` equivalent at `960×540` so axis labels, temperatures, and chyrons remain crisp even when viewed inside Steam's `637×358` preview player.

* **Station Location Bug (Top-Left of Video Pane):** Compact translucent badge identifying the station coordinates and verified Planetsmith climate inputs, e.g.:  
  `STATION: TROPICAL COAST · 17.5°N · 2,020 MM/YR · MONSOON SHARE 64%`

* **Lower-Third Broadcast Chyron (Bottom of Video Pane):** Updates dynamically with the animated timeline playhead to connect the graph directly to colony survival, e.g.:  
  `WINTER DRY SEASON — 146h Mean Dry Spell · Wildfire Safeguard Active on Large Blazes`

## 4. Media Plan: Animated Preview, Broadcast GIFs & Static Gallery

### A. Animated `Preview.png` (Workshop Thumbnail & Hero Slot)

* **File path:** `Mod/About/Preview.png` (encoded as an optimized GIF, renamed `.png`)

* **Target specs:** `640 × 360` (16:9), `12–15 fps`, `3.5–4.0 seconds` seamless loop, **`≤ 900 KB`** (must stay comfortably under Steam's 1 MB Workshop preview ceiling).

* **Composition:** Split-screen broadcast card with bold labels legible at `200px` browse-grid width:

  * **Left half (`MONSOON COAST`):** Summer downpour over crops cross-fading into parched winter brush and smoke, with a mini seasonal rain bar shifting from summer peak to winter trough.

  * **Right half (`DRY INTERIOR`):** Afternoon sun (`39 °C`) cross-fading into frosty midnight (`-10 °C`), with a mini diurnal wave sweeping from peak to frost trough.

  * **Bottom Broadcast Banner:** **Planetsmith Local Weather** (`RimWorld 1.7`).

### B. Inline Broadcast GIFs (Hosted via Steam Community Artwork)

* **Hosting:** Upload via **Steam Profile → Artwork → Upload Artwork** (Public) so they stay on `images.steamusercontent.com` without appearing in the top Workshop gallery.

* **Target specs:** `960 × 540` or `1280 × 720` (16:9), `15–20 fps`, `4–6 seconds` loop, `1.5–3.5 MB` each.

| Order | Artwork Slot / Placeholder | Left Pane (65% — Live RimWorld Footage) | Right Pane (35% — Animated Weather Chart) | Verified Telemetry Values to Plot | 
| ----- | ----- | ----- | ----- | ----- | 
| **1** | `PLACEHOLDER_SEASONAL_RAIN` | Time-lapse of tropical monsoon colony on `tile 26758` (`17.52° N, 21.78° W`, `TropicalRainforest`, `2,020 mm/yr`, `64.4%` share): **Jugust (Summer)** heavy rainstorms rolling over green fields → **Decembary (Winter)** clear skies, dry brush, and a brushfire starting. | **Seasonal Climograph (Summer vs. Winter Rainy Hours):** Grouped bar chart comparing **Vanilla** (`19.1%` S / `18.0%` W, flat) vs. **Local Weather Balanced** (`23.9%` S / `12.7%` W, `+11.1 pts` swing) plus a dry-spell callout (`94.5h` S → `146.1h` W mean; max `682.7h`). Animated playhead sweeps across Quadrums in sync with the footage. | Task 06 10-year `siteMonsoon` (`tile 26758`, Balanced): Annual `18.29%` vs. `18.54%` control (`−0.25 pts` drift). | 
| **2** | `PLACEHOLDER_COASTAL_FOG` | Coastal colony on upwelling shoreline `tile 99508` (`TemperateForest`, `CoastalAnomaly = −1.00`): dense marine fog rolling off the ocean across wind turbines and farmland while HUD weather switches to `Fog`. | **Coastal Upwelling Synoptic & Fog Chart:** Clean cross-section/map diagram showing offshore wind + cold upwelling current (`Anomaly −1.00`) beside a bar readout comparing **Warm / Inland Coast** vs. **Cold Upwelling Coast** (`+25%` max fog boost on Balanced; `0%` on ineligible deserts). | Task 03 & 06 `coastalFog` (`tile 99508`, `CoastalAnomaly −1.00`) vs. `desertCoast` (`tile 8689`, fog omitted). | 
| **3** | `PLACEHOLDER_DIURNAL_SWING` | Split or rapid day–night colony cut on dry interior `tile 50893` (`Desert`, swing `1.15×`) at `14:00` (heat shimmer, colonists cooling indoors) vs. `04:00` (overnight frost, heaters running), with station bug contrasting `tile 13527` (`0.85×` damp coast). | **24-Hour Diurnal Temperature Wave:** Overlaid hourly curves sharing the exact same dashed **Daily Mean** line: damp coast (`0.85×`, `−9.8 °C` to `33.3 °C`) vs. dry interior (`1.15×`, `−10.1 °C` to `39.9 °C`), with shaded **Frost (`< 0 °C`)** and **Heat (`> 36 °C`)** bands and a moving `00:00 → 23:00` clock dot. | Task 07 2,880-hour study: `tile 13527` (`0.85×`) vs. `tile 43654` / `50893` (`1.15×`, hours `> 36 °C` rising `34 → 50`). | 
| **4** | `PLACEHOLDER_TERRAIN_PREVIEW` | World map cursor clicking across `tile 26758` (Monsoon Coast), `tile 99508` (Foggy Coast), and `tile 50893` (Dry Interior) as the **Terrain** tab updates live. | **Landing Forecast Card:** Highlighted callout panel zooming in on the plain-English **Terrain** tab lines (`Local weather: Wetter summers, longer dry spells in winter` / `Day–night difference: Larger than usual`) alongside the underlying Planetsmith inputs. | Task 06 & 07 `WITab_Terrain` readouts at `1.0x` UI scale (`Prefs.DevMode = false`). | 

### C. Top Workshop Gallery (Static Screenshots + Optional Video — Zero Duplication)

Upload these **4 static `1920 × 1080` PNGs** to the Workshop item's **"Add/edit images & videos"** manager so players can inspect sharp UI text at full resolution:

| Gallery Slot | Filename | Visual Concept & Composition | Why Static Works Better Here | 
| ----- | ----- | ----- | ----- | 
| **1** | `gallery-01-terrain-readout.png` | World map open on seasonal coast `tile 26758` with the **Terrain** tab scrolled so both Planetsmith's climate summary and Local Weather's `Local weather` + `Day–night difference` rows are sharp and readable at `1.0x` UI scale. | Small UI font stays crisp without GIF palette dithering or `637×358` downscaling. | 
| **2** | `gallery-02-coast-vs-interior.png` | Two-panel comparison of the **Terrain** tab for a mild humid coast (`tile 13527`) vs. a dry continental interior (`tile 43654`), with subtle broadcast callout boxes around the contrasting rows. | Lets detail-oriented players compare exact numbers side by side. | 
| **3** | `gallery-03-hud-tooltip.png` | Active colony view with the cursor hovering over the bottom-right HUD weather readout, displaying the non-dev player tooltip showing active local modifiers. | Shows clean HUD integration in real gameplay. | 
| **4** | `gallery-04-settings-presets.png` | Mod Settings window displaying all 5 presets (*Gentle*, *Balanced*, *Realistic*, *Extreme*, *API Only*), independent feature toggles, and clear slider tooltips. | Reassures tinkerers and *Atmosphere Overhaul* veterans that intensity is customizable. | 
| **5 (Optional)** | YouTube Embed | 40–50 second broadcast-style cut combining all 4 chart + footage clips with ambient RimWorld audio and station chyrons. | Captures players who click the play button first. | 

## 5. Implementation Notes for the Coding Harness

1. **Branch Hygiene:** Keep all temporary camera framing, fast-forward weather staging, or HUD-hover helpers strictly on the `showcase-capture` branch. Never merge capture code into `main`.

2. **Reproducible Seed & Verified Coordinates:** Use world seed `local-weather-parity-beta` (30% coverage, normal world settings):

   * **Seasonal Monsoon Coast:** Tile `26758` (`17.52° N, 21.78° W`, `TropicalRainforest`, `2,020 mm/yr`, `64.4%` monsoon share)

   * **Upwelling Coastal Fog:** Tile `99508` (`TemperateForest`, `CoastalAnomaly = −1.00`)

   * **Damp Mild Coast:** Tile `13527` (`TemperateForest`, swing factor `0.85`)

   * **Dry Continental Interior:** Tile `43654` (`TemperateForest`, swing factor `1.15`) or Tile `50893` (`Desert`, swing factor `1.15`)

3. **Programmatic Chart Generation & Compositing:**

   * Render the 4 right-hand meteorological chart animations programmatically in Python (`matplotlib` / `Pillow` at `336×540` or `448×720`, transparent/slate `#15191E` background) using the verified telemetry figures in §4.B so playhead sweep, curves, and typography are pixel-accurate.

   * Capture raw RimWorld map footage at `1920 × 1080` (`1.0x` UI scale, `Prefs.DevMode = false`), crop/scale to the left 65% pane (`624×540` or `832×720`), overlay the station bug and lower-third chyron, and composite side-by-side via `ffmpeg`.

   * Encode `Mod/About/Preview.png` (`640×360`, `≤ 900 KB`) and the 4 Steam Artwork GIFs using `ffmpeg` two-pass palette generation (`palettegen=stats_mode=diff` + `paletteuse=dither=bayer:bayer_scale=3`) so both chart lines and RimWorld terrain render cleanly.

4. **Release Day Pinned Comment:** Post a pinned comment with seed `local-weather-parity-beta` and tiles `26758` and `50893` so new subscribers can test a wet/dry season and an inland temperature swing within their first year.