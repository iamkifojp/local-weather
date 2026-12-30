Feature: The settings show what each version of the weather offers
  Scenario: A 1.1 colony is told once, looks at 1.2, switches and thins the clouds
    Given the main menu is open
    Then the settings are photographed for both versions and the clouds follow their slider
    And no errors were logged
