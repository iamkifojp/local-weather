Feature: Local Weather presets and settings migration

  Scenario: Change presets without changing the weather already in progress
    Given a colony on a northern monsoon tile with maps on a southern monsoon tile and a foggy coast
    Then current presets and legacy settings can be read from disk
    And the regional wind choice survives migration and every round trip
    And presets and zero custom strengths reach the live calculations
    When I select Gentle and turn seasonal rain off
    And I open the Local Weather settings
    And I click button keyed "LocalWeather_GroupAdvanced"
    And I take a screenshot "task08-advanced-settings"
    And I click button keyed "LocalWeather_ResetRain"
    Then the section reset restores only seasonal rain
    When I enable Local Weather diagnostics
    And I click button keyed "LocalWeather_GroupDisplay"
    And I disable the weather preview
    And I click button keyed "LocalWeather_ResetDisplay"
    Then the display reset restores the preview and keeps diagnostics
    When I click button keyed "LocalWeather_GroupWeather"
    And I click button "Preset (Custom)"
    Then the Local Weather preset menu lists four choices
    When I click button keyed "LocalWeather_GroupAdvanced"
    And I tick API only in the Local Weather settings
    And I close all dialogs
    Then API-only mode preserves observations and uses the game's odds
    When I save and reload
    Then API-only mode preserves observations and uses the game's odds
    When I open the Local Weather settings
    And I click button keyed "LocalWeather_GroupWeather"
    And I click button keyed "LocalWeather_ResetAll"
    And I close all dialogs
    Then the reset restores Balanced on disk and in the live calculations
    And no errors were logged
