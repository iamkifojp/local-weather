Feature: 5D-5 forecasts, warnings and the planet view
  Scenario: One typhoon from the ship to the colony, then 1.1 with the box off
    Given the ship looks down on a planet with the new weather
    Then the landing screen describes a coast with a typhoon on the way
    And the colony there meets the same typhoon from first signs to passing
    And a season letter follows the site's own wetter half
    And the old weather returns with the box off and the same typhoon with it on
    And no errors were logged
