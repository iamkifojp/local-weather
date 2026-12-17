Feature: Regional wind hook

  @wind-hook
  Scenario: Dormant, bounded and repeatable regional wind
    Given a disposable colony for the wind hook
    Then the dormant wind hook leaves base wind exactly as the game makes it
    And regional wind follows the player's settings and the public wind sample
    And regional wind matches the 10a survey path at strength 0.10
    And regional wind matches the 10a survey path at strength 0.30
    And weather, minimums and wind equipment still follow the adjusted base wind
    When I save and reload
    Then regional wind repeats the recorded factors after reload
    And the settings from before the scenario are restored exactly
    And no errors were logged

  @wind-hook
  Scenario: Regional wind handles multiple maps, disabled wind and world switching
    Given a disposable colony for the wind hook
    Then regional wind distinguishes multiple surface maps and respects disabled wind
    And regional wind updates cleanly after switching worlds
    And the settings from before the scenario are restored exactly
    And no errors were logged
