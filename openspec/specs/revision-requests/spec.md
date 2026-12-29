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
