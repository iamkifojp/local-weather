Feature: Typical rain and local season changes

  Scenario: Two named colonies cross their own half-year boundaries
    Given the main menu is open
    And I start the seasonal notice colonies
    Then local rain numbers and wording respect uncertainty and foreign odds
    And the season notices follow the clock and switches
    When I save and reload
    Then the north colony receives one wet season notice
    When I save and reload as "season-change"
    Then the wet season notice does not repeat
    And no errors were logged

  Scenario: Moderate monsoons in both hemispheres
    Given the main menu is open
    Then both moderate monsoon colonies agree with the HUD throughout the year
    And no errors were logged

  @requires:Odyssey
  Scenario: A permanent weather condition leaves the old Terrain wording intact
    Given the main menu is open
    Then the Windy tile keeps its original weather wording
    And no errors were logged

  Scenario: A colony plays through its season change
    Given the main menu is open
    Then a colony playing through its season change gets one notice
    And no errors were logged
