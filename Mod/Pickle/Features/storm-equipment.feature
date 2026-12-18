Feature: Task 11e live storm wind consumers

  @storm-equipment
  Scenario: Live DBH pump and VFE Power turbine under storm wind
    Given the main menu is open
    Then I verify live storm lulls and gusts on DBH and VFE Power
    And no errors were logged
