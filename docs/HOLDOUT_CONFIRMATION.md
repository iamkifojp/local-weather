# Task 11h held-out confirmation · `local-weather-11-confirm`

Frozen tuning commit: **`8abd203`** (`git diff 8abd203 -- src/` empty). All 11 trial switches remain `false` by default.
World: `local-weather-11-confirm`, coverage `50%`, default Planetsmith `2.3.1`, Settlements Addon `1.0.1`, RimWorld `1.7.5041 rev1065` (macOS arm64, windowed), seed `5122`.
Zero retuning performed after opening this world.

## Verdict & misses summary

**All Gate A quantitative checks, reload parity checks, and Absent vs API-only parity checks passed across all 9 roles on both `all-dlcs` and `core` (0 misses, 0 unavailable).**

**Notable holdout observations (not tuning failures):**
- Role `4a` (tile `129559`) biome differs by DLC: `Scarlands` on `all-dlcs` vs `TemperateForest` on `core`.

Core substitutes the ordinary arm only for roles with zero recorded passages in years 21–35. The tables below distinguish measured arms from these substitutions.

## 1. Locked nine roles (deterministic frozen 11a-3 discovery)

Land tiles: `152517`, eligible common: `139559`, southern selected: **`3`** (all 9 naturally placed; zero forced south).

| Code | Role | Tile | Lat / Lon | Elev / Hill | River | all-DLC biome | Core biome | Pool (South) | Rain (mm) | Mean / WMin / SMax (°C) | Cont / Arid / Shdw / MonSh |
|---|---|---:|---|---|---|---|---|---:|---:|---|---|
| `1` | Afternoon thunder | `85363` | 8.90° / -52.67° | 11 m Mountainous | No | `TropicalRainforest` | `TropicalRainforest` | 27937 (14830) | 3660 | 34.8 / 29.7 / 39.8 | 0.05 / 2.07 / 0.00 / 0.16 |
| `2` | Rainy season | `89773` | -15.95° / -15.21° | 25 m Flat | Yes | `TropicalRainforest` | `TropicalRainforest` | 2 (2) | 2281 | 25.5 / 19.0 / 32.1 | 0.05 / 1.52 / 0.00 / 0.53 |
| `3` | Grey, windy rain | `80150` | 50.10° / 67.94° | 10 m LargeHills | No | `TemperateForest` | `TemperateForest` | 398 (259) | 2117 | 7.0 / -7.0 / 21.0 | 0.05 / 3.00 / 0.00 / 0.00 |
| `4a` | Snowy windward coast | `129559` | 51.09° / 45.15° | 5 m Flat | No | `Scarlands` | `TemperateForest` | 655 (273) | 1692 | 1.0 / -13.2 / 15.2 | 0.05 / 3.00 / 0.00 / 0.00 |
| `4b` | Cold blizzards | `168350` | -55.85° / 1.86° | 211 m Flat | Yes | `Tundra` | `Tundra` | 6375 (2033) | 520 | -6.1 / -29.3 / 17.1 | 0.95 / 3.00 / 0.00 / 0.00 |
| `5` | Dry thunder | `87938` | 24.99° / -54.79° | 902 m Flat | No | `ExtremeDesert` | `ExtremeDesert` | 32701 (13990) | 101 | 17.2 / 4.2 / 30.2 | 0.95 / 0.10 / 0.73 / 0.00 |
| `6` | Dust storms | `110710` | 12.88° / 16.69° | 232 m Flat | No | `Desert` | `Desert` | 15105 (5104) | 309 | 26.8 / 17.7 / 36.0 | 1.00 / 0.20 / 0.00 / 0.00 |
| `7` | Typhoons | `275880` | -10.61° / 6.52° | 7 m SmallHills | Yes | `TropicalRainforest` | `TropicalRainforest` | 6 (5) | 2782 | 33.0 / 27.6 / 38.4 | 0.05 / 1.57 / 0.00 / 0.27 |
| `8` | Settled weather | `199452` | 0.27° / -1.30° | 2093 m Flat | No | `TemperateForest` | `TemperateForest` | 38460 (17103) | 1122 | 17.5 / 12.6 / 22.4 | 1.00 / 1.09 / 0.85 / 0.00 |

## 2. Reload parity & visited NPC settlement

