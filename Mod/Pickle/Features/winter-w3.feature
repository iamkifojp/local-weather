Feature: W3 winter storms in the game
  Scenario: One winter storm from the ship to the colony, with a reload
    Given the ship looks down on a planet with the new weather
    Then the landing screen describes a cold coast with a winter storm on the way
    And the colony there meets the same winter storm from first signs to clearing
    And the winter storm survives a reload, damages what gales reach, and clears
    And no errors were logged
