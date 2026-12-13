Feature: Wet-world monsoon strength

  Scenario: Strong monsoon keeps seasonal rain on a VeryHigh rainfall world
    Given a colony on a VeryHigh rainfall world tile with raw monsoon strength above one
    Then that tile exposes its monsoon through the API, Terrain preview and live odds
    When I open the wet-world tile Terrain tab
    And I take a screenshot "wet-world-monsoon-terrain"
    Then no errors were logged
