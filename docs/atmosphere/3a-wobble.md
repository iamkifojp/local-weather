# 3A-2 · Stronger regional wobble

## Registration · 27 December 2026

Owner approved one more round after [the fixed-date miss](3a-variety.md). Use the identical inputs, three 60-day years, absolute birth ticks modulo year, positions, physical speed, six-hour steps, shared band, 2A systems, inertia, drift and lifetime rules. Compare the band, the previous combined variant and one candidate. No change to the frozen winds. No refit or second attempt.

- Replace the 11-day oscillation with two independent longitude waves per component. Four waves around the world with new phases every ten days and seven with new phases every six days. Cosine-interpolate the wind values between knots. Key phases by world seed, hemisphere, component, wave and absolute knot index. Uniform phases give zero expected anomaly, without a calendar reset. No storm-specific inputs.
- Sum the two sines with coefficients 1.15 m/s east and 0.80 m/s north per wave. A persistent 1 m/s difference moves a storm 3.89° in five days. Smoothly taper the anomaly from zero at the equator to full at 8° geographic latitude, then from full at 30° to zero at 45°. No static highs or track constraints.
- Aim for **4–6° median great-circle separation at 120 hours** across the three year pairs of each template surviving in every year and variant. Report counts, quartiles, each year pairing, and each variant's own survivors. Compare on the same templates. Natural date bins are secondary. Preserve [movement and pooled variety safeguards](3a-band.md#protocol) and report stalls, fast paths, basin and NW typhoon sensitivity with synthetic dates. Include paired maps and stop for owner review.
- Run from the root, saving raw output in .local/atmosphere/3a/regional and evidence in docs/atmosphere/3a2/regional.

```sh
PYTHONPATH=.local/atmosphere/1c/venv/lib/python3.14/site-packages python3 -B -m tools.atmosphere.regional_3a2
```
