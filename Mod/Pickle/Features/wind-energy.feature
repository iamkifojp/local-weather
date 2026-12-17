Feature: Regional wind energy measurements

  Scenario: Matched Clear and changing weather years at both trial strengths
    Given the main menu is open
    Then I measure the 10d regional wind energy comparisons
    And no errors were logged

  @wind-monsoon
  Scenario: Revised Monsoon weight on frozen tuning and confirmation sites
    Given the main menu is open
    Then I freeze the 10d Monsoon sites and measure the revised weight
    And no errors were logged
