## ADDED Requirements

Examples in this capability use the base text `"The Buyer shall pay within 30 days."` (35 characters; `"Buyer"` is at 4, length 5; `"30"` is at 27, length 2), and these changes unless a scenario says otherwise:
- `c1`: intent `i1`, range (4, 5), replacement `"Purchaser"`;
- `c2`: intent `i2`, range (27, 2), replacement `"45"`.

### Requirement: A proposal is an immutable set of changes over a stored base
`Proposal` SHALL be an immutable, sealed type in the namespace `Net.Code.DiffMatchPatch.Review` with `Id`, `Base` (the base text), `BaseHash` (lowercase hex SHA-256 of the base text's UTF-8 bytes), `Brief`, `Intents`, `Changes`, `ChoiceGroups` and `UnanchoredEdits`. `Proposal.FromChanges(string baseText, IEnumerable<Intent> intents, IEnumerable<ProposedChange> changes, ProposalOptions? options = null)` SHALL create a proposal whose changes are all `Pending`. A `ProposedChange` SHALL carry `Id`, `IntentId` (or `null`), `Start`, `Length`, `NewText`, `Association` (for insertions; see the change-set capability), an optional `ChoiceKey` and an optional `Origin`. Every operation that changes a proposal SHALL return a new proposal and leave the original unchanged. Every review type SHALL be marked `[Experimental("DMP0001")]`.

#### Scenario: Create a proposal
- **WHEN** `Proposal.FromChanges(base, [i1, i2], [c1, c2])` is called
- **THEN** it has two changes, both `Pending`, ordered by `Start`, and `BaseHash` is the SHA-256 of the base

#### Scenario: Decisions do not change the original
- **WHEN** `p2 = p.Accept("c1")` is called
- **THEN** `c1` is `Accepted` in `p2` and still `Pending` in `p`

#### Scenario: Ids are unique
- **WHEN** `Proposal.FromChanges` is given two changes with the id `"c1"`, or two intents with the same id, or a change whose `IntentId` names no intent
- **THEN** it throws `ArgumentException`

### Requirement: Changes do not overlap, except inside a choice group
Two changes SHALL NOT overlap: their ranges SHALL share no base character, and an insertion SHALL NOT lie strictly inside another change's range. Two insertions at the same offset SHALL NOT both exist, because their order would be undefined. Changes with the same `ChoiceKey` form a `ChoiceGroup` and MAY overlap each other; a choice group SHALL have at least two changes. `FromChanges` SHALL throw `ArgumentException` for overlapping changes outside a choice group. Changes that touch SHALL be allowed; at the same `Start`, an insertion is applied before a non-empty change.

#### Scenario: Overlapping changes are rejected
- **WHEN** `Proposal.FromChanges` is given `c1` and a change `c5` with range (6, 5) and no `ChoiceKey`
- **THEN** it throws `ArgumentException`

#### Scenario: Two insertions at one offset are rejected
- **WHEN** `Proposal.FromChanges` is given two insertions at offset 4 without a common `ChoiceKey`
- **THEN** it throws `ArgumentException`

#### Scenario: Alternatives form a choice group
- **WHEN** `Proposal.FromChanges` is given `c1` and `c4` (range (4, 5), replacement `"Customer"`), both with `ChoiceKey` `"party"`
- **THEN** it creates one choice group `"party"` with changes `c1` and `c4`

#### Scenario: An insertion next to a replacement
- **WHEN** the base is `"abc"`, change `x` inserts `"X"` at 1 and change `y` replaces (1, 1) with `"Y"`, and both are accepted
- **THEN** `Apply()` returns `"aXYc"`

### Requirement: Change states
A change's `State` SHALL be one of `Pending`, `Accepted`, `Modified` (accepted with a replacement the reviewer wrote, `NewText` replaced and the agent's replacement kept as `ProposedText`), `Rejected`, `Superseded` (another change of its choice group was chosen), `Stale` (set only by rebase; see proposal-rebase) and `AlreadyApplied` (set only by rebase). The decision methods SHALL be:
- `Accept(changeId)`, `Reject(changeId)`, `Modify(changeId, string newText)` and `Reopen(changeId)` (back to `Pending`) for single changes;
- `AcceptIntent(intentId)`, `RejectIntent(intentId)` and `ReopenIntent(intentId)` for all changes of an intent;
- `Choose(changeId)` for a change in a choice group: it accepts that change and makes the other changes of its group `Superseded`. `Reopen` of the chosen change SHALL reopen the whole group.

