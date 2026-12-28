Starts after `add-review-app` is archived. Test first for every task with behaviour: red, green, refactor.

## 1. Revision requests in the library

- [x] 1.1 `RequestRevision`, its `Can...` twin, withdrawing, and the list of requests (D1). Tests: the scenarios of "Ask
      for a revision" and "A decision withdraws the request"
- [x] 1.2 `Revise` (D2). Tests: the scenario of "Answer a request", atomic intents, choice groups, overlaps, unused ids
- [x] 1.3 Feedback as text and JSON. Tests: approved texts, no requests
- [x] 1.4 Carry requests through `Reanchor`, `Rebase`, `Merge` and `WithIdPrefix` (D3), with a test for each
- [x] 1.5 Store requests in `ProposalJson`. Tests: round trip, 2.1 documents load, invalid targets; the AOT smoke test

## 2. Commands

- [x] 2.1 `propose`, with the CRLF rule (D9). Tests: its scenarios, exit codes, `--force`
- [x] 2.2 `revise` (D4). Tests: a corrected edit and an answered request in one call
- [x] 2.3 `explain` (D10). Tests: an unexplained difference, a claim that did not happen
- [x] 2.4 Add requests to `show`

## 3. MCP server

- [x] 3.1 `netdiff mcp` with `--root` and `--allow-write`. Tests: paths, links, dry run, only proposal files written
- [x] 3.2 The four tools with the commands' JSON, the size limit (D11) and descriptions. Tests: each scenario of the spec,
      and one that the list of tools holds no decision
- [x] 3.3 `--as` (D13), for the server and the commands. Tests: a claimed producer is ignored, none without `--as`
- [x] 3.4 `--open` (D7). Test: the address is in no result
- [ ] 3.5 Try the whole loop with a real agent in Claude Code and in Claude Desktop; record what was changed after it
      (Claude Code: done, see "Found while building" in the design. Claude Desktop: to do)

## 4. The page

- [x] 4.1 Show the producer; ask, show and withdraw requests, in the shared components
- [x] 4.2 Show a new version as it arrives and mark what is new. Tests: a decision and a revision at the same moment

## 5. Documentation and finish

- [x] 5.1 Write `docs/MCP.md` with "Configure a host" and the limits of the guardrails; list it in `docs/site.json`
- [x] 5.2 Update `CLI.md`, `REVIEW.md`, `AGENT_EDITS.md`, `FOR_AGENTS.md` (regenerate the skill) and the release notes
- [x] 5.3 Run `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release` and `bash tools/ci-extra.sh`
