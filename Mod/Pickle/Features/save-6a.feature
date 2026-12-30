Feature: A colony keeps its weather across upgrades
  @requires:Odyssey
  Scenario: Migrate an untouched 1.1 save and reload a typhoon after a rain ban
    Given the main menu is open
    Then the old and switched colonies keep separate weather and actual typhoon rain
    And no errors were logged
    And no errors were logged while the game started
