# Stage T3 · Readability and Continuous-Play Review (Gate T)

**27 December 2026 · Antigravity.** Windowed continuous-play review of the T2 Beijing twin trial (`11-dev-earth30`, `tile 314338`, `T2 Beijing twin.rws`). No runtime code, replay TSVs, or saved colony files were modified.

## 1. Phase Gate & Method

- **Phase Gate at T3 entry:** **Clear.** Phase 1 (`SC+M2+I` + `FZ`), Phase 2 / Gate B (`fronts_v2`), T1 (`084049e`), T2 (`c6fcf17`, `9626d9c`, `f85e01e`), and the T2 review fixes (`b9530a7`, `pickle-04rdnt7l` 1/1 passed) had no open blockers. Earlier owner-accepted exceptions and carryovers stand.
- **Run:** `atmosphere-t3-review.feature` / [AtmosphereT3Steps.cs](../../tests/Pickle.Steps/AtmosphereT3Steps.cs) loaded `.local/atmosphere/t2/profile/Saves/T2 Beijing twin.rws` without overwriting it (`pickle-yj22if_5`: **1/1 passed**, `20.4 s`, exit `0`, `0` errors/exceptions in `stdout.log`). Reports and all 19 screenshots live under `.local/atmosphere/t3/reports/pickle-yj22if_5/`.
- **Continuous playback:** Changeover blocks ticked continuously without overwriting `curWeatherAge` or `lastWeather` so RimWorld's real 4,000-tick weather fade, `CurWeatherPerceived` lag, and `RainRate`/`SnowRate` interpolation were observed directly.
- **Known owner notes (not re-reported as new findings):** The owner's T2 review notes (`f85e01e`) already assign smaller HUD size, moving text into tooltips, closer vanilla RimWorld styling, and visible ground cloud shadows to **4D / 5A**.

## 2. Can the Sky Picture and Map Be Understood Without Panel Text? (For 5A)

### Reads clearly without text
- **Clear day vs clear night** (`t3-02`, `t3-10`): unmistakable contrast between deep starry night sky and bright blue daylight.
- **High `veil` and `streaks`** (`t3-11`, `t3-12`, `t3-13`): pale horizontal streaks and haze high on a bright blue sky clearly separate upper precursors from low cloud decks.
- **Breaking cloud** (`t3-10`): a single bright white puff against open blue reads immediately as clearing.
- **Heavy rain and nighttime rain** (`t3-05`, `t3-15`): dark overcast paired with clear blue rain streaks in the sky box and the vanilla map overlay reads at a glance.

### Does NOT read clearly without text (actionable for 5A)
- **Three distinct sky states look nearly identical:** `Small puffy clouds` (`t3-07`, `cov=0.64`), `A plain grey sky` (`t3-08`, `cov=0.66`), and `Pale low cloud covers most of the sky` (`t3-03`, `cov=0.77`) all render as the same solid wall of pale-grey circles across the upper half of the sky box. Without text, players cannot distinguish scattered convective puffs from flat stratus or a pre-rain bank.
- **Daytime steady rain streaks fade out:** In `t3-01` and `t3-14`, blue rain lines have very low contrast against the pale blue-grey lower sky; they only become clear in heavy rain (`t3-05`) or at night (`t3-15`).
- **Dusk overcast flattens out:** At `t3-06` (`sun=-0.00`, `cov=0.33`), the sky box collapses into a muted mauve-grey rectangle that barely reads as cloud.
- **Upper cloud drift direction is invisible in a still glance:** `High cloud coming from the west` (`t3-11`–`t3-13`) cannot be read without watching animation over time (and T2 drifts clouds only east–west).
- **No visual badge for `Yielding` / `Held`:** During forced fog (`t3-17`), the sky box still shows the export's snow clouds with no icon or border cue that an event or rain ban has taken over. When text moves into tooltips in 5A, the compact widget needs a clear status icon/badge whenever the game overrides the weather.
- **Map ground tint alone is too subtle:** Uniform tint dulling (`ShadeSky`) does not separate `veil`, `streaks`, `puffs`, `grey`, or `dark_bank` from bare desert sand without side-by-side comparison.

## 3. Where Stronger Cloud Shadows Would Help Most (For 4D)

