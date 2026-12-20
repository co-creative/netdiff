## Context

Four sibling repositories have a browser playground on their documentation site, all Blazor WebAssembly apps with the
same shape: yadal (`Net.Code.ADONet.Playground`, change `browser-playground`: Roslyn in the browser running the docs'
C# examples, "Try it" links on the site), netpdf (`Net.Code.Pdf.Playground`: relative base href,
`tools/build-site.sh`, CodeMirror 6 vendored by `tools/playground-editor/`), graph (`src/Net.Code.Graph.Playground`:
a domain UI without code, share links) and netcsv (change `add-playground`: a domain UI with a sheet). This change
follows them so the five look and work alike. yadal is the closest reference: `DocumentationSnippetTests` here is
nearly the same as yadal's, and the Code mode is yadal's playground without SQLite.

What this repository already has: the site builder takes `--keep <folder>` (`Program.cs`) and `SiteConfig` has
`OptionalFolders`, so the link check can accept links into a folder that only exists after publishing.
`SiteCodeBlockRenderer` writes a language label and a copy button but has no site root and no "Try it" link.
`pages.yml` runs the snippet tests and the site build directly; there is no `tools/` folder. The 2.0 foundations
(`diff-granularity`, `structured-patch-apply`, `change-set`, `three-way-merge`, `diff-render-model`) are in
`openspec/specs/`. The review layer (`review-proposal-model`: `Proposal`, intents, decisions, `Proposal.FromEdits`,
`Review()`, `Render`, `AgentEditJson`) is being implemented and is `[Experimental("DMP0001")]`. The agent-edit corpus
(`Net.Code.DiffMatchPatch.Tests/Corpus/AgentEdits/`, review-proposal-model task 4.8) holds real agent edit attempts
with base texts, Apache-2.0.

## Goals / Non-Goals

**Goals:** let a reader of the docs run and change every runnable example without installing anything; show what
diffs, patches, merges and review proposals look like for texts the reader types; share any state by link; build and
deploy with the docs site; no server.

**Non-Goals:** a server side; persistence beyond share links; editing the library in the browser; completion or
code fixes; calling an LLM; cancelling a running program in Code mode.

## Spike

Done first (tasks 1.x), on 20 December 2026: .NET SDK 11.0.100, Microsoft.CodeAnalysis.CSharp 5.0.0, Chrome headless,
the site served under `/diff-match-patch/` with gzip as GitHub Pages serves it (`tools/playground-check/serve.mjs`).

- **Code mode works.** The QUICKSTART example compiles (about 0.7 s on first compile in the browser) and prints the
  output its page states. Every sample compiles with the embedded references and prints its page's output
  (`SnippetCompilerTests`, which uses the same compiler and reference set as the browser).
- **Lazy loading works with trimming (D3 holds).** `LazyAssemblyLoader` loads Roslyn and the compiler assembly when
  the Code mode opens, without a router. The Visual mode loads none of them. Three framework assemblies that only
  Roslyn uses (`System.Reflection.Metadata`, `System.Text.Encoding.CodePages`, `System.Private.Xml`) are lazy too;
  that took the first load from 5.37 MB to 4.59 MB.
- **Size**, trimmed, published 26 MB in all; transferred compressed: the Visual mode **4.59 MB** in 79 requests, and
  opening the Code mode adds **4.98 MB**. The largest pieces are `System.Private.CoreLib` (1.6 MB compressed) and the
  runtime (1.2 MB) on the first load, `Microsoft.CodeAnalysis.CSharp` on the second.
- **No workload.** Publishing works on a machine without `wasm-tools`: nothing native is linked.
- **Response time (D7).** Timed in the published playground (the Code mode runs on the same WebAssembly runtime
  and thread as the Visual mode), prose-like text with about one word in 40 changed, time limit 2 s:

  | Characters | Character diff | Word diff | Unified view | Patch and apply | Merge |
  |---:|---:|---:|---:|---:|---:|
  | 50,000 | 19 ms | 22 ms | 14 ms | 39 ms | 8 ms |
  | 100,000 | 11 ms | 28 ms | 22 ms | 92 ms | 10 ms |
  | 200,000 | 22 ms | 64 ms | 40 ms | 305 ms | 30 ms |
  | 400,000 | 54 ms | 1,651 ms | 88 ms | 936 ms | 76 ms |

  Up to 200,000 characters every operation stays within about 300 ms; at 400,000 a word diff takes over a second and
  freezes the page while it runs. **The input limit is 200,000 characters per text and the pause 300 ms**
  (`Limits` in `DiffView.cs`). These are the playground's settings, not claims about the library, so they are not
  in `docs/PERFORMANCE.md`; `docs/PLAYGROUND.md` states the limit and no time.
