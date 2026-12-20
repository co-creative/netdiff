## Why

The documentation shows what the library does with examples that the tests compile and run, but a reader who wants to
change one has to create a project, add the package and run it. And much of 2.0 is best understood by looking:
what a word diff does that a character diff does not, how far a patch drifted and how well it matched, where a merge
conflicts, and how an agent's edits anchor in a text and turn into a proposal a person accepts change by change. The
sibling libraries (yadal, netpdf, graph, netcsv) have a browser playground on their documentation sites; this library
can have one too, in the same style.

## What Changes

- A **playground**: a Blazor WebAssembly app, `Net.Code.DiffMatchPatch.Playground` (not packed), published with the
  docs site at `https://jhgbrt.github.io/diff-match-patch/playground/`. It runs entirely in the browser: no text the
  reader types leaves the machine.
- Two **modes** (design D1); the playground opens in the Visual mode's Diff tab, and "Try it" links open the Code
  mode:
  - **Code**: as in yadal, the reader edits a C# console program; the playground compiles it in the browser with
    Roslyn against the library, shows errors and warnings at their lines after a pause in typing, and on Run (or
    Ctrl+Enter) runs it and shows what it printed. The samples are the runnable C# examples of the documentation: the
    blocks `DocumentationSnippetTests` runs.
  - **Visual**: no code, four tabs.
    - **Diff**: two texts; granularity Character, Word or Line; cleanup. Shows the diff as marked text, the
      `UnifiedDiff` model with inline changes, and the delta, patch text and unified diff text.
    - **Patch**: patches made from two texts and applied to a third, edited text. Shows the `PatchApplyResult`: per
      patch the status, expected and actual place, drift, match score and result range.
    - **Merge**: base, ours and theirs. Shows the merge regions and conflicts, and a resolution per conflict
      (ours, theirs, both, or typed text) through `MergeResult.Resolve`.
    - **Review**: a base text and an agent edit document in JSON, anchored into a `Proposal`. Shows the review report,
      lets the reader accept, reject or modify changes and intents, and shows the rendered result with provenance.
      This tab needs the `review-proposal-model` change implemented; the other tabs ship first (tasks).
- **Share links**: the address holds the mode, the tab or sample and the inputs (deflate + base64url), as in the
  sibling playgrounds.
- **Site**: a Playground tab; a "Try it" link on every runnable C# example that opens it in the playground's Code
  mode. `tools/build-site.sh` (new) publishes the playground into `_site/playground/` and builds the docs with
  `--keep playground`; `.github/workflows/pages.yml` runs it. The editor is CodeMirror 6, vendored and built by
  `tools/playground-editor/` as in yadal and netpdf.

## Capabilities

### New Capabilities

- `playground`: the browser playground on the documentation site: the Code mode with its samples, the Visual mode
  with its Diff, Patch, Merge and Review tabs, share links, the "Try it" links on the site and the editor bundle.

### Modified Capabilities

None. The documentation site has no spec; the requirements for its Playground tab and "Try it" links are in
`playground`.

## Impact

- **Public API:** none. Not a library change: no type, member or behaviour of `Net.Code.DiffMatchPatch` changes. Not
  a break, no version bump of its own; it ships with 2.0.0.
- **Delta and patch text formats:** unchanged. The playground shows them as the library writes them.
- **Divergences from the original diff-match-patch:** none; nothing in the library's behaviour changes.
- **Package, targets and dependencies:** unchanged (`netstandard2.1` and `net10.0`; `System.Collections.Immutable`
  and `System.Text.Json`). The playground is a separate, not packable project that references the library; its own
  packages (Blazor WebAssembly, Roslyn) are not dependencies of the package.
- **Experimental API:** the review types are `[Experimental("DMP0001")]`. The playground suppresses DMP0001 in its
  own build and in the compilations of the reader's code, as `DocumentationSnippetTests` does and `docs/INSTALL.md`
  tells readers to do.
- **New:** `Net.Code.DiffMatchPatch.Playground/` in `Net.Code.DiffMatchPatch.slnx`; tests in
  `Net.Code.DiffMatchPatch.Tests/Playground/` (the test project references the playground);
  `tools/build-site.sh`; `tools/playground-editor/`.
- **Site:** `Net.Code.DiffMatchPatch.Site`'s code block renderer adds the "Try it" link (it needs the site root, which
  it does not get today), `site.css` styles it; `docs/site.json` gets a Playground tab and
  `"optionalFolders": ["playground"]` (already supported by `SiteConfig`), so a site build without the playground
  still passes its link check; `pages.yml` runs the playground tests and `tools/build-site.sh`.
- **Docs:** `docs/PLAYGROUND.md` (what the playground does, its modes, share links, limits), listed in
  `docs/site.json` and `docs/README.md`; links from `README.md`, `docs/index.md` and `docs/QUICKSTART.md`; an entry
  under 2.0.0 in `docs/RELEASE_NOTES.md`.
- **Repository rules:** `AGENTS.md` and `openspec/config.yaml` gain the playground lines, as in yadal (project, publish
  script, samples are the runnable docs examples, editor bundle rebuilt with `tools/playground-editor/build.sh`).
- **Size:** measured in the spike; no figure before. Roslyn makes the download large (yadal measured about 11.5 MB
  compressed); downloaded only by people who open the playground, and the Visual mode may not need Roslyn at all
  (design D3).
- **Benchmarks:** none. The playground makes no speed claim; the library's claims stay in `docs/PERFORMANCE.md`.

## Non-goals

- A server side of any kind; every computation runs in the browser.
- Persistence beyond share links: no accounts, no saved sessions, no local storage of inputs.
- Editing or rebuilding the library in the browser; the playground uses the library as built from the same commit.
- Completion, hover or code fixes in the editor.
- Calling an LLM from the Review tab. The reader pastes or edits the agent's JSON; the samples hold agent documents.
- Stopping an endless loop in Code mode (the code runs on the page's only thread; the reader reloads).
