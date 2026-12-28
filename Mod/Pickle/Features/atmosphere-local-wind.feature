Feature: Local wind around a colony
  Scenario: Hills and coasts shape the wind of live colonies
    Given a new summer colony at the Beijing twin
    And I note the 1.1 wind at the twin
    When the new weather box is ticked
    And a colony is founded on the stormy coast
    Then the weather's own code adds little to each tick
    When a colony is founded at the foot of the nearest mountains
    Then each colony's wind is shaped by its own surroundings
    And the map wind follows the wind on the ground
    And clearing the box for a moment gives the twin its 1.1 wind back
    When I note the wind to come
    And I save and reload
    Then the loaded colonies have the same wind to come
    And clearing the box gives both colonies their 1.1 weather back
    And no errors were logged
    And every number is within its limit
