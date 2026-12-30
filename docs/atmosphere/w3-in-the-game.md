# W3 · Winter storms in the game

**Built 31 December 2026 · Claude Code.** Uses the accepted [W1 model](w1-winter-cyclones.md) and [W2 local weather](w2-local-weather.md). One owner rule was added to the model: the distance between two storms.

## What the player sees

| When | What |
|---|---|
| Choosing a site | "A winter storm will arrive about 2 days after landing", and the storm on the map. The Weather tab has a Winter storms card, such as "About 2 a year" |
| 36 to 24 hours before | The cirrus icon in the sky panel. Nothing on the colony map, and never named in an alert |
| 24 to 12 hours before | A ring round the sun or moon, or a red sunrise, each with a quiet alert. The ring shows **only in the sky panel**, as its cirrostratus, never on the map (owner) |
| From 12 hours before | Alert "Winter storm" with a countdown and advice for the worst weather coming |
| During the storm | The `deep_low` icon in the sky panel, "A winter storm is passing" in the outlook, and wind damage at the same limits as typhoons, marked by small wind streaks |

Signs need the right clouds, so many storms come without any. The Storm events setting turns off warnings, map and damage together. The first eight days soften heavy snow as before, and the advice follows that.

**Map.** A simple weather map instead of a typhoon's circle and track (owner): a red L, larger for deeper storms, then a purple, a red and a blue front with the usual bumps and triangles. No pressure lines. The fronts lie along the lines that bring the colony its weather, and [end where that weather ends](#longer-fronts--31-december-2026).

## Distance between storms

Two winter storms never come within **2,000 km** (owner). The weaker loses its extra depth over the 12 hours before they would meet and goes on as an ordinary low. A new one that would deepen too close to a deeper one never does. Typhoons keep their own rule: none forms within 10° of another, and the weaker ends within 9°.

| | 1,500 km | 2,000 km |
|---|---:|---:|
| Maps with a winter storm where the lines touch, Earth | 0.6% | 0.0% |
| The same, `11-dev` | 0.1% | 0.0% |
| Storms a year, Earth, 11.9 before | 11.7 | 11.3 |
| The same, `11-dev`, 16.9 before | 16.0 | 15.4 |

Each hemisphere's cold season is settled at once, so the years can be asked for in any order. Typhoon tracks and ordinary lows are unchanged. A year of highs and lows takes about 50 ms longer to work out on Earth and 20 ms on `11-dev`.

### W1 and W2 scores with the rule

| | Accepted | Now |
|---|---:|---:|
| New York, Halifax, Sapporo, events a year | 1.18, 1.93, 2.50 | 1.07, 1.77, 2.40 |
| **London, limit 0.3** | 0.30 | **0.28, now a miss** |
| Beijing, meant to be below New York | 1.18, a tie | 1.15, now above |
| Sapporo, events with gales, limit 40% | 41% | 43%, still missed |
| Sapporo, change in mean wind, limit 0.15 m/s | 0.254 | 0.243, still missed |
| Harbin, extra wet hours, limit 15% | 15.3% | 14.8%, now met |
| `11-dev` tropical site-hours that differ | 17,555 | 12,689, still missed |

Every other mark keeps its result. Nothing was tuned to win London back.

## Earth cities, 20 years

`tools/atmosphere/measure_w3`. New York: 1.2 a year, 88% with the full 12 hours of warning, median 19 hours, 48% with at least one sign. Its worst weather is a blizzard in 60%, heavy snow in 28% and rain in 12%. None in Mumbai, Darwin, Singapore or Antofagasta.

**Damage will be rare.** The strongest wind in a winter storm at any of the 18 cities was 23 m/s. The lowest limit is 25 m/s in Realistic and 33 in Balanced.

## Checks

- One windowed storm from the ship to clearing, with a reload in the middle, passed on the final code. It covers the warning at exactly 12 hours, no early warning, the setting, the same storm and weather after the reload, no damage at 20 m/s and damage at 40 m/s (both set by the test), and the storm leaving the map. Pictures are in `.local/atmosphere/w3/`.
- `Climate.Tests`: the new `winter-approach`, then `typhoon-approach`, `site-climate`, `wind-damage`, `planet-clouds`, `sky-readout`, `planet-check`, `orbital-filter` and `live-tornado`. Release builds clean.
- **Found by the reload.** The game keeps the outdoor temperature for 60 ticks, and on loading it was read before this weather was ready. Snow near freezing could turn to rain for a moment. Fixed for all 1.2 weather.

**Not checked:** cirrus before a real storm (the test storm had none, so the sky panel's icon was staged), a real ring at night, a full-strength blizzard on screen, frame and tick cost in play, and Chinese and Japanese text, which waits for 6B-2.

## Wind streaks · 31 December 2026

The owner found the cirrus streaks on the colony map distracting, so they moved to the sky panel. The map now shows wind only where it does damage.

- **Look.** Three thin pale lines, about three cells long, crossing a cell downwind in under a second. Brighter when that gust damaged something. At most 90 on screen, never under a roof or in full shelter.
- **Where and when.** `TyphoonWindDamage` starts them (`WindStreaks`) on the same cells as the storm's damage pattern, for typhoons and winter storms alike. They need wind over the lowest damage limit, 25 m/s in Realistic and 33 in Balanced. None with wind damage off.
- **Unchanged.** Damage, its limits and its pattern. Nothing is saved.
- **Checks.** One windowed winter storm passed with set winds: none at 20 m/s, up to 9 at once at 35 m/s, up to 24 at 55 m/s, none at 55 m/s with damage off. Lines follow west and south-west winds. `wind-damage`, `winter-approach` and `sky-readout` passed.
- **Not checked.** A real typhoon, night, heavy rain, fast game speeds, and frame cost.

## Longer fronts · 31 December 2026

The owner found the fronts short for a storm this big. The storms were the right size, with low pressure reaching 2,200 to 2,850 km from the centre, but the lines stopped before the fronts' own weather did. They now run to its end.

| Middle storm of 30 years, Earth | Length |
|---|---:|
| Cold front | 2,170 km |
| Warm front | 1,510 km |
| Joined front | 510 km |

- **Two storms at once.** At this length the lines would come within 170 km of each other on 0.4% of storm maps on Earth and 0.7% on `11-dev`. Keeping storms 2,440 km apart would still leave 0.4% on `11-dev` and cost more storms, so the 2,000 km rule stays. Instead the shallower storm's lines stop 2.5° (280 km) short of the deeper one's.
- **Drawing only.** Storms, weather, warnings and scores are unchanged.
- **Checks.** `winter-approach` now covers the lengths and the gap. One windowed winter storm passed. Two storms side by side were checked offline only, not seen on the map.
