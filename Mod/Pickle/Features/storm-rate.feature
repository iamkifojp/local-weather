Feature: Test-only thunderstorm intensity
  @storm-schedule
  Scenario: A higher rate during scheduled thunder leaves ordinary rain alone
    Given the storm schedule colonies are ready
    When a regional thunderstorm starts over neighbouring colonies
    Then I compare heavier scheduled rain with the normal rain rate
    And no errors were logged
