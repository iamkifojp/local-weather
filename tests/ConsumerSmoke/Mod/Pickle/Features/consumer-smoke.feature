Feature: An independent mod uses Local Weather as an optional dependency

  @requires:iamkifojp.planetsmithlocalweather
  Scenario: Bind the v1 API and read a tile without a map
    Given the main menu is open
    Then the independent Local Weather binding reads a generated tile
    And no errors were logged

  Scenario: A missing Local Weather mod leaves the consumer usable
    Given the main menu is open
    And mod "iamkifojp.planetsmithlocalweather" is not loaded
    Then the independent Local Weather binding returns unavailable
    And no errors were logged
