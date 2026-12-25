## MODIFIED Requirements

### Requirement: Review tab
The Review tab SHALL read a base text and an agent edit document in JSON with `AgentEditJson.Parse`, anchor the edits
with `Proposal.FromEdits` and the anchor options the reader sets, and show: the parse errors with their JSON path; the
text with each change in place, its deleted and inserted text widened to whole words; the items of `Proposal.Review()`
that need attention, before the changes; the changes grouped by intent with their state; and the text as decided, with
each span marked by its origin. The reader SHALL be able to accept, reject, modify and reopen changes and intents, split
an atomic intent, and choose in choice groups; an action SHALL be enabled only when the library's corresponding check
allows it, and a refused action SHALL show the library's reason.

#### Scenario: Unanchored edit
- **WHEN** the agent document has an edit whose `Find` occurs twice in the base and has no `Occurrence`
- **THEN** the tab lists it among the items that need attention, ahead of the changes, and the feedback text names its
  id and both places

#### Scenario: Accept an atomic intent
- **WHEN** an intent is `Atomic` and the reader tries to accept one of its changes alone
- **THEN** the action is refused with the library's reason, accepting the intent accepts all its changes, and after
  Split the change can be accepted alone

#### Scenario: Whole words
- **WHEN** an edit replaces `Buyer` by `Customer`
- **THEN** the text shows `Buyer` deleted and `Customer` inserted

#### Scenario: Provenance
- **WHEN** the reader accepts change `c1` and shows the result
- **THEN** the text that came from `c1` is marked with `c1` and its intent, and the rest is marked as base

#### Scenario: Invalid JSON
- **WHEN** the agent document is not JSON
- **THEN** the tab shows the parse error and no proposal, and the page stays usable

#### Scenario: The agent's document is shown
- **WHEN** the reader opens the input view
- **THEN** the base text and the agent's JSON are each shown in an editor

## ADDED Requirements

### Requirement: Review scenarios
The Review tab SHALL open on a scenario and SHALL offer scenarios that show: deciding on changes, correcting edits that
did not anchor, a base that changed, the proposals of two agents, and a brief. The agent-edit corpus cases SHALL be
offered as samples in a list of their own.

#### Scenario: Open the tab
- **WHEN** the reader opens the Review tab without parameters
- **THEN** it shows the first scenario, with an atomic intent, an intent that requires it, and a choice

### Requirement: Later rounds of a review
The Review tab SHALL let the reader send corrected edits (`Proposal.Reanchor`), replace the base (`Proposal.Rebase`) and
add a second agent's document (`Proposal.Merge`), prefilled where the scenario has a text for it. Each SHALL be a step of
the review, after which the decisions the library keeps are kept, and the tab SHALL say what the step did. The tab SHALL
list the steps in order and undo the last one. A step the library refuses SHALL show the reason and change nothing.

#### Scenario: Corrected edits
- **WHEN** the reader sends the correction of the scenario with edits that did not anchor
- **THEN** no edit is unanchored, and the corrected changes are pending

#### Scenario: The base changed
- **WHEN** the reader applies the changed text of its scenario
- **THEN** the tab says which changes moved, which the text already has and which are stale

#### Scenario: Two agents
- **WHEN** the reader adds the second agent's answer of its scenario
- **THEN** a change both propose is there once, and changes that overlap are a choice

### Requirement: The review as code
The Review tab SHALL show the C# program that performs the shown review, with a link that opens it in the Code mode, and
the stored form of the proposal (`ProposalJson.Serialize`).

#### Scenario: Same result
- **WHEN** the program of any scenario, with its decisions and steps, is run
- **THEN** it prints the text the tab shows as the result
