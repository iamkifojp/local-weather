Feature: Diagnose three-map tick overhead on the R5 save

  @requires:aspctt.planetsmith
  @r5-count
  Scenario: R5 count
    Given the save file "perf-3map" is loaded
    Then I run R5 block 1 in "Count" mode
    And no errors were logged

  @requires:aspctt.planetsmith
  @r5-fresh
  Scenario: R5 fresh
    Given the save file "perf-3map" is loaded
    Then I run R5 block 1 in "Fresh" mode
    And no errors were logged

  @requires:aspctt.planetsmith
  @r5-switch-1
  Scenario: R5 switch-1
    Given the save file "perf-3map" is loaded
    Then I run R5 block 1 in "Removed" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 2 in "ApiOnly" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 3 in "Balanced" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 4 in "Removed" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 5 in "ApiOnly" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 6 in "Balanced" mode
    And no errors were logged

  @requires:aspctt.planetsmith
  @r5-switch-2
  Scenario: R5 switch-2
    Given the save file "perf-3map" is loaded
    Then I run R5 block 1 in "ApiOnly" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 2 in "Balanced" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 3 in "Removed" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 4 in "ApiOnly" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 5 in "Balanced" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 6 in "Removed" mode
    And no errors were logged

  @requires:aspctt.planetsmith
  @r5-switch-3
  Scenario: R5 switch-3
    Given the save file "perf-3map" is loaded
    Then I run R5 block 1 in "Balanced" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 2 in "Removed" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 3 in "ApiOnly" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 4 in "Balanced" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 5 in "Removed" mode
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I run R5 block 6 in "ApiOnly" mode
    And no errors were logged
