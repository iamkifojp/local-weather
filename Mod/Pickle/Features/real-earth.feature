Feature: Real Earth (Worldbuilder) with Planetsmith and Local Weather
  Scenario: A colony near Numazu runs 1.2 weather on Real Earth with the measured sea
    Given a colony near Numazu on the Real Earth planet
    Then outdoor temperature with 1.2 off is unchanged
    And the Real Earth climate matches real.bin on land and uses the measured sea on ocean
    And switching on 1.2 weather starts cleanly and matches the offline typhoon count
    And two days of 1.2 weather on Real Earth run cleanly
    And no errors were logged
