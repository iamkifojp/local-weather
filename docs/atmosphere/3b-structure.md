# 3B-1 · Independent Size, Intensity, Radial Structure, and Coupled Steering

## Registration · 28 December 2026

Base commit `0c7f855`. Offline round **3B-1** as approved by the owner on 28 December 2026: verify independent intensity and outer circulation size, environmental ablations, physically consistent radial pressure/wind/rain structure, a pure exposure sampler, and coupled steering replay **before** adding the storm trail in **3B-2**.

No changes to `src/`, `Mod/`, `tests/`, `tools/atmosphere/reference_3a/`, frozen Phase 1/2/3A modules, or `parity-beta*`. No RimWorld launch or remote push.

### Pinned inputs

```text
2a9886d42cdaa6139a6f1eb3e32ba8a36f31e11445a3826242c1e76fbb5f6bee  .local/11g-typhoon/full-local-weather-11-dev.tsv
37678b47416f2b17f3301c0e30f040302d30800a240580107583ff35bee68f31  .local/11g-typhoon/full-local-weather-11-dev-earth30.tsv
28c7d7c3a4e51581d5f6021c0b9d76f47ab83b6cb7955cc183bae8cc430d99da  .local/11g-typhoon/full-local-weather-11-dev-earth40.tsv
2c81157efa284698791af929c2245fd71080b2dcf4d1ef8e253e619e009909fc  .local/atmosphere/3a/tracks/11-dev.npz
df18f1a1f40b0c87d136994aa905f69b1a50c83f6fe5d1ff655a9950a498df5b  .local/atmosphere/3a/tracks/11-dev-earth30.npz
eaf808e9a8e798dd05f0e7a13b40401789ba3c0ff6d5ddaa89e8ff48295970bb  .local/atmosphere/3a/tracks/11-dev-earth40.npz
d16c06138c7f6a7b7016dc79051dfed587bb135ac364a6f5230ddac7cd1d4a60  .local/atmosphere/3a/calendar/rolls.csv
3c3cf88a6b1f047ba208ed7d2b51f5ab3641ad19c552fd4e405df83182c01ad1  .local/atmosphere/2b/11-dev.tsv
ac06bc4015063b880cfe8c3cd07f6fdbe43acbd58d07e5e392a37b178e868b81  .local/atmosphere/2b/11-dev-earth30.tsv
1e6cea36cdeedaed1d1b960c2633a33045b203be97f87ac19630cc2a9f058aa1  .local/atmosphere/2b/11-dev-earth40.tsv
```

### Unified water source

- **Single source for both formation and growth:** `2C` water via `trace_2b.prepare(grid, OWN)` and cyclic raised-cosine bracket `sea_2c.w.fronts._cyclic_bracket(tick / DAY)` over days 5/20/35/50, with `grid.ocean_frac[i, j] > 0` wet-cell guard (identical to `calendar_3a2.py`).
- **Formation gate:** From `rolls.csv` (years −2..3; scoring years 0..2 plus prior survivors), retain only rolls whose birth cell has finite `2C` sea temperature `≥ 26.0 °C`. This yields **483** warm-water rolls in years 0–2 (`11-dev`: 161, `11-dev-earth30`: 162, `11-dev-earth40`: 160; 62–100 per hemisphere) with zero sub-26 °C births.
- **Unknown/unmapped water:** `not isfinite(sea)` supplies zero heat (cannot intensify).

### Environmental inputs (world-agnostic, zero Earth coordinates)

- `sst` (°C): `2C` water (`nan` if unmapped/all-land).
- `land` ∈ [0, 1]: 1° belt-cell land fraction from `tracks_3a2.Surface(path)`.
- `land_5deg` ∈ [0, 1]: `smooth_spherical(grid.land_frac, 5.0°, lat, grid_deg)`.
- `q_env` ∈ [0.05, 1.0]: environmental moisture index distinct from raw SST:
  `clip((1 − 0.70 · land_5deg) · (0.85 − 0.025 · p_sfc_rel_hpa) · clip((sst_eff − 12) / 14, 0.25, 1.0), 0.05, 1.0)`, using `t_sl_c` when `sst` is `nan`.
