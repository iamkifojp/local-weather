Feature: Visual mod with live precipitation
  Scenario: Render dry weather, ordinary rain and typhoon rain
    Given the main menu is open
    Then I compare live precipitation with the sky panel
    And no errors were logged
