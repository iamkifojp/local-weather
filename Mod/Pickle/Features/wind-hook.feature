Feature: Regional wind hook

  Scenario: Dormant, bounded and repeatable regional wind
    Given a disposable colony for the wind hook
    Then the dormant wind hook leaves base wind exactly as the game makes it
    And regional wind matches the 10a survey path at strength 0.10
    And regional wind matches the 10a survey path at strength 0.30
    And weather, minimums and wind equipment still follow the adjusted base wind
    When I save and reload
    Then regional wind repeats the recorded factors after reload
    And no errors were logged
