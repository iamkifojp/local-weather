# 1T-6c · Arabian Sea wind diagnosis

26 December 2026 · Claude Code. Diagnosis only. No model change, new candidate, freeze, download, game launch or access to `parity-beta*`. [Final (1T-5)](../../IMPLEMENTATION_PLAN.md#final-1e-freeze) remains the baseline. The owner widened the scope from April and October to the whole year.

## Findings

1. **The Arabian Sea has two separate faults.** In summer the pressure is roughly right but the wind responds too weakly to it. In April and October the pressure pattern is wrong, with the east–west and north–south slopes about equally to blame.
2. **Bengal shares the weak response.** There a north–south pressure slope about 50% too steep in July hides it. The 1T-6b review said the shortfall looked specific to the Arabian Sea. Only the net shortfall is.
3. **The model has almost no east–west pressure slope over either sea.** ERA5 has one that reverses between winter and summer.
4. **The high winter speeds come from pressure flattening.** The winter direction failure of P and PC comes mainly from the edge of their sheltering multiplier.

## The year over the Arabian Sea

Regional-mean wind error against ERA5 in m/s. Positive is too far eastward. "Pressure" is the change from replacing ERA5 pressure with the model's. "Response" is the error left when the model's wind equation is given ERA5 pressure.

| C+M2 | Jan | Feb | Mar | Apr | May | Jun | Jul | Aug | Sep | Oct | Nov | Dec |
|---|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|---:|
| Arabian, eastward error | −2.0 | −2.1 | −1.7 | −1.4 | −2.2 | −3.5 | −3.8 | −3.3 | −2.7 | −1.7 | −1.2 | −1.6 |
| from pressure | −3.4 | −3.4 | −2.6 | −1.5 | −0.6 | −0.5 | −0.7 | −0.3 | −0.5 | −1.3 | −2.4 | −3.1 |
| from response | 1.4 | 1.3 | 0.9 | 0.1 | −1.6 | −3.0 | −3.1 | −2.9 | −2.3 | −0.4 | 1.1 | 1.5 |
| Bengal, eastward error | −1.7 | −1.9 | −1.2 | −0.2 | 0.0 | 0.1 | −0.1 | −0.5 | −0.9 | −0.8 | −0.7 | −1.3 |
| from pressure | −3.2 | −3.1 | −1.8 | 0.2 | 1.8 | 2.6 | 2.5 | 2.1 | 1.3 | −0.1 | −1.6 | −2.8 |
| from response | 1.5 | 1.2 | 0.6 | −0.4 | −1.8 | −2.6 | −2.6 | −2.5 | −2.2 | −0.7 | 0.9 | 1.5 |

* **Summer.** Given ERA5 pressure in July, the equation blows 4.1 m/s eastward and 5.3 northward. ERA5 has 7.1 and 5.2. The northward part is right and the eastward part is about 40% short.
* **Winter.** The response error changes sign because the wind does. The eastward or westward part is always too weak, and the model's steeper pressure more than makes up for it.
* **April and October.** The shortfall is widespread, not an averaging artifact. It covers 98% of the sea's area in both months in C+M2. ERA5's average northwesterly does include some cancellation, since only 57% of the area blows eastward in April and 74% in October. C+M2 has 38% and 15%.
* **Reversed or merely weak.** In October 45% of the scored wind in C+M2 is more than 90° wrong. ERA5 is below 1 m/s over 14% of the area, which is excluded. Another 8% is too weak in the model to have a direction. April has 18% reversed, 3% excluded and 5% too weak.
* **Transition pressure.** In April the monsoon term pushes 2.7 m/s eastward and 2.2 northward, against −3.0 and −2.1 left from the winter pattern. They cancel. Of C+M2's eastward pressure error, the east–west slope causes −0.8 m/s in April and −0.6 in October. The north–south slope causes −0.7 and −0.6.
* **PC+L** improves October from 13% to 40% within 45°. Its eastward shortfall is still 1.3 m/s.

Average pressure slope in the model's gradient units. A positive east–west value means pressure rises eastward.

| | Jan | Apr | Jul | Oct |
|---|---:|---:|---:|---:|
| Arabian east–west, ERA5 / C+M2 | −0.13 / 0.03 | −0.06 / 0.02 | 0.15 / 0.02 | −0.06 / 0.01 |
| Bengal east–west, ERA5 / C+M2 | −0.07 / 0.00 | 0.05 / 0.01 | 0.17 / 0.03 | 0.05 / 0.03 |
| Arabian north–south, ERA5 / Final / C+M2 | 0.28 / 0.40 / 0.54 | −0.05 / 0.30 / 0.04 | −0.61 / −0.47 / −0.47 | −0.01 / 0.30 / 0.07 |
| Bengal north–south, ERA5 / Final / C+M2 | 0.24 / 0.42 / 0.57 | −0.10 / 0.31 / −0.09 | −0.44 / −0.67 / −0.66 | −0.03 / 0.34 / 0.00 |

In July ERA5's lowest pressure lies over Arabia and Pakistan. The model puts it over northern India. The missing slope mainly costs northward wind in summer.

## Friction implied by ERA5

One factor on the model's drag, or one on overall wind strength, was fitted for each region and month using ERA5 pressure and wind. These are diagnostic fits, not candidates.

| | Drag factor, 12 months | Vector error now → drag fitted → strength fitted, July | Mean model drag |
|---|---|---|---:|
| Arabian Sea | 0.30–0.60 | 3.7 → 2.8 → 3.2 | 0.19 |
| Bay of Bengal | 0.30–0.65 | 3.0 → 2.0 → 2.9 | 0.21 |
| South China Sea | 0.60–1.40 | 1.9 → 1.8 → 1.8 | 0.24 |
| Four trade-wind boxes | 0.40–0.75 | 1.8–2.2 → 1.4–1.7 → 0.9–1.1 | 0.14 |

Both monsoon seas want about half the drag. Lower drag beats greater strength there in every month except April in Bengal. The South China Sea barely changes.

**The extra tropical drag is not the cause.** Splitting each sea at 12° latitude gives July factors of 0.60 south and 0.55 north in the Arabian Sea, and 0.55 and 0.50 in Bengal. The tropical term is small in the north. E3 also removes up to 85% of it, yet the July response error stays at −3.1 m/s and the seasonal speed only moves from 5.6 to 5.9.

**No single rule fits every ocean.** At 1.35 times the wind strength with drag refitted (factors 0.50–1.00), error in the trades falls to 0.3–1.2 m/s. In the monsoon seas in July the same strength leaves 3.2 and 2.9 m/s, because the northward wind becomes too strong.

## Winter

Model day 50 against the ERA5 December–February mean, in the box used by the inherited direction cap of 20.34°. ERA5 blows at 4.46 m/s there.

| Step | E3 or C: speed / error | P or PC: speed / error |
|---|---:|---:|
| Final | 4.43 / 20.3° | 4.43 / 20.3° |
| + pressure flattening | 6.22 / 19.4° | 5.16 / 25.7° |
| + drag relief | 6.26 / 19.7° | 5.19 / 26.1° |
| + momentum, full (E3 or P) | 6.27 / 16.6° | 5.14 / 22.5° |
| + momentum, sheltered (C or PC) | 6.26 / 18.4° | 5.16 / 24.4° |

* **Speed.** Flattening lowers pressure toward the equator and steepens a north–south slope that is already 1.6 times ERA5's over the wider Arabian Sea in Final. It becomes 2.1 times. Drag and momentum barely change the speed.
* **Direction.** The P multiplier varies with longitude, so it adds its own east–west slope of the wrong sign (+0.04 against ERA5's −0.15). Without that slope the error would be 19.8° instead of 25.7°, inside the cap. That calculation is not a real pressure field, only a way to separate the terms. Adding the slope back returns 25.7°.
* **Momentum** then recovers 3–4° at full strength and under 2° when sheltered. This is why C passes and PC doesn't.
* **Regional and local errors differ.** All arms score 94% within 45° over the wider sea. Mean cell errors in the cap box are 23–27°.
* **Bengal** has the same speed rise from flattening (4.95 to 6.58 m/s). The multiplier is zero there, so P removes the rise with no added slope.
* **Equatorial Indian Ocean.** Flattening raises the mean cell error from 47° to 62°. Full momentum takes it to 85°. PC holds it to 53°.

## Reversed winds

Share of scored area more than 90° wrong. Every region and season is in `reversed.csv`. These rose by at least 10 points in at least one candidate.

| Region and season | Final | E3+M2 | C+M2 | PC+M2 | PC+L | PC+LI |
|---|---:|---:|---:|---:|---:|---:|
| East Asia land, spring | 11 | 40 | 40 | 40 | 43 | 11 |
| Equatorial Indian, winter | 17 | 48 | 34 | 21 | 21 | 21 |
| Equatorial Indian, spring | 40 | 50 | 38 | 56 | 18 | 18 |
| Maritime Continent, winter | 5 | 24 | 19 | 9 | 9 | 9 |
| Maritime Continent, summer | 6 | 12 | 18 | 9 | 9 | 9 |

The worst left in C+M2 are Arabian autumn (58%, down from 87), West Africa spring (57%, from 91) and Central Asia spring (57%, from 70). East Asia spring has 32 scored cells and West Africa spring 21.

## Interpretation

**Causes, strongest evidence first**

1. **Flattening causes the winter speed rise.** Isolated directly in both seas.
2. **The multiplier's edge causes most of P's winter direction failure.** Isolated directly.
3. **The model lacks an east–west pressure slope.** It is near zero in every arm and month, while ERA5's reverses with the seasons in both seas. It accounts for about half of the April and October pressure error in the Arabian Sea and 1.1 of the 3.4 m/s in January. Why it is missing is inferred. The monsoon term varies smoothly with longitude and has no separate low over Arabia.
4. **The wind response over the two monsoon seas is too weak east–west.** The size and sign agree in both seas, but the cause is unknown. Lower drag fits best and still leaves 1.9–2.8 m/s in summer. Excess tropical drag is ruled out as the main cause. The omitted acceleration of the Somali jet, monthly averaging and the fixed wind scale remain possible.

**One hypothesis for a future trial.** Monsoon pressure should follow where land heats and cools along each latitude, so it can form an east–west slope instead of one broad trough.

* **What would disprove it.** Arabian spring and autumn should reach the existing 50% marks, and the winter direction error should fall below 20.34°. Reject it if they don't, or if Bengal summer drops more than 5 points.
* **What it won't fix.** Weak Arabian summer wind. A correct slope adds about 0.9 m/s northward in July and slightly reduces the eastward part. The response fault needs its own explanation before anyone tunes drag.
* **Risk.** Bengal's summer wind is right only because two errors cancel, so correcting one could make it worse.

**Update while planning 1T-6d.** The model already turns temperature contrast along each latitude into pressure. Feeding ERA5's temperatures into that term closes about half of the Arabian slope gap in spring and a third in summer and winter. Autumn doesn't improve, and Bengal is mixed. Land heating is therefore unlikely to fix autumn by itself. [1T-6d](../../IMPLEMENTATION_PLAN.md#atmosphere-1t-6d) tests a second cause beside it. Reproduce with `python3 -B -m tools.atmosphere.trace_1t6d`.

**What to preserve**

* The equatorial Pacific gain, which is the same with C and nearly the same with P.
* C's Indian Ocean autumn recovery and P's winter speeds. Any future shelter should avoid adding a slope at its edge.
* LI's inland blend. It returns East Asia to 11% reversed in spring and to within 3 points of Final in autumn. The cause there is the longer monsoon season reaching too far inland.
* Arabian summer direction. Final had 80.6%, C+M2 72.4% and E3+M2 69.1%, so carried momentum costs part of it.

Add the reversed share to the checks of any future trial. None of the 30 current checks measures it.

## Reproduce

```bash
python3 -B -m tools.atmosphere.diagnose_1t6c
```

It checks the 1T-6b code, input and output hashes, then stops unless 120 monthly rows, 1,088 seasonal rows and 8 winter cap values match the saved ones. All did. Output and hashes are in `.local/atmosphere/1t6c/`. It refuses to overwrite them. [ERA5 credits](1c-earth-comparison.md#credits).

**Limits.** Monthly model winds use one date per month and the annual ocean temperature, as in 1T-6b. Winter steps depend on the order in which the parts are added. ERA5 pressure is reduced to sea level, so its values over high land are uncertain. Earlier outputs of this script were replaced as slope and drag checks were added. The manifest's commit predates the script's final version, so use its code hash. The drag and strength factors were fitted to ERA5, so any trial that reuses them must say so. Other arms and northward components are in `cycle.csv`, `balance.csv` and `slope_error.csv`. Before this stage, the 1T-6b review also scored E3's three parts separately. None of these is a candidate.
