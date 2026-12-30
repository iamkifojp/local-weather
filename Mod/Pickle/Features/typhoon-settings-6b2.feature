Feature: 6B-2 typhoon settings
  Scenario: New games choose their typhoons and a save changes only what comes next
    Given the ship looks down on a planet with the new weather
    Then the typhoon settings reach the ship, the colony, the next hours and the save
    And no errors were logged
