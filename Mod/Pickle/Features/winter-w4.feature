Feature: W4 winter sky
  Scenario: Natural cirrus and a blizzard at the same colony
    Given the ship looks down on a planet with the new weather
    Then the colony sees cirrus before a winter storm and a blizzard during a different storm
    And no errors were logged
