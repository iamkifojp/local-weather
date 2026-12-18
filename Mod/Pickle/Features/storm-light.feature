Feature: Task 11e lighting and overlay measurements

  @storm-light
  Scenario: Compare storm nights, overlay cost, solar charging and lightning
    Given the ordinary storm family maps are ready
    Then I measure storm nights, overlay frame cost and solar battery charging
    And no errors were logged
