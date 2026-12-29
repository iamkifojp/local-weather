Feature: Sky HUD 5A-3 verification
  Scenario: Verify night, snow, forced weather, climate adjuster, tornado, typhoon, locked access, size persistence, UI scale, and Weather tab comparison
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    And a second colony on a stormy coast has its own hours
    Then the 5A-3 checks pass on the sky panel
    When the coast reaches its peak typhoon hour
    Then the sky panel shows the coast typhoon warning
    And no errors were logged
