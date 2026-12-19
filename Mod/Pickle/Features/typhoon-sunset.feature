Feature: Sunset ahead of a typhoon
  @typhoon-sunset
  Scenario: A red sunset changes colour without changing sky glow or solar power
    Given a coastal colony faces an isolated typhoon
    Then I compare the ordinary and red sunset at the same colony
    And no errors were logged
