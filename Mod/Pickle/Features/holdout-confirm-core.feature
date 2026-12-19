Feature: Task 11h held-out confirmation Core parity and storms

  @holdout-confirm
  Scenario: Verify Core parity, baselines, temperatures, 15-year paired storms and unfiltered year
    Given the main menu is open
    And the locked 11h confirmation colonies are prepared on Core
    When I save and reload
    Then I record Core 11h baselines, temperatures, calendars and paired storms
    And I record the 11h unfiltered continuous year
    And I verify a visited NPC settlement for 11h
    And no errors were logged