- **Highest value:**
  1. **Broken convective buildup and clearing (`puffs`, `towers`, `clearing` — `t3-07`, `t3-10`):** Patchy drifting ground shadows distinguish cumulus from flat stratus and convey surface wind direction and speed directly on the map.
  2. **Pre-rain darkening ramps (`dark_bank` / thickening `grey` — `t3-03`, `t3-08`, `t3-13 → t3-14`):** Broadening, deepening shadow sheets 1–2 h before rain give an unmistakable on-map warning before precipitation starts.
  3. **Sunshowers (`Steady rain with the sun still shining` — `t3-04`, `t3-09`):** Moving sun breaks between cloud shadows visually separate sunshowers from solid grey rain (`t3-05`), matching the tooltip wording.
- **Keep subtle or off:** High thin `streaks`/`veil` (`t3-11`, `t3-12`) so they stay distinct from low cumulus, and nighttime (`t3-02`, `t3-15`) so the map remains readable.

## 4. Continuous-Play Changeovers & Engine Interactions (For 4A / 4C / 4D)

### Screenshot & telemetry summary

The original run was `pickle-yj22if_5`. Use the corrected `t3-16` from `.local/atmosphere/t3/reports/pickle-crjvt1g5/` (27 December 2026). The original screenshot followed the observation loop at hour 2560. Its 4,281 ticks counted only part of the perceived snow. The rerun captured the image between two matching readings, then tracked perceived weather and snow rate independently through the fade. The scenario cleanup hook ran at exit. Gate T remains passed.

| Shot | Game time | Export sign / phase | HUD title | Map `cur` / `perc` | Key observation |
|---|---|---|---|---|---|
| `t3-01` | `2 Jug 04h+1010` | `rain` / `Rain` (3.13 mm) | Steady rain | `Rain` / `Rain` (`lerp=0.25`) | Natural onset ramp; daytime rain streaks faint in sky box |
| `t3-02` | `2 Jug 18h+1500` | `clearing` / `None` | Stars are showing through again | `Clear` / `Rain` (`RainRate=0.62`) | **Rain-end lag:** clear starry HUD while rain still pours |
| `t3-03` | `6 Jug 08h+1250` | `dark_bank` / `None` | Pale low cloud covers most of the sky | `Clear` / `Clear` | Bottom-right reads `Cloudy`; nearly identical sky box to `t3-07`/`t3-08` |
| `t3-04` | `6 Jug 09h+1000` | `rain` / `Rain` (4.92 mm) | Steady rain with the sun still shining | `Rain` / `Rain` (`lerp=0.25`) | Sunshower needs drifting shadow/sun breaks on the map |
| `t3-05` | `6 Jug 12h+1250` | `rain` / `Rain` (9.80 mm) | Heavy rain | `Rain` / `Rain` (`lerp=1.00`) | Strong dark overcast, legible sky streaks, clear map rain |
| `t3-06` | `6 Jug 17h+1500` | `dark_bank` / `None` | Pale low cloud covers most of the sky | `Clear` / `Rain` (`RainRate=0.62`) | Dusk overcast flattens; rain-end lag persists after `h=497` |
| `t3-07` | `8 Jug 13h+1250` | `puffs` / `None` | Small puffy clouds | `Clear` / `Clear` | Reads like a flat grey wall rather than scattered puffs |
| `t3-08` | `9 Jug 08h+1250` | `grey` / `None` | A plain grey sky | `Clear` / `Clear` | Indistinguishable from `t3-07` and `t3-03` without text |
| `t3-09` | `9 Jug 10h+1250` | `rain` / `Rain` (4.05 mm) | Steady rain with the sun still shining | `Rain` / `Rain` (`lerp=0.94`) | Looks similar to steady solid rain on the desert map |
| `t3-10` | `9 Jug 16h+1250` | `clearing` / `None` | The cloud is breaking up | `Clear` / `Clear` (`lerp=0.94`) | Clear single white puff on blue sky; reads well without text |
| `t3-11` | `12 Jug 04h+1250` | `veil` / `None` | A veil of cloud is spreading over the sky | `Clear` / `Clear` | Distinct bright-blue upper haze; `High cloud coming from the west` fits cleanly |
| `t3-12` | `12 Jug 06h+1250` | `streaks` / `None` | Thin streaks of cloud, very high up | `Clear` / `Clear` | Distinct high streaks; autosave modal briefly centered in frame |
| `t3-13` | `12 Jug 11h+1250` | `veil` / `None` | A veil of cloud is spreading over the sky | `Clear` / `Clear` | Clear midday warm-front precursor after NW→W wind backing |
| `t3-14` | `12 Jug 14h+1000` | `rain` / `Rain` (2.02 mm) | Steady rain | `Rain` / `Rain` (`lerp=0.25`) | Clean front arrival; daytime rain streaks faint in sky box |
| `t3-15` | `12 Jug 22h+1500` | `rain` / `Rain` (0.85 mm) | Light rain | `Rain` / `Rain` (`lerp=0.38`) | Crisp blue rain streaks on dark night sky; feels fair after grey dusk |
| `t3-16` | `h=2558+2400–2404` | `rain` / `Snow` (0.18 mm) | Light snow | `SnowGentle` / `SnowGentle` (`3.4 °C`) | **Two issues:** 1 h `TransitionTo` jump + snow falling above freezing |
| `t3-17` | `h=2720+1211` | `rain` / `Snow` (0.98 mm) | Gentle snow | `Fog` / `SnowGentle` (`Yielding=True`) | Yielding rule works (`Held=False`); widget lacks an override badge |
| `t3-18` | `12 Jug 04h+1253` | `veil` / `None` | A veil of cloud is spreading over the sky | `Clear` / `Clear` (`125%` UI) | Clean layout, no overlap on 3-colonist bar; `text.Above` fits |
| `t3-19` | `12 Jug 04h+1253` | `veil` / `None` | A veil of cloud is spreading over the sky | `Clear` / `Clear` (`150%` UI) | Clean layout, no overlap on 3-colonist bar; `text.Above` fits |

