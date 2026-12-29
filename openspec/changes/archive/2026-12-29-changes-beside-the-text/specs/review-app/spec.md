## MODIFIED Requirements

### Requirement: Reasons first
The page SHALL list the proposal's intents with their status, rationale, dependencies and number of changes, and SHALL
list changes without an intent as a separate, unexplained group. Items that require attention in the review report MUST
be marked and come first. The list SHALL stay in view beside the text where the window is wide enough. Selecting an intent
or the group SHALL go to its next change in the order of the text, and after the last to the first, SHALL say which of how
many it is, and SHALL point out its other changes.

#### Scenario: A rename with many changes
- **WHEN** a proposal has one intent with 14 changes and one change without an intent
- **THEN** the page lists the intent once, with 14 changes, and one unexplained change marked for attention

#### Scenario: Go through a reason
- **WHEN** a person clicks four times on a reason with three changes
- **THEN** the page goes to its first, second, third and first change, and says "1 of 3", "2 of 3", "3 of 3" and "1 of 3"

#### Scenario: From a change to the next with the same reason
- **WHEN** the second of three changes of a reason is chosen in the text and the person clicks the reason
- **THEN** the page goes to the third

### Requirement: Choose rendered or source
For a Markdown document the page SHALL offer the rendered text and the source in every view, and SHALL open with the rendered
text. The selected change SHALL stay in view when a person switches, and going to a change SHALL bring it well into view.

#### Scenario: Look at the source
- **WHEN** a person selects a change and chooses Source
- **THEN** the page shows every character of the document with the same change selected and in view

#### Scenario: Go to the next change
- **WHEN** a person goes to a change that is not in view
- **THEN** the change is shown about a third from the top of the view, unless the document starts or ends there

#### Scenario: Plain text
- **WHEN** the document is `notes.txt`
- **THEN** the page shows it as plain text and does not offer the choice

## ADDED Requirements

### Requirement: Changes beside the text
The page SHALL show a card for each change beside the text, near its change, and the text and the cards SHALL scroll together.
The card of the chosen change SHALL be at the height of the change and SHALL offer the reason and the decisions. Cards MUST
NOT cover each other. This SHALL hold in place and side by side, for rendered text and for source. A change that is out of date
SHALL be listed with what needs attention, and any other change without a place in the text with its reason.

#### Scenario: Choose a change
- **WHEN** a person clicks a change in the text
- **THEN** its card is beside it, with its reason, Accept, Reject, Rewrite and Ask for a revision

#### Scenario: Changes close together
- **WHEN** one paragraph has five changes and the person chooses the third
- **THEN** the third card is at the height of its change, and the other four are above and below it in the order of the text

#### Scenario: Another width
- **WHEN** the window becomes narrower and the lines of the text break elsewhere
- **THEN** the card of the chosen change is at the height of the change again

#### Scenario: An edit without a place
- **WHEN** the proposal has a change that is out of date
- **THEN** it is listed with what needs attention, where it can be dismissed

### Requirement: Bring a change into view
Going to a change from the list, with the buttons or with the keyboard SHALL bring it well into view with its card. Choosing
a change or a card that is well in view MUST NOT scroll, and a decision MUST NOT scroll or change what is chosen.

#### Scenario: The next change is far away
- **WHEN** a person chooses Next and the next change is three screens down
- **THEN** the change is about a third from the top of the window, unless the document ends there, and its card is beside it

#### Scenario: A decision
- **WHEN** a person accepts the chosen change
- **THEN** the change is still chosen and at the same height, and its card says that it is accepted

### Requirement: Show the state with a mark
The page SHALL show the state of each change with a mark that differs in shape and not only in colour, and with its name for a
screen reader. A button that has only an icon SHALL have a name and a tooltip.

#### Scenario: A decided reason
- **WHEN** a reason has one accepted, one rejected and one pending change
- **THEN** the list shows three different marks for it, named "Accepted", "Rejected" and "To decide"

### Requirement: Narrow windows
The page SHALL be usable at a width of 390 pixels without scrolling sideways. Where there is no room for a margin, the card of
the chosen change SHALL be shown together with the change.

#### Scenario: A phone
- **WHEN** a person chooses a change in a window of 390 by 844 pixels
- **THEN** both the change and the buttons of its card are in view
