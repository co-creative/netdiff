## Context

`Proposal.Reanchor` corrects edits that found no place; nothing replaces a change that did find one. `AgentEditJson.Schema`
is already a tool's input schema and `AnchorReport.ToFeedbackJson()` a tool's answer. The library kit asks for an `mcp`
subcommand that offers the commands' operations with the same JSON, inside given folders, writing nothing unless allowed.
`netpdf` has the precedent for the exception made here: no MCP tool approves.

## Goals / Non-Goals

**Goals:** the agent gets precise feedback in one call; a person's decisions survive every action of the agent.

**Non-Goals:** security against an agent with a shell. It can edit the document or the proposal file directly. The rules
below stop mistakes and shortcuts, and the documentation says so.

## Decisions

- **D1 A request is not a state.** A change with a request stays `Pending`, and the request is a separate record (target,
  comment, metadata). A new `ChangeState` would break every `switch` over the states and complicate atomic intents. Any
  decision on the target withdraws its request.
- **D2 `Revise` replaces only what was asked.** It requires an open request on the target, removes the target's changes and
  anchors the new edits under the same intent. New changes get ids not used before, so that no old decision or link
  applies to them. An edit that overlaps another change becomes unanchored with reason `Overlaps`, as in `FromEdits`; the
  old changes are gone, and the feedback says what to correct. The cost is that of anchoring the new edits; the result
  is a new immutable proposal.
- **D3 `Reanchor`, `Rebase`, `Merge` and `WithIdPrefix` carry requests.** When a rebase makes the target stale, its
  request stays, because the agent's answer is then the way out.
- **D4 `revise` answers everything open.** Its edits correct unanchored edits (same edit id) and answer requests (by
  target). The agent does not need to know which library method applies.
- **D5 `propose` never replaces a review.** It fails when a proposal is stored. The person removes it, or the agent uses
  `revise`.
- **D6 Dry run without `--allow-write`.** `propose` and `explain` return the feedback and report and say that nothing was
  stored. Returning the proposal itself would send the whole document through the agent's context.
- **D7 The person's page opens from the server, on request.** With `--open`, the server opens the review in the person's
  browser after the first `propose` or `explain`, for hosts without a shell. The address is not in the tool's result, so
  the agent is not handed a page that can accept. Without `--open`, the result tells the agent to ask the person to run
  `netdiff review`.
- **D8 `status` is polled.** It returns decisions, comments, open requests and unanchored edits. Waiting inside a call was
  the alternative: reviews take minutes to days, and hosts time out.
- **D9 Edits follow the document's line endings.** When a document uses CRLF throughout, `\n` in an agent's `find`,
  `replace` and context is read as CRLF. The library does not do this itself: it works on strings as given.
- **D10 Explanations are claims.** `explain` uses `Proposal.FromText` with the agent's edits as claims. Differences no
  claim covers stay unexplained, and claims that did not happen are listed. It cannot check that a reason is honest, and
  the documentation says so.
- **D11 Document text is data.** Results put it only inside JSON, are limited to 32 KiB with an `omitted` count, and the
  tool descriptions say it is content of a file, as in `netcsv`.
- **D12 Rules per role, one role now.** The rule is "nobody approves their own work, and a person decides who may
  approve", not "only a person decides". This server has the proposing role, and has no option that lets it decide.
  `add-agent-reviewers` adds a role with its own server entry in the host, so that a host can tell the two apart; it does
  not widen this one.
- **D13 Names come from the configuration.** The protocol does not say which agent calls, and an agent can claim any name.
  `--as` sets `Intent.Producer`; a `producer` in the agent's JSON is ignored, and without `--as` the producer is empty.
  The reviewer role needs this to tell an agent's own proposals from those of others.

### Found while building

- **Ids stay used.** The JSON keeps the ids of replaced changes with their intent (`retiredChanges`), so that a later
  revision never gives one again and an edit may still name a replaced change.
- **Choice groups.** An answer without a choice key that overlaps an alternative of a replaced change takes its place in
  the group; an alternative left alone loses its key.
- **No intent.** The new changes of a change without an intent are unclaimed, as the old one was. Its edits have the id of
  the change as their `intentId`.
- **Merge** turns a request about duplicates into one on the kept changes. Asking again replaces a request.
- **Unread text is not decided.** A decision about a change or intent that was revised at the same moment is refused, not
  applied to the new version: the person has not read it. Other decisions are applied to it.
- **Asking is opt-in in the components** (`CanAsk`). The playground has no agent to answer, so it does not offer it.
- **`--open` needs `--allow-write`**: without it there is nothing to review.
- **Real agents (task 3.5).** Tried on 2026-12-28 in Claude Code with Haiku and Sonnet: propose, a comment in the page,
  status, revise; and explain with a change nobody mentioned. Claude Code gives the agent only the structured content,
  so the agent did not see the server's summary and did not say how to review. The summary is now also `message` in the
  JSON. With that, both named `netdiff review`, and both answered the comment.
  Tried on 2026-12-29 in Claude Desktop (Windows, 20.3155.2.0) by a person: two changes proposed, one accepted, a
  revision asked for the other ("21 days" instead of 30), the answer accepted and both applied. The first decision
  stayed. Nothing changed in the tool after it; `docs/MCP.md` did, since this version has no Developer page in its
  settings and lists the server under Plugins.

## Open

- An answer cannot change the description of its intent: after a revision from 14 to 21 days, the reason still says "to 14
  days", and one of the agents had to warn about it in the chat. In Claude Desktop the rationale went stale as well: the
  accepted change says 21 days, its stored reason argues for 30. Not in the specs of this change.

## Risks / Trade-offs

- [Agent and person write at the same time] → both use the locked read-change-write of `add-review-app` (D8 there), and
  the page applies a decision to the newest proposal, or says why it no longer can.
- [A revision arrives while the person reads the old text] → the page marks revised changes until they are seen.
- [Agents ignore feedback or loop] → feedback names each edit and its fix; the server keeps no hidden state.
