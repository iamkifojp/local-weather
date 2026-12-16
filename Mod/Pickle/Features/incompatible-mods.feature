Feature: Incompatible mod notice

  Scenario: Atmosphere Overhaul is announced at launch
    Given the initial menu has loaded with startup dialogs intact
    Then the incompatibility notice matches the loaded mods
    And no errors were logged
