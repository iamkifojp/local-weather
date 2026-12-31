# 3A-2 · Steering revision after the crossing stop

Registered 27 December 2026 against 84476b6. The owner accepted [Antigravity's recommendation](3a-tracks.md#antigravity-review-result) with the following qualifications. The 19 physical and 18 matched crossings remain open. There were 79 shared fixes at exactly 25°. Initial directions at all weights and the deduplicated bend ranking were seen before registration. A rising weight has no full-track result. Environmental growth and decay, pressure, size and intensity coupling stay in 3B. Calibrate against IBTrACS, including early deaths, with ERA5 for environmental context. 1.1 supplies a gameplay control. No equator cutoff or latitude exclusion.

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

## Result · 27 December 2026 · stopped for the owner

**Two storms crossed while active in every one of the 36 configurations.** These are the same births reused across configurations. No steering choice qualifies. The prior 16 tails added no crossings. The movement audit found no nonfinite paths, jumps, rapid alternating reversals or all-land strength gains.

### What changed on generated worlds

Each cell gives the number of crossings among 425 births at physical speed followed by matched speed, counting the entire 14-day path. The [summary](3a2/revision/summary.csv) also counts crossings through the lifetime marker, by world and hemisphere. One apparent improvement at 1/4, from 19 to 18 at matched speed, came solely from earlier death. The unrestricted count stayed at 19.

| Trial | 1/4 | 3/8 | 5/12 |
|---|---:|---:|---:|
| Fixed blend | 19 / 19 | 3 / 3 | 2 / 2 |
| Upper divided by 1.36 | 32 / 32 | 5 / 5 | 3 / 3 |
| Lower weight under shear | 45 / 44 | 31 / 30 | 25 / 24 |
| Static subtropical highs | 18 / 18 | 3 / 3 | 2 / 2 |
| Moving pressure systems | 19 / 20 | 3 / 3 | 2 / 2 |
| Wobbled subtropical highs | 17 / 16 | 3 / 3 | 2 / 2 |

For fixed weights at physical speed, 1/4 passed both variety marks in all worlds. The 10th–90th percentile span of turning latitude was 8.65–9.77° across worlds. At 3/8 it fell to 3.65–5.75°, and at 5/12 to 3.05–4.79°, below the required 6°. In 11-dev only 15/101 long-lived storms turned at 5/12. Scaling the upper wind at 3/8 restored variety across worlds but left five crossings at each speed.

### The two persistent cases

[Births and crossings](3a2/revision/births-and-crossings.csv) includes all baseline births and tails at physical speed and all crossing rows. Read IDs as strings. Both cases are on 11-dev-earth30. Figures below are for the uncorrected 5/12 blend at physical speed. Northward velocities are positive.

| Storm | Geographic / belt | 850 / 250 hPa northward m/s | Drift m/s | Net at birth m/s | First opposite fix |
|---|---|---:|---:|---:|---:|
| 10224091327188379236 | 6.35°S / 9.44°S | +8.22 / −6.80 | −1.37 | +0.59 | 102 h |
| 9765327931802044758 | 7.78°N / 11.15°N | −5.81 / +3.63 | +1.46 | −0.41 | 186 h |

Both begin with opposing winds. Even at 5/12 the lower wind wins. As the centres approach the equator, the upper wind and drift offer less opposition. The belt rule admits 63 births inside 8° geographic. Twelve of the 19 baseline crossings at 1/4 started there. Substituting belt latitude in drift at birth alone changes the equatorward count from 26 to 26, 6 to 5 and 5 to 3 across the three weights. These are direction counts only. No births were dropped.

### Earth comparison

[Scores](3a2/revision/scores.csv) · [basin-season misses](3a2/revision/basins.csv) · [ERA5 and corrected outer sample](3a2/revision/bend_diagnostics.csv). Each cell averages original and 20–35° equal-basin vector errors in m/s, even / odd. These two samples overlap. The additional 25–35° sample excludes all 79 shared keys and retains 6,107 pairs before group filters. Five basins qualify there. ERA5 1/4 still leads at 2.63 / 2.61 m/s.

| Trial | 1/4 | 3/8 | 5/12 |
|---|---:|---:|---:|
| Fixed blend | 2.135 / 2.155 | 2.202 / 2.292 | 2.341 / 2.435 |
| Shear | 2.484 / 2.465 | 2.067 / 2.075 | 1.993 / 2.013 |
| Static highs | 2.584 / 2.617 | 2.266 / 2.341 | 2.284 / 2.361 |
| Moving systems | 2.104 / 2.140 | 2.176 / 2.269 | 2.321 / 2.410 |
| Wobbled highs | 2.560 / 2.616 | 2.253 / 2.342 | 2.274 / 2.365 |

Only moving systems improved the fixed baseline on both splits at both required weights. In the odd-year bend sample at 3/8 they reduced NE Pacific error from 3.20 to 3.04 and N Atlantic from 4.25 to 4.13 but raised NW Pacific from 3.11 to 3.14. The synthetic weather dates limit interpretation. Wobble improved on static highs without beating the baseline at the required weights. The low Earth error for shear at 5/12 came with 25 physical unrestricted crossings.

### Verification and decision

The registered command took 58.63 s. Input hashes matched. All 441 original baseline lifetimes and crossing flags matched at both speeds. The cold wind reload and reverse birth replay reproduced all six-hour rows exactly with shared surface and correction tables. Periodic wind and high field checks passed across the seam and year boundary. Moving systems and wobble use absolute time and need not repeat annually. Local manifest, group rows, all audits, and compressed paths are under .local/atmosphere/3a/revision. After the first end marker only the continued motion has diagnostic meaning. The original fixtures and twelve-hour comparison stand for the baseline only.

**Proposal for a separate owner decision.** Compare one smooth latitude-dependent blend against the fixed controls. Use 1/2 upper wind inside 10° geographic, tapering with a half cosine to 1/4 at 20°, then keep 1/4. This tests opposing tropical winds without giving the upper jet more influence at the bend. The transition is a hypothesis informed by these cases. Check all births, both speed scales, the original basin and bend scores, low-latitude observed motion, unrestricted crossings and variety. Keep the winds, drift and intensity unchanged. No such trial has run.

The stop precedes manual review of flagged stalls, loops and fast tracks, owner comparison pages, ocean and interaction work and 3B. No gameplay, full-suite or live checks.
