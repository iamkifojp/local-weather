Feature: Local forecasts in the Weather tab
  @weather-outlook @storm-schedule
  Scenario: Compare a river colony and a frozen site while the forecast changes
    Given the development river coast is open with normal storm settings
    Then the Weather tab follows the local clock, interruptions and pinned temperature units
    And no errors were logged
