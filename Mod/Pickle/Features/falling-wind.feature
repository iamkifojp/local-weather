Feature: Rain and snow in the wind
  Scenario: Rain and snow lean with the wind at the colony
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    And a colony is founded on the stormy coast
    Then rain and snow lean with the local wind
    And no errors were logged
