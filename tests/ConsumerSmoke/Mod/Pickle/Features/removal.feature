Feature: Remove Local Weather from a colony in progress

  # Two launches. Copy local-weather-removal.rws from the first profile's Saves folder to the second's.
  @timeout:170 @requires:iamkifojp.planetsmithlocalweather
  Scenario: Save a colony with Local Weather active
    Given a colony on a northern monsoon tile with maps on a southern monsoon tile and a foggy coast
    When I wait 3000 ticks
    And I save and reload as "local-weather-removal"
    Then no errors were logged

  @timeout:170
  Scenario: Continue that colony without Local Weather
    Given mod "iamkifojp.planetsmithlocalweather" is not loaded
    And the save file "local-weather-removal" is loaded
    When I wait 3000 ticks
    Then the save round trips
    And no errors were logged
    And no errors were logged while the game started
