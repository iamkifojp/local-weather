Feature: Task 11h held-out confirmation discovery and baselines (all DLCs)

  @holdout-confirm
  Scenario: Discover nine confirmation roles, verify reload parity, capture baselines and world census
    Given the main menu is open
    And the 11h confirmation world is generated and discovered
    When I save and reload the 11h confirmation world
    Then I record 11h confirmation baselines, temperatures, typhoons, tornadoes and world census
    And no errors were logged
