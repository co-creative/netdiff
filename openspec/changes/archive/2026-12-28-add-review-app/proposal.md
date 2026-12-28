## Why

The review API can hold an agent's changes, group them by reason and apply what a person accepts, but only a program can
use it. The playground shows the experience, on pasted text and without files. People who want to review the changes to a
file, by an agent or by a colleague, need a tool that opens that file, lets them decide by reason, and writes the result.

## What Changes

- A .NET tool, `Net.Code.DiffMatchPatch.Tool`, with the command `netdiff`:

  ```sh
  netdiff review contract.md                  # the stored proposal for contract.md
  netdiff review contract.md returned.md      # two versions: every difference is a change to decide
  netdiff show contract.md --json             # the review report, for scripts and CI
  netdiff apply contract.md                   # write what was accepted
  ```

- `netdiff review` serves a page from this machine and opens it in the browser. The page lists the reasons (intents)
  first, shows the changes in place in the text or side by side, saves each decision, and writes the document only when
  asked.
- A proposal is stored next to its document, as `contract.md.proposal.json`, in the existing `dmp.proposal/1` format.
- The playground's review components move to a shared project that the playground and the tool both use. The playground
  looks and works as before; the side-by-side view is in the tool only.
- Documentation: `CLI.md` ("The netdiff command"), with the JSON of `show` marked as subject to change while the review
  API is experimental.

Not in this change: agents that propose through the tool, MCP, and asking an agent for a revision (all in
`add-agent-review-loop`); several documents in one review; three-way merge; Word and other
non-text files; decisions from the command line; plain `diff` and `patch` commands.

## Capabilities

### New Capabilities

- `review-app`: the local page on which a person reviews a proposal by reason, and saves and applies decisions.
- `command-line-tool`: the `netdiff` command: its commands, files, exit codes and safety rules.

### Modified Capabilities

None. The playground's requirements do not change.

## Impact

- **Public API of the library:** none, not breaking; a 2.x minor version. The delta and patch text formats and the
  algorithms do not change, so there is no divergence from the original diff-match-patch.
- **Library dependencies, targets, trimming, AOT:** unchanged. The tool has its own: System.CommandLine and the ASP.NET
  Core shared framework, which comes with the .NET SDK. The tool is not trimmed and not AOT-compiled.
- **Projects:** adds the tool, its tests and the shared components project; the playground loses the code that moves.
- **Release:** a second package in `kit.json`, with the library's version number.
- **Docs and site:** `CLI.md` under Tools, `INSTALL.md`, `FOR_AGENTS.md` (and the skill made from it), release notes.
