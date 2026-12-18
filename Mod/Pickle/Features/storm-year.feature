Feature: Ordinary storms in continuous play

  @storm-schedule
  Scenario: Development colonies through sixty days of play
    Given a fresh year of ordinary storms begins
    Then I record a full year including the opening and interruptions
    And no errors were logged
