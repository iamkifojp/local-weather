Feature: Odyssey weather during gravship travel
  @requires:Odyssey
  Scenario: Crewed round trip
    Given the main menu is open
    Then the same pilot flies to orbit and back to local weather
    And no errors were logged
