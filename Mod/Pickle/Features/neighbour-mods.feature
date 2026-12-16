Feature: Weather mods that sit alongside Local Weather

  @requires:Mlie.PredictableWeather
  Scenario: Predictable Weather forecasts with Local Weather's odds
    Given a single Balanced monsoon colony
    Then the patches owned by "predictableweather" are recorded and none touch Local Weather's hooks
    And Local Weather's rain numbers stay on
    And Predictable Weather rolls its forecast with Local Weather's odds
    And I measure how far ahead Predictable Weather rolls weather over 12 days of play
    And a newly settled map opens with weather from its biome
    And no errors were logged

  @requires:astryl.DynamicAtmosphere
  Scenario: Dynamic Atmosphere leaves Local Weather's hooks alone
    Given a single Balanced monsoon colony
    Then the patches owned by "dynamicatmosphere" are recorded and none touch Local Weather's hooks
    And Local Weather's rain numbers stay on
    And Dynamic Atmosphere's wind over the colony is recorded beside Planetsmith's prevailing wind
    And no errors were logged