Each decision method SHALL take an optional `DecisionMetadata` (see review-provenance) and store it on the changes it decides. These rules SHALL hold, each violation throwing `InvalidOperationException`:
- `Accept`, `Modify` and `Choose` refuse a `Stale`, `AlreadyApplied` or `Superseded` change; `Reject` is allowed for a `Stale` change.
- `Accept` refuses a change in a choice group (`Choose` is the operation); `Reject` of a change in a choice group is allowed.
- `AcceptIntent` accepts every `Pending` change of the intent, and refuses while the intent has a `Stale` change or a change in a choice group where nothing is chosen: the reviewer resolves those first.
- `RejectIntent` rejects every `Pending`, `Accepted`, `Modified` and `Stale` change of the intent and leaves `Superseded` and `AlreadyApplied` changes as they are.

| Change state | `Accept` | `Reject` | `Modify` | `Choose` | `Reopen` | Rendered |
|---|---|---|---|---|---|---|
| `Pending` | yes (not in a group) | yes | yes | yes (in a group) | no-op | with `AsProposed` (not in an undecided group) |
| `Accepted` | no-op | yes | yes | no-op | yes | always |
| `Modified` | no-op | yes | yes | no-op | yes | always |
| `Rejected` | yes (not in a group) | no-op | yes | yes (in a group) | yes | never |
| `Superseded` | no | no | no | yes (switches the choice) | via the chosen change | never |
| `Stale` | no | yes | no | no | no | never |
| `AlreadyApplied` | no | no | no | no | no | never (already in the base) |

Cohesion and dependencies (next requirements) restrict these further.

#### Scenario: Accept and reopen
- **WHEN** `p.Accept("c1").Reopen("c1")` is called
- **THEN** `c1` is `Pending`

#### Scenario: Modify a suggestion
- **WHEN** `p.Modify("c2", "60")` is called
- **THEN** `c2` is `Modified` with `NewText` `"60"` and `ProposedText` `"45"`, and `Apply()` returns `"The Buyer shall pay within 60 days."`

#### Scenario: Choose an alternative
- **WHEN** a proposal with choice group `"party"` (`c1` of intent `i1`, `c4` of intent `i3`) calls `Choose("c4")`
- **THEN** `c4` is `Accepted` and `c1` is `Superseded`

#### Scenario: Accepting one alternative directly is refused
- **WHEN** the same proposal calls `Accept("c4")`
- **THEN** it throws `InvalidOperationException`, because accepting one change of a choice group must reject the others and `Choose` says so

### Requirement: Decisions can be checked before they are made
For every decision method there SHALL be a `Can...` method (`CanAccept`, `CanReject`, `CanModify`, `CanReopen`, `CanChoose`, `CanAcceptIntent`, `CanRejectIntent`, `CanReopenIntent`, `CanSplit`) that returns `false` with the reason, in the same words as the exception, exactly when the decision method would throw `InvalidOperationException`.

#### Scenario: Ask before accepting
- **WHEN** `p.CanAccept("c4", out string? reason)` is called for a change in a choice group
- **THEN** it returns `false` and `reason` says to use `Choose`

### Requirement: Intents carry cohesion and dependencies
An `Intent` SHALL have `Id`, `Description`, an optional `Rationale`, `Cohesion` (`Atomic` or `Divisible`, default `Atomic`), `Requires` (ids of other intents) and an optional `Producer` (an opaque string naming the agent). The intents' `Requires` relation SHALL be acyclic; `FromChanges` SHALL throw `ArgumentException` for a cycle or an unknown id.
- For an `Atomic` intent with more than one change, `Accept`, `Reject` and `Reopen` on one of its changes SHALL throw `InvalidOperationException`; the intent methods decide it. `Modify` SHALL be allowed on a change of an atomic intent only when that change is already `Accepted` or `Modified` (the reviewer tweaks one place of a whole that was accepted). An intent with one change behaves the same whatever its cohesion. `Split(intentId)` SHALL make the intent `Divisible` and record that the reviewer split it (`Intent.SplitBy` holds the decision metadata).
- `Choose` SHALL throw `InvalidOperationException` when it would make a change `Superseded` whose intent is `Atomic` and has other changes that are not `Rejected` or `Superseded`: superseding one place of an atomic intent would split it. The reviewer rejects or splits that intent first.
- Accepting a change of an intent SHALL throw `InvalidOperationException` when an intent it requires has a status other than `Accepted` or `Partial`. Rejecting, reopening or splitting a required intent SHALL throw `InvalidOperationException` while an intent that requires it has accepted changes.

