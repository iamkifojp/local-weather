# 3A-2 · Steering revision after the crossing stop

Registered 27 December 2026 against 0849be1. The owner accepted [Antigravity's recommendation](3a-tracks.md#antigravity-review-result) with the following qualifications. The 19 physical and 18 matched crossings remain open. There were 79 shared fixes at exactly 25°. Initial directions at all weights and the deduplicated bend ranking were seen before registration. A rising weight has no full-track result. Environmental growth and decay, pressure, size and intensity coupling stay in 3B. Calibrate against IBTrACS, including early deaths, with ERA5 for environmental context. 1.1 supplies a gameplay control. No equator cutoff or latitude exclusion.

## Inputs and command

Inherit [3A-2 controls, masks, fixtures, tolerances and flags](3a-tracks.md) and [hashes](3a-inputs.txt). Same 425 births and 16 prior tails, three related worlds, seed −1401110502. Verify saved 3a/calendar.csv and pairs.csv against the original registration. Additional SHA-256 under .local/atmosphere/3a/tracks

```text
df18f1a1f40b0c87d136994aa905f69b1a50c83f6fe5d1ff655a9950a498df5b  11-dev-earth30.npz
eaf808e9a8e798dd05f0e7a13b40401789ba3c0ff6d5ddaa89e8ff48295970bb  11-dev-earth40.npz
2c81157efa284698791af929c2245fd71080b2dcf4d1ef8e253e619e009909fc  11-dev.npz
d60f0f3096c431977f33b623de4f5f91fa9b296c018a1bf610b66f2d49e31aa4  bend.csv
```

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.revision_3a2
```

## One diagnostic round

- Keep 2 m/s drift at geographic latitude. Compare all three fixed weights at physical speed and ×1.4511782484419795. Cross each with frozen or ÷1.36 upper wind on generated worlds only. The 1.36 describes upper speed, not shear. Audit starting geographic versus belt latitude, drift, season and crossing IDs. Keep the corrected land units, 0.14202133964675534°/h decay pace and original simplified intensity as a termination marker only. Continue every centre through 336 h independently of that marker. Report live and unrestricted first crossings, including cases concealed by death. No claim about coupled tracks.
- At each weight compare shear, highs, moving systems separately against unscaled control. Compare wobbled highs against static highs. No combined refit. Use the [original shear and Gaussian high rules](3a-tracks.md#motion-first) on the four seasonal grids, linear time interpolation on generated tracks. Place highs on geographic rows closest to the target belt by longitude. Use the local belt for meridional offset. Apply a shared 11-day sinusoid phased by seed to the half-difference between highs shifted ±4° zonally and multiplied by 1±0.3. This gives zero mean at fixed season. Use 2A blend_bounded systems with front variety, hourly compact pressure cores only, linearly interpolated in time, 2A pressure gradients, damping and level factors, 1U wind scales. Exclude front troughs and local effects.
- Earth uses the same seasonal winds and paired IBTrACS groups as before. Report original and 20–35° results by basin, season and parity for each applicable correction. Keep the original and bend samples separate. For 25–35° diagnostics remove shared (SID, date) keys and score model and ERA5, including 600 hPa. For synthetic weather on Earth use seed 0, map March 1 to day −2.5 and each three-month season to 15 days, cycle 1990–2019 over three game years. Synthetic dates test sensitivity only. Compare equal-basin vector errors in both samples and splits, with original eligibility and missing groups visible. No correction advances without improving the even mean across both samples at 1/4 and 3/8 without worsening odd means.
- Save under .local/atmosphere/3a/revision. CSVs for paired scores and flags, variant/world/ID birth audit, six-hour centres and forcing through the unrestricted tail, end markers, crossings and movement flags, variety by world and hemisphere. JSON for hashes and timings. Compare regenerated baseline against corrected saved checks, verify cold reverse replay and seam/year continuity. Evaluate the whole fixed panel together against the original movement and variety marks. Stop if none qualifies before further experiments, ocean, meetings or 3B. No new tuning.
