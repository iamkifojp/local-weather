Feature: Task 11a-3 storm development fixtures and present baselines

  @storm-fixtures
  Scenario: Validate nine development fixtures, reload parity, and present baselines
    Given the main menu is open
    And the 11a-3 storm fixture world is prepared
    When I save and reload if 11a-3 is locked
    And I verify 11a-3 reload parity and capture present baselines
    Then no errors were logged
