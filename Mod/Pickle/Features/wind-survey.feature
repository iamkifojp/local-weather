Feature: Task 10a wind survey and paired energy trials

  Scenario: Save precision, out-of-order ticks, and live turbine check
    Given the main menu is open
    And the starting-site page is open on the terrain weather fixtures
    Then I record 10a wind scores before landing
    When I land at the terrain weather fixture colony
    Then 10a wind scores match after landing
    When I save and reload
    Then 10a wind scores match after reload and pass the live turbine check
    And no errors were logged

  Scenario: Four-world land tile wind survey
    Given the main menu is open
    Then I run the 10a four-world land tile wind survey
    And no errors were logged

  Scenario: Paired 250-tick full-year wind energy runs
    Given the main menu is open
    Then I run the 10a paired full-year wind energy trials
    And no errors were logged
