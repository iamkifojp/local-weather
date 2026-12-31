Feature: What a player sees on Real Earth
  Scenario: Pictures of the Real Earth landing screen
    Given the Real Earth planet is open on the landing screen with 1.2 enabled
    Then pictures of the Real Earth landing screen are saved
    And no errors were logged