- **`all-dlcs`**: max `TileRain` drift across reload = rain `0.000046`, snow `0.000103`. Visited NPC: tile `811` (`Ketzgaaz Flamehome`, `Desert`, `Clear`, `247` other settlements remained unloaded).
- **`core`**: max `TileRain` drift across reload = rain `0.000049`, snow `0.000113`. Visited NPC: tile `1302` (`Theheen`, `AridShrubland`, `Clear`, `247` other settlements remained unloaded).

## 3. 100-year controls (`all-dlcs`): Absent vs API-only vs 10g Balanced

| Code | Exact tick/start diff | Absent R% | API-only R% | 10g R% | 10g−Abs R (pp) | Absent S% | API-only S% | 10g S% | Abs/10g WndF | Abs/10g Dry (h) |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|---|
| `1` | 0 / 0 | 25.30 | 25.30 | 25.35 | +0.05 | 0.00 | 0.00 | 0.00 | 1.115 / 1.113 | 279.9 / 278.5 |
| `2` | 0 / 0 | 19.89 | 19.89 | 19.65 | -0.24 | 0.00 | 0.00 | 0.00 | 1.085 / 1.082 | 359.8 / 368.8 |
| `3` | 0 / 0 | 9.48 | 9.48 | 9.50 | +0.02 | 4.03 | 4.03 | 4.73 | 1.050 / 1.053 | 401.9 / 401.4 |
| `4a` | 0 / 0 | 11.19 | 11.19 | 11.40 | +0.21 | 5.89 | 5.89 | 6.12 | 1.067 / 1.068 | 383.0 / 380.1 |
| `4b` | 0 / 0 | 2.03 | 2.03 | 1.97 | -0.06 | 10.62 | 10.62 | 10.57 | 1.097 / 1.096 | 538.0 / 538.1 |
| `5` | 0 / 0 | 0.51 | 0.51 | 0.47 | -0.04 | 0.02 | 0.02 | 0.02 | 1.032 / 1.032 | 1317.3 / 1327.5 |
| `6` | 0 / 0 | 2.87 | 2.87 | 2.84 | -0.03 | 0.00 | 0.00 | 0.00 | 1.044 / 1.043 | 1043.4 / 1045.4 |
| `7` | 0 / 0 | 21.74 | 21.74 | 22.06 | +0.32 | 0.00 | 0.00 | 0.00 | 1.094 / 1.096 | 326.9 / 331.6 |
| `8` | 0 / 0 | 10.77 | 10.77 | 10.62 | -0.14 | 0.00 | 0.00 | 0.00 | 1.042 / 1.041 | 544.4 / 544.4 |

## 3. 100-year controls (`core`): Absent vs API-only vs 10g Balanced

| Code | Exact tick/start diff | Absent R% | API-only R% | 10g R% | 10g−Abs R (pp) | Absent S% | API-only S% | 10g S% | Abs/10g WndF | Abs/10g Dry (h) |
|---|---|---:|---:|---:|---:|---:|---:|---:|---|---|
| `1` | 0 / 0 | 24.83 | 24.83 | 24.80 | -0.03 | 0.00 | 0.00 | 0.00 | 1.109 / 1.106 | 284.0 / 281.6 |
| `2` | 0 / 0 | 20.30 | 20.30 | 19.80 | -0.50 | 0.00 | 0.00 | 0.00 | 1.084 / 1.082 | 330.0 / 368.9 |
| `3` | 0 / 0 | 10.53 | 10.53 | 10.74 | +0.21 | 4.68 | 4.68 | 4.79 | 1.058 / 1.060 | 382.8 / 379.0 |
| `4a` | 0 / 0 | 7.28 | 7.28 | 7.37 | +0.09 | 9.24 | 9.24 | 9.65 | 1.062 / 1.064 | 379.6 / 380.8 |
| `4b` | 0 / 0 | 1.93 | 1.93 | 1.93 | -0.00 | 9.59 | 9.59 | 9.61 | 1.051 / 1.051 | 561.4 / 558.8 |
| `5` | 0 / 0 | 0.55 | 0.55 | 0.55 | -0.00 | 0.01 | 0.01 | 0.01 | 1.010 / 1.010 | 1344.6 / 1344.2 |
| `6` | 0 / 0 | 3.08 | 3.08 | 3.08 | +0.00 | 0.00 | 0.00 | 0.00 | 1.024 / 1.024 | 1030.4 / 1030.4 |
| `7` | 0 / 0 | 22.03 | 22.03 | 21.81 | -0.22 | 0.00 | 0.00 | 0.00 | 1.091 / 1.091 | 308.9 / 320.5 |
| `8` | 0 / 0 | 12.08 | 12.08 | 11.93 | -0.15 | 0.00 | 0.00 | 0.02 | 1.048 / 1.047 | 534.7 / 526.8 |