## Decisions

**D1. A hybrid: a Code mode and a Visual mode.** The playground has two modes, switched in its header.
- *Code* runs the docs' C# examples and the reader's edits of them (as yadal). It shows the API as a developer uses
  it, keeps the docs honest (every sample is tested), and answers "what does this call return".
- *Visual* needs no code: tabs Diff, Patch, Merge and Review, each with text inputs and a rendering of the library's
  result model. It shows what the algorithms do with the reader's own texts, which prose and printed output show
  poorly: where a word diff draws its boundaries, how far a patch drifted, which regions conflict, how agent edits
  anchor and what a reviewer sees.

Alternatives considered:
- *Code runner only* (yadal's choice). Smallest UI, every result tested. But to see a diff of two texts of their own
  the reader writes code and reads `Console.WriteLine` output; the render model, patch outcomes and provenance are
  visual by nature and printing them hides the point. The Review tab in particular needs interaction (accept, reject)
  that a console program does not have.
- *Visual only* (graph's and netcsv's choice). Friendlier and smaller (no Roslyn). But the docs' examples stay
  read-only, and the playground no longer teaches the API, which is what a library's site is for. yadal shows the
  "Try it" link is the most direct path from a page to running code.
- Two separate apps. Doubles the project, the publish and the share-link format for no gain; one app with lazy loading
  (D3) gives the same first-load size.

**D2. Same project pattern as the siblings.**
- `Net.Code.DiffMatchPatch.Playground` at the repository root, `Microsoft.NET.Sdk.BlazorWebAssembly`, `net11.0`,
  `Nullable` enabled, `IsPackable` false, `OverrideHtmlAssetPlaceholders` true, `CompressionEnabled` false (GitHub
  Pages compresses responses itself and never serves `.br` or `.gz` files), `InvariantGlobalization` true (the
  examples print in the invariant culture, as the tests check them), `SatelliteResourceLanguages` `en` (Roslyn's
  messages in English only), `NoWarn` DMP0001.
- Packages: `Microsoft.AspNetCore.Components.WebAssembly` and `Microsoft.AspNetCore.Components.Gateway`
  (`PrivateAssets="all"`) at 11.0.1, as the siblings, and `Microsoft.CodeAnalysis.CSharp` for the Code mode. No
  component libraries. `ProjectReference` to the library (it resolves its `net10.0` build).
- Files: `Program.cs`; `App.razor` with the site header of the docs theme (brand, nav with Playground current) and the
  mode switch; components per tab; plain classes for the logic (`Samples`, `PlaygroundLink`, `DiffView`,
  `PatchView`, `MergeView`, `ReviewView`, `SnippetCompiler`, `SnippetRunner`); `wwwroot/index.html` with
  `<base href="./" />` (netpdf: works under any path, no rewrite at publish), the site's stylesheet plus `css/app.css`,
  and `js/playground.js` for the few browser calls (editor bridge, clipboard, address).
- Logic in plain classes, tested in `Net.Code.DiffMatchPatch.Tests/Playground/` (the test project references the
  playground; `InternalsVisibleTo`). Razor components only bind and render.
- The test project also runs against the library's `netstandard2.1` build (`-p:LibraryTargetFramework=netstandard2.1`
  in `buildandtest.yml` and `release.yml`). The playground always uses the `net10.0` build, so with that property set
  the test project neither references the playground nor compiles `Playground/**` (two builds of one assembly in one
  test run would clash). The Playground tests run in the default run and in `pages.yml`.

