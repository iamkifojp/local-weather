Feature: Local Weather day and night temperatures

  Scenario: Change only the day and night swing
    Given a colony on a damp temperate coast and a map in a dry interior
    Then no warning matching "Day and night temperature changes are off" was logged
    And each tile's day and night offset is the game's own times its factor
    And missing and malformed swing inputs preserve the original solar offset
    And averages, yearly extremes and the growing period stay the same
    And turning local day and night temperatures off restores the game's offsets
    And temperate farms stay within the acceptance limits
    And I log hourly extremes for the named sites
    And near freezing the game's own thresholds control rain and snow
    And maps and plants feel the local swing and caravans away from maps do not
    And an Odyssey pocket map keeps its fixed outdoor temperature
    And reading the offset draws no random numbers and allocates nothing
    And the Terrain tab describes the swing only where it is noticeable
    And a failure inside the temperature hook falls back to the game's offsets
    And 1 warnings matching "Day and night temperature changes are off" were logged
    When I inspect the dry interior on the world map
    And I take a screenshot "task07-terrain-interior"
    And I inspect the damp coast on the world map
    And I take a screenshot "task07-terrain-coast"
    And I leave the world map
    And I open the Local Weather settings
    And I take a screenshot "task07-settings"
    And I close all dialogs
    When I save and reload
    Then each tile's day and night offset is the game's own times its factor
    And no errors were logged
