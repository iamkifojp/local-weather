Feature: Live clouds
  Scenario: Clouds, shadows and a storm's edge follow the new weather
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    Then live clouds follow the weather over a flat tropical colony
    And clearing the new weather box removes the cloud shadows
    And no errors were logged
