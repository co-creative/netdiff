## Why

With `add-review-app` a person can review a stored proposal, but an agent has no way to make one without a program, and a
reviewer can only take or leave what it proposed. A review is a conversation: "right idea, softer wording" should reach
the agent, and its answer should come back in the same review with the other decisions intact.

## What Changes

- **Ask for a revision** (library, experimental review API). A reviewer asks on a pending change or intent; the agent's
  answer replaces those changes and leaves every other decision alone:

  ```csharp
  proposal = proposal.RequestRevision("i2", "Softer wording", new DecisionMetadata("ann"));
  var feedback = proposal.GetRevisionFeedback();   // text for the agent, like AnchorReport.ToFeedback()
  proposal = proposal.Revise("i2", [new AgentEdit("i2", "30 days", "a reasonable period") { Before = "within " }]);
  ```

- **`netdiff mcp`**: an MCP server with four tools: `propose`, `revise`, `explain` (reasons for the differences between
  two files) and `status` (what was decided and asked). The same operations are commands, with the same JSON.
- **A proposing agent does not decide.** Nobody approves their own work, and a person decides who may approve what. The
  server in this change is for proposing agents: no tool accepts, rejects or applies, or changes a brief. `--allow-write` lets the
  server write proposal files, never documents. Without it, the tools check edits and return feedback only.
- **Who proposed is recorded.** `--as <name>` names the agent on its intents. The name comes from the person's
  configuration, never from the agent.
- **The page** gets "Ask the agent" on a change and an intent, and shows an agent's revision when it arrives.
- Documentation: `MCP.md`, and a section on revisions in the review guide.

Follow-up change, `add-agent-reviewers`: a reviewer role for a second agent. First it advises (a recommendation and comment
per intent, nothing decided); then, opt-in, it decides within limits a person sets, on changes the review report does not
flag. Agents that apply the result to the document stay out until there is a need for unattended use.

Not in this change: a host that starts agents (the person or their MCP host does that); a person's brief as a file;
merging two agents' proposals through the tool; and everything `add-review-app` leaves out.

## Capabilities

### New Capabilities

- `revision-requests`: asking for a revision of a pending change or intent, and replacing it with the answer.
- `mcp-server`: the tools `netdiff mcp` offers to agents, and what it refuses.

### Modified Capabilities

- `command-line-tool` (added by `add-review-app`): the commands `propose`, `revise` and `explain`.
- `review-app` (added by `add-review-app`): asking the agent, and showing its answer.

## Impact

- **Depends on** `add-review-app`, which is implemented and archived first.
- **Public API:** additions to the experimental review API only (DMP0001); not breaking, a 2.x minor version. The delta
  and patch text formats and the algorithms do not change; no divergence from the original.
- **Stored proposals:** `dmp.proposal/1` gets an optional list of requests. Older versions of the library ignore it, and
  drop it when they store the proposal again.
- **Dependencies:** none for the library; `ModelContextProtocol` for the tool. The library's targets, trimming and AOT
  are unchanged, and the new JSON is source-generated.
- **Docs and site:** `MCP.md`, `CLI.md`, `REVIEW.md`, `AGENT_EDITS.md`, `FOR_AGENTS.md` (and the skill), release notes.