## 4. Gate A 15-year paired storms & 1-year unfiltered play (`all-dlcs`)

Three disjoint 5-year blocks (years 21–35, seeds `5122–5124`, 15-day lead-in each). Tolerance: **±5.00 pp inclusive** on liquid rain for all 9 roles and frozen/snow time for `4a` & `4b`.

Stage counts include three 15-day lead-ins (15.75 years total). Hourly calendar checks cover only seed `5122`, including its lead-in.

| Code | Arm | Est R% | Meas R% | R Err (pp) | Est S% | Meas S% | S Err (pp) | Range (in/15y) | Dry/Wet max (h) | Thunder (winter) | Coldest Th (°C) | Missed / starts (unexp) | 1y Play W% / F% / Fire% |
|---|---|---:|---:|---:|---:|---:|---:|---|---|---|---|---|---|
| `1` | `off` | 25.88 | 25.82 | -0.06 | 0.00 | 0.00 | +0.00 | 19.0–32.6 (8/15) | 552 / 144 | 73 (0) | 21.1 | 0/0 (0) | — |
| `1` | `ordinary` | 32.89 | 32.28 | -0.62 | 0.00 | 0.00 | +0.00 | 26.0–39.3 (8/15) | 165 / 95 | 568 (0) | 21.0 | 0/1086 (0) | — |
| `1` | `with_typhoons` | 32.89 | 32.28 | -0.62 | 0.00 | 0.00 | +0.00 | 26.0–39.3 (8/15) | 165 / 95 | 568 (0) | 21.0 | 0/1086 (0) | 48.7 / 0.0 / 2.44 |
| `2` | `off` | 19.79 | 18.76 | -1.04 | 0.00 | 0.00 | +0.00 | 12.9–26.8 (12/15) | 687 / 176 | 65 (17) | 13.4 | 0/0 (0) | — |
| `2` | `ordinary` | 24.59 | 23.58 | -1.01 | 0.00 | 0.00 | +0.00 | 17.2–31.5 (13/15) | 467 / 81 | 188 (13) | 16.0 | 0/374 (0) | — |
| `2` | `with_typhoons` | 24.59 | 24.57 | -0.01 | 0.00 | 0.00 | +0.00 | 17.2–31.5 (12/15) | 467 / 81 | 186 (14) | 13.7 | 0/392 (0) | 27.9 / 0.0 / 1.96 |
| `3` | `off` | 9.90 | 10.07 | +0.16 | 4.55 | 4.64 | +0.09 | 4.0–14.9 (10/15) | 729 / 74 | 43 (2) | 0.4 | 0/0 (0) | — |
| `3` | `ordinary` | 19.10 | 20.57 | +1.47 | 7.64 | 6.20 | -1.44 | 11.8–23.9 (11/15) | 426 / 96 | 47 (3) | 0.4 | 14/658 (0) | — |
| `3` | `with_typhoons` | 19.10 | 20.57 | +1.47 | 7.64 | 6.20 | -1.44 | 11.8–23.9 (11/15) | 426 / 96 | 47 (3) | 0.4 | 14/658 (0) | 13.5 / 11.0 / 0.04 |
| `4a` | `off` | 10.72 | 9.93 | -0.80 | 6.70 | 5.83 | -0.87 | 5.4–15.6 (12/15) | 725 / 112 | 26 (0) | 0.7 | 0/0 (0) | — |
| `4a` | `ordinary` | 16.82 | 15.57 | -1.25 | 10.85 | 9.46 | -1.39 | 12.2–22.5 (11/15) | 347 / 87 | 36 (1) | 0.4 | 5/560 (0) | — |
| `4a` | `with_typhoons` | 16.82 | 15.57 | -1.25 | 10.85 | 9.46 | -1.39 | 12.2–22.5 (11/15) | 347 / 87 | 36 (1) | 0.4 | 5/560 (0) | 15.4 / 10.8 / 0.00 |
| `4b` | `off` | 1.82 | 1.61 | -0.20 | 9.52 | 12.14 | +2.63 | 0.0–4.3 (14/15) | 1128 / 54 | 17 (0) | 1.3 | 0/0 (0) | — |
| `4b` | `ordinary` | 2.68 | 1.84 | -0.84 | 15.33 | 17.45 | +2.12 | 0.4–5.8 (13/15) | 959 / 54 | 51 (0) | 2.4 | 11/247 (0) | — |
| `4b` | `with_typhoons` | 2.68 | 1.84 | -0.84 | 15.33 | 17.45 | +2.12 | 0.4–5.8 (13/15) | 959 / 54 | 51 (0) | 2.4 | 11/247 (0) | 0.0 / 24.0 / 0.00 |
| `5` | `off` | 0.44 | 0.34 | -0.10 | 0.04 | 0.02 | -0.02 | 0.0–1.9 (15/15) | 1440 / 26 | 34 (9) | 1.4 | 0/0 (0) | — |
| `5` | `ordinary` | 0.43 | 0.38 | -0.05 | 0.04 | 0.00 | -0.04 | 0.0–1.7 (14/15) | 1440 / 26 | 49 (13) | 0.6 | 1/68 (0) | — |
| `5` | `with_typhoons` | 0.43 | 0.38 | -0.05 | 0.04 | 0.00 | -0.04 | 0.0–1.7 (14/15) | 1440 / 26 | 49 (13) | 0.6 | 1/68 (0) | 0.0 / 0.0 / 0.00 |
| `6` | `off` | 2.73 | 3.31 | +0.58 | 0.00 | 0.00 | +0.00 | 0.0–6.2 (13/15) | 1440 / 61 | 29 (0) | 9.8 | 0/0 (0) | — |
| `6` | `ordinary` | 2.63 | 3.13 | +0.50 | 0.00 | 0.00 | +0.00 | 0.0–6.0 (14/15) | 1440 / 58 | 28 (0) | 9.6 | 1/68 (0) | — |
| `6` | `with_typhoons` | 2.63 | 3.13 | +0.50 | 0.00 | 0.00 | +0.00 | 0.0–6.0 (14/15) | 1440 / 58 | 28 (0) | 9.6 | 1/68 (0) | 2.0 / 0.0 / 0.00 |
| `7` | `off` | 22.26 | 23.92 | +1.65 | 0.00 | 0.00 | +0.00 | 14.9–30.6 (13/15) | 505 / 143 | 66 (0) | 22.3 | 0/0 (0) | — |
| `7` | `ordinary` | 26.29 | 27.57 | +1.27 | 0.00 | 0.00 | +0.00 | 20.0–33.2 (13/15) | 314 / 143 | 364 (0) | 16.3 | 0/647 (0) | — |
| `7` | `with_typhoons` | 26.29 | 27.57 | +1.27 | 0.00 | 0.00 | +0.00 | 20.0–33.2 (13/15) | 314 / 143 | 364 (0) | 16.3 | 0/647 (0) | 38.7 / 0.0 / 4.60 |
| `8` | `off` | 11.37 | 13.50 | +2.13 | 0.00 | 0.00 | -0.00 | 5.6–18.2 (12/15) | 754 / 111 | 55 (0) | 0.5 | 0/0 (0) | — |
| `8` | `ordinary` | 11.37 | 13.50 | +2.13 | 0.00 | 0.00 | -0.00 | 5.6–18.2 (12/15) | 754 / 111 | 55 (0) | 0.5 | 0/0 (0) | — |
| `8` | `with_typhoons` | 11.37 | 13.50 | +2.13 | 0.00 | 0.00 | -0.00 | 5.6–18.2 (12/15) | 754 / 111 | 55 (0) | 0.5 | 0/0 (0) | 16.3 / 1.3 / 0.05 |

