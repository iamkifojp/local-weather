Feature: Wet-world monsoon strength

  Scenario: Strong monsoon keeps seasonal rain on a VeryHigh rainfall world
    Given a colony on a VeryHigh rainfall world tile with raw monsoon strength above one
    Then that tile exposes its monsoon through the API, Terrain preview and live odds
    And no errors were logged
