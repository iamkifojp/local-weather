Feature: Starting-site rain with every expansion

  @anomaly-setup @requires:Royalty @requires:Ideology @requires:Biotech @requires:Anomaly @requires:Odyssey
  Scenario: Gray Pall eligibility changes without losing the rain table
    Given the main menu is open
    And I choose Ambient Horror before opening the starting-site page
    Then the starting site respects the chosen Anomaly mode and monolith level
    And no errors were logged

  @requires:Odyssey @rain-coverage
  Scenario: Survey the reliability of every land tile before landing
    Given the main menu is open
    And the starting-site page is open on the terrain weather fixtures
    Then I check every land tile for missing rain estimates
    And no errors were logged
