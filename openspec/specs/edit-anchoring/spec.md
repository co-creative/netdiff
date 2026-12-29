# edit-anchoring Specification

## Purpose
TBD - created by archiving change review-proposal-model. Update Purpose after archive.

## Requirements

### Requirement: The agent edit language
`AgentEdit` SHALL be an immutable record with `Id` (optional; `"e1"`, `"e2"`, ... in input order when absent), `IntentId`, `Find` (non-empty), `Replace`, optional `Before` and `After` context, `Occurrence` and optional `ChoiceKey`. `Occurrence` SHALL be `One` (the default: `Find` must identify exactly one place), `All` (every place) or `Nth(int n)` (the n-th place, 1-based, in base order). `Before` SHALL have to end immediately before the found text and `After` SHALL have to start immediately after it. Edits SHALL contain no line numbers or offsets.

`Proposal.FromEdits(string baseText, IEnumerable<Intent> intents, IEnumerable<AgentEdit> edits, AnchorOptions? options = null, ProposalOptions? proposalOptions = null)` SHALL anchor the edits in input order and create a proposal. Each anchored place SHALL become one change of the edit's intent, with `Origin` set to an `AnchorOrigin` (edit id, method, score, matched range, occurrence). A change SHALL be narrowed to the part that differs: the tokens the matched text of `Find` and `Replace` start with and end with in common are removed from the change's range and replacement; the matched range stays in the origin. `AnchorOptions.Granularity` SHALL set the tokens: `Word` (the default), `Character` or `Line`, those of `DiffGranularity`. A change SHALL NOT reach outside the matched text of `Find`, also where that starts or ends inside a word. When the narrowed change is an insertion, its `Association` SHALL follow the anchor: `Before` (attached to the text before it) when at least one character of the matched text `Before + Find + After` precedes the insertion point, and `After` when the insertion point is the start of the matched text.

#### Scenario: A unique exact edit
- **WHEN** an edit with `Find` `"30 days"` and `Replace` `"45 days"` is anchored
- **THEN** the proposal has one change with range (27, 2) and `NewText` `"45"`, and its origin has method `Exact` and matched range (27, 7)

#### Scenario: Every occurrence
- **WHEN** an edit with `Find` `"Buyer"`, `Replace` `"Purchaser"` and `Occurrence` `All` is anchored
- **THEN** the proposal has two changes of the edit's intent, at 4 and at 40

#### Scenario: The n-th occurrence
- **WHEN** the same edit with `Occurrence` `Nth(2)` is anchored
- **THEN** the proposal has one change, at 40

#### Scenario: An insertion anchored on the text before it
- **WHEN** an edit with `Find` `"30 days"` and `Replace` `"30 calendar days"` is anchored
- **THEN** the change inserts `"calendar "` at 30 with `Association` `Before`

#### Scenario: An insertion at the start of its anchor
- **WHEN** an edit with `Find` `"days."` and `Replace` `"calendar days."` is anchored
- **THEN** the change inserts `"calendar "` at 30 with `Association` `After`

#### Scenario: Context selects the place
- **WHEN** an edit with `Find` `"Buyer"`, `Before` `"The "`, `After` `" may"` and `Replace` `"Purchaser"` is anchored
- **THEN** the proposal has one change, at 40

#### Scenario: Whole words
- **WHEN** an edit with `Find` `"Buyer"`, `Replace` `"Customer"` and `Occurrence` `Nth(1)` is anchored
- **THEN** the change has range (4, 5) and `NewText` `"Customer"`, and `Modify` with `"Client"` gives a text that starts with `"The Client shall"`

#### Scenario: Characters
- **WHEN** the same edit is anchored with `Granularity` `Character`
- **THEN** the change has range (4, 3) and `NewText` `"Custom"`

### Requirement: Edits that do not anchor stay in the proposal
An edit that cannot be anchored SHALL NOT be dropped and SHALL NOT throw. It SHALL be listed in `Proposal.UnanchoredEdits` as an `UnanchoredEdit` with the edit, a `Reason` and up to `AnchorOptions.MaxCandidates` (default 5) `Candidates`, each with a range, a 1-based line and column, and a score where there is one. Reasons SHALL be:
- `NotFound`: no place matches at any enabled method; the candidates are the closest places found by fuzzy matching, computed even when fuzzy anchoring is disabled;
- `Ambiguous`: `Occurrence` is `One` and more than one place matches at the first method that finds any; the candidates are those places;
- `OccurrenceOutOfRange`: `Nth(n)` with fewer than n places;
- `Overlaps`: the edit anchors where an earlier anchored change of another intent already is, without a common `ChoiceKey`; the candidate is that place and the reason names the other change;
- `UnknownIntent`: `IntentId` names no intent.

