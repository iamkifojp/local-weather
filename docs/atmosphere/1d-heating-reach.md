# Continental heating over tropical water · 1D diagnosis

25 December 2026 · Codex · Follow-up to the [Arabian Sea gradient diagnosis](1d-arabian-gradient.md). Keep the frozen M5 model, 1B input and 45° regional criterion. No candidates or 1E work.

## Design before measuring

- Compare day 20 northern and day 50 southern summer from the equator through 23.5° latitude on the 2.5° grid. For distance profiles use ≥90% ocean. Measure great-circle distance from cell centre to the nearest majority-land grid centre with positive seasonal land warming, Earth radius 6,371 km. Count islands meeting the same definition. Use 500 km bins through 3,000 km and a farther bin. These distances are approximate at this resolution.
- Isolate the effect of seasonal continental heating by resetting only those warm land components to their annual midpoints. Hold water, land fraction, elevation, time, annual means and planetary belt migration fixed. Subtract this diagnostic from M5. This removes seasonal excess in land-dominated cells, not all land–water contrast. Use cosine-weighted mean magnitudes of vector differences for reach. Report where the direct thermal response falls below 10% of its largest binned mean and remains below. This is descriptive only.
- Split the baseline thermal difference into the local smoothed temperature term and the latitude-wide mean subtraction. Isolate the extra M5 heating term, local belt shift, belt weakening and thickness. Apply all pressure smoothing and spherical derivatives before comparing forces. Report activation separately from propagated effects. Use matched shift-only belt evaluation to separate shift from weakening. Attribute interaction to weakening last.
- Keep the original 42-cell Arabian Sea mask, 1C calm rules and day 20 score. Use signed northward forces in the southern and northern halves and by latitude. Check whether thermal and belt contributions reinforce or oppose each other. Check all components against frozen M5. No substitute input counts as an acceptance result.

## Results

**Heating reaches the southern Arabian Sea. Several terms nearly cancel there.** The original 42-cell wind error remains 48.8469° against ≤45°. About 40.0% of the moving area agrees within 45°. The experiment explains an internal model balance, not a measured real-world transport distance.

### Offshore reach

The sample covers 889 northern and 929 southern summer ocean cells. Each column shows the area-weighted mean magnitude of the change in lower pressure force, in relative hPa per degree of arc. The two numbers are northern / southern summer. Magnitudes cannot be added as signed contributions. Direct smoothing refers to the baseline thermal term before the latitude mean subtraction. Extra heating is the difference between the M5 and baseline thermal terms. The local belt response combines shift and weakening.

| Distance to heated land (km) | Direct smoothing | Extra heating | Local belt response | Latitude mean subtraction |
|---|---|---|---|---|
| 0–500 | 0.273 / 0.200 | 0.162 / 0.101 | 0.077 / 0.064 | 0.157 / 0.059 |
| 500–1,000 | 0.218 / 0.159 | 0.103 / 0.062 | 0.042 / 0.038 | 0.147 / 0.062 |
| 1,000–1,500 | 0.120 / 0.084 | 0.031 / 0.014 | 0.010 / 0.010 | 0.139 / 0.060 |
| 1,500–2,000 | 0.061 / 0.040 | 0.007 / 0.002 | 0.003 / 0.002 | 0.147 / 0.058 |
| 2,000–2,500 | 0.033 / 0.016 | 0.001 / <0.001 | 0.002 / 0.001 | 0.159 / 0.057 |
| 2,500–3,000 | 0.011 / 0.005 | <0.001 / <0.001 | 0.001 / <0.001 | 0.151 / 0.057 |
| ≥3,000 | <0.001 / <0.001 | <0.001 / <0.001 | <0.001 / <0.001 | 0.141 / 0.061 |