## 4. Gate A 15-year paired storms & 1-year unfiltered play (`core`)

Three disjoint 5-year blocks (years 21–35, seeds `5122–5124`, 15-day lead-in each). Tolerance: **±5.00 pp inclusive** on liquid rain for all 9 roles and frozen/snow time for `4a` & `4b`.

Stage counts include three 15-day lead-ins (15.75 years total). Hourly calendar checks cover only seed `5122`, including its lead-in.

| Code | Arm | Est R% | Meas R% | R Err (pp) | Est S% | Meas S% | S Err (pp) | Range (in/15y) | Dry/Wet max (h) | Thunder (winter) | Coldest Th (°C) | Missed / starts (unexp) | 1y Play W% / F% / Fire% |
|---|---|---:|---:|---:|---:|---:|---:|---|---|---|---|---|---|
| `1` | `off` | 24.82 | 27.30 | +2.48 | 0.00 | 0.00 | +0.00 | 17.8–34.3 (12/15) | 495 / 143 | 72 (0) | 19.3 | 0/0 (0) | — |
| `1` | `ordinary` | 31.93 | 32.52 | +0.59 | 0.00 | 0.00 | +0.00 | 26.0–38.1 (12/15) | 163 / 104 | 542 (0) | 21.4 | 0/1086 (0) | — |
| `1` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | 39.4 / 0.0 / 2.51 |
| `2` | `off` | 19.22 | 19.71 | +0.50 | 0.00 | 0.00 | +0.00 | 12.5–26.7 (14/15) | 674 / 106 | 59 (6) | 13.2 | 0/0 (0) | — |
| `2` | `ordinary` | 23.99 | 25.57 | +1.58 | 0.00 | 0.00 | +0.00 | 16.9–31.5 (13/15) | 732 / 143 | 207 (5) | 14.2 | 0/374 (0) | — |
| `2` | `with_typhoons` | 23.99 | 26.04 | +2.05 | 0.00 | 0.00 | +0.00 | 16.9–31.5 (13/15) | 732 / 143 | 206 (5) | 12.1 | 0/392 (0) | 37.9 / 0.0 / 3.24 |
| `3` | `off` | 10.64 | 11.62 | +0.99 | 4.87 | 4.36 | -0.51 | 5.3–16.4 (11/15) | 755 / 143 | 28 (4) | 0.0 | 0/0 (0) | — |
| `3` | `ordinary` | 19.74 | 21.92 | +2.19 | 7.92 | 6.44 | -1.48 | 14.9–26.4 (14/15) | 367 / 87 | 32 (2) | 0.0 | 14/658 (0) | — |
| `3` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | 17.4 / 7.1 / 0.00 |
| `4a` | `off` | 7.07 | 8.49 | +1.42 | 10.18 | 8.81 | -1.37 | 2.6–11.4 (11/15) | 656 / 106 | 18 (0) | 0.4 | 0/0 (0) | — |
| `4a` | `ordinary` | 14.00 | 14.40 | +0.41 | 13.93 | 13.93 | +0.00 | 9.0–18.8 (13/15) | 312 / 89 | 21 (0) | 0.4 | 5/560 (0) | — |
| `4a` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | 12.7 / 14.4 / 0.52 |
| `4b` | `off` | 2.16 | 1.83 | -0.33 | 9.91 | 9.54 | -0.37 | 0.0–5.6 (15/15) | 773 / 60 | 20 (0) | 0.1 | 0/0 (0) | — |
| `4b` | `ordinary` | 2.99 | 3.17 | +0.19 | 15.51 | 14.76 | -0.75 | 0.6–5.7 (12/15) | 571 / 66 | 53 (0) | 2.7 | 11/247 (0) | — |
| `4b` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | 2.6 / 11.9 / 0.00 |
| `5` | `off` | 0.47 | 0.56 | +0.09 | 0.04 | 0.04 | -0.00 | 0.0–1.5 (13/15) | 1440 / 50 | 35 (9) | 1.3 | 0/0 (0) | — |
| `5` | `ordinary` | 0.47 | 0.33 | -0.14 | 0.04 | 0.00 | -0.04 | 0.0–1.5 (14/15) | 1440 / 24 | 51 (9) | 0.6 | 0/15 (0) | — |
| `5` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | 0.3 / 0.0 / 0.00 |
| `6` | `off` | 2.85 | 1.71 | -1.14 | 0.00 | 0.00 | +0.00 | 0.0–6.4 (15/15) | 1440 / 60 | 41 (0) | 5.3 | 0/0 (0) | — |
| `6` | `ordinary` | 2.85 | 1.71 | -1.14 | 0.00 | 0.00 | +0.00 | 0.0–6.4 (15/15) | 1440 / 60 | 41 (0) | 5.3 | 0/0 (0) | — |
| `6` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | 3.4 / 0.0 / 0.00 |
| `7` | `off` | 21.52 | 22.48 | +0.96 | 0.00 | 0.00 | +0.00 | 14.9–28.9 (13/15) | 584 / 143 | 65 (0) | 19.4 | 0/0 (0) | — |
| `7` | `ordinary` | 25.58 | 26.83 | +1.25 | 0.00 | 0.00 | +0.00 | 19.0–32.8 (10/15) | 255 / 87 | 352 (0) | 18.0 | 0/647 (0) | — |
| `7` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | 46.4 / 0.0 / 5.19 |
| `8` | `off` | 12.27 | 13.57 | +1.29 | 0.00 | 0.00 | -0.00 | 7.2–20.0 (11/15) | 822 / 106 | 44 (0) | 4.4 | 0/0 (0) | — |
| `8` | `ordinary` | 12.27 | 13.57 | +1.29 | 0.00 | 0.00 | -0.00 | 7.2–20.0 (11/15) | 822 / 106 | 44 (0) | 4.4 | 0/0 (0) | — |
| `8` | `with_typhoons` | — | (0 passages in y21–35; identical to `ordinary`) | — | — | — | — | — | — | — | — | — | 13.0 / 0.8 / 0.00 |

