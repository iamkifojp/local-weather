Feature: Task 11g-3 combined hazards matrix

  @combined-hazards @storm-schedule
  Scenario: Temperature stacking, untouched sources, and cold survival on the development world
    Given the combined hazards world is ready
    When I measure temperature stacking and untouched sources
    Then I record the prepared versus unprepared cold survival case
    And no errors were logged

  @combined-hazards @storm-schedule
  Scenario: Rain vetoes, forced weather, and sky-only conditions combine cleanly with storms
    Given the combined hazards world is ready
    When I verify rain vetoes and forced weather handovers
    Then I measure sky-only conditions overlapping peak storm skies
    And no errors were logged

  @combined-hazards @storm-schedule
  Scenario: Temperature incidents during storms, power losses, and extra thunder fire losses
    Given the combined hazards world is ready
    When I measure storms with heat waves, cold snaps, and cooling power
    Then I measure fire losses from extra rainy-season thunder
    And no errors were logged
