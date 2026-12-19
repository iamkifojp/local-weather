Feature: Remove Local Weather in the middle of a storm

  # Copy local-weather-storm-removal.rws from storm-integration.feature's profile to this one's Saves folder.
  @timeout:170
  Scenario: Continue a stormy colony without Local Weather
    Given mod "iamkifojp.planetsmithlocalweather" is not loaded
    And the save file "local-weather-storm-removal" is loaded
    When I wait 12000 ticks
    Then the save round trips
    And no errors were logged
    And no errors were logged while the game started
