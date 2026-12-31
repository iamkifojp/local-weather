Feature: Wind turbine modes, settings persistence, placement banner, and Weather tab preview
  Scenario: Turbine settings start on Balanced and keep what a player chose
    Given the main menu is open
    Then turbine settings round-trip and migrate legacy turbinePower XML
    And no errors were logged

  Scenario: Live 1.2 turbines, placement banner, and Wind card work in RimWorld
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    Then live turbines follow speed and direction settings on both cardinal axes
    And the turbine placement banner renders below the colonist bar
    And the Weather tab displays the 1.2 Wind card and estimate
    And turbine test settings are restored cleanly
    And no errors were logged