- Direct smoothing first stays below 10% of peak in the 2,500–3,000 km northern bin and 2,000–2,500 km southern bin. The extra heating and local belt terms both cross that descriptive boundary in the 1,500–2,000 km bin. Geography and heating strength vary across bins. These are approximate ranges, not hard cutoffs.
- Local enhancement is already very small beyond 1,000 km (maximum weight <0.05% in either hemisphere). Pressure smoothing at 3° and then 5° continues to transmit changes offshore. The baseline thermal term also has 8° smoothing before those two passes.
- The model subtracts each latitude's mean temperature from local temperature before computing baseline thermal pressure. Summer warming changes that mean at **every** longitude. The lower pressure force responds to its north–south variation even thousands of kilometres from the source. This accounts for nearly all remaining change beyond 3,000 km. It is a reference effect, not transported heat.
- Recovered the migrating global belt from the archived 1C zonal mean surface pressure. Its thermal anomaly averages to zero and its belt is straight. After lower smoothing, this matches the independently extracted planetary component at all six Arabian Sea latitudes. In both summer hemispheres the mean subtraction pushes equatorward, opposing the planetary force at 1.25° and 3.75° absolute latitude and reinforcing it in all seven rows from 6.25° through 21.25°. This comparison is between two terms only. The local belt response can oppose that sum.

### Arabian Sea force balance

All values are signed northward components in relative hPa per degree of arc. The M5 columns describe the actual day 20 field. The change columns measure M5 minus the same model with positive seasonal warming removed from majority-land cells. These differences include all heated land, not solely India. The baseline thermal change is split into local and latitude-mean terms below.

| Contribution | M5 south | Change south | M5 north | Change north |
|---|---:|---:|---:|---:|
| Migrating global belt | −0.3117 | 0 | −0.5478 | 0 |
| Local shift | +0.0538 | +0.0509 | +0.0895 | +0.0905 |
| Local weakening | +0.0320 | +0.0298 | +0.1567 | +0.1529 |
| Baseline thermal | +0.1831 | +0.1761 | +0.2942 | +0.3158 |
| Extra M5 heating | +0.1533 | +0.1532 | +0.3293 | +0.3293 |
| Lower thickness | −0.1201 | −0.0980 | −0.1183 | −0.1485 |
| **Net** | **−0.0096** | **+0.3119** | **+0.2036** | **+0.7401** |

South of 15°N the 21 cells average 858 km from heated land and have mean local heating weight 1.38%. The baseline thermal change is +0.3325 direct and −0.1565 from the latitude mean, a 47% offset. Local shift and weakening together help by +0.0807. The net change of +0.3119 nearly balances the neutral case's −0.3215. The residual points slightly south with a larger westward component (−0.0632). The first row with positive mean northward force is 13.75°N, after negative means at 8.75° and 11.25°N.

North of 15°N the corresponding averages are 358 km and 49.70% activation. Heating contributes +0.5056 directly and −0.1898 via the latitude mean, a 38% offset. The belt response helps by +0.2434. The larger combined response overcomes the opposing force even though the planetary belt is stronger there.

**Interpretation.** The southern error does not establish a need for longer-range heating. First isolate the latitude-reference effect from the local belt response in a future controlled experiment. Changing the reference everywhere could affect distant trade winds and seasonal pressure. The present decomposition does not establish that removing or weakening this term would pass the 45° criterion. No adjustment or new deferral was made.

## Reproduce and verify

Run from the repository root with the original 1B inputs, [1C climatology and archive](1c-earth-comparison.md#reproduce) and [provisional M5 freeze](1m-m5-m8.md#provisional-freeze). No new external data. ERA5 is used for the unchanged wind comparison only. See [1C credits](1c-earth-comparison.md#credits).

```sh
python3 -m tools.atmosphere.run_1d_heating
python3 -m tools.atmosphere.render_1d_heating
```

Python 3.14.8, NumPy 2.5.5 and Pillow. In `.local/atmosphere/1d-heating/`, the runner writes `manifest.json`, `profiles.csv`, `cells.csv` and `arabian.csv`. The renderer reads those tables and the 1C archive to produce `belts.csv` and `reach.png`. Both dates matched frozen surface and lower pressures and lower wind components exactly. The activation calculation, force reconstruction and latitude split matched within 1e−12. The day 20 error reproduced within 1e−10°. Verified the three runner table hashes and inspected the plot. No development-world rerun, gameplay testing, new calibration, reserved seeds or 1E work.
