Feature: Local Weather settlement parity

  Scenario: Capture deterministic settlement parity snapshots across three fixed seeds
    Given the main menu is open
    Then settlement parity snapshots match across repeated generations of three fixed seeds
    And no errors were logged
