## MODIFIED Requirements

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
