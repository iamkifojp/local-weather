Feature: The Terrain tab weather line

  Scenario: Show one weather line above the biome description at each supported scale
    Given the main menu is open
    And the starting-site page is open on the terrain weather fixtures
    Then the Terrain weather line fits at every UI scale before landing
    When I land at the terrain weather fixture colony
    Then the Terrain weather line fits at every UI scale during play
    And no warning matching "Terrain weather line could not move" was logged
    And no warning matching "Terrain weather readout failed" was logged
    And no errors were logged
