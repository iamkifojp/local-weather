Feature: Elapsed weather matrix with Local Weather absent

  @requires:aspctt.planetsmith @weather-matrix-absent
  Scenario: Measure the six release-matrix sites with Local Weather absent
    Given the main menu is open
    Then I run the paired elapsed weather matrix with Local Weather absent
    And no errors were logged

  @requires:aspctt.planetsmith @quadrums-absent
  Scenario: Collect local quadrum totals without Local Weather
    Given the main menu is open
    Then I run the quadrum matrix with Local Weather absent
    And no errors were logged
