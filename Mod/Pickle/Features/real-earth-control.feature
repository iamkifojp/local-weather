Feature: Ordinary Planetsmith planet control check
  Scenario: 11-dev keeps the exact PlanetReport fingerprint and colony site values from main
    Given the main menu is open
    Then loading 11-dev in 1.2 matches main's planet fingerprint and three colonies
    And no errors were logged
