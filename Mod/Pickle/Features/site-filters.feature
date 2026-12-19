Feature: Local weather choices in Rim Embark and Landing Tile Filter

  # Needs both filter mods and a saved Landing Tile Filter preset called "weather check" that asks for typhoons.
  Scenario: Search a planet by its weather with both filter mods open
    Given the main menu is open
    And the starting-site page is open on the terrain weather fixtures
    Then Rim Embark offers the local weather choices and finds the right sites
    And Landing Tile Filter offers the local weather choices and finds the right sites
    And changing the weather settings refreshes both open filters
    And no warning matching "Rim Embark" was logged
    And no warning matching "Landing Tile Filter" was logged
    And no errors were logged