**D3. Roslyn loaded only when the Code mode opens (to verify in the spike).** Roslyn and the reference assemblies are
most of the download, and a reader who opens the Visual mode from the Playground tab does not need them. Plan: the
compiler and runner live in a second assembly, `Net.Code.DiffMatchPatch.Playground.Compiler` (a class library in the
same folder tree, referenced by the playground), which also embeds the reference assemblies; it and the Roslyn
assemblies are marked `BlazorWebAssemblyLazyLoad`, and the Code mode calls `LazyAssemblyLoader` before first use and
shows what is loading. Deferring only the Roslyn DLLs is not enough: yadal embeds the reference assemblies in the
playground assembly itself, so they would still be in the first load. If the spike shows lazy loading does not work
with trimming, or saves little, everything loads up front as in yadal and the page says what is loading.
Alternative: fetch the reference assemblies as static files on demand. Rejected unless the spike needs it: more
requests, and `.dll` downloads are blocked on some networks (yadal's reason for embedding).

**D4. Code mode: yadal's compiler without SQLite.**
- The compilation matches `DocumentationSnippetTests.Compile`: `LanguageVersion.Preview`, nullable enabled, the
  implicit usings of a console project, DMP0001 suppressed (`WithSpecificDiagnosticOptions`), console application.
  Single-threaded: `concurrentBuild: false`. Run as yadal: load the emitted image into an `AssemblyLoadContext`,
  invoke the entry point with the console redirected, await a returned task, in the invariant culture.
- Reference assemblies embedded (D3), picked by an MSBuild target from `@(ReferencePath)` so they always match the
  build. One item list, `PlaygroundAssembly`, is both the embedded reference set and the trimmer's roots (yadal's
  rule: code that compiles also finds its methods at run time). It covers what the implicit usings and the examples
  need: `System.Runtime`, `System.Console`, `System.Collections`, `System.Linq`, `System.Memory`,
  `System.Text.RegularExpressions`, `System.Threading`, `System.Net.Http` (an implicit using; the namespace must
  resolve), `System.Collections.Immutable`, `System.Text.Json` and the library; facades for the compiler only. The
  spike settles the exact list; a test compiles every sample with it.
- Compile after a pause in typing (600 ms, as yadal), run on Run or Ctrl+Enter and once when a sample opens.
  Diagnostics as editor markers and as a list.
- The Code mode is not the default: the playground opens in the Visual mode's Diff tab, so the Playground tab of the
  site does not load Roslyn (D3); "Try it" links and `mode=code` open the Code mode.

