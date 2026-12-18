Feature: Regional storm schedule trial

  @storm-schedule
  Scenario: Every land tile keeps its storm climate and calendar after saving
    Given the storm schedule colonies are ready
    Then I record the storm calendar
    When I save and reload
    Then the storm calendar is unchanged after loading

  @storm-schedule
  Scenario: Neighbouring colonies follow one thunderstorm through a reload
    Given the storm schedule colonies are ready
    When a regional thunderstorm starts over neighbouring colonies
    And I save and reload
    Then the colonies finish the same thunderstorm on time
    And a settled spell holds at the sheltered site
    And no errors were logged

  @storm-schedule @requires:Anomaly
  Scenario: Gray Pall holds back one colony while the other keeps the schedule
    Given the storm schedule colonies are ready
    When Gray Pall covers one colony before a regional thunderstorm
    And I save and reload
    Then only the remaining thunderstorm returns when Gray Pall ends
    And no errors were logged

  @storm-schedule
  Scenario: Protections hold back a stage and release it once
    Given the storm schedule colonies are ready
    Then weather without odds waits and joins once
    And overlapping protections release a stage only when the last one ends
    And large fires accept rain once and hold back dry stages
    And settings, the tutorial and another weather mod keep control
    And a cold snap crossing freezing interrupts rain while the clock runs
    And no errors were logged

  @storm-schedule
  Scenario: The trial is dormant by default and cheap when running
    Given the storm schedule colonies are ready
    Then the dormant hook leaves every weather choice unchanged
    And the storm hook allocates nothing between stages
    And I measure years of weather through the real hook
    And no errors were logged

  @storm-schedule
  Scenario: Scheduled rain is compared with no storm during large fires
    Given the storm schedule colonies are ready
    Then I compare large fires with no storm, rain and thunder
    And no errors were logged

  @storm-schedule
  Scenario: Stages met by large fires return only if owed
    Given the storm schedule colonies are ready
    When large fires meet stages with different histories
    Then each stage returns only if it is still owed
    And no errors were logged

  @storm-schedule
  Scenario: Stages met by large fires return only if owed after a save
    Given the storm schedule colonies are ready
    When large fires meet stages with different histories
    And I save and reload
    Then each stage returns only if it is still owed
    And no errors were logged

  @storm-schedule
  Scenario: Neighbouring tiles with different climates are compared
    Given the storm schedule colonies are ready
    Then I measure storm agreement between real neighbouring tiles
