Feature: Incompatible mod notice

  Scenario: Declared incompatible mods are announced at launch
    Given the initial menu has loaded with startup dialogs intact
    Then the incompatibility notice matches the loaded mods
    And no errors were logged
