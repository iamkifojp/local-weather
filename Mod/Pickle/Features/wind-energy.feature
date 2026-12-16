Feature: Regional wind energy measurements

  Scenario: Matched Clear and changing weather years at both trial strengths
    Given the main menu is open
    Then I measure the 10d regional wind energy comparisons
    And no errors were logged
