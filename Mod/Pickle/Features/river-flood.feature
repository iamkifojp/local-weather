Feature: Task 11f floodwater and river floods

  @river-flood @storm-schedule @river-flood-trigger
  Scenario: Storms flood rivers once, in season, and floods survive a reload
    Given the river flood colonies are ready
    Then scheduled storms start one river flood and respect every protection
    And random river floods follow the season of the map they would hit
    When floodwater is rising at both river colonies
    And I save and reload
    Then both floods carry on without starting again
    And no errors were logged

  @river-flood @storm-schedule
  Scenario: Floodwater from rain, torrential rain and river floods
    Given the river flood colonies are ready
    Then I measure ordinary rain, torrential rain and river floods
    And no errors were logged
