Feature: Full planet site search
  Scenario: Compare both adapters to the live orbital scan
    Given the ship looks down on a planet with the new weather
    Then both site filters find the live weather choices
    And no errors were logged
