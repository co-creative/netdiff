# review-app Specification

## Purpose
Lets a person review the changes proposed to a document in a local page, decide them by reason, and write the result.

## Requirements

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

### Requirement: Changes in place
The page SHALL show the document with deleted and inserted text in place, and SHALL offer a view of the result.
Text of the document MUST be shown as text. The page MUST NOT interpret HTML in it, and MUST NOT run, load or open anything
the document names.

#### Scenario: Markup in the document
- **WHEN** the document contains `<script>alert(1)</script>`
- **THEN** the page shows those characters and runs nothing

#### Scenario: A hostile Markdown document
- **WHEN** a Markdown document contains a script, a `javascript:` link and an image from another site
- **THEN** the page runs and requests nothing, and shows the script as text, the text of the link and the description of the
  image

### Requirement: Side by side
The page SHALL offer a view with the base on the left and the proposed text on the right, with corresponding lines next to
each other, the changed words marked, and long unchanged parts folded. It SHALL show the same changes, reasons and
decisions as the view in place, and SHALL let a person go to the next and previous change by keyboard. It SHALL open first
when a review is made from two files.

#### Scenario: Lines added on one side
- **WHEN** the second file has three lines more in the middle and is otherwise equal
- **THEN** the left side has an empty space of three lines there, and the lines after it are next to each other

#### Scenario: Decide side by side
- **WHEN** a person rejects a change in the side-by-side view and switches to the view in place
- **THEN** the change is rejected there too, and the right side showed the base text for it

### Requirement: Decisions
The page SHALL let a person accept, reject, modify and reopen a change or intent, split an intent, choose between
alternatives, and undo the decisions of the session. A decision the proposal does not allow MUST be disabled with the
reason. The unexplained group SHALL be decidable as a whole.

#### Scenario: Part of an atomic intent
- **WHEN** a change belongs to an atomic intent with several changes
- **THEN** accepting only that change is disabled, and the reason is shown

### Requirement: Decisions are saved
Each decision SHALL be saved in the proposal file before the page shows it as saved. The document itself MUST NOT change
until the person applies the result.

#### Scenario: Continue later
- **WHEN** a person accepts one intent, closes the page and opens the review again
- **THEN** that intent is accepted, and the document is unchanged

### Requirement: Decisions name the person
Each decision SHALL be stored with the time and the name of the person: the name given with `--as`, else the user name of
the operating system.

#### Scenario: A given name
- **WHEN** the review was opened with `--as ann` and an intent is accepted
- **THEN** the stored decision has the actor `ann` and the time

### Requirement: The document changed
When the document no longer matches the proposal's base, the page SHALL say so, SHALL refuse to apply, and SHALL offer to
rebase the proposal, showing which changes moved, were already applied or are stale.

#### Scenario: A colleague edits during the review
- **WHEN** the document changes on disk while the page is open
- **THEN** the page reports it without a reload, and applying is not possible until the proposal is rebased

### Requirement: Private to this machine
The page SHALL be served on the loopback address only, under an address that cannot be guessed, and MUST refuse requests
with another host or origin. It MUST NOT load anything from the network.

#### Scenario: Another site calls the page
- **WHEN** a request arrives with a foreign `Host` or `Origin` header
- **THEN** it is refused and no text of the document is returned

### Requirement: Ask the agent
The page SHALL let a person ask for a revision of a pending change or intent with a comment, show open requests, and
withdraw them.

#### Scenario: Softer wording
- **WHEN** a person asks for a softer wording of an intent
- **THEN** the page shows the intent as waiting for the agent, and the request is saved in the proposal file

### Requirement: Show the proposer
The page SHALL show the producer of each intent that has one.

#### Scenario: A named agent
- **WHEN** an intent has the producer `drafter`
- **THEN** the page shows `drafter` with that intent

### Requirement: The agent's answer arrives
When the stored proposal changes, the open page SHALL show the new version without a reload and mark the changes that are
new. A decision made at the same moment MUST be applied to the new version or refused with a reason, never lost silently.

#### Scenario: A revision during the review
- **WHEN** the agent revises `i2` while the page is open and `i1` is accepted
- **THEN** the page shows the new changes of `i2`, marked as new, and `i1` is still accepted

### Requirement: Render Markdown with its changes
The page SHALL show a Markdown document rendered, with headings, emphasis, lists, quotes, code and tables, and with every
change marked at its place: in place, side by side and in the result. It SHALL show added and removed blocks, list items
and table rows as such. The changes and their decisions MUST be the same as in the source.

#### Scenario: A number in a table
- **WHEN** a change replaces `4 hours` by `1 hour` in a cell of a table
- **THEN** the table is shown with rows and columns, and both texts are marked in that cell

#### Scenario: A row more
- **WHEN** a change adds a row to a table
- **THEN** the table shows that row, marked as added, and it can be selected and decided

#### Scenario: A change in a bold phrase
- **WHEN** a change replaces one word in `**Business Day**`
- **THEN** the deleted and the inserted word are both bold and marked, and no asterisks are shown

### Requirement: Never hide a change of the formatting
A change that cannot be shown completely in the rendered text SHALL be shown in the source of the block around it, with the
reason. When a document cannot be parsed, the page SHALL show its source and say so.

#### Scenario: A phrase becomes bold
- **WHEN** a change turns `5 days` into `**5 days**`
- **THEN** that paragraph shows its source, with the added asterisks marked, and the rest of the document is rendered

#### Scenario: Another address
- **WHEN** a change replaces only the address of a link
- **THEN** the paragraph shows its source, with both addresses marked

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

### Requirement: Show a changed reason
The page SHALL mark a reason that an answer changed as new until the person has seen it, and SHALL let the person read the
earlier one. A decision on the intent made before the new reason was shown MUST be refused with an explanation.

#### Scenario: An answer with a new reason
- **WHEN** an agent answers a request with new text and a new reason while the page is open
- **THEN** the page shows both, marks them as new, and offers the earlier reason

### Requirement: Compare two files in readable changes
A review made from two files SHALL show a rewritten phrase as one change, and rewritten lines as a change for each line.

#### Scenario: A rewritten sentence
- **WHEN** a person opens a review of two versions in which one sentence is rewritten and a number elsewhere is changed
- **THEN** the page lists two changes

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
