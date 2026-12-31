Feature: Real Earth (Worldbuilder) with Planetsmith and Local Weather
  Scenario: A colony near Numazu runs 1.2 weather on Real Earth
    Given a colony near Numazu on the Real Earth planet
    Then outdoor temperature with 1.2 off is unchanged
    And the Real Earth climate matches real.bin and reports the seven cities
    And switching on 1.2 weather starts cleanly and controls the colony
    And two days of 1.2 weather on Real Earth run cleanly
    And no errors were logged
