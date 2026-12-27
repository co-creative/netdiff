# proposal-rebase Specification

## Purpose
TBD - created by archiving change review-proposal-model. Update Purpose after archive.

## Requirements

### Requirement: Rebase maps every change through the base's own changes
`Proposal.Rebase(string newBase, RebaseOptions? options = null)` SHALL compute the change set from the current base to `newBase` (`Diff.Compute` at `RebaseOptions.Granularity`, default `Character`, with `Semantic` cleanup and no time limit) and rebase on it. `Proposal.Rebase(string newBase, ChangeSet baseChanges, RebaseOptions? options = null)` SHALL use a change set the application already has (for example from its editor), and SHALL throw `ArgumentException` when `baseChanges.Apply(Base)` is not `newBase`. Both SHALL return a `RebaseResult` with the new `Proposal` (base `newBase`, the same id and intents, and the brief with its ranges mapped) and one `ChangeRebaseOutcome` per change, from `ChangeSet.MapThrough` of the change, as an edit of its own, through the base's change set, with `BaseText` the old base, `AdjacentEditsConflict` from `RebaseOptions.AdjacentEditsConflict` (default `false`) and `InsertionAssociation` the change's `Association`:
- `Mapped`: the change moves to its mapped range and keeps its state and decision metadata;
- `AlreadyApplied`: the base's edits that conflict with the change produce the same text as the change (change-set capability); the change's state becomes `AlreadyApplied` whatever it was;
- `Reanchored`: see the next requirement;
- `Stale`: the change conflicts with the base's changes and could not be re-anchored; its state becomes `Stale` and it keeps its old range in `StaleRange` for display, but takes no part in rendering.

Rebase SHALL never apply a change at a guessed place: a change that is not `Mapped`, `AlreadyApplied` or `Reanchored` SHALL be `Stale`.

#### Scenario: A change that moves
- **WHEN** `p.Accept("c1")` is rebased onto `"Today, The Buyer shall pay within 30 days."`
- **THEN** `c1` is `Mapped` to (11, 5) and still `Accepted`, `c2` is `Mapped` to (34, 2), and `Apply()` returns `"Today, The Purchaser shall pay within 30 days."`

#### Scenario: The person made the same edit
- **WHEN** `p` is rebased onto `"The Buyer shall pay within 45 days."`
- **THEN** `c2` is `AlreadyApplied`, and `Preview()` of the result returns `"The Purchaser shall pay within 45 days."`

