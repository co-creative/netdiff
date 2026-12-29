## ADDED Requirements

### Requirement: Changes beside their cards in the Review tab
The Review tab SHALL show the reasons, the text and a card beside each change in the text, as the page of `netdiff review`
does. The text and the cards SHALL scroll together. The chosen card SHALL be at the height of its change, with the reason and the
decisions the library allows; the other cards SHALL stay small and SHALL NOT overlap. Choosing a reason SHALL go to its next
change and, after the last, to its first. The tab SHALL NOT offer what needs an agent that answers.

#### Scenario: Choose a change
- **WHEN** the reader chooses a change in the text
- **THEN** its card is beside it with the reason and the decisions, and both are in view

#### Scenario: Go through a reason
- **WHEN** the reader clicks a reason with three changes a second time
- **THEN** its second change is chosen and in view, and the reason says "2 of 3"

#### Scenario: Decide
- **WHEN** the reader accepts the chosen change
- **THEN** it stays chosen, and the text does not move

#### Scenario: Leave the tab and come back
- **WHEN** the reader goes to another tab and back to Review
- **THEN** the cards are beside their changes

### Requirement: Room for the playground's own parts
The Review tab SHALL show the scenarios above the review and the next round above the reasons. In a view without changes to
choose it SHALL show no cards. In a window too narrow for three columns the reasons SHALL be above the text, and on a phone the
chosen card SHALL be at the bottom of the window.

#### Scenario: The input
- **WHEN** the reader opens Input
- **THEN** no cards are shown, and Alt+Up and Alt+Down in its editor stay with the editor

#### Scenario: A phone
- **WHEN** the reader chooses a change in a window 390 pixels wide
- **THEN** the change and the buttons of its card are both in view, and nothing scrolls sideways
