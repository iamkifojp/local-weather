Feature: Real Earth (Worldbuilder) with Planetsmith and Local Weather
  Scenario: Real Earth supports 1.2 weather across landing, UI, clouds, storms, filters and reload
    Given the Real Earth planet is open on the landing screen with 1.2 enabled
    Then the landing screen shows planet clouds, storm icons, Weather tab, site filters and planet page
    When a colony settles near Numazu on Real Earth
    Then saving and reloading keeps the next 24 hours identical with nothing new in the save
    And no errors were logged
