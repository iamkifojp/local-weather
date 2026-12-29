Feature: Coastal generation
  Scenario: Stock turbine and solar output for one year
    Given a flat grassland coast for power measurements
    Then record sixty days of stock generation
    And no errors were logged
