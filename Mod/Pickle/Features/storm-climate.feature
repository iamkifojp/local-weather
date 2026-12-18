Feature: Regional climate inputs before scheduling

  Scenario: Sample climate gradients and nine regions before and after saving
    Given the main menu is open
    And the 11a-3 storm fixture world is prepared
    Then I survey the fresh storm regions
    When I save and reload if 11a-3 is locked
    Then I survey the reloaded storm regions
    And no errors were logged
