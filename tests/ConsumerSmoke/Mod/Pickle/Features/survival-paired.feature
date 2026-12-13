Feature: Paired real-time survival across four climate sites

  @requires:aspctt.planetsmith
  Scenario: Measure paired real-time colony survival across four climate sites
    Given the main menu is open
    Then I measure paired real-time survival across four climate sites and write the survival report
    And no errors were logged
