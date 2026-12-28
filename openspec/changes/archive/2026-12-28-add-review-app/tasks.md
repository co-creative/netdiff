Test first for every task with behaviour: red, green, refactor.

## 1. Spike (throwaway, outside the repository)

- [x] 1.1 Pack a .NET tool with an interactive Blazor Server page, install it from a local feed and load the page, on
      Windows and Linux; try `net10.0` and `net11.0`
- [x] 1.2 Record the result, the target framework and how static files are packed in design D1; stop and revise the
      design if it does not work

## 2. Shared review components

- [x] 2.1 Add the components project (not packable) and move the review view model with its tests, unchanged
- [x] 2.2 Split `ReviewView` into the starting proposal and the replayed steps (D3). Tests: a view from a stored proposal
      equals the view from its JSON; undo
- [x] 2.3 Move the Review tab's markup into components, with their own stylesheet; the playground uses them
- [x] 2.4 Check the playground: its tests and `tools/playground-check` pass, share links from before still open

## 3. The tool: documents and proposals

- [x] 3.1 Add the tool and test projects, central package versions, solution and `kit.json` entries
- [x] 3.2 Read and write documents (D7, D8). Tests: byte order marks, strict UTF-8, CRLF and mixed line endings, a failed
      write leaves the old file
- [x] 3.3 Store proposals beside the document (D4, D8). Tests: two writers at once lose no decision
- [x] 3.4 `show`, with `--json`. Tests: each scenario of "Report a review", exit codes
- [x] 3.5 `apply`. Tests: each scenario of "Apply a review" and "Keep what was not changed"

## 4. The review page

- [x] 4.1 Serve the page (D9). Tests: loopback, random path, foreign `Host` and `Origin` refused, no external requests
- [x] 4.2 `review` for a stored proposal and for two files (D5). Tests: the scenarios of "Open a review"
- [x] 4.3 Reasons, unexplained group with accept and reject all, decisions saved as they are made,
      with the person's name and the time (D11)
- [x] 4.4 Side by side (D10): the rows as a view model, then the component. Tests: the scenarios of "Side by side",
      changes across lines, a change at the end without a line feed, choice groups, folding, every change in both views
- [x] 4.5 Notice a changed document, rebase, apply from the page. Tests: the scenario of "The document changed"
- [x] 4.6 Check the page in a browser: both views, keyboard use, light and dark, a document with markup in it

## 5. Documentation and finish

- [x] 5.1 Write `docs/CLI.md`, list it in `docs/site.json`; update `INSTALL.md`, `REVIEW.md` and `docs/README.md`
- [x] 5.2 Update `docs/FOR_AGENTS.md`, regenerate the skill; add the tool under `## Unreleased` in the release notes
- [x] 5.3 Add to `tools/ci-extra.sh`: pack and install the tool, run `show`, load the page
- [x] 5.4 Update `.apm/instructions/netdiff.instructions.md` and run `apm compile`
- [x] 5.5 Run `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release` and `bash tools/ci-extra.sh`
