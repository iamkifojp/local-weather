# 3C-5 · Wider births and storm movement

## Registration · 28 December 2026

Owner approved exploring a 5–10° extension and more irregular tracks. This is one offline comparison. The four [3C-4 misses](3c4-earth-check.md) remain open. No freeze, planet runs, runtime edits or changes to the accepted climate, lifetime or intensity coefficients.

[Input hashes](3c5/inputs.sha256). Use the 3C-4 corrected Earth, seed −1401110502, shared years 40–59, 40 days of warm-up, 200 game and 82 real attempts. Same 1990–2019 IBTrACS filters, with the latitude ceiling matched to each arm. This is a paired sensitivity comparison on previously seen years. Use both calendars. Hold annual attempts fixed to isolate where storms start. Report the cost in total births as the eligible observed population grows.

- Keep the lower edge at 8°. Compare upper edges 20°, 26° and 30° exclusive in both hemispheres. Preserve all existing region IDs. New six-degree rows start at 20° and 26°, with the last clipped at 30° and its open share still divided by a full cell. Retain the deep water, open sea, ≥26°C, seasonal and latitude rules.
- For each ceiling, compare existing regional waves alone and with two independent mean-reverting velocity components per axis. Start at stationary variance. Every six hours multiply by exp(−6/τ) and add a standard Gaussian times σ√(1−exp(−12/τ)). Use (τ hours, σ m/s) of (36, 1.2) and (9, 2.4). Seed PCG64 per storm from the world seed and opportunity ID. Add before the existing 12-hour steering relaxation. Keep beta drift, wind layers, growth and decay fixed.
- Require exact 20° control paths and logs, valid membership, reverse/seam agreement within 1e−12 and no spacing failures or crossings. Compare the 3C-4 marks with observations matched to each ceiling, retaining corrected 4c game minimum and northern gaps. The repeat mark is control reproduction only. Empty equatorial samples remain unverified.
- For recommending a wider range, require the 8–10° and ≥20° shares each within 8 points of matched observations. For drift, require median six-hour turn within 2° of matched observations and the share of turns above 45° within 5 points. Report speed, landfall, survival, latitude tails and any other misses before deciding. No automatic adoption or retuning.

Run with the 1c environment from [3C-4](3c4-earth-check.md). Use `python3 -B -m tools.atmosphere.trial_3c5` then `python3 -B -m tools.atmosphere.score_3c5`. Local files in `.local/atmosphere/3c5/` contain pools by ceiling, paths by ID and counts by calendar/ceiling/drift, and seconds by job. Publish one row per arm, matched observations, mark verdicts and maps of all year 40 game births.