- `shear` (m/s): `hypot(hi_u − lo_u, hi_v − lo_v)` from scaled `tracks_3a2.Winds(world)`.
- `vort_env`, `conv_env` (m/s per 10°): spherical gradients of `6°`-smoothed scaled `bg` lower wind:
  `vort_env = sign(lat) · (dv/dx − du/dy)`, `conv_env = −(du/dx + dv/dy)`.
- `p_env_hpa` (hPa): `1013.25 + p_sfc_rel_hpa + dp_2a`.
- `p_ring_diff` (hPa): `p_sfc_smooth_12deg − p_sfc_smooth_4deg` (positive in broad troughs, negative in tight ridges).
- `front_interact` ∈ [0, 1]: nearest active 2A `"low"` (`blend_bounded`, `front_variety=True`) within 15°, scaled by `amp · max(0.3, front_strength) · (1 − dist / 15)`.

### Independent state with memory (`dt = 6 h`)

- **State:** `(v_max, r_outer, front_phase, age_h)` keeping one centre and storm ID.
- **Initial values:** `v_max0 = 14.0 m/s` (identical for all births). If an active 2A low is within 12°, `r_outer0 = clip(0.55 · low.radius_deg, 2.8°, 6.0°)`; otherwise uniform deterministic `blake2b(world_seed, storm_id)` in `[2.8°, 5.6°]`, strictly independent of `v_max0`.
- **Vigour:** deterministic `blake2b(world_seed, storm_id)` in `[0.82, 1.18]`.
- **Intensity (`v_max`, m/s; `τ_int = 24 h`; `Δv ∈ [−12.0, +9.0]` m/s per 6 h; cap 336 h with linear fade over hours 312..336):**
  - `v_mpi = 0` if `sst < 26` or non-finite, else `20 + 52 · clip((sst − 26) / 6, 0, 1)`.
  - `f_moist = clip((q_env − 0.15) / 0.70, 0, 1) ** 0.7`.
  - `f_shear = 1 / (1 + (max(0, shear − 6) / 14) ** 2)`.
  - `v_target = vigour · v_mpi · (0.45 + 0.55 · f_moist) · f_shear`.
  - Warm ocean growth: relax toward `v_target` with rate `(1 − exp(−dt / 24)) · (1 − land)`.
  - Cold/sheared/dry ocean decay: `exp(−dt · (0.0045 · max(0, 26 − sst) + 0.008 · max(0, (shear − 14)/10) + 0.006 · max(0, 0.40 − q_env)) · (1 − land))`, weakened by up to 40% during baroclinic interaction (`front_interact > 0.25`, `|lat| > 24°`, `sst < 26`).
  - Land decay: multiply by `exp(−0.075 · land · dt)` (guarantees zero gain when `land == 1` and stationary decay).
  - Active flags: `core_active = v_max_eff >= 10.0 m/s`, `rain_active = r_rain > 0` while `v_max_eff >= 7.5 m/s` and `h < 336`. Dry cutoff (`q_env < 0.28`, `v_max_eff < 15.0`, `front_phase < 0.25`) sets `r_rain = 0`.
- **Outer circulation size (`r_outer`, degrees; clamped `[2.0°, 11.5°]`; `τ_size = 60 h`; `Δr ∈ [−0.30°, +0.40°]` per 6 h):**
  - `r_target = clip(4.0 + d_inflow + d_press + d_lat + d_age + d_front, 2.2, 11.2)`:
    - `d_inflow = 1.2 · clip(vort_env / 1.5, −1.0, 1.5) + 0.8 · clip(conv_env / 1.5, −0.8, 1.2)`
    - `d_press = 1.0 · clip(p_ring_diff / 2.5, −1.0, 1.5)`
    - `d_lat = 2.4 · clip((|lat| − 12) / 30, 0, 1)`
    - `d_age = 1.4 · clip(age_h / 240, 0, 1)`
    - `d_front = 2.8 · front_interact · clip((|lat| − 15) / 20, 0.2, 1)`
  - Over dry land (`land > 0.6`, `front_interact < 0.2`), gently contract target toward `2.4°` (40% weight).
  - Intensity-only control: `r_outer_ctrl = 3.0 + 4.5 · clip((v_max − 10) / 50, 0, 1)`.

