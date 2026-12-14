Feature: Local Weather release matrix checks

  @real-pointer
  Scenario: Verify real-pointer live HUD tooltip and dual-row Terrain tab
    Given a world and colony with a dual-row terrain tile
    When I inspect the dual-row tile on the world map
    Then the weather line and Day-night difference row are available on the Terrain tab
    And I take a screenshot "task09-terrain-both-rows"
    When I return to the dual-row colony in summer
    And I move the real OS pointer over the live HUD weather label
    Then the live weather tooltip appears with the Local Weather tip signal
    And I take a screenshot "task09-live-hud-tooltip"
    When I enable developer diagnostics and refresh the real-pointer HUD tooltip
    And I take a screenshot "task09-live-hud-tooltip-dev"
    And I restore the real OS pointer
    And I save and reload
    And I inspect the dual-row tile on the world map
    Then the weather line and Day-night difference row are available on the Terrain tab
    And no errors were logged

  @weather-fixtures
  Scenario: Audit climate before running the weather matrix
    Given I audit the fixed weather matrix tiles against their original climate criteria
    Then no errors were logged

  @weather-matrix
  Scenario: Elapsed weather matrix across six climate archetypes
    # The paired gate also requires weather-matrix-absent.feature and compare_weather_matrix.py.
    Given the main menu is open
    Then I run the paired elapsed weather matrix with all four release setups
    And no errors were logged

  @wider-presets
  Scenario: Evaluate wider presets hourly farming and cold exposure
    Given the main menu is open
    Then I evaluate all wider presets using the game's hourly outdoor temperature
    And no errors were logged

  @requires:Odyssey
  Scenario: Odyssey orbital map and real pocket map save lifecycle
    Given the release-matrix world and colony for Odyssey lifecycle
    When I open an Odyssey orbital map and real pocket map
    Then the Odyssey orbital map and real pocket map stay neutral
    And Odyssey storm odds stay at the game values
    When I save and reload as "local-weather-odyssey-lifecycle"
    Then the Odyssey orbital map and real pocket map stay neutral
    And Odyssey storm odds stay at the game values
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
    Then Dubs Bad Hygiene runs with rain irrigation off and on without interference
    And no errors were logged

  @requires:sarg.alphabiomes
  Scenario: Custom biomes and custom weather packs
    Given the release-matrix world with custom biomes and weather packs
    Then custom biomes render cleanly and custom weather definitions stay untouched
    When I save and reload
    Then custom biomes render cleanly and custom weather definitions stay untouched
    And no errors were logged

  @requires:sjaandi.realtiltmod
  @tilt-paired
  Scenario: Other temperature mod with Local Weather temperature disabled
    Given the save file "perf-1map" is loaded
    When I disable Local Weather daily temperatures and verify the other temperature mod
    And I save and reload
    Then Local Weather daily temperatures stay disabled after reload
    And no errors were logged

  @quadrums
  Scenario: Collect typical precipitation and game totals for every preset
    Given the main menu is open
    Then I compare cached estimates with the quadrum matrix
    And no errors were logged
