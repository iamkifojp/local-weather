Feature: Cloud shadows on open ground
  Scenario: Four clouds over a flat temperate forest and a flat desert
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    Then four clouds are captured on a flat forest and a flat desert
    And no errors were logged
