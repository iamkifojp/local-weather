Feature: The settings show what the weather read from the planet
  Scenario: The planet page in the menu, in a 1.1 save, in 1.2 and on two changed planets
    Given the main menu is open
    Then the planet page shows the menu, 1.1, this planet and two changed ones
    And no errors were logged
