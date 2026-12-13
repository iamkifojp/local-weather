Feature: Paired real-time survival across four climate sites

  @requires:aspctt.planetsmith
  @survival-fixtures
  Scenario: Audit climate before running the paired survival profiles
    Given I audit the fixed survival tiles using the original climate rankings
    Then no errors were logged

  @requires:aspctt.planetsmith
  @survival-profile
  Scenario: Measure paired real-time colony survival across four climate sites
    # Pair the three isolated profiles with tests/ReleaseChecks/compare_survival.py.
    Given the main menu is open
    Then I measure paired real-time survival across four climate sites and write the survival report
    And no errors were logged
