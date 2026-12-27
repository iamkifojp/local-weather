# 3A-2 · Trade winds in the typhoon band

## Brief for Antigravity · 28 December 2026

**Question from the owner.** How should we bring the trade winds over the southwest Pacific, 155–180°E, back into a realistic range? The owner expects that a sound fix for one region will improve others. Please test that expectation against the saved data as well.

Read-only review. Return findings here under a new heading and stop for the owner. Codex runs the [approved round](../../IMPLEMENTATION_PLAN.md#atmosphere-3a-2-trades) only after that.

### What is known

- [Equator crossings and their link to the southwest Pacific](3a-limited.md#claude-review). Low-level trades there are too strong by 3–4 m/s westward at 5–16°, and by 3.8 m/s toward the equator at 5–9°. Beside Australia, 110–<155°E, they are nearly right.
- [Earlier southwest Pacific review](3a-pacific-review.md#claude-review). East of about 160–170°E our wind barely changes with longitude, while ERA5 does. Supplying only ERA5's east–west pattern fixed that sector but harmed Australia and NW Pacific typhoons, so some present agreement comes from cancelling errors.
- The Earth input has no west Pacific warm pool. Part of the miss may belong to the test input, not the wind model.
- At 16–22°S the upper wind is the larger error. Keep it separate from the trades.

### Please check

1. **Is the excess real?** Reproduce the table from `.local/atmosphere/3a/pairs.csv` (`model850_*`, `era850_*`) by basin, latitude and local season, even and odd years separately. The 5–9° samples are small in the south, 58 and 43 pairs. Compare with an ocean-area mean, since storms sample only part of the region.
2. **What kind of error is it?** Separate wrong strength, wrong direction, and trades that reach too far in latitude or longitude. Each needs a different correction.
3. **What causes it?** Consider the missing warm pool, the pressure gradient, and the friction or damping used near the equator, in [model.py](../../tools/atmosphere/model.py). Say what the saved data can and cannot settle.
4. **How should it be corrected?** Compare simple forms by arithmetic on the saved pairs, for example a strength factor by latitude, a north–south factor only, or one tied to sea warmth or distance from land. Size on even years, check on odd.
5. **Does fixing this region help the rest?** Show every basin before and after, with the SW Pacific split at 155°E. Name any that get worse, especially Australia, SW Indian and NW Pacific typhoons at ≥64 kt.

### Limits

- The correction acts inside the typhoon band only. The frozen winds stay unchanged. If the cause lies in them, say so as a separate proposal.
- It must work on generated worlds, which have other continents and no ERA5. Use quantities every world has, never a longitude box or a Pacific constant.
- Keep the 1× wobble, drift, inertia and upper-wind weights as they are. No track runs, game or regression checks.
- Recommend one form and value for Codex to register, or explain why none is ready.

<a id="antigravity-review"></a>
## Antigravity review · 28 December 2026

**Read-only review complete. Stop for owner decision before Codex registers the track round.**

Reproduce every table below with:

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.review_trades_3a2
```

### Summary verdict

1. **The excess is real and splits into two separate 850 hPa errors.**
   - **Global cross-isobar equatorward inflow excess.** In [planetary_1p.py](../../tools/atmosphere/planetary_1p.py), `R_LOW_BASE = 0.06` and `R_EQ_LOW = 0.14` give a mean 850 hPa cross-isobar inflow angle `atan(r/f)` of `38.6°` at `5–9°` and `15.7°` at `12–16°` (global ocean annual inflow `63.9°` at `2.5–5°`, `37.8°` at `5–9°`, `15.4°` at `12–16°`, against ERA5 `6.1°`, `8.4°`, `6.6°`). This excess equatorward component is what leaves the five weakest dev-world births within `10°` of the equator with only `+0.35` to `+1.03 m/s` of poleward push before wobble.
   - **Flat wide-ocean westward trades.** Across `10–18°`, our model keeps `u850` nearly constant around `-5.3` to `-6.7 m/s` across open oceans, whereas ERA5 weakens strongly on the **western** edge of wide oceans (`S Pacific 170°E`: `-5.87` vs `-1.70`; `N Pacific 125–145°E`: `-3.77`/`-6.38` vs `+0.03`/`-3.66`; `S Indian 50°E`: `-5.33` vs `-2.37`).
2. **The owner's expectation holds on 850 hPa itself, but splits on IBTrACS storm motion.** Even replacing our model's 850 hPa wind with **exact ERA5 850 hPa** (`ERA850+Mod250`) cuts `SW Pacific 155–180°E` error from `4.69/5.18` to `2.55/2.98 m/s` and `SW Indian` from `2.14/2.43` to `1.50/1.58`, yet **raises NW Pacific typhoons `≥64 kt` from `0.80/0.87` to `1.81/1.81 m/s`**. NW Pacific's current low score relies on overly westward `850 hPa` trades (`-4.46` vs `-3.02`) masking a `+7.7 m/s` eastward bias in frozen `250 hPa` (`+8.09` vs ERA5 `+0.38`).
3. **Verdict on the three exometeorology mechanisms from Gemini:**
   - **1. Basin fetch (`d_east`, eastward distance to land) — strong physical match for 850 hPa.** Using a `land_frac < 0.35` ocean mask smoothed at `6°`, `d_east` cleanly separates wide-ocean western edges (`SWP 165°E = 119.6°`, `NWP 135°E = 125.3°`, `SWInd 65°E = 81.6°`) from narrow or sheltered basins (`NAtl 55°W = 34.1°`, `Aus 130°E = 28.4°`, `NInd 75°E = 5.3°`) and transfers cleanly to generated worlds (`≥60°`: `11-dev` `0.0%`, `earth30` `42.6%`, `earth40` `27.9%` vs Earth `34.9%`). Adding `d_east` damping cuts 850 hPa RMSE vs ERA5 in SWP (`4.15 → 2.30 m/s`) and NWP (`3.83 → 2.71 m/s`), cuts SWP IBTrACS error to `3.13/3.59`, and improves Aus, SWInd, NAtl, and NEP — **but unmasks frozen NW Pacific `250 hPa` (`NWtyp 0.80/0.87 → 1.50/1.68`)**. Adding an explicit poleward western-edge shift (`EastHigh`) adds no meaningful gain over `d_east` damping alone (`SWP 3.12/3.56` vs `3.13/3.59`).
   - **2. Zonal land-blocking fraction (`hem_land`) — reject for the typhoon band.** Its large Earth-1B IBTrACS gain (`Comb 2.09/2.10 → 1.67/1.70`, `SWP 4.69/5.18 → 3.19/3.69`) is compensating for Earth 1B's `+12.2 °C` warm ocean bias at `46°S` (which starves SH `u250` to `+5.74` vs ERA5 `+10.18 m/s`). It actually **worsens** 850 hPa ocean RMSE vs ERA5 (`Global 2.92 → 3.28 m/s`, `Aus 2.84 → 3.31`, `EPacS 2.34 → 3.39`). At 850 hPa the SH ridge latitude is already accurate (`29.5°` vs ERA5 `29.6°`), and on generated worlds SH `u250` at `16–22°S` is already `+16.5–16.9 m/s` (stronger than ERA5), so an open-hemisphere eastward bleed would over-boost generated worlds. Earth also has only two hemispheres (one degree of freedom).
   - **3. Continental thermal offset — already in the frozen model.** `P3_belts` (`RIDGE_SUPPRESS_MAX = 0.70`) and `U2_broad`/`M2_I` already break the ridge and soften/flip summer trades over Australia (`Aus 110–<155°E` is already `1.13/1.42 m/s`, and `135°E` DJF is slightly over-flipped at `+2.51` vs ERA5 `-0.54`). Extra warm-land softening barely moves open-ocean `155–180°E` (`4.65/5.13 → 4.59/5.08`).

### 1. Is the excess real?

Saved `.local/atmosphere/3a/pairs.csv` (`model850 - era850`, positive westward / equatorward, m/s) reproduced on `even` and `odd` splits separately:

| Region | Band | Split | N | `m_west` / `e_west` (`d_west`) | `m_eqw` / `e_eqw` (`d_eqw`) | Angle |
|---|---|---|---:|---:|---:|---:|
| SW Pacific 155–180°E | 5–9° | even / odd | 25 / 33 | 4.49/1.11 (`+3.38`) / 6.15/2.76 (`+3.39`) | 2.53/−0.89 (`+3.41`) / 3.51/−0.53 (`+4.04`) | 67.9° / 40.5° |
| SW Pacific 155–180°E | 9–12° | even / odd | 144 / 205 | 5.64/1.52 (`+4.12`) / 6.06/2.23 (`+3.83`) | 1.94/−0.51 (`+2.45`) / 2.22/−0.51 (`+2.73`) | 37.5° / 33.0° |
| SW Pacific 155–180°E | 12–16° | even / odd | 545 / 434 | 5.75/2.09 (`+3.66`) / 5.75/2.01 (`+3.75`) | 0.89/−0.04 (`+0.93`) / 1.06/−0.25 (`+1.31`) | 10.0° / 17.6° |
| SW Pacific 155–180°E | 16–20° | even / odd | 448 / 351 | 5.00/2.78 (`+2.22`) / 4.93/2.84 (`+2.08`) | 0.28/0.14 (`+0.13`) / −0.01/0.25 (`−0.25`) | 0.2° / 5.1° |
| Australia 110–<155°E | 5–9° | even / odd | 23 / 20 | 2.02/1.71 (`+0.31`) / 2.82/2.46 (`+0.36`) | 1.41/1.09 (`+0.32`) / 1.99/1.11 (`+0.88`) | 2.4° / 10.9° |
| Australia 110–<155°E | 12–16° | even / odd | 899 / 841 | 1.23/1.69 (`−0.46`) / 2.41/2.48 (`−0.07`) | 0.86/0.53 (`+0.33`) / 1.24/0.79 (`+0.46`) | 17.5° / 9.7° |
| NW Pacific | 5–9° | even / odd | 388 / 541 | 5.60/3.90 (`+1.70`) / 5.64/4.03 (`+1.61`) | 4.42/0.75 (`+3.67`) / 4.42/0.76 (`+3.65`) | 27.4° / 27.3° |
| N Indian | 5–9° | all | 223 | 4.45/1.58 (`+2.87`) | 3.49/0.98 (`+2.51`) | 6.3° |
| SW Indian | 5–9° | even / odd | 188 / 95 | 4.68/3.39 (`+1.29`) / 3.86/1.11 (`+2.75`) | 2.29/1.39 (`+0.90`) / 2.11/0.94 (`+1.17`) | 3.8° / 11.7° |

The `5–9°` south samples are small (`25/33` in SWP, `23/20` in Aus), but the **ocean-area mean** (`land_frac ≤ 0.5`, cosine-weighted) confirms the exact same pattern across both local summer and autumn:
- `SW Pacific 155–180°E`, `5–9°` annual: `d_west = +2.45`, `d_eqw = +4.28` (autumn `d_eqw = +4.51`, inflow angle `36.3°` vs ERA5 `−23.1°`); `12–16°` summer `d_west = +4.45`, autumn `+3.89`.
- `Australia 110–<155°E`, `5–9°` annual: `d_west = −0.30`, `d_eqw = +1.21` (still has an inflow excess in autumn, `+1.50`); `12–16°` annual `d_west = −0.98`, `d_eqw = +0.43`.
- `N Atlantic`, `5–9°` annual: `d_west = −0.22`, `d_eqw = +4.48` (inflow angle `39.3°` vs `1.6°`).

### 2. What kind of error is it?

- **Not ridge latitude.** Subtropical ridge (`u850 = 0` on ocean in local summer+autumn) is already close globally: SH `29.5°` vs ERA5 `29.6°`, NH `31.0°` vs `30.4°`. In SWP it is slightly equatorward (`29.4°` vs `31.7°`), which would weaken trades rather than strengthen them.
- **Error A — wrong direction (excess cross-isobar inflow) everywhere near the equator.** Global ocean-area annual inflow angle `atan2(eqw, west)`:
  - `2.5–5°`: `63.9°` vs ERA5 `6.1°` (`d_eqw = +2.46`)
  - `5–9°`: `37.8°` vs ERA5 `8.4°` (`d_eqw = +2.59`; winter `+4.07`, autumn `+2.63`)
  - `9–12°`: `20.6°` vs ERA5 `7.9°` (`d_eqw = +1.32`)
  - `12–16°`: `15.4°` vs ERA5 `6.6°` (`d_eqw = +0.81`)
  - `16–20°`: `12.0°` vs ERA5 `6.2°` (`d_eqw = +0.35`)
- **Error B — missing zonal variation across wide oceans.** In `10–18°` (local summer+autumn), model `u850` is nearly flat while ERA5 drops sharply toward the western edge of wide oceans:
  - `S Pacific`: `170°E` `−5.87` vs `−1.70` (`d = −4.17`), `190°E` `−5.98` vs `−2.65` (`−3.34`), `230°E` `−6.06` vs `−6.57` (`+0.51`).
  - `N Pacific`: `125°E` `−3.77` vs `+0.03` (`−3.80`), `145°E` `−6.38` vs `−3.66` (`−2.72`), `185°E` `−6.67` vs `−7.48` (`+0.81`).
  - `S Indian`: `50°E` `−5.33` vs `−2.37` (`−2.97`), `80°E` `−5.30` vs `−4.26` (`−1.05`).

### 3. What causes it?

- **Equatorial damping in `planetary_1p.py` explains Error A directly.** At `5–9°`, `|f| = 0.131` and `r_low_eff = 0.102`, giving `atan(r/f) = 38.6°`, matching the measured `37.8°` ocean inflow angle almost exactly. Because the typhoon band reads 850 hPa directly, it inherits surface-like cross-isobar turning instead of free-tropospheric flow.
- **Missing west-Pacific warm pool explains only a minor fraction of Error B.** Evaluating the frozen model on `observed_temperature` (no double-counted O3 anomaly):
  - `SW Pac 155–180°E` `u850`: `12–16° DJF` improves from `−5.15` to `−4.52` vs ERA5 `−0.71` (`14%` of the gap); `12–16° MAM` from `−6.65` to `−5.87` vs `−2.76` (`20%`).
  - Meanwhile `obsT` raises `u250` dramatically (`SWP 16–22° DJF`: `+4.39 → +11.44` vs ERA5 `+10.74`), cutting SWP IBTrACS error from `4.69/5.18` to `2.72/3.20` — mostly from `250 hPa` temperature gradient restoration, not `850 hPa`.
  - Earth 1B ocean `T_sl` at `14°S` in DJF has only `0.33 °C` standard deviation (`26.29–28.90°C`), so sea-warmth cannot index a trade correction on Earth 1B. Earth 1B is also `+12.2 °C` too warm over ocean at `46.2°S` (`+22.4` vs ERA5 `+10.2°C`).
- **`P3_belts` `BELT_REDIST_FRAC = 0.50` is minor:** turning it off changes `SW Pac 12–16°S` DJF `u850` from `−5.46` to `−5.22 m/s` (`0.24 m/s`).
- **What saved data cannot settle:** without an ERA5 850 hPa geopotential height gradient check, we cannot separate how much of the remaining wide-ocean western bias (`d_east`) belongs to missing Walker/SPCZ pressure forcing versus missing eddy momentum transport.

### 4 & 5. Candidate comparison and cross-basin impact

Sized on **even** years, checked on **odd** years. All candidates act inside the typhoon band only on `850 hPa` before blending with unchanged `250 hPa` and `2 m/s` drift.

| Candidate | `Comb` (even/odd) | `SWP155` | `Aus110` | `NWP` | `NWtyp ≥64 kt` | `NEP` | `NAtl` | `NInd` | `SWInd` | 850 RMSE `Global / SWP / NWP` |
|---|---|---|---|---|---|---|---|---|---|---|
| `Base` (retained band) | 2.09/2.10 | 4.69/5.18 | 1.13/1.42 | 0.84/0.83 | 0.80/0.87 | 1.46/1.32 | 1.60/1.33 | 1.59/2.20 | 2.14/2.43 | 3.40 / 4.15 / 3.83 |
| `ERA850+Mod250` (ceiling) | 2.04/2.13 | 2.55/2.98 | 1.21/1.38 | 1.60/1.74 | 1.81/1.81 | 1.53/1.45 | 1.15/0.92 | 1.38/2.00 | 1.50/1.58 | 0.00 / 0.00 / 0.00 |
| `ERA850+ERA250` (ref) | 1.62/1.67 | 1.42/1.87 | 0.91/0.99 | 1.35/1.47 | 1.31/1.35 | 0.99/0.82 | 1.30/1.25 | 1.67/2.02 | 1.80/1.79 | — |
| `V_rfree=0.025_eqw` | 1.98/1.98 | 4.65/5.13 | 1.29/1.42 | 0.84/0.83 | 0.76/0.85 | 1.16/1.06 | 1.33/1.01 | 1.62/2.19 | 2.18/2.40 | 2.81 / 3.59 / 3.38 |
| **`V_ek_rf=0.025`** | **2.02/2.03** | 4.65/5.13 | **1.12/1.42** | **0.82/0.82** | **0.75/0.84** | **1.34/1.20** | **1.32/1.01** | **1.60/2.19** | **2.18/2.40** | **2.92 / 3.65 / 3.43** |
| `V_ek_cap=0.8` | 2.01/2.02 | 4.64/5.12 | 1.12/1.42 | 0.84/0.83 | 0.76/0.84 | 1.31/1.17 | 1.28/0.94 | 1.61/2.19 | 2.19/2.40 | 2.91 / 3.60 / 3.38 |
| **`V_ek025+latU(0.35,16)`** | **2.00/2.01** | 4.57/5.02 | **1.09/1.37** | **0.78/0.77** | **0.74/0.87** | **1.34/1.19** | **1.33/1.05** | **1.47/2.05** | **2.09/2.30** | **2.90 / 3.44 / 3.25** |
| `V_ek025+fetch(0.45)` | 1.96/1.98 | 3.13/3.59 | 1.02/1.24 | 1.24/1.33 | 1.50/1.68 | 1.34/1.20 | 1.32/1.01 | 1.60/2.19 | 1.89/2.06 | 2.92 / 2.30 / 2.71 |
| `V_ek025+EastHigh` | 1.95/1.97 | 3.12/3.56 | 1.02/1.25 | 1.27/1.35 | 1.49/1.68 | 1.34/1.20 | 1.32/1.01 | 1.60/2.19 | 1.90/2.06 | 2.90 / 2.19 / 2.58 |
| `V_ek025+hem_bleed(2.5)` | 1.67/1.70 | 3.19/3.69 | 1.19/1.16 | 0.82/0.82 | 0.75/0.84 | 1.34/1.20 | 1.32/1.01 | 1.60/2.19 | 1.17/1.30 | 3.28 / 2.71 / 3.43 |
| `V_ek025+cont(0.5)` | 1.99/2.01 | 4.59/5.08 | 0.99/1.27 | 0.83/0.84 | 0.78/0.89 | 1.31/1.16 | 1.37/1.10 | 1.50/2.08 | 2.14/2.36 | 2.90 / 3.61 / 3.37 |

**Why `V_ek_rf=0.025` beats naive latitude scaling (`V_rfree=0.025_eqw`).** Scaling all equatorward `v850` down worsens Australia on even years (`1.13 → 1.29 m/s`) because it removes real pressure-driven monsoon/cross-equatorial flow where trades are weak. Tying the correction to the westward trade component `max(0, -u850)` removes only the spurious Ekman inflow caused by `planetary_1p`'s excess `r_low_eff`.

**Crossing-birth margin (99 dev-world births within `10°`, before wobble):**

| Rule | `<1.0 m/s` | `<1.5 m/s` | Weakest 5 poleward pushes, m/s |
|---|---:|---:|---|
| `Base` | 4 | 5 | `+0.35`, `+0.37`, `+0.66`, `+0.89`, `+1.03` |
| `V_lat(0.8,16)` | 0 | 1 | `+1.30`, `+1.59`, `+1.91`, `+2.00`, `+2.01` |
| `V_ek_rf=0.025` | 0 | 0 | `+1.62`, `+1.79`, `+1.79`, `+1.88`, `+2.03` |
| `V_ek_cap=0.8` | 0 | 0 | `+1.64`, `+1.88`, `+1.90`, `+1.92`, `+2.03` |
| `V_ek025+latU(0.35,16)` | 0 | 0 | `+1.62`, `+1.79`, `+1.79`, `+1.88`, `+2.03` |
| `V_ek025+fetch(0.45)` | 0 | 0 | `+1.62`, `+1.79`, `+1.79`, `+1.88`, `+2.03` |

Every Ekman-based option raises all five crossing birthplaces cleanly above the `0.5–0.6 m/s` wobble mean that triggered crossings on extra seeds.

### Recommendation for Codex's approved round (awaiting owner decision)

1. **N–S arm (recommended):** `V_ek_rf=0.025`
   - Formula inside the typhoon band on `850 hPa` only, using frozen `planetary_1p` constants (`r_low_base = 0.06`, `r_eq_low = 0.14`, `eq_width = 10°`):
     `r_old = sqrt(0.06² + (0.14 · exp(-(lat/10)²))²)`
     `fade = 1 - clip((|lat| - 25) / 10, 0, 1)`
     `dv = fade · (max(0, r_old - 0.025) / hypot(|sin(lat)|, r_old)) · max(0, -u850)`
     `v850_new = v850 + sign(lat) · min(dv, max(0, -sign(lat) · v850))`
   - Zero regressions in Aus, SWInd, or NWtyp; cuts global 850 hPa RMSE `3.40 → 2.92 m/s`; clears the crossing-birth margin (`min +1.62 m/s`).
2. **Both-parts arm — owner choice before Codex registers:**
   - **Path A (zero regressions, recommended for closing this round cleanly):** `V_ek025+latU(0.35,16)` — adds `u850_new = u850 · (1 - 0.35 · cos²(π·|lat|/32°))` for `u850 < 0` and `|lat| < 16°`. Improves or holds every basin/subset on both splits (`Comb 2.00/2.01`, `Aus 1.09/1.37`, `NWtyp 0.74/0.87`, `SWInd 2.09/2.30`), while leaving `SWP 155–180°E` `12–22°S` (`4.57/5.02`) as a documented limitation.
   - **Path B (include Gemini #1 basin fetch now):** `V_ek025+fetch(0.45)` — adds `u850_new = u850 · (1 - 0.45 · ramp(d_east, 55°, 120°) · (1 - ramp(|lat|, 18°, 26°)))` for `u850 < 0`, where `d_east` is eastward distance to the next `land_frac ≥ 0.35` barrier smoothed at `6°`. Cuts SWP (`3.13/3.59`, 850 RMSE `2.30`) and improves Aus/SWInd/NAtl/NEP, **but requires the owner to waive the NW-typhoon rejection gate** (`0.80/0.87 → 1.50/1.68`, still better than exact `ERA850+Mod250` at `1.81/1.81`).
3. **Suggested "clearly worse" threshold for Codex's registration:** `>+0.10 m/s` on either parity split in Australia `110–<155°E`, SW Indian, or NW Pacific typhoons `≥64 kt` (unless Path B is chosen with the NW-typhoon waiver noted above).
4. **Keep frozen winds untouched for 3A-2.** The root causes live in Phase 1's frozen `planetary_1p.py` (`R_EQ_LOW = 0.14`, `R_LOW_BASE = 0.06` at 850 hPa; no wide-ocean `d_east` asymmetry) and `upper_1u.py` (`FZ` NW Pacific `250 hPa` eastward bias). If addressed at all, handle them as a separate scoped Phase 1/4 proposal, not inside this round.

### Owner decision · 28 December 2026

Proceed with **Path A** for Codex's approved round: compare `W1` as it is, `V_ek_rf=0.025` (N–S only), and `V_ek025+latU(0.35,16)` (both parts), with rejection threshold `>+0.10 m/s` on either parity split in Australia `110–<155°E`, SW Indian, or NW Pacific typhoons `≥64 kt`. Keep frozen winds untouched for 3A-2. **Deferred for a later revisit:** wide-ocean trade winds (including Gemini #1's `d_east` basin fetch) and the remaining `SW Pacific 155–180°E` `12–22°S` miss, to be revisited alongside frozen `850 + 250 hPa` winds so `250 hPa` eastward bias does not offset the fix.

## Path A registration · 28 December 2026

One offline round on 2cc6246. Inherit all 15 SHA-256 inputs from the [steering revision](3a-steering-revision.md) and its motion manifest, verified by revision_3a2.inputs. [Limited-round](3a-limited.md) W1 control, unchanged 1× regional anomaly, physical speed, six-hour steps, 12-hour inertia, 2 m/s drift scale and component weights. Only the sampled low wind changes before blending. V uses [v_ek_rf](../../tools/atmosphere/review_trades_3a2.py) at 0.025 on the original vector, UV adds the Path A westward reduction above, also using original u. No moving systems.

- Earth uses the review's Q4C climatological comparison (zero mean wobble). Both splits were seen during review. Freeze even-year sizing and report odd checks without selection or refit. For original and bend separately, group by parity, basin, season, latitude bin and intensity, ≥10 rows and ≥3 storm IDs. Count-weight vector errors of group means within basin, average six unsplit basins equally then average the two samples. Also regroup at 155°E and for NW ≥64 kt. Reject if original error exceeds W1 by more than 0.10 m/s on either split in any protected subset above. Report seasons and bend separately.
- All three development worlds, shared seed −1401110502 and replacements 1–20. Repeat each of 425 births at its exact annual date in years 0–2 and include 16 prior tails once per seed. Require no crossing through hour 336 including after expiry and no active speed ≥30 m/s (1e−9 tolerance). Separate active and post-expiry events. Require ≥4° median day-five separation per seed across common three-year survivors, all three year pairs. Report actual-calendar pooled turns per world (≥20 five-day tracks, 15–85% turn, 90th–10th percentile span ≥6°), stalls and fast tracks. Check pooled turns on every seed. On own seed repeat seam and reverse replay and report natural close bins against 2.5° as context. No claim of independent worlds or natural coverage.
- Save per-path seed, world, ID, arm, dates, crossings, peaks and day-five endpoints, calendar audits, grouped errors, hashes and timing under .local/atmosphere/3a/trades/. Publish seed, separation, turn and Earth tables plus paired actual-calendar SVGs under 3a2/trades/. Stop for owner review. No second attempt.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.trades_3a2
```

## Path A result · 28 December 2026

**Both corrections stopped the crossings. Neither passed every gate.** On seed 17 in 11-dev, 39 of 100 five-day UV storms turned. Their central 80% of turning latitudes spanned **5.946°**, short of 6°. W1 and V also missed there (5.648° and 5.558°). This was the sole failed world/seed combination for pooled turns out of 63 per version. Combining worlds would hide it. The shared world seed passed in all three worlds.

**Owner decision · 28 December 2026.** Retain UV for offline steering. The owner accepted the 5.946° turn spread only on 11-dev seed 17. The 6° threshold stands elsewhere. It improved the spread over W1 on that case, eliminated the observed crossings and gave the smallest combined motion error on both splits. W1 remains the comparison control. No refit or second attempt.

### Generated tracks

[11-dev](3a2/trades/11-dev.svg) · [Earth30](3a2/trades/11-dev-earth30.svg) · [Earth40](3a2/trades/11-dev-earth40.svg). Each row follows the same births on the shared seed. Orange marks birth IDs implicated on any repeat.

| Version | Crossings through 336 h | Active crossings | Lowest seed median at day five | Highest active speed | Shared seed stalls / fast |
|---|---:|---:|---:|---:|---:|
| W1 | 12 | 11 | 4.30° | 19.55 m/s | 235 / 49 |
| V | 0 | 0 | 4.23° | 19.54 m/s | 220 / 54 |
| UV | 0 | 0 | 4.23° | 19.54 m/s | 223 / 48 |

[21 seeds](3a2/trades/seeds.csv) × (425 births × 3 years + 16 tails) = 27,111 paths per version. These reuse the same birthplaces. [Crossing details](3a2/trades/crossings.csv) list the first crossing hour and lifetime in hours. The alive column describes day-five survival. [Turn counts and movement flags](3a2/trades/turns.csv) use the actual calendar, excluding tails. Hemisphere rows are diagnostic.

On the shared seed, 963 [common comparisons](3a2/trades/pairs.csv) gave 5.21° / 5.22° / 5.22° for W1 / V / UV. The common cohort differs from the earlier eight-version round. [Natural pairs](3a2/trades/separation.csv) gave 7.62° / 7.57° / 7.40° within two days (11 pairs) and 3.74° / 3.69° / 3.65° over two through five days (14 pairs). Both exceed 2.5°. Natural coverage remains open.

### Earth motion

Even / odd vector errors in m/s. [Original and bend by season and basin](3a2/trades/scores.csv) and [combined means](3a2/trades/combined.csv). The sector rows use the full original latitude mask. They do not isolate the deferred 12–22°S problem.

| Original sample unless marked | W1 | V | UV |
|---|---:|---:|---:|
| Australia 110–<155°E | 1.13 / 1.42 | 1.12 / 1.42 | 1.09 / 1.37 |
| SW Pacific 155–180°E | 4.69 / 5.18 | 4.65 / 5.13 | 4.57 / 5.02 |
| SW Indian | 2.14 / 2.43 | 2.18 / 2.40 | 2.09 / 2.30 |
| NW Pacific | 0.84 / 0.83 | 0.82 / 0.82 | 0.78 / 0.77 |
| NW Pacific ≥64 kt | 0.80 / 0.87 | 0.75 / 0.84 | 0.74 / 0.87 |
| NE Pacific | 1.46 / 1.32 | 1.34 / 1.20 | 1.34 / 1.19 |
| N Atlantic | 1.60 / 1.33 | 1.32 / 1.01 | 1.33 / 1.05 |
| N Indian | 1.59 / 2.20 | 1.60 / 2.19 | 1.47 / 2.05 |
| Original and bend combined | 2.09 / 2.10 | 2.02 / 2.03 | 2.00 / 2.01 |

Neither correction exceeded +0.10 m/s. At full precision UV raised odd NW typhoon error by 0.0024 m/s. V raised even SW Indian by 0.0374 and even N Indian by 0.0130 m/s. Both splits were visible before registration.

The [runner](../../tools/atmosphere/trades_3a2.py) ran in two parts during implementation. The registered command ran tracks first (29.5 s), including input hashes, seam and cold reverse replay. With the same PYTHONPATH, `python3 -B -c 'from tools.atmosphere.trades_3a2 import report; report()'` scored Earth and produced the tables and maps from saved tracks (2.8 s). The finished module calls both in order. All three SVGs parsed. No game, regression suite, ocean, spacing, meetings or 3B work.

## Claude Code review brief

Review `2cc6246..1c35d16` in a fresh session. Compare registration `55b2842` with [the runner](../../tools/atmosphere/trades_3a2.py), [published evidence](3a2/trades/) and saved rows under `.local/atmosphere/3a/trades/`.

- Check that UV uses the original low wind for both corrections, that the Earth and generated paths use the same correction, and that W1, frozen winds and motion settings are preserved.
- Trace the 21-seed counts, crossing and lifetime definitions, common survivors, cap and pooled turns. Preserve the accepted seed 17 exception in the record.
- Check the parity and seasonal grouping, protected basin deltas at full precision and how the maps identify repeated births. Distinguish evidence limitations from implementation defects.
- Return findings with file and line references to the owner. Read-only review using saved data. No new track run, refit, gameplay checks or 3B work.

<a id="claude-review"></a>
## Claude Code review · 28 December 2026

**No code defect, and the headline results reproduce. Keep UV, but note that it makes some seasons clearly worse.** Read-only review of `2cc6246..1c35d16` from saved data. No track runs, refit or game checks.

### Some seasons get worse

"Neither correction exceeded +0.10 m/s" above holds for the registered gate, which uses full-year averages of the protected subsets. It does not hold by season. The figures are in [scores.csv](3a2/trades/scores.csv) but the result did not mention them. Errors in m/s, even / odd years, original sample:

| Subset | Samples | W1 | V | UV |
|---|---:|---:|---:|---:|
| NW Pacific ≥64 kt, Dec–Feb | 214 / 174 | 1.04 / 0.83 | 1.45 / 1.16 | 1.61 / 1.30 |
| NW Pacific, Dec–Feb | 679 / 642 | 1.02 / 1.32 | 1.64 / 1.82 | 1.64 / 1.64 |
| SW Indian, Sep–Nov | 560 / 339 | 1.36 / 1.74 | 1.88 / 2.12 | 1.76 / 1.97 |

- December to February is about 7% of the NW Pacific typhoon samples, so the full-year average hides it. An extra 0.5 m/s could shift a track by roughly 2° over five days.
- Likely cause: for those typhoons the uncorrected 850 hPa flow toward the equator averages 2.05 m/s against 1.70 in ERA5. There is little real excess to remove.
- Not a gate failure. Suggest looking at it with the deferred 850 + 250 hPa wind work.

### Limits of the evidence

- **Four births.** All 12 W1 crossings come from four birth IDs in Earth30 and Earth40. Seeds 1–5 had been seen before the correction was designed. On the unseen seeds 6–20, W1 crossed 8 times and UV never did. This supports the fix at these birthplaces, not on new worlds.
- **Maps.** Nothing crossed on the shared seed they show. Orange marks births that crossed on other seeds, so the maps cannot show a crossing being fixed.
- **Fast tracks and loops, all 21 seeds.** Fast tracks were 1,080 / 1,221 / 1,111 for W1 / V / UV. V and UV each add one loop, storm 2041837970427766598 in 11-dev on seed 10.
- **One run.** Track files postdate the registration commit. Saved data cannot prove there was no other run.

### Smooth the equator before any game use

The correction removes only flow toward the equator, so its sign flips there ([review_trades_3a2.py](../../tools/atmosphere/review_trades_3a2.py), `v_ek_rf`). With 6 m/s trades and 3 m/s northward flow, the northward part jumps from 0 to 3 m/s across the line. This is the registered formula. No UV storm was closer than 9° on day five, so it had no visible effect here.

### Confirmed

- UV uses the original low wind for both parts. Earth and generated paths share `lower` in [trades_3a2.py](../../tools/atmosphere/trades_3a2.py).
- All 441 W1 tracks on the shared seed match the limited round exactly. All 15 input hashes match.
- Path counts, crossings, separation, top speeds, pooled turns and Earth scores were recomputed from saved rows and agree.
- Seed 17 in 11-dev is the only pooled turn miss, for every version. The owner's exception is recorded correctly at 5.946° for UV.