#### Scenario: Atomic intent decided as a whole
- **WHEN** intent `i1` is `Atomic` with changes `c1` and `c3` (range (35, 0), inserting `" Interest applies."`), and `p.Accept("c1")` is called
- **THEN** it throws `InvalidOperationException`, and `p.AcceptIntent("i1")` accepts both

#### Scenario: Split an atomic intent
- **WHEN** `p.Split("i1").Accept("c1")` is called on the same proposal
- **THEN** `c1` is `Accepted`, `c3` is `Pending`, `i1` is `Divisible` with `SplitBy` set, and `i1`'s status is `Partial`

#### Scenario: A dependency must be accepted first
- **WHEN** `i1` requires `i2`, and `p.AcceptIntent("i1")` is called while `i2` is pending
- **THEN** it throws `InvalidOperationException`, and `p.AcceptIntent("i2").AcceptIntent("i1")` succeeds

#### Scenario: A required intent cannot be withdrawn under an accepted dependant
- **WHEN** `i1` requires `i2`, both are accepted, and `RejectIntent("i2")` is called
- **THEN** it throws `InvalidOperationException`

### Requirement: Intent status is derived
`Proposal.GetIntentStatus(intentId)` SHALL be derived from the intent's changes and dependencies, never set. `Superseded` changes SHALL be left out (a choice made elsewhere does not make an intent partial), and `Stale` changes SHALL count as pending (they still need a decision). Then, in this order:
1. `Blocked` when an intent it requires is `Rejected`, `Blocked` or `Superseded`;
2. `Superseded` when no change is left;
3. `Accepted` when every change is `Accepted`, `Modified` or `AlreadyApplied`;
4. `Rejected` when every change is `Rejected`;
5. `Pending` when every change is `Pending` or `Stale`;
6. `Partial` otherwise.

#### Scenario: A stale change keeps an intent partial
- **WHEN** intent `i1` has 13 accepted changes and one `Stale` change after a rebase
- **THEN** its status is `Partial`, `AcceptIntent("i1")` throws `InvalidOperationException`, and after `Reject` of the stale change the status is still `Partial`

#### Scenario: Choosing an intent's alternative
- **WHEN** intent `i3` has one change `c4` in the choice group `"party"`, and `Choose("c4")` is called
- **THEN** the status of `i3` is `Accepted`, and the status of `i1` (whose only change `c1` is now `Superseded`) is `Superseded`

#### Scenario: Blocked by a rejected dependency
- **WHEN** `i1` requires `i2` and `p.RejectIntent("i2")` is called
- **THEN** the status of `i1` is `Blocked`, and accepting `i1` throws `InvalidOperationException`

### Requirement: Rendering projects base plus decisions
`Proposal.Render(PendingPolicy policy)` SHALL return an `AttributedText` (see review-provenance) for the base with these changes applied: `Accepted` and `Modified` changes always; `Pending` changes only when `policy` is `AsProposed`, except changes in a choice group with no chosen change, which SHALL render as the base; never `Rejected`, `Superseded`, `Stale` or `AlreadyApplied` changes. `Apply()` SHALL return `Render(PendingPolicy.AsBase).Text` and `Preview()` SHALL return `Render(PendingPolicy.AsProposed).Text`. Rendering SHALL build the result text once.

#### Scenario: Apply and preview
- **WHEN** `p.Accept("c1")` is rendered
- **THEN** `Apply()` returns `"The Purchaser shall pay within 30 days."` and `Preview()` returns `"The Purchaser shall pay within 45 days."`

#### Scenario: Nothing decided
- **WHEN** a proposal with only pending changes is rendered
- **THEN** `Apply()` returns the base

#### Scenario: An undecided choice group
- **WHEN** a proposal with the pending choice group `"party"` is previewed
- **THEN** `"Buyer"` is unchanged in the preview

### Requirement: Proposals are safe to share
`Proposal` and every type it exposes SHALL be immutable and safe to share between threads. Ids SHALL be ordinal strings. A proposal created without ids SHALL get deterministic ids: `Proposal.Id` from `ProposalOptions.Id` or a new `Guid` in `"N"` format, change ids `"c1"`, `"c2"`, ... in base order, intent ids as given.

#### Scenario: Deterministic change ids
- **WHEN** two proposals are created from the same edits with the same `ProposalOptions.Id`
- **THEN** they are equal, change ids included
