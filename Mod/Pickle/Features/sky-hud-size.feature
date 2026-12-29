Feature: The sky panel's size
  Scenario: The panel starts smaller on a Steam Deck screen and follows the player's size
    Given a new summer colony at the Beijing twin
    When the new weather box is ticked
    Then the sky panel is smaller on a Steam Deck screen
    And no errors were logged