#### Scenario: Ambiguous
- **WHEN** an edit with `Find` `"Buyer"` and `Occurrence` `One` is anchored
- **THEN** the proposal has no change for it, and one unanchored edit with reason `Ambiguous` and candidates at 4 (line 1, column 5) and 40 (line 1, column 41)

#### Scenario: Not found
- **WHEN** an edit with `Find` `"Seller"` is anchored with default options
- **THEN** it is unanchored with reason `NotFound`

#### Scenario: Overlapping edits
- **WHEN** edit `e1` (intent `i1`) replaces `"pay within 30"` with `"pay within 45"` and edit `e2` (intent `i2`) replaces `"30 days"` with `"45 days"`, in that order
- **THEN** `e1` is anchored and `e2` is unanchored with reason `Overlaps`, naming the change of `e1`

### Requirement: The anchoring ladder
Each edit SHALL be anchored with the first method that finds a place, in this order, and the method SHALL be recorded:
1. `Exact`: `Before + Find + After` occurs verbatim (ordinal comparison);
2. `WhitespaceNormalized` (when `AnchorOptions.AllowWhitespaceNormalization`, default `true`): it occurs when every run of white space, line breaks included, in both texts is treated as one space; the matched range is the corresponding range of the base;
3. `Fuzzy` (only when `AnchorOptions.AllowFuzzy`, default `false`): the best place found by Bitap matching (`Match.Find`) of `Before + Find + After` with `AnchorOptions.MatchThreshold` (default 0.5) and a match distance of `int.MaxValue`, so that the place in the text does not affect the score (the score is then the share of errors). Bitap returns one place per search, so the candidates SHALL be collected by searching the whole base, then the text before and the text after each place found, until no place within the threshold remains; `Occurrence` then applies to the candidates in base order, as for the other methods. The score of each place is recorded. Patterns longer than 32 characters are matched on their first 32 characters and accepted only when the edit distance between the whole pattern and the matched text is at most `MatchThreshold` times the pattern length (divergence V10).

A later method SHALL NOT be tried when an earlier one finds any place, so an exact place is never passed over for a fuzzy one. `Replace` SHALL be inserted as given at every method.

#### Scenario: Whitespace-normalised anchor
- **WHEN** the base is `"The Buyer shall pay\nwithin 30 days."` and an edit with `Find` `"pay within 30"` is anchored
- **THEN** it is anchored with method `WhitespaceNormalized` and matched range (16, 13)

#### Scenario: Fuzzy is opt-in
- **WHEN** an edit with `Find` `"within 31 days"` is anchored on the example base with default options, and again with `AllowFuzzy` `true`
- **THEN** the first is unanchored with reason `NotFound` and a candidate at 20; the second is anchored with method `Fuzzy` at 20 and a score greater than 0

#### Scenario: Exact wins over fuzzy
- **WHEN** an edit with `Find` `"30 days"` is anchored with `AllowFuzzy` `true`
- **THEN** it is anchored with method `Exact`

### Requirement: Feedback to the agent and re-anchoring
`Proposal.AnchorReport` SHALL list every unanchored edit and every change anchored with a method other than `Exact`. `AnchorReport.ToFeedback()` SHALL render the unanchored edits as plain text an agent can act on: for each, the edit id, the reason, the candidates with line, column and a quote of up to 40 characters of the base around them, and what would resolve it (add `Before` or `After` context, or use `Occurrence` for `Ambiguous`; check the text for `NotFound`). It SHALL return an empty string when every edit anchored exactly. `Proposal.Reanchor(IEnumerable<AgentEdit> corrected)` SHALL replace unanchored edits with corrected edits of the same id and anchor them by the same rules; an id that is not unanchored SHALL throw `ArgumentException`.

