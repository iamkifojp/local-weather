Feature: Paired real-time survival across four climate sites

  @requires:aspctt.planetsmith
  Scenario: Measure paired real-time colony survival across four climate sites
    # Pair the three isolated profiles with tests/ReleaseChecks/compare_survival.py.
    Given the main menu is open
    Then I measure paired real-time survival across four climate sites and write the survival report
    And no errors were logged
