Feature: Player weather from site choice to a storm at home
  @requires:Odyssey
  Scenario: Compare identical starts, reload a typhoon and observe colony weather
    Given the ship looks down on a planet with the new weather
    Then I compare pinned sites and time both models from one save
    And the typhoon survives a reload and clears without another warning
    And two colonies and a crewed gravship see their own weather coverage
    And a storm tornado stays through weaker wind and fades in clearing weather
    And no errors were logged
