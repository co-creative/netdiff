## ADDED Requirements

### Requirement: An answer can replace the reason
Revising SHALL accept a new description and rationale for the intent of the revised changes, and SHALL keep the earlier
ones with the intent, oldest first. Everything else of the intent MUST stay the same. Without a new reason, or with the same
one, the reason and its history SHALL stay as they are. A new reason for a change without an intent MUST be refused.

#### Scenario: A new number, a new reason
- **WHEN** a requested revision of `i2`, "from 14 to 30 days", is answered with 21 days and the reason "from 14 to 21 days"
- **THEN** `i2` is described as "from 14 to 21 days", and its earlier reason is "from 14 to 30 days"

### Requirement: A decided reason stays
A new reason MUST be refused, and nothing changed, while a change of the intent is accepted, rejected or modified. The
message SHALL say how to go on.

#### Scenario: Part of the intent is accepted
- **WHEN** one change of `i2` is accepted, a revision of its other change is requested, and the answer has a new reason
- **THEN** it is refused, and the message says to keep the reason or to reopen the accepted change

### Requirement: Earlier reasons are kept
Storing and loading, rebasing, merging and prefixing ids SHALL keep the earlier reasons. A stored proposal without them MUST
load as before.

#### Scenario: Round trip
- **WHEN** a proposal with an earlier reason is serialized and deserialized
- **THEN** the result equals the original