#### Scenario: The same result through a different edit
- **WHEN** a proposal whose change `c2` replaces (27, 2) with `"35"` is rebased onto `"The Buyer shall pay within 35 days."` (the base's own edit is (28, 1) → `"5"`)
- **THEN** `c2` is `AlreadyApplied`

#### Scenario: The person edited inside a change
- **WHEN** `p` is rebased onto `"The Buyer shall pay within 60 days."`
- **THEN** `c2` is `Stale` with `StaleRange` (27, 2), and `Preview()` returns `"The Purchaser shall pay within 60 days."`

#### Scenario: A change set that does not match
- **WHEN** `Rebase` is given a new base and a change set whose `Apply(Base)` is a different text
- **THEN** it throws `ArgumentException`

### Requirement: Stale changes from agent edits are re-anchored
When a change in conflict has an `AnchorOrigin` and `RebaseOptions.Reanchor` is `true` (the default), rebase SHALL anchor the origin edit's `Before + Find + After` in the new base with the methods the proposal was anchored with, and accept the place only when exactly one place is found. The change SHALL then be narrowed again against the new base, its state SHALL become `Pending` (the text it applies to has changed, so an earlier decision no longer holds), and its outcome SHALL be `Reanchored` with the method used. Otherwise it SHALL be `Stale`. Unanchored edits SHALL be anchored again against the new base by the rules of edit-anchoring.

#### Scenario: A sentence the person moved
- **WHEN** a proposal over `"Payment: 30 days. Delivery: 10 days."` has the change of edit `Find` `"Payment: 30"`, `Replace` `"Payment: 45"` at (9, 2), accepted, and is rebased with the change set that deletes (0, 18) and inserts `" Payment: 30 days."` at 36
- **THEN** the change is `Reanchored` at (28, 2) with method `Exact`, and its state is `Pending`

#### Scenario: Re-anchoring off
- **WHEN** the same rebase runs with `Reanchor` `false`
- **THEN** the change is `Stale`

### Requirement: Brief ranges move with the base
Every range in the brief (`Scope`, `Protect`) and every claimed region of an intent SHALL be mapped with `ChangeSet.MapRange`. A range that is `Modified` SHALL grow to cover the base's replacement text; a range that is `Deleted` SHALL be removed and reported in `RebaseResult.RemovedBriefRanges`.

#### Scenario: Scope moves
- **WHEN** a proposal with `Scope` (20, 14) (`"within 30 days"`) is rebased onto `"Today, The Buyer shall pay within 30 days."`
- **THEN** its scope is (27, 14)

### Requirement: Merging two proposals over one base
`Proposal.Merge(Proposal other)` SHALL return a `ProposalMergeResult` with the merged `Proposal` and `Duplicates`. It SHALL throw `ArgumentException` when the base hashes differ or when change ids, intent ids or the ids of unanchored edits clash. The merged proposal SHALL have the intents and changes of both, and the union of both briefs. A change of `other` with the same range and `NewText` as a change of this proposal SHALL be left out and listed in `Duplicates`; an unanchored edit of `other` that names it in `OverlapsChangeId` SHALL name the change that is kept. Changes that overlap under the rules of review-proposal SHALL be put in one choice group (joining an existing group where one of them already is one), with a generated `ChoiceKey` (`"merge-1"`, `"merge-2"`, ...), and those whose state was `Accepted` or `Modified` SHALL be reset to `Pending`.

#### Scenario: Two agents propose different terms
- **WHEN** a proposal with `c1` and `c2` is merged with a proposal over the same base with `d1` ((4, 5) → `"Customer"`, intent `j1`) and `d2` ((35, 0) → `" Interest applies."`, intent `j2`)
- **THEN** the merged proposal has `c1`, `c2`, `d1` and `d2`, and one choice group `"merge-1"` with `c1` and `d1`

#### Scenario: The same suggestion twice
- **WHEN** both proposals contain a change (27, 2) → `"45"`
- **THEN** the merged proposal has it once, and the other is in `Duplicates`

#### Scenario: Different bases
- **WHEN** two proposals over different base texts are merged
- **THEN** it throws `ArgumentException`

#### Scenario: Unanchored edits with one id
- **WHEN** both proposals have an unanchored edit `e1`
- **THEN** it throws `ArgumentException`, because correcting one would lose the other

### Requirement: Rebase is deterministic
Rebase SHALL depend only on the proposal, the new base (or change set) and the options; it SHALL use no time limit. Cancellation SHALL throw `OperationCanceledException`. Rebasing onto the same base SHALL return an equal proposal with every change `Mapped`.

#### Scenario: Rebase onto the same text
- **WHEN** `p.Rebase(p.Base)` is called
- **THEN** every outcome is `Mapped` and the proposal equals `p`

### Requirement: A prefix for the ids of one agent
`Proposal.WithIdPrefix(string prefix)` SHALL return the proposal with `prefix` before the ids of its intents, changes and edits (unanchored edits, claims and the origins of changes) and before its choice keys, wherever they are used. It SHALL keep the decisions, the proposal's `Id` and the origins of the base. A null prefix SHALL throw `ArgumentNullException` and an empty one `ArgumentException`.

#### Scenario: Two answers on one text
- **WHEN** two proposals made with `FromEdits` both have the intent `i1` and the change `c1`, and `first.Merge(second.WithIdPrefix("b-"))` is called
- **THEN** the merged proposal has the intents `i1` and `b-i1` and the changes `c1` and `b-c1`

#### Scenario: Each agent corrects its own edit
- **WHEN** both proposals also have an unanchored edit `e3`, and the merged proposal is given a correction for `b-e3`
- **THEN** `b-e3` is anchored, and `e3` is still in `UnanchoredEdits`
