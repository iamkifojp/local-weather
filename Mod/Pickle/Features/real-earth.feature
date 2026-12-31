Feature: Real Earth (Worldbuilder) with Planetsmith and Local Weather
  Scenario: A colony on the Real Earth planet records which weather it gets
    Given a colony near Numazu on the Real Earth planet
    Then the Real Earth climate that Local Weather can read is recorded
    And switching on the 1.2 weather there is recorded
    And two days of weather on Real Earth are recorded
    And no errors were logged
