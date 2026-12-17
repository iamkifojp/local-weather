@wind-10e
Feature: Regional wind 10e balance and equipment

  @wind-10e-balance
  Scenario: Three-fresh-seed balance, preset ladder, intermediate sliders and vanilla turbine
    Given the main menu is open
    Then I measure 10e wind balance across three fresh worlds
    And I prepare and verify live vanilla wind turbine, obstructions and PowerNet battery
    When I save and reload
    Then the reloaded vanilla wind turbine updates without rebuilding
    And the 10e settings from before the scenario are restored exactly
    And no errors were logged

  @wind-10e-dbh
  Scenario: Live Dubs Bad Hygiene wind pump capacity, obstructions, reload and water delivery
    Given the main menu is open
    Then I prepare and measure live DBH wind pump capacity, obstructions and water delivery
    When I save and reload
    Then the reloaded DBH wind pump updates without rebuilding
    And the 10e settings from before the scenario are restored exactly
    And no errors were logged

  @wind-10e-vfe
  Scenario: Live VFE Power advanced wind turbine alongside vanilla turbine and DBH pump
    Given the main menu is open
    Then I prepare and measure live VFE Power advanced wind turbine alongside vanilla and DBH
    When I save and reload
    Then the reloaded VFE Power, vanilla and DBH wind equipment updates without rebuilding
    And the 10e settings from before the scenario are restored exactly
    And no errors were logged