## 5. Regional climate (11b), flooding (11f), typhoons & tornadoes (11g, 20 years)

Flood rolls use episode starts or typhoon arrivals before live eligibility checks. Parentheses give 20-year counts for monsoon, marine and typhoon rolls. Odyssey requires a river, so roles 3 and 4a cannot flood. Even on rivers, peak timing, active rain, temperature, open banks and incident restrictions can change the outcome.

| Code | River | 11b families (Spr / Sum / Aut / Win) | Flood season dates (/12) | Theoretical flood rolls/y (M / Ma / T) | Typhoons 20y (cores, eyes, maxStr) | Typhoon tornadoes `250×250` (20y, max/core) | Supercell pot (actual / flat) | Squalls 20y → SC spawns (tiers T0–T3) |
|---|---|---|---|---|---|---|---|---|
| `1` | No | Thunder / Thunder / Thunder / Thunder | Unexplained:12 | 0.00 (0/0/0) | 0 (0, 0, 0.00) | 0 (max 0) | 0.000 / 0.000 | 0 → 0 (0/0/0/0) |
| `2` | Yes | Thunder / Thunder, Monsoon / Thunder / — | Closed:7, RainySeason:5 | 1.10 (19/0/3) | 6 (0, 0, 0.30) | 0 (max 0) | 0.000 / 0.000 | 0 → 0 (0/0/0/0) |
| `3` | No | MarineRain / MarineRain / MarineRain / CoastalSnow | Closed:8, Fronts:2, Snowmelt:2 | 1.40 (0/28/0) | 0 (0, 0, 0.00) | 0 (max 0) | 0.000 / 0.000 | 0 → 0 (0/0/0/0) |
| `4a` | No | MarineRain, CoastalSnow / MarineRain / MarineRain, CoastalSnow / CoastalSnow | Closed:8, Fronts:2, Snowmelt:2 | 0.95 (0/19/0) | 0 (0, 0, 0.00) | 0 (max 0) | 0.000 / 0.000 | 0 → 0 (0/0/0/0) |
| `4b` | Yes | InlandSnow, Blizzard / Squall / InlandSnow, Blizzard / InlandSnow, Blizzard | Closed:11, Snowmelt:1 | 0.00 (0/0/0) | 0 (0, 0, 0.00) | 0 (max 0) | 0.000 / 0.000 | 47 → 0 (0/0/0/0) |
| `5` | No | Dust / DryLightning, Dust / Dust / — | Unexplained:12 | 0.00 (0/0/0) | 0 (0, 0, 0.00) | 0 (max 0) | 0.000 / 0.000 | 0 → 0 (0/0/0/0) |
| `6` | No | Dust / Dust / Dust / Dust | Unexplained:12 | 0.00 (0/0/0) | 0 (0, 0, 0.00) | 0 (max 0) | 0.000 / 0.000 | 0 → 0 (0/0/0/0) |
| `7` | Yes | Thunder / Thunder / Thunder / Thunder | Unexplained:12 | 0.00 (0/0/0) | 0 (0, 0, 0.00) | 0 (max 0) | 0.000 / 0.000 | 0 → 0 (0/0/0/0) |
| `8` | No | — / — / — / — | Unexplained:12 | 0.00 (0/0/0) | 0 (0, 0, 0.00) | 0 (max 0) | 0.000 / 0.000 | 0 → 0 (0/0/0/0) |

