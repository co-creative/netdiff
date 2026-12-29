# revision-requests Specification

## Purpose
Lets a reviewer ask for a better version of a proposed change or intent, and replaces it with the answer while keeping all other decisions.

## Requirements

### Requirement: Ask for a revision
A proposal SHALL let a reviewer request a revision of a pending change or of an intent with pending changes, with a
comment and optional decision metadata. The changes SHALL stay pending. A request on anything else MUST be refused with a
reason, and it SHALL be possible to ask for that reason first.

#### Scenario: Ask on an intent
- **WHEN** a revision of the pending intent `i2` is requested with the comment "Softer wording"
- **THEN** the proposal lists one request for `i2` with that comment, and the changes of `i2` are pending

#### Scenario: Ask on an accepted change
- **WHEN** a revision of an accepted change is requested
- **THEN** it is refused, and the reason says to reopen the change first

### Requirement: A decision withdraws the request
Accepting, rejecting, modifying or superseding every change a request is about SHALL remove the request.

#### Scenario: Accept after asking
- **WHEN** an intent with an open request is accepted
- **THEN** the intent is accepted and the proposal has no request for it

### Requirement: Answer a request
Revising SHALL replace the changes a request is about by newly anchored edits of the same intent, pending, with ids the
proposal did not use before, and SHALL remove the request. Every other change and decision MUST stay the same. Edits that
cannot be placed SHALL be listed as unanchored. Revising without an open request MUST be refused.

#### Scenario: Other decisions survive
- **WHEN** `i1` is accepted and a requested revision of `i2` is answered with one edit
- **THEN** `i1` is still accepted with its metadata, and `i2` has one pending change with a new id

### Requirement: Feedback for the agent
A proposal SHALL give its open requests as text and as JSON, with the target, the comment, and the current old and new
text of each change.

#### Scenario: No requests
- **WHEN** a proposal has no open request
- **THEN** the text feedback is empty

### Requirement: Requests are kept
Storing and loading, rebasing, merging and prefixing ids SHALL keep requests, with their targets updated. A stored
proposal without requests MUST load as before.

#### Scenario: Round trip
- **WHEN** a proposal with a request is serialized and deserialized
- **THEN** the result equals the original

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