### Three runtime findings to address in Phase 4
1. **Rain-end lag (`t3-02`, `t3-06`):** Onset (`Clear → Rain`) flips `CurWeatherPerceived` at `720` ticks (`~17` game min, `lerp=0.18`), which feels natural. Ending (`Rain → Clear`) holds `CurWeatherPerceived == Rain` for **`3,280` ticks (`1.31` game h, `lerp=0.82`)** and keeps rain falling for **`4,000` ticks (`1.60` h)**. In `t3-02` (`h=402+1500`), the HUD shows stars and *"Stars are showing through again"* (`cov=0.10`) while the map still pours (`RainRate=0.62`) and the bottom-right label reads `Rain`. Sync tapering-rain wording/sky or shorten rain-out transitions in **4C / 4D / 5A**.
2. **1-hour spell `TransitionTo` jump (`t3-16`, `h=2558`, `0.18 mm`):** Because RimWorld's `SnowRate` and `RainRate` interpolate linearly from `lastWeather` to `curWeather`, transitioning `SnowGentle → Clear` at the end of a 2,500-tick (`1.0 h`) spell (`peakLerp=0.625`, `SnowRate=0.50`) causes `SnowRate` to **jump UP from `0.50` to `0.80`** (100% `SnowGentle`) on the first tick of `Clear`, stretching a `0.18 mm` dusting to **`5,060` ticks (`2.024` h)** of perceived `Gentle snow`. Perception began at tick 6,395,720 and switched to clear at 6,400,780. Snow rate jumped from 0.4998 to 0.8000 at 6,397,500 and reached zero at 6,401,500. The same jump affects 1-hour rain showers (`0.625 → 1.00`). Flag for **4C / 4D**.
3. **Above-freezing snow (`t3-16`, `h=2558`):** `SnowGentle` fell at **`3.4 °C` (`Outdoors 3C`)**. Auditing `.local/atmosphere/2c/fronts_v2/trial_beijing/hourly.csv` shows **`25/78` (`32%`)** of Beijing twin snow hours exceed `+1 °C` (up to **`+4.90 °C`**), because `weather_2b.QUIET` permits dry-air wet-bulb snow up to `5 °C`. In RimWorld this conflicts with vanilla `WeatherDef.temperatureRange` (`≤ 0–1 °C`) and prevents ground snow accumulation, looking like a bug to players. Align runtime rain/snow phase with RimWorld's freezing threshold (`≤ 0.5–1 °C`) in **4A / 4C**.

