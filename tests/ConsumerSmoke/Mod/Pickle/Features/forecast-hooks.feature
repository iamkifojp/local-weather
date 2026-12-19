Feature: A weather technology add-on can lock the forecast

  @forecast-hooks @requires:iamkifojp.planetsmithlocalweather
  Scenario: Lock a section, show its reason and unlock it
    Given the main menu is open
    Then the sample add-on locks the forecast while choosing a site, then unlocks it
    And no errors were logged

  @forecast-hooks-absent
  Scenario: The add-on works without Local Weather
    Given the main menu is open
    And mod "iamkifojp.planetsmithlocalweather" is not loaded
    Then the sample add-on finds no forecast to lock
    And no errors were logged
