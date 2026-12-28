---
description: Rules specific to netdiff, Net.Code.DiffMatchPatch (owned by this repository; compiled into AGENTS.md with the harness rules)
applyTo: "**"
---

# netdiff (Net.Code.DiffMatchPatch)

A C# library for diffing, matching and patching plain text, evolved from Neil Fraser's diff-match-patch (the same
algorithms and text formats; immutable results, an allocation-conscious diff engine), with change sets, three-way
merge, a render model and an experimental API for reviewing the changes agents propose. Package
`Net.Code.DiffMatchPatch` on nuget.org; repository `co-creative/netdiff`.

## Repository

- Library: `Net.Code.DiffMatchPatch` (targets `netstandard2.1` and `net10.0`; the `net10.0` build is trimmable and
  AOT-compatible). Dependencies: System.Collections.Immutable and System.Text.Json, framework assemblies on
  `net10.0`, packages only for `netstandard2.1`. The review API (`Net.Code.DiffMatchPatch.Review`) is
  `[Experimental("DMP0001")]`.
- Tests: `Net.Code.DiffMatchPatch.Tests` (TUnit, `net11.0`). They run against the library's `net10.0` build, or
  against its `netstandard2.1` build with `-p:LibraryTargetFramework=netstandard2.1`, which leaves the playground
  and component tests out. `DifferentialTests` compare with the original C# implementation (`DiffMatchPatch.Original.cs`, kept as
  written). `DocumentationSnippetTests` compiles every ```` ```csharp ```` block in `docs/` and checks the `// ...`
  output comments; mark deliberate excerpts ```` ```csharp fragment ````.
- Tool: `Net.Code.DiffMatchPatch.Tool` (the `netdiff` command: `review`, `show`, `apply`, `propose`, `revise`,
  `explain`, `mcp`; `net10.0`, rolls forward), a
  second package with the library's version. `review` serves a Blazor Server page on the loopback address. Tests:
  `Net.Code.DiffMatchPatch.Tool.Tests`; `tools/review-check` checks the page of an installed tool in a browser. The tool
  never writes a document that differs from the proposal's base, and never writes one without being asked. The MCP server
  shares the operations of the commands (`AgentOperations`) and is for an agent that proposes: it gets no tool or option
  that decides, applies or changes a brief.
- Review components: `Net.Code.DiffMatchPatch.Components` (`net10.0`, not packable), used by the playground and the
  tool. The order of `ReviewActionKind` is part of the playground's share links: add at the end.
- `tools/ci-extra.sh`, run by CI and the release: the tests against the `netstandard2.1` build, the native AOT smoke
  test (`Net.Code.DiffMatchPatch.AotSmokeTest`, which fails on any trim or AOT warning), and the packed tool, installed
  and run.
- Benchmarks: `Net.Code.DiffMatchPatch.PerformanceTest` (BenchmarkDotNet). Results that back a claim go in
  `docs/PERFORMANCE.md`.
- Site host: `Net.Code.DiffMatchPatch.Site` (`DocSite.Run` with `TryItExtension`, which keeps the "Try it" link
  only on the examples the playground runs).
- Playground: `Net.Code.DiffMatchPatch.Playground` (Blazor WebAssembly, `net11.0`) with
  `Net.Code.DiffMatchPatch.Playground.Compiler` (Roslyn, loaded when the Code mode opens); its logic is tested in
  `Net.Code.DiffMatchPatch.Tests/Playground`. Its Code samples are exactly the docs examples that
  `DocumentationSnippetTests` runs: the rule is `DocumentationExample.cs`, shared with the site host and the tests.
  Rebuild its editor bundle (`wwwroot/lib/codemirror`) with `tools/playground-editor/build.sh`, never by hand;
  `tools/playground-check` checks the published playground in a browser.

## Rules

- The original diff-match-patch is the behavioural reference for the algorithms and the delta and patch text
  formats. Record every divergence and why, in the OpenSpec change and in `docs/RELEASE_NOTES.md` (and in
  `docs/COMING_FROM_GOOGLE.md`).
- Keep the package on the targets `netstandard2.1` and `net10.0`, with System.Collections.Immutable and
  System.Text.Json as its only dependencies, unless a change argues otherwise.
- Results are immutable and safe to share between threads. Keep allocations low in the diff engine: it works on
  ranges and creates strings once, for the result.
- No speed or allocation claim in the README, the docs or the package metadata without a BenchmarkDotNet result in
  `docs/PERFORMANCE.md`.
- The review API may change in a 2.x minor version while it is experimental; the rest of the public API follows
  semantic versioning.
