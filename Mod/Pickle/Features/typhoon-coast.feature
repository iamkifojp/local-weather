Feature: Site 7 forecast and typhoon effects
  @typhoon-coast @storm-schedule
  Scenario: Natural typhoon stripes and a controlled core at the river colony
    Given the development river coast is open with normal storm settings
    Then the site seven forecast and resumed rain agree with the river colony
    And no errors were logged
