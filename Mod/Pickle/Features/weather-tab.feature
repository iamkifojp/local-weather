Feature: Compare weather at two sites

  Scenario: Compare before and after landing
    Given the main menu is open
    And the starting-site page is open on the terrain weather fixtures
    Then I can compare the weather at two sites
    When I land at the terrain weather fixture colony
    Then I can compare the weather at two sites
    And no errors were logged
