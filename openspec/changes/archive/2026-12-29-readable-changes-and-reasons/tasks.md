Starts after `add-agent-review-loop` is archived. Test first for every task with behaviour.

## 1. Readable changes

- [x] 1.1 `HybridOptions.JoinChanges` and the join in `FromText` (D1–D4). Tests: each scenario of the spec; a property test
      that rendering gives the target and that no claim changes; ideographs, CRLF, insertions and deletions
- [x] 1.2 `explain` and `netdiff review` with two files. Tests: the returned agreement of the trial, as a test file

## 2. Reasons

- [x] 2.1 `RevisedReason`, `Intent.EarlierReasons` and the parameter of `Revise` (D5–D7). Tests: each scenario of the spec
- [x] 2.2 JSON, `Rebase`, `Merge`, `WithIdPrefix`. Tests: round trip, a proposal stored by 2.1.0, the AOT smoke test
- [x] 2.3 `revise` with intents, in the command and the MCP server, and their descriptions (D8). Tests: forgotten, new, same
      and refused reasons; the producer
- [x] 2.4 `show` lists earlier reasons. Test: text and JSON
- [x] 2.5 The page: mark a new reason, show the earlier one, refuse a decision at the same moment (D9). Tests: the session;
      `tools/review-check`

## 3. Finish

- [x] 3.1 `AGENT_EDITS.md`, `REVIEW.md`, `CLI.md`, `MCP.md`, `FOR_AGENTS.md` and the skill, `docs/RELEASE_NOTES.md` (with how
      to get the old result of `FromText`)
- [x] 3.2 Try both scenarios of the trial again with an agent in Claude Desktop; record what was changed after it
- [x] 3.3 `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release` and `bash tools/ci-extra.sh`