#### Scenario: Feedback for an ambiguous edit
- **WHEN** `ToFeedback()` is called after the ambiguous `"Buyer"` edit `e1`
- **THEN** the text names `e1`, says it is ambiguous with 2 matches, gives line 1 column 5 and line 1 column 41, and suggests context or an occurrence

#### Scenario: Repair loop
- **WHEN** `p.Reanchor([e1 with After = " shall"])` is called on that proposal
- **THEN** `e1` is no longer unanchored, the proposal has a change at 4, and `ToFeedback()` returns an empty string

### Requirement: Hybrid input checks the agent's claims against its text
`Proposal.FromText(string baseText, string target, IEnumerable<Intent> intents, IEnumerable<AgentEdit> claims, HybridOptions? options = null)` SHALL diff the base and the target at `HybridOptions.Granularity` (default `Word`), turn each diff change into a proposed change, and assign it to the intent of a claim when the claim anchors in the base to a range that overlaps or touches the change and the target contains the claim's `Replace` at the change's place. Changes not assigned SHALL have no intent and be listed in `Proposal.Unclaimed`. Claims that anchor but whose replacement does not appear in the target, and claims that do not anchor, SHALL be listed in `Proposal.UnrealisedClaims`. Rendering the proposal with every change accepted SHALL give `target`.

#### Scenario: An unclaimed change
- **WHEN** the base is `"The Buyer shall pay within 30 days."`, the target is `"The Purchaser shall pay within 45 days!"`, and the claims are `"Buyer"` → `"Purchaser"` (intent `i1`) and `"30"` → `"45"` (intent `i2`)
- **THEN** the proposal has three changes; those at 4 and 27 belong to `i1` and `i2`; the change of `"."` to `"!"` has no intent and is the one entry in `Unclaimed`; `UnrealisedClaims` is empty

#### Scenario: An unrealised claim
- **WHEN** the same texts are used with the claim `"30"` → `"60"` for `i2`
- **THEN** that claim is in `UnrealisedClaims`, and the change of `"30"` to `"45"` is in `Unclaimed`

### Requirement: Intents claim the regions they touch
`Intent.Within` SHALL be an optional list of `RegionAnchor`s (`Find`, optional `Before` and `After`, `Occurrence`), anchored in the base by the same ladder as edits. The anchored ranges SHALL be the intent's *claimed regions*, available from `Proposal.GetIntentRegions(intentId)`. When an intent has claimed regions, every change of the intent SHALL lie inside one of them (an insertion at a region's start or end counts as inside); a change that does not SHALL be reported as `OutsideIntentRegion` in the review report (review-brief). A region anchor that does not anchor SHALL be reported as `UnanchoredRegion`, with its reason and candidates as for edits, and SHALL claim nothing. An intent without `Within` claims no regions and is not checked.

#### Scenario: A change inside its intent's region
- **WHEN** intent `i2` has `Within` `[ "within 30 days" ]` and its edit replaces `"30"` with `"45"`
- **THEN** the region of `i2` is (20, 14), and the review report has no `OutsideIntentRegion` item

#### Scenario: A change outside its intent's region
- **WHEN** the same intent `i2` also has an edit with `Find` `"Buyer may"` and `Replace` `"Purchaser may"`
- **THEN** the review report has an `OutsideIntentRegion` item for the change at 40

#### Scenario: A region that does not anchor
- **WHEN** an intent has `Within` `[ "Section 4" ]`
- **THEN** the review report has an `UnanchoredRegion` item for that intent, and its changes are not checked against a region

### Requirement: Public fuzzy match
`Match.Find(string text, string pattern, int expectedLocation, MatchSettings? settings = null)` SHALL return the original's `match_main` location as a `MatchResult?` with `Index` and `Score`, or `null` when there is no match. `Score` SHALL be the Bitap score of the chosen location (0 for an exact match at the expected location). Patterns longer than 32 characters SHALL throw `ArgumentException`, as in the original.

#### Scenario: Exact match
- **WHEN** `Match.Find("abcdef", "de", 3)` is called
- **THEN** it returns `Index` 3 and `Score` 0

#### Scenario: The original's fuzzy example
- **WHEN** `Match.Find("I am the very model of a modern major general.", " that berry ", 5, new MatchSettings(0.7f, 1000))` is called
- **THEN** it returns `Index` 4 and a `Score` greater than 0 and at most 0.7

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
