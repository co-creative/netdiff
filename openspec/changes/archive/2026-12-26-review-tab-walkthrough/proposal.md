## Why

The Review tab does not show what the review API is for. It opens on a recorded agent answer with one trivial change;
the sample list repeats one instruction per recorded model; the text shows what is inserted but not what is deleted;
the report, the changes and the feedback are three separate views; and everything after the first round (correcting
edits, a base that changes, a second agent, storing a review) can only be reached by writing code. The agent's document
is not even visible: `js/editor.js` uses `json` without importing it, so that editor never loads.

## What Changes

- The tab opens on a **scenario**: a short services agreement and an agent's answer. Five scenarios each show one
  possibility: deciding, correcting, a text that changed, two agents, and a brief. The recorded agent answers stay, in
  a list of their own.
- The text shows the changes **in place**, deletions and insertions, whole words. Clicking a change selects its card.
- One **review panel** next to it: progress, what needs attention in plain words, and the intents with their decisions.
- **Next steps**: send the agent's corrections (`Reanchor`), change the text (`Rebase`), add a second agent's answer
  (`Merge`). Each is prefilled by the scenario, can be edited, and is a step of the review like a decision.
- A **history** of the steps with undo, in the share link.
- Views of the **result**, the **C#** program that does the same (opens in the Code mode) and the stored **JSON**.
- Fix: the agent's document is shown and can be edited.

## Capabilities

### Modified Capabilities

- `playground`: the Review tab and the share links.

## Impact

- **Public API, formats, package, dependencies:** none; nothing in `Net.Code.DiffMatchPatch` changes. No divergence
  from the original diff-match-patch.
- **Docs and site:** `docs/PLAYGROUND.md`, `docs/RELEASE_NOTES.md`; the check in `tools/playground-check`.
- **Share links:** links to a named sample or to own texts keep working. A link to the Review tab without a sample name
  opened the first recorded answer and now opens the first scenario.

## Non-goals

`Proposal.FromText`, custom invariants and attributed bases in the Visual mode (the Code mode has examples); calling a
model; changes to the review API.
