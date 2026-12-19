## ADDED Requirements

Examples use the base text `"The Buyer shall pay within 30 days."` and the changes `c1` ((4, 5) → `"Purchaser"`, intent `i1`) and `c2` ((27, 2) → `"45"`, intent `i2`) of the review-proposal capability, unless a scenario says otherwise.

### Requirement: The brief states the person's intent as checkable rules
`Brief` SHALL be an immutable record with `Scope` (ranges of the base that may change; empty means the whole base), `Protect` (ranges that must not change), `Preserve` (`PreservePattern`s: a regular expression, its `RegexOptions` and a name) and `Invariants` (`IInvariant`s). `Proposal.WithBrief(Brief brief)` SHALL return the proposal with that brief; ranges outside the base SHALL throw `ArgumentException`. `Brief.Empty` SHALL have no rules.

#### Scenario: An empty brief
- **WHEN** a proposal has `Brief.Empty`
- **THEN** `Review()` reports no violations

### Requirement: Violations are found mechanically and attached to changes
`Proposal.Review()` SHALL check every change that is `Pending`, `Accepted` or `Modified` against the brief and report each failure as a `Violation` with `Kind`, the ids of the changes it concerns, the name of the rule and a message:
- `OutOfScope`: `Scope` is not empty and the change's range is not inside any scope range (an insertion at a scope range's start or end counts as inside);
- `Protected`: the change's range overlaps a protected range, or the change is an insertion strictly inside one;
- `PatternChanged`: the change overlaps a match of a preserved pattern in the base (it removes or alters the match), or a match of the pattern in `Render(PendingPolicy.AsProposed)` overlaps text the change produced (it introduces a match);
- `Invariant`: an `IInvariant` reported it;
- `CheckFailed`: a rule could not be evaluated: a regular expression timed out (`BriefOptions.RegexTimeout`, default 1 second) or an invariant threw; the message holds the reason. A failing rule SHALL NOT stop the other checks.

#### Scenario: Out of scope
- **WHEN** the brief has `Scope` (20, 14) (`"within 30 days"`)
- **THEN** `Review()` reports one `OutOfScope` violation, for `c1`, and none for `c2`

#### Scenario: Protected text
- **WHEN** the brief protects (4, 5) (`"Buyer"`)
- **THEN** `Review()` reports one `Protected` violation, for `c1`

#### Scenario: A preserved pattern is altered
- **WHEN** the brief preserves the pattern `\d+` named `"amounts"`
- **THEN** `Review()` reports a `PatternChanged` violation for `c2`, naming `"amounts"`

#### Scenario: A preserved pattern is introduced
- **WHEN** the brief preserves `\d+` and a change inserts `" Interest of 5% applies."` at 35
- **THEN** `Review()` reports a `PatternChanged` violation for that change

#### Scenario: A rejected change is not checked
- **WHEN** the brief protects (4, 5) and `c1` is rejected
- **THEN** `Review()` reports no violation

#### Scenario: A failing invariant
- **WHEN** an `IInvariant` throws `InvalidOperationException`
- **THEN** `Review()` reports a `CheckFailed` violation naming the invariant, and the other rules are still checked

### Requirement: Custom invariants
`IInvariant` SHALL have a `Name` and a method `IEnumerable<InvariantViolation> Check(InvariantContext context)`, where `InvariantContext` gives the proposal, the changes under review and the preview as `AttributedText`. Each `InvariantViolation` SHALL name the change ids it concerns and a message; ids that are not changes of the proposal SHALL be reported as `CheckFailed`.

#### Scenario: An application rule
- **WHEN** an invariant named `"no-new-parties"` reports change `c1` with the message `"Introduces a new party name"`
- **THEN** `Review()` reports an `Invariant` violation for `c1` with that name and message

### Requirement: The review report puts what needs attention first
`Proposal.Review()` SHALL return a `ReviewReport` with `Items` in this order, and within each group in base order:
1. violations (`Protected`, `OutOfScope`, `PatternChanged`, `Invariant`, `CheckFailed`);
2. changes the agent did not account for: unclaimed changes and `OutsideIntentRegion` changes (edit-anchoring);
3. unrealised claims;
4. unanchored edits and `UnanchoredRegion` items;
5. stale changes;
6. changes anchored `Fuzzy`, then `WhitespaceNormalized`;
7. every other pending change, grouped by intent.

Each item SHALL carry its `Kind`, the change, edit or intent ids it concerns and a message. `ReviewReport.RequiresAttention` SHALL be `true` when any item of groups 1 to 6 exists. `ReviewReport.Counts` SHALL give the number of items per kind.

#### Scenario: Attention first
- **WHEN** a proposal has an out-of-scope change, an unclaimed change, a fuzzy-anchored change and two other pending changes
- **THEN** the report lists them in that order, and `RequiresAttention` is `true`

#### Scenario: Nothing to flag
- **WHEN** every change of a proposal is anchored exactly, claimed, within scope and pending
- **THEN** `RequiresAttention` is `false` and the items are the pending changes grouped by intent
