Feature: Scheduled weather feasibility

  Scenario: A short stage interrupts ordinary weather and yields at expiry
    Given a single Balanced monsoon colony
    Then a test stage interrupts ordinary weather at its scheduled tick
    And no errors were logged

  @requires:Mlie.PredictableWeather
  Scenario: Predictable Weather retains its original queue across an interruption
    Given a single Balanced monsoon colony
    When a test stage interrupts Predictable Weather
    And I save and reload
    Then Predictable Weather resumes its original forecast
    And no errors were logged
