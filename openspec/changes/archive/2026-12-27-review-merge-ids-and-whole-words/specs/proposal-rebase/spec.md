## MODIFIED Requirements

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

## ADDED Requirements

### Requirement: A prefix for the ids of one agent
`Proposal.WithIdPrefix(string prefix)` SHALL return the proposal with `prefix` before the ids of its intents, changes and edits (unanchored edits, claims and the origins of changes) and before its choice keys, wherever they are used. It SHALL keep the decisions, the proposal's `Id` and the origins of the base. A null prefix SHALL throw `ArgumentNullException` and an empty one `ArgumentException`.

#### Scenario: Two answers on one text
- **WHEN** two proposals made with `FromEdits` both have the intent `i1` and the change `c1`, and `first.Merge(second.WithIdPrefix("b-"))` is called
- **THEN** the merged proposal has the intents `i1` and `b-i1` and the changes `c1` and `b-c1`

#### Scenario: Each agent corrects its own edit
- **WHEN** both proposals also have an unanchored edit `e3`, and the merged proposal is given a correction for `b-e3`
- **THEN** `b-e3` is anchored, and `e3` is still in `UnanchoredEdits`
