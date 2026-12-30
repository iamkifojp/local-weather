# Winter cyclones · Owner’s bomb cyclone reference

30 December 2026 · Separate 1.2 work. [Scope and evidence](6-release-plan.md#cold-cyclones). Keep this out of ordinary wind calibration in 6C-3.

The owner’s text below is preserved as design input. Validate the hemisphere conventions and optional phenomena before implementation. The examples describe possible sequences, not required behaviour for every low. Follow the centre over time and evaluate precipitation and wind at affected tiles separately. The [New York examples](6c2-formations.md#why-local-pressure-alone-undercounts-storm-impacts) illustrate why a local pressure cutoff misses offshore systems.

```text
system: bomb_cyclone_extratropical
hemisphere_note: directions assume Northern Hemisphere; mirror E/W and veer/back for Southern Hemisphere
core_mechanics:
  thermal_profile: cold_core_baroclinic (unlike symmetric warm-core typhoons)
  intensification_trigger: westward tilt with height (surface low downstream of upper trough)
  decay_trigger: vertically_stacked (occlusion cuts off thermal gradient -> weakening)
  center_surface:
    pressure: absolute minimum
    wind: brief, disorganized lull as center passes, then sharp ramp from opposite direction
  center_cloud_precip:
    classic_occlusion: overcast stratus, mist, steady light-mod precip; dry slot on S/SE flank
    warm_seclusion_marine: trapped pocket of warm moist air at core surrounded by intense front; can mimic ragged clear "eye"

fronts:
  warm_front:
    position: leading_edge
    slope: shallow
    wind: steady E/SE ramping up; shifts S/SW after passage; low gustiness
    precip: broad, steady, long-duration (6-12h+) light-to-mod stratiform rain/sleet/wet snow
    post_passage: warm_sector (temp rise, drizzle/overcast break, gusty S/SW)
  cold_front:
    position: trailing_edge
    slope: steep_wedge
    wind: abrupt veer from S/SW to W/NW; sharp peak gust spike
    precip: narrow, short-duration (1-3h) intense squall line / downpour / snow squall
    post_passage: rapid clearing, sharp temp drop
  occluded_front:
    position: mature_inland_low (comma_head)
    mechanism: cold front overtakes warm front; warm sector lifted aloft
    wind: sustained gusty E/NE shifting N/NW; no warm break
    precip: persistent, widespread wrap-around shield; heaviest prolonged snow/cold rain
  bent_back_warm_front:
    position: rapid_marine_bomb (Shapiro-Keyser T-bone)
    mechanism: wraps westward behind low; isolates warm_seclusion
    wind: tightest pressure gradient; strongest sustained winds (up to hurricane-force on cold side)
    hazard: optional sting_jet (narrow ~100 km, 3-4h corridor of extreme descending gusts near dry slot / frontal fracture)
    precip: sharp dry slot adjacent to heavy wrap-around rain/blizzard snow on NW quadrant

track_relative_tile_sequences:
  tile_south_of_center:
    - 1_warm_front: falling P, steady E/SE wind, long steady rain/wet snow
    - 2_warm_sector: temp jump, drizzle/dry break, gusty S/SW wind
    - 3_cold_front: abrupt W/NW veer, gust spike, brief heavy squall, sharp temp drop
  tile_north_or_nw_of_center:
    - 1_occluded_or_bent_back: trapped in cold air, no warm break, sustained gale-to-hurricane winds (E/NE -> N/NW), prolonged heavy snow/freezing rain
  tile_direct_hit:
    - 1_approach: max pressure drop rate, peaking wind/precip
    - 2_core_pass: P minimum, brief disorganized lull (optional warm seclusion break)
    - 3_backside: sudden wind reversal, sharp gust surge (highest if crossing bent-back/sting_jet), heavy wrap-around precip
```
