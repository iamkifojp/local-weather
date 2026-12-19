Feature: Temperature safety for random wildlife

  Scenario: Ordinary wildlife respects outdoor safety while explicit kinds bypass the filter
    Given the main menu is open
    Then I check wildlife selection in safe and dangerous temperatures
    And no errors were logged
