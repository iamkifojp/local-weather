Feature: Local Weather tile climate

  Scenario: Read Planetsmith climate across world generation and load
    Given the main menu is open
    Then tile climate follows the world through generation, save and reload
    And no errors were logged
