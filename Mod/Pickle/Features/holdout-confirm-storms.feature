Feature: Task 11h held-out confirmation storms and unfiltered play (all DLCs)

  @holdout-confirm
  Scenario: Compare 15-year controlled storms and record one unfiltered continuous year
    Given the main menu is open
    And the locked 11h confirmation colonies are loaded
    When I save and reload
    Then I record the 11h paired 15-year storm comparison
    And I record the 11h unfiltered continuous year
    And no errors were logged
