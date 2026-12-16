Feature: Prevailing wind from the Terrain tab

  Scenario: Storm track persists through landing and reload
    Given the main menu is open
    And the starting-site page is open on the terrain weather fixtures
    Then I record Terrain winds with a curved track
    When I land at the terrain weather fixture colony
    Then Terrain winds match the landing preview
    When I save and reload
    Then Terrain winds match the saved track
    When I save and reload
    Then Terrain winds match the first reload
    And no errors were logged

  Scenario: Older climate data without a storm track
    Given the main menu is open
    And the starting-site page is open on the terrain weather fixtures
    Then I record Terrain winds with a straight track
    When I land at the terrain weather fixture colony
    Then Terrain winds match the landing preview
    When I prepare a copy without storm track fields
    Given the save file "lw-wind-legacy" is loaded
    Then Terrain winds match the saved track
    And no errors were logged

  Scenario: Southern boundaries and exposure evidence
    Given the main menu is open
    And the starting-site page is open on the wind globe
    Then I record Terrain winds with a global track
    When I land at the terrain weather fixture colony
    Then Terrain winds match the landing preview
    When I save and reload
    Then Terrain winds match the saved track
    When I save and reload
    Then Terrain winds match the first reload
    And no errors were logged