## 5. Phase 2 Items Judged in Play (`10:00–14:00` Starts & Night Fronts)

- **`10:00–14:00` convective starts:** Over 3 years, `22/52` (`42.3%`) of wet spells start in `10:00–14:00` local solar time. During `2–13 Jugust`, `2/6` start at `10.8L` (`6`, `9 Jugust`), `2/6` at `15.8L` (`8`, `12 Jugust`), and `2/6` overnight (`2`, `12–13 Jugust`). Timing felt varied enough across 11 days, though the convective warning window is only ~1 h (`h=488→489`, `541→542`, `560→561`). Add mild onset jitter and a 2–3 h pre-shower buildup in **4A**; no Phase 2 reopen needed.
- **Fronts and unannounced night rain:** The 12 Jugust warm front (`S+0045-C70-0-L-WF`: `veil → streaks → veil` + `NW→W` backing → `dark_bank` → rain over ~10 h, `t3-11`–`t3-14`) is the standout gameplay sequence — clear, readable, and rewarding. The midnight rain (`h=646`, `t3-15`) arrived under persistent overcast (`No stars. Cloud covers the sky`), so it felt fair rather than abrupt. Over 3 years, `10/15` (`67%`) wet fronts give a pre-12 h cue, `3/15` arrive unannounced at night, and `2/15` unannounced by day. Acceptable for **4A**; wind-shift cues at night are worth considering in **5A**.

## 6. T2 Untested Items Checked

- **Forced weather (`t3-17`):** Passed (`Yielding=True`, `Held=False`, HUD title switched to `CurWeatherPerceived.LabelCap` = `Gentle snow` while `curWeather=Fog`, and `SnowGentle` resumed cleanly when `End()` was called).
- **Live large fire:** Passed (`fireDanger=120.0`, `Yielding=True`, `Held=False`; `0` weather changes and `pinnedToAgePlusHour=0` over 2,000 continuous ticks, `curWeatherDuration` held at `49,173`; resumed `Clear` cleanly when cleared). Note: on desert sand, the test held `fireDanger = 120f` via `FieldRef` (matching `StormScheduleSteps.HoldFire`) after confirming raw spawned fires burn out below `90` on zero-flammability sand.
- **UI scales (`t3-18` at `125%`, `t3-19` at `150%`):** Zero overlap with the 3-colonist bar, Learning Helper, or right-hand alerts, and `text.Above` fits without clipping. Note for **5A**: the fixed `y=112f` position would collide with row 2 of a 15+ colonist bar at 1080p / 125–150%, reinforcing the owner's 5A plan (smaller, movable, top-right/bar-aware).
- **Tooltips & drag reset:** Logged tooltip text (`veil`, `rain`, `snow`) is coherent and consistent. `AtmosphereTrialHud.ResetDrag()` cleared `grabbed`.
- **Tick cost (5,000 warmed ticks at `h=413`):** Trial ON `250.98 ms` (`50.2 µs/tick`) vs OFF `235.76 ms` (`47.2 µs/tick`), delta `+15.23 ms` (`+3.0 µs/tick`, `+6.5%` on a nearly empty 3-colonist desert map). Direct `TrialReplay.At` took `0.70 ms` for 100k calls (`6.97 ns/call`). The corrected run measured +1.4% (49.9 vs 49.2 µs/tick). These single samples vary too much to establish release performance. Cache hourly weather/wind state per hour or every 60 ticks in **4A** so **6D** stays well under `< 1%`.
- **Still manual-only (not automated):** Interactive mouse drag feel, live hover-tooltip feel, multi-day continuous human play, and other monitor aspect ratios.

## 7. Gate T Recommendation

**Recommend passing Gate T** and proceeding to **Phase 3 (3A · Codex)** without reopening Phase 2 or extending the trial. The weather rhythm works in real play, the 12 Jugust front feels great, yielding rules hold cleanly, and the three concrete runtime issues found (`Rain→Clear` lag, 1-hour spell `TransitionTo` jump, and above-freezing snow) belong cleanly in **4A / 4C / 4D / 5A / 6D**.
