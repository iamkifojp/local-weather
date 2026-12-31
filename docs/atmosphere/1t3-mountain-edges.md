# 1T-3 · Winds at playable mountain edges

## Protocol registered before scoring · 26 December 2026 · Claude Code

**Owner direction.** Most colonies are founded beside mountains and hills, so investigate those tiles and see whether the model can be solved there. This extends the planned diagnosis with an offline candidate for local terrain. Frozen `O3_soft`, 1T terrain off, runtime code and reserved worlds stay unchanged. Adoption needs owner approval.

**Phase gate.** 1T and 1T-2 are [reviewed](1t-terrain.md#independent-review--26-december-2026--claude-code) with no blocking item. Status only: the 1T choice is owner-deferred, earlier exceptions and policy skips stand, no open PR, `main` is unpushed.

### Data

- **Reference.** ERA5 10 m winds at 0.25°, 1990–2019 climatology, [WeatherBench 2](https://github.com/google-research/weatherbench2). Tiles are about 0.28° apart, so this is close to one value per tile. Twenty 3-day periods, five per season, all four times of day, averaged to seasonal vectors. Check the sample against the full-season 2.8° cache before use. ERA5's own terrain is smoothed, so it cannot validate a wind inside one valley.
- **Aloft.** 925, 850 and 700 hPa from the 2.8° files already cached for 1C. Use the lowest level at least 300 m above the cell's mean ground, taking nominal heights of 760, 1460 and 3010 m. Above 2,710 m no cached level qualifies, so aloft terms are switched off there and the loss reported. O3 runs use the model's own lower wind, a single 850 hPa proxy, never observations. These are seasonal horizontal winds. They cannot show ascent, descent or mixing directly.
- **Playable tiles.** RimWorld 1.7 `TileFinder.IsValidTileForNewSettlement` rejects impassable tiles and unbuildable biomes. Mountainous tiles are allowed. Real Earth stores hilliness 1–4 only, with **no impassable tile**, so mountainous (4) is the labelled proxy for a barrier. Development exports carry no hilliness.
- **Groups**, land between 60°S and 70°N. *Mountain edge*: flat to large hills touching a mountainous tile. *Mountainous*: the mountainous tiles. *Hill edge*: flat, touching hills and no mountain. *Open*: flat with no hill or mountain within two tiles. Neighbours are the adjacent tiles of the RimWorld grid.

### Question 1. Where does the error come from?

Hypotheses, each with what would support it:

| Hypothesis | Supported by | Weakened by |
|---|---|---|
| Broad pressure pattern (P3 belts, U2 trough) | A stage worsens direction similarity at edges in several ranges | Loss confined to one range, or present before P3 |
| Excess terrain drag | Model minus ERA5 turning grows with the model's drag | The same excess at every drag level |
| Unresolved local relief | Large local share, reduced by terrain terms on unseen ranges | Small local share, or terms that fail unseen |
| Vertical coupling | Aloft terms improve unseen edges beyond surface terms | No gain once surface terms are present |
| Weak seasonal winds | Direction error falls sharply when light winds are left out | Similar error at all speeds |

Write C(·) for the 2.5° cell mean interpolated back to tiles. The O3 error at a tile has a broad part, O3 − C(full-season ERA5), and a local part, C(sample) − sample. Report their mean squares by group, with the sample's own departure from the full season on a separate line. If the broad part dominates, a local terrain rule cannot solve the edge by itself.

- **Stages.** Trace P0, P1, P2, P3, U2 and O3 at mountain-edge tiles in every named range against the full-season broad wind, on common moving samples. Report direction, vector RMSE, speed bias and a scale-free vector similarity.
- **Drag.** Compare turning and speed ratio from 850 hPa to the surface in O3 and full-season ERA5, by quarter of the model's own surface drag. Inland, poleward of 20° and with ground at least 300 m below 850 hPa.
- **Heights.** Reconcile the Rockies 57 and 25 sample medians on shared cells.

### Question 2. Can terrain supply the local part?

Drive a local rule with the *observed* broad wind V = C(ERA5), so O3 errors cannot hide or imitate terrain effects. All terms use tile elevation, land and neighbours only. n is the uphill unit vector of elevation averaged three times over neighbours, g its slope in m/degree and w = g/(g+500). Exposure x = d/(|d|+500), where d is neighbour-mean elevation minus its cell mean. Roughness r = s/(s+300), where s is the elevation spread over the tile and its neighbours.

| Term | Contribution |
|---|---|
| Coast | land·V |
| Roughness | −r·V |
| Exposure | x·V |
| Windward, lee | −w·max(V·n,0)·n and −w·min(V·n,0)·n |
| Slope wind | −w·n and −w·n·(local winter +1, summer −1, equinox 0, times sin of latitude, absolute value) |
| Aloft | max(x,0)·(aloft − V) and min(z/3000,1)·(aloft − V) |

Every term F enters as F − C(F). The rule therefore redistributes wind inside a broad cell and leaves broad means, and hence the approved planetary checks, essentially unchanged. Coefficients come from ordinary least squares on seasonal wind vectors over all land tiles.

Ladder: none, coast, coast+speed (roughness, exposure), coast+steering (windward, lee), coast+slope wind, all surface terms, all plus aloft.

**Split.** Fit on North America, Europe and Africa (west of 60°E, excluding South America south of 13°N). Test on South America, Asia east of 60°E and Oceania. Also fit and test the other way round. That result is reported and does not decide the choice, but a rule that passes one way only is described as unconfirmed. No refit after seeing test scores.

**A rule is supported only if**, on mountain-edge tiles in the unseen half with the observed broad wind:

1. vector RMSE falls at least 10% below the coast-only rule, with a 95% interval above zero from resampling 5° blocks,
2. median direction error falls,
3. RMSE falls in at least two thirds of named test ranges with 50 or more edge tiles,
4. open tiles worsen by no more than 1%.

Prefer the simplest rule within 1 percentage point of the best RMSE reduction. Then apply it unchanged to O3 and report whether the edge improves end to end. Failure there means the broad wind must be fixed first.

Direction needs ERA5 ≥1 m/s and prediction ≥0.3 m/s. Vector errors keep all speeds. O3 uses the 1T surface scale. Tiles within a block are not independent, so intervals use blocks. ERA5's effective resolution is coarser than its grid, so a pass demonstrates terrain response over roughly 100 km, and speed terms partly learn ERA5's own drag scheme.

## Stage 2 · Broad wind over high ground, registered before scoring · 26 December 2026

Stage 1, run once at `23db7a2`, found that the broad part dominates (3.08 of 4.17 m²/s² at mountain edges against 0.84 local). The full local rule met every criterion on the registered split with a 10.5% gain, but reached only 8.7% in reverse, so it is unconfirmed. In the two higher drag quarters O3 turns the surface wind 32–34° from 850 hPa where ERA5 turns 16° and 12°, while O3's surface wind is also too strong. High ground lies closer to 850 hPa, so this supports two related faults: terrain drag that over-turns the wind, and a surface wind on plateaus driven by *sea-level* pressure although the ground sits high in the lower atmosphere.

These hypotheses came from diagnostics that include both halves. The parameters below are chosen on one half only.

Post-process O3's surface layer on the 2.5° grid. Pressure, 850 and 250 hPa winds, ocean feedback and all lowland drag stay fixed.

- **φ, terrain drag removed** (0, 0.5, 1). Subtract φ·S(0.22·elevation + 0.16·land·roughness) from the drag P1 applies, with P1's own smoothing S, and solve the same balance again.
- **H, ground height at which the surface wind follows the lower wind** (off, 3000, 2000, 1000 m). h = S(min(ground/H, 1)). Wind = (1 − h)·surface + h·lower, both in their relative units.
- **μ, slowing by terrain** (0, 0.25, 0.5, 0.75). Multiply by 1 − μ·S(terrain drag / 0.38).

Choose the lowest RMSE against the full-season broad wind over mountain-edge and mountainous tiles in the fit half, separately with H off (*drag only*), φ = 0 (*height only*) and all free (*both*). Slowing alone lowers RMSE without improving a wind, so *slow only* (φ = 0, H off) is the control. Test on the unseen half and repeat in reverse.

**Supported only if**, on unseen mountain-edge tiles and against O3: RMSE falls at least 10% with a block interval above zero, similarity rises above both O3 and *slow only*, median direction error falls on common samples, and RMSE and similarity both improve in two thirds of named ranges with 50 or more edge tiles. It must do this **in both split directions** and pass all 14 inherited atmospheric checks, including development worlds, with a single parameter set refitted on both halves. Prefer the simplest supported form within 1 point of the best RMSE gain.

Then add the frozen Stage 1 local rule and report end-to-end error at the tile against O3. No further search follows this one.

## Results · 26 December 2026

**Not solved, but the search is much narrower.** About three quarters of the wind error at playable mountain edges comes from the broad wind and one fifth from local terrain. On high ground the model's lower wind predicts the direction of the real surface wind better than its surface wind does. Across all mountain edges, using it lowers median direction error from 36° to 31° and raises similarity from 0.56 to 0.60. The gain is large in autumn and winter over the Rockies and Himalaya and reverses in summer. No candidate met every registered condition, so nothing is adopted.

**No version yet beats a forecast of calm on vector error.** At mountain edges the observed seasonal wind has an RMS of 1.38 m/s. O3 misses by 1.75 and the best rules by 1.44–1.45. RMSE gains here mostly reflect weaker wind, as the *slow only* control shows. Direction and similarity are the meaningful gains.

Stage 1 ran once at `23db7a2` and Stage 2 once at `2a7b31d`. No parameter was changed after scoring.

### Playable edges

Real Earth has 9,374 mountain-edge tiles in the study area, plus 6,517 mountainous, 22,702 hill-edge and 52,544 open tiles. It marks no tile impassable, so barriers here are mountainous tiles by proxy. Development exports hold no hilliness and give no edge coverage. They were used for the inherited planetary checks only.

| Mean square error, m²/s² | Total | Broad wind | Local terrain | Sampling |
|---|---:|---:|---:|---:|
| Mountain edge | 4.17 | 3.08 | 0.84 | 0.10 |
| Mountainous | 3.84 | 2.82 | 0.82 | 0.10 |
| Hill edge | 4.11 | 3.22 | 0.42 | 0.06 |
| Open | 3.27 | 2.85 | 0.13 | 0.03 |

Parts do not sum exactly because they are correlated. At mountain edges 68% of tile-dates have a seasonal wind below 1 m/s, so direction scores describe the remaining minority.

### What the evidence says about each explanation

| Explanation | Finding |
|---|---|
| Broad pressure pattern | **Mixed by range.** Across all edges P3 raises vector similarity 0.44 → 0.53 and U2 to 0.56. P3 worsens direction in the Rockies (31° → 45°), Himalaya (40° → 54°) and Tian Shan (70° → 87°), and U2 worsens Caucasus and Anatolia (46° → 61°). |
| Terrain drag | **Consistent, not isolated.** From the lowest to highest drag quarter O3 turns the wind 25°, 32°, 32° and 34° from 850 hPa. ERA5 turns 21°, 26°, 16° and 12°. Reducing drag alone barely improved unseen edges (33.0° → 32.4°). |
| Surface wind follows the wrong height | **Best supported, cause unseparated.** Following the lower wind gave the largest direction gain among single changes. The lower layer has both a different pressure pattern and much less drag (about 0.15 against 0.57 in the Rockies), and the drag family never went that low. Either could explain it. This does not measure mixing or descent. |
| Unresolved local relief | **Real but smaller.** See the local rule below. |
| Vertical coupling inside a cell | **Weak.** Adding aloft terms to the local rule gained 0.6 to 1.7 points. No cached level clears the ground above 2,710 m, which removes 938 edge tiles from that test. |
| Weak seasonal winds | **Contributes.** O3 direction error is 51° at 1–2 m/s, 45° at 2–3 and 31° above 3. |

The 1T-2 heights reconcile. On the 57 moving Rockies cells the surface misses by 53.0° and 250 hPa by 10.1°. On the 25 with valid 850 hPa the three heights miss by 60.0°, 27.1° and 10.3°.

### Local rule, driven by observed broad wind

| Rule | Unseen half, gain over coast only | Reverse split |
|---|---:|---:|
| Speed (roughness, exposure) | 8.7% | 5.6% |
| Steering (windward, lee) | 1.1% | 0.5% |
| Slope wind | 1.0% | 2.2% |
| All surface terms | 9.9% | 7.1% |
| All plus aloft | **10.5%, passes** | 8.7%, misses 10% |

The aloft rule met all four criteria on the registered split and three of four in reverse. By the protocol it is **unconfirmed**. Roughness is the strongest term and the coefficients agree closely between halves (0.55 and 0.59), as do the slope wind terms (0.43 and 0.44 m/s, seasonal 0.86 and 0.82). Slope winds improve direction most (17.2° → 15.5°). The coefficients for steering are smaller than 1T's 0.45, and steering adds little. These terms only redistribute wind inside a broad cell, so they do not test 1T's broad deflection.

### High-ground surface wind

Each half was tested with parameters chosen on the other. All families chose the same values both times. *Height* follows the lower wind fully at 3,000 m and slows by up to 75% over the strongest terrain. Both values are the edge of the tested range, the weakest blend and strongest slowing, and were chosen on RMSE.

| Unseen mountain edges, broad wind | RMSE gain | Similarity | Direction | Ranges improved |
|---|---:|---:|---:|---:|
| O3, registered / reverse | – | 0.605 / 0.502 | 33.0° / 39.5° | – |
| Slow only | 18.7% / 16.5% | 0.630 / 0.512 | 33.0° / 39.5° | control |
| Drag | 15.1% / 13.9% | 0.634 / 0.519 | 32.4° / 38.6° | 7/8, 4/8 |
| **Height** | **18.3% / 15.5%** | **0.645 / 0.523** | **30.2° / 31.8°** | 7/8, 4/8 |
| Both | 15.1% / 12.9% | 0.648 / 0.525 | 29.5° / 31.7° | 8/8, 4/8 |

Why *height* does not pass:

- In reverse, RMSE falls in all eight ranges but similarity slips in Alaska and Yukon, Mexico, Caucasus and Anatolia, and the Atlas. The rule asked for both in two thirds.
- It passes 12 of 14 inherited checks. Two winter surface caps are exceeded by less than 0.01°: Arabian Sea 20.348° against 20.34° and North Atlantic 18.064° against 18.06°. The North Atlantic change comes entirely from smoothing the terrain effect out to sea. In the Arabian Sea box about two thirds does, and the rest is on coastal land cells, so a land-only rule should clear the first and may not clear the second.

| Direction by range, same samples | Tile-dates | O3 | Height |
|---|---:|---:|---:|
| All mountain edges | 13,053 of 37,496 | 36.2° | 30.7° |
| Rockies | 908 of 2,696 | 48.4° | 18.8° |
| Himalaya and Tibet | 328 of 3,416 | 52.9° | 21.9° |
| Northern Andes | 658 of 1,944 | 21.5° | 11.8° |
| Zagros | 171 of 1,288 | 38.2° | 27.0° |
| Tian Shan and Altai | 434 of 3,020 | 96.8° | 72.0° |
| Mexico | 384 of 1,280 | 58.1° | 52.4° |
| Caucasus and Anatolia | 250 of 1,636 | 61.2° | 62.6° |
| Southern Andes | 1,368 of 2,784 | 17.8° | 18.7° |
| New Zealand | 203 of 208 | 8.4° | 8.0° |

The 9,374 edge tiles share 826 broad cells. The Rockies samples come from 97 distinct cell-dates and the Himalaya from 40, so these two results rest on far fewer independent winds than the tile counts suggest. They also prompted the hypothesis. By season (a check made after scoring):

| O3 → Height | Spring | Summer | Autumn | Winter |
|---|---:|---:|---:|---:|
| Rockies | 29.5° → 11.9° | **77.8° → 84.4°** | 56.3° → 15.5° | 58.0° → 19.9° |
| Himalaya and Tibet | 95.1° → 36.1° | **21.6° → 48.6°** | none | 58.2° → 8.1° |

### End to end at the tile

Against 0.25° ERA5, with each step fitted on the other half. A forecast of calm scores 1.08 m/s (registered) and 1.10 (reverse), better than every row.

| Mountain edges | O3 | Slow only | Height | Slow only + local | Height + local |
|---|---:|---:|---:|---:|---:|
| RMSE m/s, registered | 2.19 | 1.83 | 1.84 | 1.56 | 1.57 |
| RMSE m/s, reverse | 1.83 | 1.52 | 1.54 | 1.33 | 1.35 |
| Direction, registered | 57.5° | 57.6° | 41.5° | 48.8° | **38.0°** |
| Direction, reverse | 45.0° | 44.6° | 39.6° | 41.1° | **36.2°** |

By position, in a breakdown written after scoring that uses the observed broad wind to define the side: **lee direction error falls 45° → 26°, along-slope 51° → 40°, windward stays at 51°.** Exposed edges fall 44° → 32° and sheltered 70° → 63°.

`views/sections.svg` suggests one reason. Off Chile and New Zealand the observed wind turns to run along the range upstream and nearly stops at its foot, while O3 and the tested rule carry it straight across. That fits blocking by the range. It is a hypothesis from two sections viewed after scoring, and a misplaced Pacific high could also explain Chile. The Rockies section at 41°N crosses no playable mountain edge and remains visibly wrong east of the divide.

### Limits

- Seasonal average vectors only. The slowing improves seasonal means but weakens edges that average above 3 m/s by a further 0.9 m/s. It must not be read as calmer daily weather or used to reduce gusts.
- ERA5's effective resolution is coarser than a tile. This supports a response over roughly 100 km, not the wind inside one valley. Speed terms partly learn ERA5's own drag.
- Stage 2's hypotheses came from diagnostics covering both halves. The parameters did not.
- Not done from the plan: a comparison with nearby open land matched for elevation, and separate treatment of valleys and passes. Upper levels were not extended. 600 and 500 hPa would restore the 938 highest edge tiles, surface pressure would give true ground levels, and vertical velocity is the only listed field that shows ascent or descent. Each needs a new download.
- Humidity, snow and glacier effects are absent. Ascent and descent were not measured.

### Recommendation

Continue in [1T-4](../../IMPLEMENTATION_PLAN.md#atmosphere-1t-4), assigned to Antigravity for a second opinion. In short: separate pressure from drag on high ground, build a land-only rule chosen on similarity that does not worsen summer, test upstream blocking as a hypothesis, then add the local surface rule. Judge wind strength separately, against average speeds that are not yet downloaded.

Keep the 1T additions off meanwhile, as the [1T review](1t-terrain.md#independent-review--26-december-2026--claude-code) recommends. Two winter ocean caps leave O3 itself under 0.005° of headroom, so almost any mountain change will breach them. A 0.5° allowance is proposed and awaits the owner. Caucasus, Mexico and Tian Shan need work on the pressure pattern.

No model or gameplay change was made. Terrain choice, combined freeze, `1E` and reserved worlds stay as they were.

### Reproduce

```bash
bash .local/atmosphere/1t3/era5_025/fetch.sh
```
```bash
.local/atmosphere/1c/venv/bin/python -B -m tools.atmosphere.readers.era5_1t3
```
```bash
python3 -B -m tools.atmosphere.run_1t3
```
```bash
python3 -B -m tools.atmosphere.run_1t3b
```
```bash
python3 -B -m tools.atmosphere.view_1t3
```

The runners refuse to overwrite results. Outputs are under `.local/atmosphere/1t3/`, with hashes in `reference.json`, `manifest.json` and `stage2/manifest.json`. The first command recreates 1.5 GB from `gs://weatherbench2/datasets/era5-hourly-climatology/1990-2019_6h_1440x721.zarr`: chunks 0 and 1 of the hour axis and day chunks 23–47, 53–77, 84–108 (steps of 6) and 114, 120, 4, 10, 16 for both 10 m wind components. [ERA5 credits](1c-earth-comparison.md#credits) apply.

## Independent review · 26 December 2026 · Antigravity

The underlying data pipeline, tile geometry and sample bookkeeping check out. Five parts of the error attribution need tightening before building a new mountain-wind rule.

**Verified clean**

- `readers/era5_1t3.py` reproduces the cached 1C 850 hPa ERA5 field to `≤ 8.9e-16` across all four seasons; `fine.npz` matches coarse ERA5 within `1–3%` over ocean and all land.
- `terrain_1t3.py` tile graph, spherical gradients and hemisphere signs are sound.
- 1T-2 Rockies height reconciliation and distinct cell-date counts (`826` cells; `97` Rockies and `40` Himalaya cell-dates) reproduce exactly.

**Imprecise findings corrected**

1. **Error budget & calm RMSE.** `4,056 / 9,374` (`43%`) mountain-edge tiles lie in mixed land/ocean `2.5°` cells (`land_frac ≤ 0.95`), where `Broad` smears `4.7–5.2 m/s` ocean winds onto coastal land (`RMS(season) = 1.47–2.17 m/s` vs `RMS(truth) = 0.96–1.31 m/s`). That explains the `1.38` vs `1.09 m/s` RMS inversion and inflates coastal `local_ms2` (`1.37 m²/s²` coastal vs `0.44 m²/s²` inland). Meanwhile `1.78 / 3.08 m²/s²` (`58%` overall; `68%` inland) of broad MSE is ocean-calibrated speed-scale overestimation (`O3 / truth = 2.02` on edges, `2.60` coastal); a single scalar rescaling (`α = 0.165`) reduces tile RMSE to `1.030 m/s`, beating calm (`1.087 m/s`). Stratifying by cell elevation (omitted in 1T-3) shows the broad error is an elevation/plateau and coast effect rather than specific to mountain edges: at `> 1,500 m`, open land has `broad_sim = -0.010` (`95.4°`), hill edge `0.181` (`66.8°`), and mountain edge `0.356` (`50.8°`); below `500 m`, mountain edge (`0.654`) beats open land (`0.578`).
2. **Pressure vs. drag & raw relative-unit blending.** `mountain_1t3.py` blends `surface` and `lower` in raw relative units (`|lower| / |surface| ≈ 1.4–1.6`, scale ratio `1.55`), giving `lower` `~52–55%` directional weight in the Rockies while inflating speed — forcing RMSE selection onto the grid boundary `(3000 m, 0.75)`. Direct 2×2 separation on O3 shows swapping *only* `p_low` (keeping `r_sfc`) cuts `> 1,500 m` direction error `49.5° → 31.0°` and **improves** summer in the Rockies (`78.8° → 59.3°`) and Himalaya (`21.6° → 19.1°`). Dropping drag to `r_low` causes the summer regressions (`78.8° → 110.9°` Rockies, `21.6° → 57.6°` Himalaya, `120.1° → 151.1°` Tian Shan) by suppressing cross-isobar inflow into summer heat lows.
3. **`turning.csv` altitude confounding.** `turning()` restricts to `ground ≤ 1,160 m`, where Q1→Q4 median ground rises `192 → 806 m`, shrinking distance to fixed `850 hPa` (`~1,460 m`). Against `700 hPa` (`~3,010 m`), ERA5 turning no longer drops monotonically (`19.4° → 19.0° → 10.9° → 16.8°`, `s/f` flat `0.23–0.25`).
4. **Windward blocking & `sections.svg`.** Broad `height only` improved windward direction (`49.7° → 46.5°` vs `0.25°` truth), while the Stage 1 local rule pushed it back up (`46.5° → 49.1°`; `O3 + local = 52.7°`). Andes `33°S` winter is already `80–105°` wrong `500–600 km` offshore over open ocean (misplaced SE Pacific subtropical high, wrong sign of `v`), whereas New Zealand `43.5°S` does show genuine windward deceleration/reversal within `~1°` of the coast on top of an open-ocean `35°` / `2.1×` speed bias.
5. **Masking & Stage 1 signs.** `run_1t3b.py`'s 5-way `ok` mask intersected with `slow only (0.75)` dropped `46%` of O3's moving Himalaya samples (`612 → 328`), distorting Himalaya `O3 → Height` (`52.9° → 21.9°`, spring `95.1° → 36.1°`, `n = 54` vs pairwise `48.9° → 10.0°`, spring `55.8° → 4.1°`, `n = 160`). `end_to_end.csv` used unmatched denominators across columns. Stage 1 `exposure` (`x·V`) fitted negative (`-0.13` / `-0.23`), slowing exposed crests, and `lee` flipped sign between halves (`-0.086` vs `+0.099`).

These corrections inform the pre-registered [1T-4 trial](1t4-mountain-wind.md). No 1T-3 script or saved output was changed.
