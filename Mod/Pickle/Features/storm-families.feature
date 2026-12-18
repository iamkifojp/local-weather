Feature: Ordinary regional storm families on the development world

  @storm-schedule
  Scenario: Regional calendars survive reload and the game decides local eligibility
    Given the ordinary storm family maps are ready
    When I save and reload
    Then the ordinary storm calendars and queries agree
    And I compare ordinary storm families against weather without episodes
    And I compare annual rain ranges across regional climates
    And I measure storm agreement between real neighbouring tiles
    And no errors were logged
