Feature: Paired measurements on identical 5E saves
  Scenario: Measure both weather models and the open world
    Given the main menu is open
    Then I measure paired weather loads and ticks
    And no errors were logged
