## ADDED Requirements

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
