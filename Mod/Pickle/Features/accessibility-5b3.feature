Feature: Sky HUD and cloud shadows 5B-3
  Scenario: Larger interface, triple speed, dusk, night, rain, a typhoon and snowy ground
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    And a second colony on a stormy coast has its own hours
    Then the sky panel keeps its size when the interface is enlarged
    And shadows keep moving at triple speed and stop when paused
    And shadows fade at dusk and are gone at night
    And puffy clouds and a typhoon show their rain
    And shadows show on snowy ground beside colonists
    And every 5B-3 view is as planned
    And no errors were logged
