## 1. Spike

- [x] 1.1 Create `Net.Code.DiffMatchPatch.Playground` as in yadal and netpdf (csproj settings of design D2, Program.cs,
      App.razor with the site header, wwwroot with base href `./`); compile and run the QUICKSTART example with Roslyn
      in a headless Chromium; output as on the page
- [x] 1.2 Measure published and compressed first-load size, trimmed, of the Visual mode alone and with the Code mode;
      try lazy loading Roslyn and a `Net.Code.DiffMatchPatch.Playground.Compiler` assembly with the embedded
      references (design D3) with trimming on; check that publishing needs no workload
- [x] 1.3 Time a word diff, a patch apply and a merge of texts of some hundred kilobytes on the page's thread; set the
      input limit and the recompute pause (design D7)
- [x] 1.4 Record the findings in design.md (Spike) and settle D3 and the open question on visual samples

## 2. Core (plain classes, tests in Net.Code.DiffMatchPatch.Tests/Playground)

- [x] 2.1 Tests first (`DocumentationExampleTests`): fence reading, `fragment` skipped, output comments as
      `DocumentationSnippetTests.The_output_comments_are_found`; then `DocumentationExample.cs` in the playground,
      and `DocumentationSnippetTests.ExpectedOutput` calling it (design D5); the test project references the playground
      and compiles `Playground/**` only when `LibraryTargetFramework` is not set (design D2), checked by running both
      `dotnet test` commands of `buildandtest.yml`
- [x] 2.2 Tests first (`SamplesTests`): sample names from page and heading, unique with `-2` for a second example under
      one heading; CRLF and LF pages give the same code; Code samples equal to the blocks
      `DocumentationSnippetTests` runs; one visual sample per tab; Review samples are the agent-edit corpus cases;
      then `Samples` with `docs/*.md` and the corpus embedded as resources
- [x] 2.3 Tests first (`SnippetCompilerTests`): every Code sample compiles without errors with the embedded references
      and prints what its page states; CS0029 at its line and column; DMP0001 not reported; an exception with the
      output before it; then `SnippetCompiler` and `SnippetRunner` with the `PlaygroundAssembly` list as references
      and trimmer roots (design D4)
