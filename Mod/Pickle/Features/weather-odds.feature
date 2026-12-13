Feature: Local Weather odds

  Scenario: Adjust only eligible weather in a live colony
    Given a colony on a northern monsoon tile with maps on a southern monsoon tile and a foggy coast
    Then no warning matching "Weather changes are off" was logged
    And the odds follow each map's own summer through a year and match the modifier query
    And turning features off restores the game's odds
    And large fires and droughts keep the game's odds
    And forced, unknown and ruled-out weather is left alone
    And choosing weather draws the same random numbers as the unpatched game
    And a failure inside the weather hook falls back to the game's odds
    And 1 warnings matching "Weather changes are off" were logged
    And the conditions query matches the game
    And the settings survive being saved and read back
    And the debug actions menu builds
    When I trigger debug action "Log weather odds" in category "Local Weather"
    And I open the Local Weather settings
    And I take a screenshot "local-weather-settings"
    And I close all dialogs
    When I save and reload
    Then the odds follow each map's own summer through a year and match the modifier query
    And no errors were logged
