Feature: Remove Local Weather after a seasonal notice
  Scenario: Continue the two-colony save after a wet season notice
    Given mod "iamkifojp.planetsmithlocalweather" is not loaded
    And the save file "season-change" is loaded
    When I wait 3000 ticks
    Then the save round trips
    And no errors were logged
    And no errors were logged while the game started