### World east-coast typhoon & supercell census (`local-weather-11-confirm`)

| Belt (east coast) | Pool (tile ID divisible by 4) | Evaluated tiles | Passages/y | Cores/y | Typhoon tornadoes `250×250`/y | Mean tornadoes/core |
|---|---:|---:|---:|---:|---:|---:|
| 8-20 east | 178 | 40 | 0.46 | 0.03 | 0.08 | 2.42 |
| 20-30 east | 107 | 40 | 0.53 | 0.12 | 0.51 | 4.14 |
| 30-36 east | 55 | 40 | 0.34 | 0.13 | 0.49 | 3.74 |
| 36-44 east | 74 | 40 | 0.09 | 0.01 | 0.03 | 2.88 |

The original capture estimated the sample size from one quarter of settleable land. It did not count successful reads for tile IDs divisible by four. Both shares are approximate.

Supercell scan (settleable land, tile ID divisible by 4, `n≈36186`) found `3676` eligible under flat terrain (`10.16%`) and `2925` with actual hilliness (`8.08%`). On `50` sampled eligible tiles over 20 years, the calendar yielded `111` potential spawns (`0.111/y` mean, `0.45/y` max, `14.4%` peak T3).

## 6. Gate A temperature incidents (Round 3 replay across 9 confirmed histories)

