Feature: The cost of the new weather
  Scenario: Game ticks with and without the new weather, over the same hours
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    Then a second colony on a stormy coast has its own hours
    When both colonies are saved shortly before New Year
    Then the weather's own code adds little to each tick
    And New Year from the same save is no slower than without it
    And no errors were logged
    And every number is within its limit
