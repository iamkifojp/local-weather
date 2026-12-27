Feature: T3 readability and continuous-play review on the Beijing twin
  @atmosphere-t3
  Scenario: Observe real weather changeovers, yielding rules, UI scales, and tick cost
    Given I load the saved Beijing twin colony and start the trial
    When I observe the 2 Jugust landing ramp
    And I take a screenshot "t3-01-rain-ramp"
    When I observe the 2 Jugust rain ending across hour 401 to 402
    And I take a screenshot "t3-02-rain-end-lag"
    When I start continuous play at hour 487 and advance to hour 488 plus 1250 ticks
    And I take a screenshot "t3-03-6jug-pre-rain"
    When I continue playing to hour 489 plus 1000 ticks
    And I take a screenshot "t3-04-6jug-rain-start"
    When I continue playing to hour 492 plus 1250 ticks
    And I take a screenshot "t3-05-6jug-heavy-rain"
    When I continue playing to hour 497 plus 1500 ticks
    And I take a screenshot "t3-06-6jug-clearing-lag"
    When I start continuous play at hour 540 and advance to hour 541 plus 1250 ticks
    And I take a screenshot "t3-07-8jug-puffs"
    When I start continuous play at hour 560 and advance to hour 560 plus 1250 ticks
    And I take a screenshot "t3-08-9jug-grey-pre-rain"
    When I continue playing to hour 562 plus 1250 ticks
    And I take a screenshot "t3-09-9jug-sunshower"
    When I continue playing to hour 568 plus 1250 ticks
    And I take a screenshot "t3-10-9jug-breaking"
    When I start continuous play at hour 628 and advance to hour 628 plus 1250 ticks
    And I take a screenshot "t3-11-12jug-veil"
    When I continue playing to hour 630 plus 1250 ticks
    And I take a screenshot "t3-12-12jug-streaks"
    When I continue playing to hour 635 plus 1250 ticks
    And I take a screenshot "t3-13-12jug-veil-midday"
    When I continue playing to hour 638 plus 1000 ticks
    And I take a screenshot "t3-14-12jug-rain-start"
    When I continue playing to hour 646 plus 1500 ticks
    And I take a screenshot "t3-15-12jug-night-rain"
    When I observe the one-hour snow spell at hour 2558
    And I take a screenshot "t3-16-one-hour-snow"
    Then I track the snow until the fade completes
    When I trigger forced fog during snow at hour 2720
    And I take a screenshot "t3-17-forced-fog"
    Then ending forced fog resumes snow
    When I trigger a live large fire during clear hour 413
    Then clearing the fire resumes clear weather
    When I set UI scale to 1.25 at veil hour 628 plus 1250
    And I take a screenshot "t3-18-scale-125"
    When I set UI scale to 1.50 at veil hour 628 plus 1250
    And I take a screenshot "t3-19-scale-150"
    Then I log HUD tooltips, test drag reset, and benchmark tick cost
    And no errors were logged
