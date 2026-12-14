Feature: Local Weather landing traits, live readout and matched-site weather

  Scenario: Preview traits, live HUD readout and matched tropical weather balance
    Given a world and colony with matched tropical sites, a foggy coast, a dry coast and a freezing monsoon site
    Then the landing traits match each site climate and settings
    When I inspect the matched monsoon site on the world map at 100% UI scale
    Then the Terrain tab shows the landing traits cleanly
    And I take a screenshot "task06-terrain-scale-100"
    When I inspect the matched monsoon site on the world map at 125% UI scale
    Then the Terrain tab shows the landing traits cleanly
    And I take a screenshot "task06-terrain-scale-125"
    When I inspect the matched low-monsoon site on the world map at 100% UI scale
    Then the Terrain tab shows the landing traits cleanly
    And I take a screenshot "task06-terrain-control"
    And I return from the world map to the colony
    Then the live weather readout reflects season, fog, settings and bypasses
    And I take a screenshot "task06-live-colony"
    And matched tropical sites show seasonal rain separation and dry-spell contrast over 1-year and 10-year runs
    And no warning matching "Live weather readout is unavailable" was logged
    And no warning matching "Terrain weather readout failed" was logged
    And no errors were logged
