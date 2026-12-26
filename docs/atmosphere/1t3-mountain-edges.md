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

Stage 1, run once at `1030814`, found that the broad part dominates (3.08 of 4.17 m²/s² at mountain edges against 0.84 local). The full local rule met every criterion on the registered split with a 10.5% gain, but reached only 8.7% in reverse, so it is unconfirmed. In the two higher drag quarters O3 turns the surface wind 32–34° from 850 hPa where ERA5 turns 16° and 12°, while O3's surface wind is also too strong. High ground lies closer to 850 hPa, so this supports two related faults: terrain drag that over-turns the wind, and a surface wind on plateaus driven by *sea-level* pressure although the ground sits high in the lower atmosphere.

These hypotheses came from diagnostics that include both halves. The parameters below are chosen on one half only.

Post-process O3's surface layer on the 2.5° grid. Pressure, 850 and 250 hPa winds, ocean feedback and all lowland drag stay fixed.

- **φ, terrain drag removed** (0, 0.5, 1). Subtract φ·S(0.22·elevation + 0.16·land·roughness) from the drag P1 applies, with P1's own smoothing S, and solve the same balance again.
- **H, ground height at which the surface wind follows the lower wind** (off, 3000, 2000, 1000 m). h = S(min(ground/H, 1)). Wind = (1 − h)·surface + h·lower, both in their relative units.
- **μ, slowing by terrain** (0, 0.25, 0.5, 0.75). Multiply by 1 − μ·S(terrain drag / 0.38).

Choose the lowest RMSE against the full-season broad wind over mountain-edge and mountainous tiles in the fit half, separately with H off (*drag only*), φ = 0 (*height only*) and all free (*both*). Slowing alone lowers RMSE without improving a wind, so *slow only* (φ = 0, H off) is the control. Test on the unseen half and repeat in reverse.

**Supported only if**, on unseen mountain-edge tiles and against O3: RMSE falls at least 10% with a block interval above zero, similarity rises above both O3 and *slow only*, median direction error falls on common samples, and RMSE and similarity both improve in two thirds of named ranges with 50 or more edge tiles. It must do this **in both split directions** and pass all 14 inherited atmospheric checks, including development worlds, with a single parameter set refitted on both halves. Prefer the simplest supported form within 1 point of the best RMSE gain.

Then add the frozen Stage 1 local rule and report end-to-end error at the tile against O3. No further search follows this one.