- [x] 2.4 Tests first (`DiffViewTests`): the spec scenarios of the Diff tab (word granularity, delta, patch and unified
      diff text equal to the library's, input limit, time limit set); then `DiffView`
- [x] 2.5 Tests first (`PatchViewTests`): the original's fuzzy example at Character granularity, a Word granularity
      patch from `Patch.FromDiffs`, a failed patch without result range, drift and
      score per patch; then `PatchView`
- [x] 2.6 Tests first (`MergeViewTests`): the conflict scenario, each resolution choice, no final text while a conflict
      is open, typed resolution; then `MergeView`
- [x] 2.7 Tests first (`PlaygroundLinkTests`): round trip per mode and tab, sample names, options only when not
      default, merge resolutions, unknown parameters ignored, broken base64url and deflate open the default, the
      length warning; then `PlaygroundLink`

## 3. UI (logic tested in section 2; the pages checked in a browser in 6.1)

- [x] 3.1 Editor bundle: `tools/playground-editor/` (CodeMirror 6, C# legacy mode, JSON mode, pinned, esbuild, bundle
      and `LICENSES.txt` under `wwwroot/lib/`); `PlaygroundEditorBundleTests` for versions and MIT licences
- [x] 3.2 Header with the mode switch; Code mode: editor, sample list, Run and Ctrl+Enter, output, exception,
      diagnostics as markers and list, compile after a pause, "loading" state for lazy assemblies
- [x] 3.3 Visual mode: Diff tab (inputs, granularity, cleanup, marked text, unified view with inline changes, text
      views), Patch tab (three inputs, thresholds, result with marked ranges, outcome table), Merge tab (three inputs,
      options, regions, conflict resolution, merged text)
- [x] 3.4 Share links in the address on every change; copy link; length warning; site theme and header; the Visual
      mode's Diff tab as the default page

## 4. Publish

- [x] 4.1 Tests first (`TryItLinkTests`): the site's "Try it" links are exactly the Code samples, each link's code
      decodes with `PlaygroundLink` to its sample, the site's encoder agrees with `PlaygroundLink`; then pass the site
      root to `SiteCodeBlockRenderer`, link `DocumentationExample.cs` into the site project, add the link; style in
      `site.css`
- [x] 4.2 `docs/site.json`: Playground tab (`url: playground/`) and `"optionalFolders": ["playground"]`; test that a
      site build without the playground passes the link check
- [x] 4.3 `tools/build-site.sh` (publish into `<output>/playground`, then the site with `--keep playground`)
- [x] 4.4 `.github/workflows/pages.yml`: the snippet and playground tests (`FullyQualifiedName~DocumentationSnippetTests|FullyQualifiedName~Playground`),
      then `tools/build-site.sh`
- [x] 4.5 Docs: `docs/PLAYGROUND.md` (modes, tabs, share links, limits, what loads when), listed in `docs/site.json`
      and `docs/README.md`; links from `README.md`, `docs/index.md` and `docs/QUICKSTART.md`; entry under 2.0.0 in
      `docs/RELEASE_NOTES.md`; checked by `DocumentationSnippetTests` and the site's link check
- [x] 4.6 Repository rules: `AGENTS.md` and `openspec/config.yaml` (playground project, `tools/build-site.sh`, samples
      are the runnable docs examples, editor bundle rebuilt with `tools/playground-editor/build.sh`, never by hand)
- [x] 4.7 No benchmark task: the playground makes no speed claim; check `docs/PLAYGROUND.md` states no figure that
      `docs/PERFORMANCE.md` does not back (size figures from the spike are stated as measured, with date)

## 5. Review tab (needs review-proposal-model tasks 2.3–2.5, 3.x, 4.x, 7.x and 8.3)

- [x] 5.1 Tests first (`ReviewViewTests`): the spec scenarios of the Review tab (ambiguous edit first in the report
      with feedback, atomic intent refused alone with the library's reason, provenance after accepting `c1`, invalid
      JSON), anchor options, brief from ranges and patterns, every corpus sample anchors as `AgentEditCorpusTests`
      expects; then `ReviewView`
- [x] 5.2 `PlaygroundLinkTests` for the Review tab: base, edits, anchor options, brief and decisions round trip;
      unknown change ids in decisions ignored; then extend `PlaygroundLink`
- [x] 5.3 Review tab UI: base and JSON editors, anchor options, brief, report, changes by intent with actions enabled
      by the `Can...` checks, Split for atomic intents, choice groups, rendered text with provenance on hover, feedback text
- [x] 5.4 `docs/PLAYGROUND.md` section on the Review tab; release notes line
- [x] 5.5 If review-proposal-model is not done when sections 1 to 4 are, move this section and the Review tab
      requirement to a change `add-playground-review` and archive this change without them (design, Open Questions). Not needed: review-proposal-model was done first

## 6. Checks

- [x] 6.1 In a browser (headless Chromium, the site served under `/diff-match-patch/`): every Code sample runs and
      prints what its page says; a "Try it" link opens its sample; Ctrl+Enter runs an edit and the address holds it;
      each Visual tab's spec scenarios; a share link per tab restores its state; the Visual mode loads without Roslyn
      if D3 holds
- [x] 6.2 Offline after load, keyboard only, and a real (non-headless) browser on desktop and mobile widths
- [ ] 6.3 CI: `pages.yml` green on GitHub and the playground live on GitHub Pages
- [x] 6.4 `dotnet build Net.Code.DiffMatchPatch.slnx -c Release` with no warnings, `openspec validate --all`, and
      `dotnet test Net.Code.DiffMatchPatch.slnx -c Release`
