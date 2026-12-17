Feature: Storm feasibility with the Settlements Addon

  Scenario: Weather sources and safe handover
    Given test colonies with recorded initial weather calls
    Then the loaded weather choices and ocean inputs are recorded
    And the storm probe respects settings and a competing hook
    And no errors were logged

  @requires:Anomaly
  Scenario: A permanent Gray Pall suppresses only the affected map
    Given test colonies with recorded initial weather calls
    When Gray Pall precedes a regional stage
    And I save and reload
    Then only the remainder resumes after Gray Pall
    When Gray Pall interrupts the remaining stage
    And I save and reload
    Then an outlasted stage never replays
    And no errors were logged

  @requires:Odyssey
  Scenario: River incidents and torrential water have separate sources
    Given a single Balanced monsoon colony
    Then the selected world tile changes the river incident season
    And torrential water spreads from river and lake but skips sea
    And no errors were logged
