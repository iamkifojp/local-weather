Feature: 5D-4 clouds on the world map
  Scenario: The ship sees every cloud and a colony sees its own circle
    Given the ship looks down on a planet with the new weather
    Then the whole planet's clouds are photographed from the ship
    And a colony sees its own circle of cloud before a typhoon
    And the whole planet shows when sight is unlimited
    And no errors were logged
