Feature: Gate A temperature extremes

  @storm-fixtures
  Scenario: Compare reference pawn limits and hourly climate on nine locked, six intermediate and three volatile development tiles
    Given the main menu is open
    And the 11a-3 storm fixture world is prepared
    When I save and reload if 11a-3 is locked
    Then I sample ordinary temperatures and incident eligibility for the development tiles
    And no errors were logged
