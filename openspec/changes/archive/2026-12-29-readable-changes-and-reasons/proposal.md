## Why

A person who tried the loop of `add-agent-review-loop` in Claude Desktop met two problems:

- **A rewritten sentence is unreadable.** Comparing two files gives the smallest word diff, which keeps every word the
  versions share by chance. "in any country in which it or its subcontractors operate" → "only in the European Economic
  Area" became five changes, such as "its" → "European". Nobody can decide on those one by one.
- **A reason goes out of date.** After a revision from 30 to 21 days, the accepted change says 21, and its stored reason
  still argues for 30. The record of the review then explains something that was not agreed.

## What Changes

- **Readable changes.** `Proposal.FromText` joins neighbouring word changes when little unchanged text is between them, so
  the sentence above is one change. It never joins:
  - across a line break, so each clause, list item and table row stays a decision of its own;
  - changes with different reasons, or one with a reason and one without, so that nothing unexplained is hidden.

  This is the default, and `new HybridOptions { JoinChanges = false }` gives the smallest changes. It improves
  `netdiff explain`, the MCP tool `explain`, and `netdiff review` with two files.
- **An answer can bring a new reason:**

  ```csharp
  proposal = proposal.Revise("i2", edits, new RevisedReason("Extend the payment term from 14 to 21 days")
  {
      Rationale = "21 days is what the reviewer asked for.",
  });
  ```

  The earlier reason is kept with the intent. A reason under which something was already decided cannot be changed.
- **`revise` asks for the reason.** An agent that answers a request must send the reason with it, new or the same, because
  the agents we tried did not think of it themselves.
- **The page** marks a changed reason as new and shows the earlier one.

Not in this change: the edits an agent sends with `propose` (they are not compared, so they do not fall apart); a setting
on the page to switch between smallest and readable changes; joining changes in a proposal that is already stored; and
changing a reason without a revision.

## Capabilities

### Modified Capabilities

- `edit-anchoring`: `FromText` joins neighbouring changes.
- `revision-requests` (added by `add-agent-review-loop`): an answer can replace the reason.
- `mcp-server` and `command-line-tool` (the parts added by `add-agent-review-loop`): `revise` takes the reason.
- `review-app`: a changed reason is shown.

## Impact

- **Depends on** `add-agent-review-loop`, which is implemented and is archived first.
- **Public API:** only the experimental review API (DMP0001), so a 2.x minor version. `HybridOptions.JoinChanges`,
  `RevisedReason` and `Intent.EarlierReasons` are new, and `Revise` (not released yet) gets an optional parameter.
  **Different result for the same input:** `FromText` gives fewer, larger changes by default. It is released since 2.0.0, so the
  release notes say how to get the old result.
- **Tool:** `revise` refuses an answer without a reason. The command and the MCP server are not released yet.
- **Stored proposals:** `dmp.proposal/1` gets an optional list of earlier reasons per intent. Older versions ignore it.
- **Not affected:** `Diff.Compute` and its cleanups, the delta and patch text formats, and the behaviour shared with the
  original diff-match-patch. No new dependency; targets, trimming and AOT stay as they are.
- **Docs:** `AGENT_EDITS.md`, `REVIEW.md`, `CLI.md`, `MCP.md`, `FOR_AGENTS.md` (and the skill), release notes.
