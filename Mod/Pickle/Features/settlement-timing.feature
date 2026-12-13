Feature: Local Weather settlement timing probe

  Scenario: Verify cache availability at first NPC placement without consuming RNG
    Given the main menu is open
    Then the dev settlement probe observes climate availability at first NPC placement without consuming RNG
    And no errors were logged
