Feature: Performance profiling across 1-map and 3-map colonies

  @requires:aspctt.planetsmith
  Scenario: Create 1-map and 3-map benchmark saves
    Given the main menu is open
    Then I create 1-map and 3-map benchmark saves on "local-weather-parity-beta"
    And no errors were logged

  @requires:aspctt.planetsmith
  @perf-measure
  Scenario: Measure worldgen timing
    Given the main menu is open
    Then I measure 30% worldgen timing across three parity seeds
    And no errors were logged

  @requires:aspctt.planetsmith
  @perf-measure
  Scenario: Measure warmed 1-map performance
    Given the save file "perf-1map" is loaded
    Then I measure warmed colony tick performance for 1 map
    And no errors were logged

  @requires:aspctt.planetsmith
  @perf-measure
  Scenario: Measure warmed 3-map performance and microbenchmarks
    Given the save file "perf-3map" is loaded
    Then I measure warmed colony tick performance for 3 maps and write the benchmark report
    And no errors were logged
