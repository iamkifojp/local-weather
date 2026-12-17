Feature: Warmed colony tick cost with and without regional wind

  @wind-warmed-absent
  Scenario: Warm the process with Local Weather absent
    Given the save file "perf-1map" is loaded
    Then I time wind block 0 with map count 1 and Local Weather "absent"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 0 with map count 1 and Local Weather "absent"
    And no errors were logged

  @wind-warmed-absent
  @wind-ticks-absent
  Scenario: 1 map timing with Local Weather absent
    Given the save file "perf-1map" is loaded
    Then I time wind block 1 with map count 1 and Local Weather "absent"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 2 with map count 1 and Local Weather "absent"
    And no errors were logged

  @wind-ticks-absent
  Scenario: 3 map timing with Local Weather absent
    Given the save file "perf-3map" is loaded
    Then I time wind block 1 with map count 3 and Local Weather "absent"
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I time wind block 2 with map count 3 and Local Weather "absent"
    And no errors were logged

  @wind-warmed-present
  Scenario: Warm the process with Local Weather present
    Given the save file "perf-1map" is loaded
    Then I time wind block 0 with map count 1 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 0 with map count 1 and Local Weather "present"
    And no errors were logged

  @wind-warmed-present
  @wind-ticks-present
  Scenario: 1 map timing with Local Weather present
    Given the save file "perf-1map" is loaded
    Then I time wind block 1 with map count 1 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 2 with map count 1 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 3 with map count 1 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 4 with map count 1 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 5 with map count 1 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 6 with map count 1 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 7 with map count 1 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-1map" is loaded
    Then I time wind block 8 with map count 1 and Local Weather "present"
    And no errors were logged

  @wind-ticks-present
  Scenario: 3 map timing with Local Weather present
    Given the save file "perf-3map" is loaded
    Then I time wind block 1 with map count 3 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I time wind block 2 with map count 3 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I time wind block 3 with map count 3 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I time wind block 4 with map count 3 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I time wind block 5 with map count 3 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I time wind block 6 with map count 3 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I time wind block 7 with map count 3 and Local Weather "present"
    And no errors were logged
    Given the save file "perf-3map" is loaded
    Then I time wind block 8 with map count 3 and Local Weather "present"
    And no errors were logged
