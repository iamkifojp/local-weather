Feature: Save lifecycle across add, legacy, Odyssey and Location Matters

  @requires:sjaandi.realtiltmod
  @tilt-only
  Scenario: Sample one day on an existing save with Tilt only
    Given the save file "perf-1map" is loaded
    Then I record Tilt-only hourly offsets from the loaded benchmark save
    And no errors were logged

  @requires:aspctt.planetsmith
  @requires:iamkifojp.planetsmithlocalweather
  Scenario: Add Local Weather to an existing Planetsmith save
    Given the save file "perf-3map" is loaded
    Then Local Weather queries and modifiers are active on all maps
    When I wait 3000 ticks
    And I save and reload as "local-weather-added"
    Then Local Weather queries and modifiers are active on all maps
    And no errors were logged

  Scenario: Create a Core-only save without Planetsmith climate fields
    Given mod "aspctt.planetsmith" is not loaded
    And mod "iamkifojp.planetsmithlocalweather" is not loaded
    Then I create and save a Core-only colony "core-only-legacy"
    And no errors were logged

  @requires:aspctt.planetsmith
  @requires:iamkifojp.planetsmithlocalweather
  Scenario: Continue an older Core-only save with Planetsmith and Local Weather active
    Given the save file "core-only-legacy" is loaded
    Then missing Planetsmith climate fields stay safely unavailable
    When I wait 1200 ticks
    Then the save round trips
    And no errors were logged

  @requires:Odyssey
  Scenario: Continue an Odyssey orbit and pocket save without Local Weather
    Given mod "iamkifojp.planetsmithlocalweather" is not loaded
    And the save file "local-weather-odyssey-lifecycle" is loaded
    When I wait 1200 ticks
    Then the save round trips
    And no errors were logged

  @requires:BlackPhoenix.locationmatters
  @requires:iamkifojp.planetsmithlocalweather
  Scenario: Save a colony with Location Matters and Local Weather active
    Given the main menu is open
    Then I create and save a Location Matters colony "local-weather-lm-removal"
    And no errors were logged

  @requires:BlackPhoenix.locationmatters
  Scenario: Continue that Location Matters colony without Local Weather
    Given mod "iamkifojp.planetsmithlocalweather" is not loaded
    And the save file "local-weather-lm-removal" is loaded
    When I wait 1200 ticks
    Then the save round trips
    And no errors were logged