**D5. Samples are exactly the examples the tests run, with one predicate.** A sample is a C# block of `docs/*.md` that
is not marked `fragment` and states its output: the blocks `DocumentationSnippetTests` compiles *and runs*. There is
no marker such as yadal's `Data Source=:memory:`, so the predicate is the output-comment detection
(`ExpectedOutput`), which three places need: the playground's `Samples`, the site's "Try it" links and the snippet
test. It moves into one source file, `Net.Code.DiffMatchPatch.Playground/DocumentationExample.cs` (fence reading,
`fragment` check, output comments), compiled into the playground and linked into the site project with
`<Compile Include Link>`; `DocumentationSnippetTests.ExpectedOutput` calls it. A test checks that the playground's
samples, the site's linked blocks and the blocks the snippet test runs are the same set. The playground embeds
`docs/**/*.md` as resources (the snippet test reads `docs/` recursively) (`LogicalName="docs/..."`), so samples are what the pages show. A sample's name is the page
and the heading above it (`merge/conflicts`), with `-2`, `-3` for further examples under one heading (yadal's rule), so links survive examples
added elsewhere. Code is compared and encoded with line endings normalised to `\n`, as the site renders it, because
the embedded pages have CRLF on a Windows checkout.
Alternative: duplicate the predicate in the site, as yadal duplicates its encoder. Rejected: the output-comment rules
are three regular expressions and a loop, and a drift would silently drop "Try it" links.

**D6. Visual mode: the library's result models, rendered by our own markup.** Each tab is a pure function from its
inputs to a view model built from the library's immutable results; nothing is cached across inputs except the last
result.
- *Diff*: `Diff.Compute` with the chosen `DiffGranularity` and `DiffCleanup`; shown as marked text (insertions and
  deletions inline), as `UnifiedDiff.Create` with `UnifiedDiffOptions.InlineGranularity` set to the chosen
  granularity (hunks, line numbers, inline changes; Word when the granularity is Line, because
  `InlineGranularity` rejects `Line`), and as text: the delta (`ToDelta`), the patch text (patches made
  from the diff, `ToText`) and the unified diff text (`UnifiedDiff.ToText`). Counts of equal, inserted and deleted
  characters or tokens. A word or line diff past the token count limit is shown as the library returns it (the
  rest of the text as one token); the page links the docs section on that limit.
- *Patch*: patches made from text 1 and text 2, with `Patch.Compute` at Character granularity (the default, the
  original's behaviour) or with `Patch.FromDiffs(text1, diffs)` from a Word or Line diff, applied with
  `PatchList.Apply` to text 3, which starts as a copy of text 1 for the reader to edit; match threshold and delete
  threshold editable. Shows the result text with the result range of each patch marked, and per patch the status,
  expected and actual start, drift, match score and edit distance, as `PatchApplyResult` gives them.
- *Merge*: `Merge.Compute(base, ours, theirs)` with the merge granularity and `AdjacentChangesConflict` options;
  regions listed in base order with their kind, conflicts marked; per conflict the reader picks ours, theirs, ours
  then theirs, theirs then ours, or types text; the merged text comes from `MergeResult.Resolve` with those choices.
- *Review* (D8).

Rendering: Razor markup with CSS classes, no component library, the site's colours. Inputs are CodeMirror editors
(D9), plain text mode; the Review tab's agent document in JSON mode.

**D7. Recompute after a pause, within the library's limits.** The Visual mode recomputes after a pause in typing
(300 ms, set by the spike) on the page's thread. Diffs set the library's time limit (`DiffOptions.Timeout`, which has no limit by
default) so a large input gives a valid but less minimal diff instead of hanging; the page says a limit is set. Inputs are
capped at 200,000 characters per text (set by the spike); above it the tab says so and does not compute. Complexity is the library's
(Myers' O(ND) diff, Bitap matching); the playground adds O(n) work to build view models and allocates one view model
per result. No library hot path changes.

**D8. The Review tab depends on review-proposal-model.** It uses `AgentEditJson.Parse` (task 8.3 there),
`Proposal.FromEdits` (4.x), `Proposal.Review()` and `ReviewReport` (7.x), the decisions with their `Can...` checks
(2.3, 2.4) and `Render` with `AttributedText` (2.5, 3.x). Its tasks are a section of their own after Publish, so the
Code mode and the Diff, Patch and Merge tabs can ship first.
- Inputs: the base text and the agent document (`{ "intents": [...], "edits": [...] }`) in a JSON editor; anchor
  options (whitespace normalisation, fuzzy); a brief with protected and scope ranges marked by selecting base text and
  preserve patterns as a list of name and regular expression.
- Output: the parse errors with their JSON path; the review report, attention items first, each selecting its change;
  the changes grouped by intent, each with its state, anchor method and score, and buttons Accept, Reject, Modify and
  Reopen per change and per intent, and Split per atomic intent, enabled by the `Can...` checks, with the refusal reason as their tooltip; choice
  groups as alternatives with Choose; the rendered text (`Preview` or `Apply`) with every span coloured by origin
  (base, or change and intent) and the origin shown on hover; the feedback text `AnchorReport.ToFeedback()` would
  send back to the agent.
- Samples: the cases of the agent-edit corpus, embedded from `Net.Code.DiffMatchPatch.Tests/Corpus/AgentEdits/`
  (base text and the agent's edits as recorded), so the samples show real agent behaviour, including failures.
- The playground uses the experimental API with DMP0001 suppressed; when that API changes in a 2.x minor version,
  the playground changes with it in the same commit (it builds from the same tree).

**D9. Editor: CodeMirror 6, vendored.** As yadal and netpdf: `tools/playground-editor/` with a pinned `package.json`
and lock file, esbuild, the bundle and `LICENSES.txt` committed under the playground's `wwwroot/lib/`, the C# mode of
`@codemirror/legacy-modes` and `@codemirror/lang-json`. A test checks the bundled packages' versions and that every
licence is MIT (as yadal's `PlaygroundEditorBundleTests`). No CDN: the playground works offline after load.

**D10. Share links like the siblings.** `PlaygroundLink` parses and writes the query string. Texts are UTF-8, raw
deflate, base64url (the siblings' encoding); options are plain values.
- Code: `?mode=code`, then `sample=<name>` while the code is an unchanged sample, else `code=<text>`. A link with
  `code=` and no `mode` opens the Code mode too (the site's "Try it" links).
- Visual (the default mode): `?tab=diff|patch|merge|review` (default `diff`), then `sample=<name>` for an unchanged visual sample, else the tab's texts
  (`a`, `b` for Diff; `a`, `b`, `t` for Patch; `base`, `ours`, `theirs` for Merge; `base`, `edits` for Review) and
  its options that differ from the defaults (granularity, cleanup, thresholds, anchor options, brief). Merge
  resolutions and Review decisions are in the link (`r`, `d`: compact lists of conflict index or change id and
  choice), so a shared link shows what the reader decided.
- Unknown parameters are ignored; a text that cannot be decoded, or a sample that does not exist, opens the default.
  The page warns when a link is longer than 8 000 characters, which some chat tools and servers cut.
Alternative: keep state in the fragment (`#`) so it never reaches the server. Rejected for consistency with the
siblings and because GitHub Pages logs nothing the reader can see either way; the texts are in the address only when
the reader copies a link.

**D11. "Try it" links built by the site.** `SiteCodeBlockRenderer` gets the site root (`SiteBuilder.RenderBody` constructs it per
page and knows the page's relative path to the root) and adds a "Try it" link to each block that D5's
predicate accepts, with `?code=` in the playground's share-link format; the playground selects the sample whose code
it is and shows it by name. The 15-line encoder is duplicated in the site (as yadal) rather than shared: it is
stable and a test checks both agree. `docs/site.json` gets a Playground tab (`url: playground/`) and
`"optionalFolders": ["playground"]`, so a site build without the playground still passes its link check.

**D12. Publish with `tools/build-site.sh`, as netpdf and yadal.** The script publishes the playground, moves its
`wwwroot` to `<output>/playground` and runs the site build with `--keep playground`. `pages.yml` runs the snippet
tests and the playground tests, then the script. Unless the spike finds otherwise, no workload is needed.

**Immutability and thread safety.** The playground only reads the library's immutable results and keeps one view
model per tab; it shares no state across threads (WebAssembly runs it on one). The library is not changed.

## Risks / Trade-offs

- [Download size with Roslyn] → measured in the spike; lazy loading (D3) keeps it out of the Visual mode's first
  load; cached after; the page says what is loading.
- [The reader's code runs on the page's thread] → an endless loop hangs the tab; the reader reloads. As yadal: no
  cancellation, because WebAssembly threads need cross-origin isolation headers GitHub Pages cannot set.
- [Code that compiles can miss a trimmed method at run time] → one list for references and trimmer roots (D4); every
  sample is compiled and run with the playground's references in a test.
- [The Review tab follows an experimental API] → it changes in the same commit as the API; its tests break first.
- [Large inputs in the Visual mode block the page] → `DiffOptions.Timeout` and an input cap (D7). Merge and
  patch making have no time limit of their own; the input cap covers them.
- [Long share links] → a warning above 8 000 characters; the reader can share a sample name instead.
- [The review layer is not finished] → the Review tab's tasks come last and can be split off (Open Questions).

## Migration Plan

Additive. The site gains `/playground/` and "Try it" links; nothing else moves.

## Open Questions

Settled:

- **Split the Review tab into a follow-up change?** No: `review-proposal-model` was done before sections 1 to 4, so
  the Review tab ships in this change (task 5.5 not needed).
- **Lazy loading (D3)** holds (Spike).
- **Visual samples for Diff, Patch and Merge:** a small set of texts written for the playground (`Samples.cs`), two
  per tab: short enough to read at a glance, chosen to show a word-level change, a patch that has to move, a conflict
  and a clean merge. The docs' examples are C# programs whose texts are spread over code, so they make poor inputs.
  The Review tab's samples are the agent-edit corpus, as D8 says.