### Consistent radial profile & pure exposure sampler

- `r_max = clip(0.22 + 0.14 · r_outer − 0.005 · max(0, v_max − 20) + 0.55 · front_phase, 0.22, 0.45 · r_outer)`.
- `B = clip(1.15 + 0.75 · clip((v_max − 18) / 45, 0, 1) − 0.35 · clip((r_outer − 4) / 6, 0, 1) − 0.40 · front_phase, 0.90, 2.10)`.
- Tapered Holland profile `V_t(r) = v_max · h(r) · T(r)` where `T(r) = 1` for `r ≤ 0.75 · r_outer`, cosine taper to `0` at `r = r_outer`, strictly `0` for `r ≥ r_outer`. Exact peak `V_t(r_max) == v_max`.
- Exact 64-point Gauss-Legendre gradient-wind integral (`ρ = 1.15 kg/m³`, `R_m = r_deg · 111195.0`, `|f| = 2 · 7.2921e−5 · sin(|lat|)`):
  `ΔP(r) = (1 / 100) ∫_r^{r_outer} ρ (V_t(s)² / s + |f| V_t(s)) ds`, `p(r) = p_env_hpa − ΔP(r)`.
- Strictly ordered radii: `r_eye < r_max ≤ r_destructive (25.7 m/s) ≤ r_gale (17.5 m/s) ≤ r_outer`.
  - `r_eye = 0.55 · r_max` only if `v_max ≥ 33.0 m/s`, `front_phase < 0.55`, and `land < 0.50`; else `0`.
  - `r_rain = 0` under dry cutoff or `v_max < 7.5`; else `clip(r_outer · (0.85 + 0.35 · q_env + 0.30 · front_phase), 0.6 · r_outer, 1.45 · r_outer)`.
- Pure sampler `sample_exposure(profile, centre_lon, centre_lat, lon, lat)`:
  - Rotation: counterclockwise in NH (`centre_lat ≥ 0`), clockwise in SH (`centre_lat < 0`).
  - Inward spiral angle: `(18° + 10° · land) · sin(π · clip(r / r_outer, 0, 1))`.
  - Translation applied once: `0.55 · (1 − r / r_outer)² · (u_trans, v_trans)` for `r < r_outer` (stronger right flank NH, left flank SH; zero at rest).
  - Zero contribution strictly enforced beyond `r_outer` (wind/pressure) and `r_rain` (rain).

### Coupled steering replay

- Base: `Trade(t.Winds(world), "UV", seed)`, `1×` wobble, `physical` speed `0.0324`, `dt = 6 h`, `12 h` inertia.
- Intensity → steering weight: `w_east(v_max) = 0.20 + 0.12 · clip((v_max − 15) / 40, 0, 1)`, `w_north(lat, v_max) = max(trial.weight(lat), w_east(v_max))`.
- Size → beta drift: `d(r_outer) = 2.0 · clip(1.0 + 0.08 · (r_outer − 4.5), 0.85, 1.35)`.
- Check all **3A-2 movement marks** on settled world seed (`OWN = -1401110502`, years −1..2, `calendar_3a2.settle` with `strength = v_max_eff / 50.0`) and 21 seeds (`OWN` + `1..20`) on the `2C ≥ 26 °C` fixed births (repeated years 0..2 for day-5 separation):
  - zero crossings through hour 336,
  - median day-5 separation `≥ 4.0°`,
  - pooled turns `15–85%` and belt spread `≥ 6.0°` (hemispheres reported separately; flag `< 20`),
  - peak active speed `< 30 m/s`, zero invalid/jumps/oscillations/all-land intensity gains,
  - report `west48` (not a pass mark; do not tune steering for it).
- Verify cold reverse replay (exact) and `±180°` seam (`< 1e−8`).

### Outputs & run command

- Raw outputs & `manifest.json`: `.local/atmosphere/3b/`
- Published tables & plots: `docs/atmosphere/3b/{ablations,classes,coupled_marks,coupled_seeds,coupled_turns,west48}.csv` and `{canonical,lifecycle,crossings}.svg`.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m unittest -v tools.atmosphere.test_3b
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.run_3b
```