World settleable volatility census (`all-dlcs`, `n=151803`): calm `<0.75×` = **`46.9%`** (`71254`), middle = **`38.4%`** (`58294`), volatile `>1.25×` = **`14.7%`** (`22255`). Max solar reconstruction error: `0.000001 °C` (`all-dlcs`), `0.000001 °C` (`core`).

| Code | m | Heat / Cold / Vol (°C) | Window | Elig h | Starts n (36 / 84) | 36 h date % (own) | 84 h date % | 36 h raw % | 84 h raw % | Beat-by 36 / 84 (°C) | 84 h peak (°C) | Vol trough (°C) | Cold+Vol stack (°C) |
|---|---:|---|---|---:|---|---:|---:|---:|---:|---|---:|---:|---:|
| `1` | 0.40 | +4.0 / -4.7 / -1.7 | `H1` | 1440 | 28765 / 28717 | 95.3 (96.9) | 100.0 | 93.9 | 99.4 | +1.5 / +2.0 | 52.6 | 19.6 | — |
| `2` | 0.40 | +4.0 / -4.7 / -1.7 | `H1` | 1176 | 23485 / 23437 | 95.7 (94.2) | 100.0 | 93.0 | 98.4 | +1.4 / +2.0 | 44.6 | 8.8 | — |
| `3` | 0.94 | +9.4 / -11.1 / -3.9 | `H1` | 174 | 3480 / 3480 | 94.6 (92.4) | 100.0 | 95.5 | 100.0 | +3.3 / +4.4 | 42.7 | -22.5 | — |
| `3` | 0.94 | +9.4 / -11.1 / -3.9 | `C1` | 260 | 5200 / 5200 | 99.2 (99.2) | 100.0 | 97.8 | 99.9 | +5.2 / +6.5 | -21.8 | -22.5 | -25.6 |
| `3` | 0.94 | +9.4 / -11.1 / -3.9 | `C2` | 260 | 5200 / 5200 | 99.4 (99.7) | 100.0 | 98.6 | 100.0 | +5.4 / +6.7 | -24.1 | -22.5 | -28.0 |
| `4a` | 0.99 | +9.9 / -11.7 / -4.1 | `C1` | 338 | 6760 / 6760 | 99.0 (98.2) | 100.0 | 99.1 | 100.0 | +5.3 / +6.6 | -22.2 | -29.3 | -26.3 |
| `4a` | 0.99 | +9.9 / -11.7 / -4.1 | `C2` | 338 | 6760 / 6760 | 99.2 (98.7) | 100.0 | 98.5 | 100.0 | +5.4 / +6.6 | -26.1 | -29.3 | -30.1 |
| `4b` | 1.57 | +15.7 / -18.4 / -6.5 | `C1` | 200 | 4000 / 4000 | 99.5 (99.0) | 100.0 | 98.9 | 100.0 | +8.7 / +10.9 | -32.9 | -53.7 | -39.3 |
| `4b` | 1.57 | +15.7 / -18.4 / -6.5 | `C2` | 200 | 3965 / 3917 | 99.8 (99.4) | 100.0 | 99.0 | 100.0 | +8.7 / +11.1 | -42.0 | -53.7 | -48.5 |
| `5` | 0.77 | +7.7 / -9.0 / -3.2 | `H1` | 620 | 12400 / 12400 | 95.2 (96.6) | 100.0 | 93.1 | 99.3 | +2.7 / +3.6 | 51.2 | -11.7 | — |
| `5` | 0.77 | +7.7 / -9.0 / -3.2 | `C1` | 642 | 12805 / 12757 | 99.4 (99.7) | 100.0 | 98.3 | 99.9 | +4.4 / +5.4 | -17.6 | -11.7 | -20.8 |
| `6` | 0.65 | +6.5 / -7.6 / -2.7 | `H1` | 1104 | 22045 / 22009 | 95.6 (95.7) | 100.0 | 92.9 | 98.6 | +2.3 / +3.2 | 55.0 | 2.9 | — |
| `7` | 0.40 | +4.0 / -4.7 / -1.7 | `H1` | 1440 | 28765 / 28717 | 95.3 (95.9) | 100.0 | 94.1 | 99.4 | +1.5 / +2.0 | 51.0 | 17.5 | — |
| `8` | 0.65 | +6.5 / -7.6 / -2.7 | `H1` | 474 | 9480 / 9480 | 94.8 (94.8) | 100.0 | 95.4 | 99.9 | +2.2 / +3.0 | 41.5 | -2.3 | — |
| `8` | 0.65 | +6.5 / -7.6 / -2.7 | `C1` | 474 | 9448 / 9400 | 99.5 (99.7) | 100.0 | 99.2 | 100.0 | +3.7 / +4.6 | -7.3 | -2.3 | -10.0 |

