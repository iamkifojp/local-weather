Feature: Light, normal and heavy rain in the new weather
  Scenario: Rain shows how hard it falls
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    And a colony is founded on the stormy coast
    And a colony is founded where it rains hard
    Then light, normal and heavy rain are seen to fall
    And no errors were logged
