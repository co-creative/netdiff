## ADDED Requirements

### Requirement: An answer states its reason
`revise` SHALL take intents beside the edits. It MUST refuse an answer about an intent that is not among them, change
nothing, and say that the reason is needed, new or the same. It MUST NOT ask for a reason that cannot change because part of the
intent is decided, for a change without an intent, or for a corrected edit. The producer rule of `--as` SHALL apply.

#### Scenario: The agent forgets the reason
- **WHEN** `revise` answers the request for `i2` with edits only
- **THEN** the call returns an error that names `i2` and its current reason, and the request is still open

#### Scenario: The agent updates the reason
- **WHEN** `revise` answers the request for `i2` with edits and a new description
- **THEN** the change and the description of `i2` are both replaced, in one step
