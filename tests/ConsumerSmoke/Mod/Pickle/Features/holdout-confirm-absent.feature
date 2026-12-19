Feature: Task 11h held-out confirmation absent control

  @holdout-confirm-absent
  Scenario: Capture absent control baselines on locked confirmation fixtures
    Given the main menu is open
    And the 11h absent confirmation control world is prepared
    When I save and reload
    Then I measure the 11h absent confirmation baselines
    And no errors were logged
