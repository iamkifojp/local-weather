Feature: Regional wind cost

  @wind-hook
  Scenario: Measure the warmed wind postfix on a monsoon tile
    Given a disposable colony for the wind hook
    Then the warmed wind postfix allocates nothing
    And the settings from before the scenario are restored exactly
    And no errors were logged
