Feature: The sky panel
  Scenario: The panel shows live weather, warns, moves and leaves with the new weather
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    Then the sky panel sits above the Learning Helper
    And a heat wave takes the third box and gives it back
    And rain shows in the sky and the third box
    And a moved panel lets the Learning Helper go home
    And the Weather tab shows the new icons
    And clearing the box removes the sky panel
    And no errors were logged
