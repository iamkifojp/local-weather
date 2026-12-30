Feature: Clouds and the zoom of the world map
  Scenario: The ship looks closer
    Given the ship looks down on a planet with the new weather
    Then the clouds thin out as the camera comes closer
    And no errors were logged
