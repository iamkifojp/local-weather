# 6C-4b · Bounded typhoon-birth and autumn trial (Option C)

**Pre-registered 30 December 2026 · Antigravity** · Committed before running any candidate. Zero changes to `src/` or `Mod/`.

Tests whether general (non-Earth-specific) birth-timing, wake-decay, spacing, and planetary-spin adjustments fix Japan's weak autumn (`N Aug–Oct = 43.7%` vs `59.9%` obs), reduce `8–10°` birth excess (`22.0%` vs `12.5%`), and narrow the `NW Pacific` vs `N Indian` / `Other` gap while keeping `AtmosphereWinds`, `AtmosphereSystems`, `AtmosphereStormSea` (steering, shear, SST), storm strength, width, and rain rules 100% fixed.

## Fixed setup

- Input: `.local/atmosphere/6c2/sample.bin` (`6c1` ERA5 `0.25°` Earth), `WindRules.Current`, seed `-1401110502`.
- Isolated runner: `tools/atmosphere/trial_6c4b/` compiles `src/Climate/*.cs` with local copies of `AtmosphereStorms.cs` and `AtmosphereStormSea.cs` parameterized only by `BirthTrialConfig(int Late, double SeaDecayH, double AirDecayH, int OldestH, double ApartDeg, double Rise, double Rate)`.
- Calibration window for `Rate`: years `10–19` (6-step bisection targeting `70.0` births/yr).
- Evaluation window: held-out years `40–59` (`3C-6` metrics) and years `0–19` (9 `C3` rain benchmarks).

## Candidate ladder

| Arm | `Late` (game d) | Wake `sea / air / max` (h) | `Apart` (°) | `Rise` (`8–17°`) | `Rate` |
|---|---:|---|---:|---:|---|
| `B0_control` | 2 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479405803851` (frozen) |
| `B1_late4` | 4 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479405803851` (frozen) |
| `B2_late5` | 5 | 192 / 60 / 576 | 13.5 | 0.7 | `0.08286479405803851` (frozen) |
| `B3_wake` | 5 | 48 / 24 / 144 | 13.5 | 0.7 | sized on `y10–19` to `~70`/yr |
| `B4_wake_space` | 5 | 48 / 24 / 144 | 10.0 | 0.7 | sized on `y10–19` to `~70`/yr |
| `B5_wake_spin` | 5 | 48 / 24 / 144 | 10.0 | 1.0 | sized on `y10–19` to `~70`/yr |

`B0_control` must reproduce `.local/atmosphere/6c4/storms-6c1_current-y40_59.csv` (`1,343` storms) identically before any other arm is interpreted.

## Registered pass marks and selection rule

**Hard gates (all must pass on `y40–59` / `y0–19`):**
- `Equator crossings == 0`
- `Spacing violations (< Apart) == 0`
- `Births / year` in `[63.7, 85.5]`
- `N Jan–Mar (quiet) <= 5.0%` and `S Jul–Sep (quiet) <= 5.0%`
- `Median turn / 6 h` within `±2.0°` of `8.22°` (`[6.22, 10.22]`)
- `Turns > 45°` within `±5.0` pts of `4.91%` (`[0.0, 9.91]`)
- `Births 20–25°` within `±8.0` pts of `8.49%` (`[0.49, 16.49]`)
- `Alive 120 h` within `±7.0` pts of `64.72%` (`[57.72, 71.72]`)
- `Past 30°` within `±5.0` pts of `27.43%` (`[22.43, 32.43]`)
- `Past 55°` within `±2.0` pts of `1.03%` (`[0.0, 3.03]`)
- `0 < Past 60° <= 2.5%`
- `Median peak` in `[26.75, 40.13]` m/s, `P90 peak` in `[51.45, 77.17]` m/s, `Max peak <= 100.0` m/s, `Over 80 m/s <= 1.5%`
- All 9 C3 typhoon-rain benchmarks inside `[0.5 * real_low, min(50%, 2.0 * real_high)]`: Taiwan `10–50%`, Luzon `15–50%`, Hainan `15–50%`, HongKong `10–50%`, EastKyushu `6–40%`, PuertoRico `4.5–50%`, PortHedland `17.5–50%`, BajaSur `17.5–50%`, GulfCoast `3–20%`.

**Improvement targets (for selection):**
- `N Aug–Oct` improves by `>= +5.0` pts over `B0_control` (`>= 48.7%`) while keeping `S Jan–Mar >= 54.0%`.
- Report `8–10°` share (3C-6 target `<= 20.5%`), `NW Pacific`, `NE Pacific`, `N Indian`, `Other`, and total 8-basin L1 error vs IBTrACS.

**Selection rule:** Choose the simplest arm clearing all hard gates that improves both `N Aug–Oct` and birthplace/basin balance. If no arm qualifies, drop Option C and fall back to Option B (level `AtmosphereWinds.SeaC` only).
