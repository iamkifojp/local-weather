Feature: Dated typhoon outlook without saved storm state
  @typhoon-outlook
  Scenario: The same ocean storm can be queried before and after a reload
    Given the typhoon outlook is recorded on the development coast
    When I save and reload
    Then the typhoon warnings and tracks reconstruct
    And no errors were logged
