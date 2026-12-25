## Decisions

- **D1 A review is a log of steps.** Corrections, a new base and a second agent's answer are `ReviewAction`s, like the
  decisions, with their text. `ReviewView.Compute` replays the log. Undo drops the last step, the link needs only new
  action codes (`f`, `b`, `g`), and the history and the C# program are two renderings of the same log. A step that
  cannot be applied is skipped and its reason shown.
- **D2 Whole words in the text.** The library narrows an edit to the characters that differ ("Buyer" to "Customer" is
  "Buy" to "Custom"). The tab widens the shown range to word boundaries, never into the next change. Only the display:
  positions and texts of the proposal are the library's.
- **D3 Two agents.** `FromEdits` numbers every proposal's changes `c1`, `c2`, ..., and `Merge` refuses equal ids, so
  the tab gives the second agent's intents and changes a prefix (`a2-`) through `Proposal.FromChanges`, and the C#
  program shows that. That loses its unanchored edits; the tab says how many were left out.
- **D4 The C# program is tested.** It is compiled and run by the tests, and must print the text the tab shows.
- **D5 Scenarios are data** (`ReviewScenarios.cs`): the texts, the brief, and the text each next step starts with.
  A scenario's brief is its default, so the link holds only a changed one.

Replaying is O(steps × changes); the input limit of the tab bounds it. The library's results stay immutable; the view
model is an immutable record as before.

## Risks

- [The scenarios' next steps depend on how the library anchors] → a test replays each one and states what it shows.
- [Links grow with a new base or a second answer] → they are compressed, and the page warns above 8 000 characters.
