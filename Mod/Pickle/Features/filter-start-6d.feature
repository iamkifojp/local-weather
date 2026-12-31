Feature: Site filters before the planet is ready
  Scenario: Start over, skip 1.1 choices and time the scan
    Given the ship looks down on a planet with the new weather
    Then site searches begun too early start over and old choices are skipped
    And no errors were logged
