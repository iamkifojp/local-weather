Feature: One colony living through Phase 2 weather
  Scenario: The Beijing twin replays the exported weather and lets go of it
    Given a new summer colony at the Beijing twin
    Then the trial is off, with none of its hooks, until a developer starts it
    When the trial reaches its next "clear" hour
    And I take a screenshot "t2-clear"
    When the trial reaches its next "rain" hour
    And I take a screenshot "t2-rain"
    Then a ban on rain holds the shower back and says so
    When I save and reload
    Then the loaded colony starts with the trial off and can start it again
    When the trial reaches its next "dusk" hour
    And I take a screenshot "t2-dusk"
    When the trial reaches its next "night" hour
    And I take a screenshot "t2-night"
    When the trial reaches its next "veil" hour
    And I take a screenshot "t2-veil"
    When the trial reaches its next "dark_bank" hour
    And I take a screenshot "t2-dark-bank"
    When the trial reaches its next "snow" hour
    And I take a screenshot "t2-snow"
    Then switching the trial off gives the game its weather back
    And no errors were logged
