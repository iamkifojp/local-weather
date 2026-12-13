Feature: Local Weather release matrix checks

  @real-pointer
  Scenario: Verify real-pointer live HUD tooltip and dual-row Terrain tab
    Given a world and colony with a dual-row terrain tile
    When I inspect the dual-row tile on the world map with both rows scrolled into view
    Then both Local weather and Day-night difference rows are visible on the Terrain tab
    And I take a screenshot "task09-terrain-both-rows"
    When I return to the dual-row colony in summer
    And I move the real OS pointer over the live HUD weather label
    Then the live weather tooltip appears with the Local Weather tip signal
    And I take a screenshot "task09-live-hud-tooltip"
    When I enable developer diagnostics and refresh the real-pointer HUD tooltip
    And I take a screenshot "task09-live-hud-tooltip-dev"
    And I restore the real OS pointer
    And no errors were logged

  @weather-matrix
  Scenario: Elapsed weather matrix across six climate archetypes
    Given the release-matrix world and six climate archetypes
    Then a 60-day smoke and 5-year elapsed weather matrix matches the expected seasonal, coastal, desert, snow, storm and fire-relief behavior
    And no errors were logged

  @wider-presets
  Scenario: Evaluate wider presets hourly farming and cold exposure
    Given the release-matrix world for wider-preset evaluation
    Then I evaluate Gentle, Balanced, Realistic and Extreme hourly crop growth and cold exposure across temperate forests and named sites
    And no errors were logged

  @requires:Odyssey
  Scenario: Odyssey orbital map and real pocket map save lifecycle
    Given the release-matrix world and colony for Odyssey lifecycle
    When I open an Odyssey orbital map and real pocket map
    Then the Odyssey orbital map and real pocket map stay neutral
    When I save and reload as "local-weather-odyssey-lifecycle"
    Then the Odyssey orbital map and real pocket map stay neutral
    When I wait 600 ticks
    Then no errors were logged

  @requires:Anomaly
  Scenario: Anomaly weather defs stay untouched
    Given the release-matrix world and colony for compatibility
    Then Anomaly weather definitions keep exact vanilla odds and neutral modifiers
    And no errors were logged

  @requires:Dubwise.DubsBadHygiene
  Scenario: Dubs Bad Hygiene rain irrigation off and on
    Given the release-matrix world and colony for compatibility
    Then Dubs Bad Hygiene runs with rain irrigation off and on without interference
    When I save and reload
    Then no errors were logged

  @requires:sarg.alphabiomes
  Scenario: Custom biomes and custom weather packs
    Given the release-matrix world with custom biomes and weather packs
    Then custom biomes render cleanly and custom weather definitions stay untouched
    When I save and reload
    Then no errors were logged

  @requires:sjaandi.realtiltmod
  Scenario: Other temperature mod with Local Weather temperature disabled
    Given the release-matrix world and colony for compatibility
    When I disable Local Weather daily temperatures and verify the other temperature mod
    And I save and reload
    Then Local Weather daily temperatures stay disabled after reload
    And no errors were logged
