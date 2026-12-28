Feature: A public page for a recipe
  A member turns on a public page for one recipe, and someone with no account and no JavaScript reads it from the link.

  Scenario: Someone signed out opens the public page of a recipe
    Given "Casey Cook" has created an account and is signed in
    And my household has a recipe "Lentil soup" with the ingredient "lentils" and the step "Simmer."
    When I open my recipes
    And I open the recipe "Lentil soup"
    And I turn on the public page of this recipe
    And someone who is signed out and has JavaScript off opens the link
    Then they see the recipe "Lentil soup" and no cookbook
    And they see the ingredient "lentils" and the step "Simmer."