## 7. Settled temperature whiskers (`TemperatureRange.cs`, frozen at `8abd203`)

| Code | Q1 Ordinary (°C) | Q1 H / C / V | Q2 Ordinary (°C) | Q2 H / C / V | Q3 Ordinary (°C) | Q3 H / C / V | Q4 Ordinary (°C) | Q4 H / C / V |
|---|---|---|---|---|---|---|---|---|
| `1` | 24.4..47.4 | 51.4 / — / 22.7 | 29.2..48.1 | 52.2 / — / 27.6 | 22.6..45.3 | 49.3 / — / 20.9 | 21.3..40.4 | 44.4 / — / 19.7 |
| `2` | 11.7..36.3 | 40.3 / — / 10.1 | 10.9..29.4 | 33.5 / — / 9.2 | 14.9..38.5 | 42.5 / — / 13.3 | 21.2..40.3 | 44.4 / — / 19.5 |
| `3` | -11.1..29.8 | — / -22.2 / -15.0 | 4.4..34.3 | 43.7 / -0.4 / 0.5 | -13.1..23.7 | — / -23.4 / -17.0 | -19.2..9.1 | — / — / -23.1 |
| `4a` | -17.5..24.5 | — / -23.4 / -21.6 | -2.3..28.1 | — / -14.0 / -6.4 | -20.6..16.9 | — / -26.1 / -24.7 | -24.1..3.1 | — / — / -28.2 |
| `4b` | -39.7..18.6 | — / -41.0 / -46.2 | -50.0..-1.5 | — / — / -56.5 | -31.3..30.1 | — / -31.6 / -37.7 | -7.4..37.2 | — / -25.9 / -13.9 |
| `5` | -0.3..39.3 | 47.0 / -9.3 / -3.5 | 13.6..42.9 | 50.6 / — / 10.5 | -6.8..33.9 | 41.6 / -15.9 / -10.0 | -8.0..22.6 | — / -17.1 / -11.2 |
| `6` | 11.0..45.3 | 51.8 / — / 8.3 | 20.8..48.0 | 54.5 / — / 18.1 | 8.2..42.5 | 49.0 / — / 5.5 | 5.7..32.1 | 38.6 / — / 3.0 |
| `7` | 20.6..42.7 | 46.8 / — / 19.0 | 18.8..37.0 | 41.0 / — / 17.1 | 23.9..44.9 | 48.9 / — / 22.2 | 28.0..47.1 | 51.1 / — / 26.3 |
| `8` | 3.0..32.8 | 39.3 / -4.7 / 0.3 | 8.8..35.3 | 41.8 / — / 6.2 | 1.8..30.3 | 36.8 / -5.8 / -0.8 | 0.7..26.8 | — / -6.9 / -2.0 |
