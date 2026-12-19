Feature: Task 11i-1 storms and temperature extremes in ordinary play

  @storm-integration @storm-schedule @typhoon-live
  Scenario: The player's settings run the storms, tornadoes, temperatures and forecast hooks
    Given three colonies play with the default storm settings
    Then storm settings default to on, migrate and survive a round trip
    And every storm switch and API only reach the features they name
    And temperatures and incidents follow each colony's own climate
    And the storm climate query, rain estimate and forecast access agree with the settings
    And a new colony's own tile has no typhoon stripes for its first 8 days
    When a typhoon core brings tornadoes to a colony
    Then one letter warns of them
    When I save and reload
    Then the same storm sends no second letter and its tornadoes end with the setting
    And I measure what storms cost one and three colonies
    And no errors were logged

  # Copy local-weather-storm-removal.rws from this profile's Saves folder for tests/ConsumerSmoke's storm-removal.feature.
  @storm-integration-removal @storm-schedule @typhoon-live
  Scenario: Save a colony in the middle of a storm with a tornado
    Given three colonies play with the default storm settings
    When a typhoon core brings tornadoes to a colony
    And I save and reload as "local-weather-storm-removal"
    Then no errors were logged

  @storm-integration-review @storm-schedule @typhoon-live
  Scenario: Overlapping storms, a locked Terrain line and temperature extremes through a colony's life
    Given three colonies play with the default storm settings
    Then overlapping storms over a colony each send their own letter
    And a new colony's spared typhoon is left out of its storm history
    And the Terrain line and tooltip keep back locked rain numbers
    And quests, pocket maps and orbit keep the right temperature strength
    When a heat wave and a cold snap are still building up
    And I save and reload
    Then both go on building up at their own colony's strength
    When another planet replaces this one
    Then temperatures follow the new planet's climate
    And no errors were logged
