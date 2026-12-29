Feature: Sky HUD 5A-3 verification
  Scenario: Verify night, snow, forced weather, climate adjuster, tornado, locked access, size persistence, UI scale, and Weather tab comparison
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    Then the 5A-3 checks pass on the sky panel
    And no errors were logged
