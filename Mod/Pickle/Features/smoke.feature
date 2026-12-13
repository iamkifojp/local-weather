Feature: Local Weather startup

  Scenario: Load Local Weather with its required mods
    Given the main menu is open
    Then mod "brrainz.harmony" is loaded
    And mod "aspctt.planetsmith" is loaded
    And mod "iamkifojp.planetsmithlocalweather" is loaded
    And mod "iamkifojp.planetsmithlocalweather" loads after "brrainz.harmony"
    And mod "iamkifojp.planetsmithlocalweather" loads after "aspctt.planetsmith"
    And RimWorld created a Local Weather mod instance
    And no warning matching "Terrain diagnostics are unavailable" was logged
    And no warning matching "Live weather readout is unavailable" was logged
    And no errors were logged while the game started
