# review-app Specification

## Purpose
Lets a person review the changes proposed to a document in a local page, decide them by reason, and write the result.

## Requirements

### Requirement: Reasons first
The page SHALL list the proposal's intents with their status, rationale, dependencies and number of changes, and SHALL
list changes without an intent as a separate, unexplained group. Items that require attention in the review report MUST
be marked. Selecting an intent SHALL show its changes in the text.

#### Scenario: A rename with many changes
- **WHEN** a proposal has one intent with 14 changes and one change without an intent
- **THEN** the page lists the intent once, with 14 changes, and one unexplained change marked for attention

### Requirement: Changes in place
The page SHALL show the document with deleted and inserted text in place, and SHALL offer a view of the result.
Text of the document MUST be shown as text and never interpreted as markup.

#### Scenario: Markup in the document
- **WHEN** the document contains `<script>alert(1)</script>`
- **THEN** the page shows those characters and runs nothing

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
