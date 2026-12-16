Feature: Incompatible mod notice

  Scenario: Atmosphere Overhaul is announced at launch
    Given the main menu is open
    Then the incompatibility notice matches the loaded mods
    And no errors were logged
