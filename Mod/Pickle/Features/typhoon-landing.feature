Feature: Typhoons on the starting screen
  @typhoon-landing @storm-schedule @typhoon-live
  Scenario: Choose a site in the way of a typhoon and meet it after landing
    Given the starting screen shows a planet in typhoon season
    Then the whole typhoon paths and the selected site's arrival agree
    When the colony lands in the way of that typhoon
    Then no unseen typhoon forms to reach the colony within 8 days
    And the colony meets the typhoon it could see
    And no errors were logged
