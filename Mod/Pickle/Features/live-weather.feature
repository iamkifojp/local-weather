Feature: Weather during caravan arrival and colony play

  Scenario: Caravan maps start on the generation thread and resume local weather
    Given a single Balanced monsoon colony
    Then settling and camping use normal opening weather and resume local effects
    And no errors were logged

  Scenario: A live colony sees early expiry and thunderstorm strikes
    Given a single Balanced monsoon colony
    Then temperature expires incompatible weather early and a live storm brings lightning
    And no errors were logged
