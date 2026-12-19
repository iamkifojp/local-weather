Feature: Typhoon alerts at home
  @typhoon-alerts
  Scenario: Quiet signs give way to a critical warning until arrival
    Given a coastal colony faces an isolated typhoon
    Then local signs and the typhoon countdown follow the passage
    And no errors were logged
