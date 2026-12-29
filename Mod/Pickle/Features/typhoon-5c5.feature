Feature: 5C-5 live typhoons, wind damage, river floods and tornadoes
  Scenario: Combined windowed verification of 5C-2a, 5C-2b, 5C-3 and 5C-4
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    And a 5C-5 river-plains colony is prepared for controlled storm triggers
    Then a direct typhoon passage resolves both eyewalls, calm eye, wind reversal and Sky HUD
    And directional wind damage verifies pattern stability, breaches, shelter, roofs and modes
    And sustained typhoon rain triggers one Odyssey river flood without duplication
    And live typhoon spin-ups and 1.2 squall supercells respect switches, caps, steering and fade
    And 5C-5 settings round-trip and tick costs are recorded
    And no errors were logged
