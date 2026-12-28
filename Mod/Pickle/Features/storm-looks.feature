Feature: The 1.1 storm looks in the new weather
  Scenario: Each storm look appears in its own weather
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    And a colony is founded on the stormy coast
    And colonies are founded for dust, monsoon, snow and thunder
    Then each storm look appears in its own weather
    And no errors were logged
