@wind-10e-controls
Feature: Regional wind 10e absent and present controls

  @wind-10e-absent
  Scenario: Measure 10e wind controls with Local Weather absent
    Given the main menu is open
    Then I measure 10e wind controls with Local Weather absent
    And no errors were logged

  @wind-10e-present-controls
  Scenario: Measure 10e wind controls with Local Weather present across all presets
    Given the main menu is open
    Then I measure 10e wind controls with Local Weather present
    And no errors were logged
