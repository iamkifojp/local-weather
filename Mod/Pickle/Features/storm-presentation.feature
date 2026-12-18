Feature: Task 11e storm wind lulls, gales, sky colours and optional dimming

  @storm-presentation
  Scenario: Measure storm wind, verify sky parity and capture blind-test stills
    Given the ordinary storm family maps are ready
    Then I measure 11e wind lulls, gales and battery impact across the development sites
    And I verify 11e sky colour parity, optional dimming, edge cases and capture blind-test stills
    And no errors were logged
