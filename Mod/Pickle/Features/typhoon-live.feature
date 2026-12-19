Feature: Task 11g-2 typhoons on loaded maps

  @typhoon-live @storm-schedule @typhoon-passage
  Scenario: One typhoon crosses two river colonies through two saves, landings and departures
    Given two river colonies wait for the same typhoon
    When I save and reload
    And the typhoon is announced and its core arrives
    And I save and reload
    Then the rest of the typhoon passes once over both colonies
    And a ship can land in the storm, leave and return without a second flood
    And no errors were logged

  @typhoon-live @storm-schedule @typhoon-tornado
  Scenario: A trial tornado keeps off mountains, survives a save and ends with the core
    Given a flat colony and a mountain colony are ready for tornadoes
    When tornadoes cross the mountain map
    And I save and reload
    Then the saved tornado is still ours and ends with the core
    And I measure what tornadoes cost a small colony
    And no errors were logged

  @typhoon-live @storm-schedule @typhoon-map
  Scenario: The world map shows a growing typhoon, and its core soaks a temperate forest
    Given a typhoon will reach a temperate forest
    Then the world map shows only where it is and the next few hours
    And its core brings torrential rain to the forest
    And no errors were logged
