Feature: Storyteller authority, protections and smooth transitions
  Scenario: Live weather shares control with RimWorld across two colonies
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    And a colony is founded on the stormy coast
    Then forced weather and Anomaly brightness yield only the affected colony
    And large fire protection yields only dry hours and honours its setting
    And rain bans, drought and condition vetoes hold rain while keeping the sky
    And temperature incidents switch live rain and snow at freezing
    And an external weather mod takes control until removed
    And wet-to-dry transitions never jump and finish in half the time across reload
    And the authority hooks stay within the tick budget and clearing restores 1.1
    And no errors were logged
