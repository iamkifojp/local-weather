Feature: Task 11a-3 storm development fixtures absent control

  @storm-fixtures-absent
  Scenario: Capture absent control baselines on nine development fixtures
    Given the main menu is open
    And the 11a-3 absent control world is prepared and measured
    Then no errors were logged
