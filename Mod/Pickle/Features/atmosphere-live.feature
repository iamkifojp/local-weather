Feature: Colonies living in the new weather
  Scenario: Two colonies get their own live weather while the box is ticked
    Given a new summer colony at the Beijing twin
    Then the colony has 1.1 weather while the box is clear
    And I take a screenshot "live-before"
    When the new weather box is ticked
    And I take a screenshot "live-after"
    Then the Beijing twin has the hours the console worked out
    And a second colony on a stormy coast has its own hours
    When the twin reaches its next wet afternoon
    And I take a screenshot "live-rain"
    Then a ban on rain holds the live rain back
    When the coast reaches its typhoon
    And I take a screenshot "live-typhoon"
    Then the next year is ready before New Year and no tick is held up
    When I note the weather to come
    And I save and reload
    Then the loaded colonies have the same weather to come
    And clearing the box gives both colonies their 1.1 weather back
    And no errors were logged
    And every number is within its limit
