## ADDED Requirements

### Requirement: Hybrid input gives readable changes
`Proposal.FromText` SHALL, at `Word` granularity and unless `HybridOptions.JoinChanges` is `false`, join two neighbouring
changes when they belong to the same intent or both to none, the text between them has no line break, and that text has at
most as many word tokens as the longer of the old and new text of each of them. Joining SHALL be repeated until no two
neighbours qualify, and SHALL come after the claims are checked. Which claims are realised MUST NOT depend on it, and
rendering with every change accepted SHALL still give the target.

#### Scenario: A rewritten phrase
- **WHEN** the base has `"stored in any country in which it or its subcontractors operate."` and the target has `"stored only in the European Economic Area."`
- **THEN** the proposal has one change, from `"in any country in which it or its subcontractors operate"` to `"only in the European Economic Area"`

#### Scenario: Two rewritten clauses
- **WHEN** two clauses on lines of their own are both rewritten
- **THEN** each has its own change, and no change contains a line break

#### Scenario: Two numbers in a sentence
- **WHEN** `"within 30 days and 12 months of notice"` becomes `"within 60 days and 24 months of notice"`
- **THEN** there are two changes, `"30"` to `"60"` and `"12"` to `"24"`

#### Scenario: A reason for a part
- **WHEN** the phrase of the first scenario is rewritten and the only claim is `"in any country"` → `"only"`
- **THEN** that part is a change of the claim's intent, and the rest is one change without an intent, listed in `Unclaimed`

#### Scenario: The smallest changes
- **WHEN** `JoinChanges` is `false`
- **THEN** each difference of the word diff is a change of its own
