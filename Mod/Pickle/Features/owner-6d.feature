Feature: Predictable Weather owns the forecast
  Scenario: Check the notice and an incoming typhoon before and after loading
    Given the initial menu has loaded with startup dialogs intact
    Then the incompatibility notice matches the loaded mods
    And Predictable Weather keeps control through a reload
    And no errors were logged
