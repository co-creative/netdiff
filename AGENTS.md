# AGENTS.md

## Repository
- Library: `Net.Code.DiffMatchPatch` (targets `netstandard2.1` and `net10.0`, nullable, C# preview), published to nuget.org as `Net.Code.DiffMatchPatch`. Version in its `.csproj`. Dependencies: System.Collections.Immutable and System.Text.Json (framework assemblies on `net10.0`, packages only for `netstandard2.1`).
- Tests: `Net.Code.DiffMatchPatch.Tests` (xUnit, `net11.0`; runs against the library's `net10.0` build, or its `netstandard2.1` build with `-p:LibraryTargetFramework=netstandard2.1`). `DocumentationSnippetTests` compiles every ```` ```csharp ```` block in `docs/` and checks the `// ...` output comments; mark deliberate excerpts ```` ```csharp fragment ````.
- Benchmarks: `Net.Code.DiffMatchPatch.PerformanceTest` (BenchmarkDotNet). Results that back a claim go in `docs/PERFORMANCE.md`.
- Docs: `docs/` (user-facing only), built into a site by `Net.Code.DiffMatchPatch.Site`; every page is listed in `docs/site.json`, and the build fails on broken links.
- Playground: `Net.Code.DiffMatchPatch.Playground` (Blazor WebAssembly, `net11.0`) with `Net.Code.DiffMatchPatch.Playground.Compiler` (Roslyn, loaded when the Code mode opens); its logic is tested in `Net.Code.DiffMatchPatch.Tests/Playground`. Its Code samples are exactly the docs examples `DocumentationSnippetTests` runs (the rule is `DocumentationExample.cs`, shared with the site's "Try it" links). `tools/build-site.sh` publishes it into the site's `playground/` folder and builds the pages. Rebuild its editor bundle (`wwwroot/lib/codemirror`) with `tools/playground-editor/build.sh`, never by hand.
- Build and test: `dotnet test Net.Code.DiffMatchPatch.slnx -c Release`, and against the `netstandard2.1` build: `dotnet test Net.Code.DiffMatchPatch.slnx -c Release -p:LibraryTargetFramework=netstandard2.1`.

## Rules
- The original diff-match-patch is the behavioural reference for algorithms and the delta and patch text formats. Record every divergence and why, in the OpenSpec change and in `docs/RELEASE_NOTES.md`.
- From 1.0.0 on, a public API break needs a major version.
- Keep the package on the targets `netstandard2.1` and `net10.0`, with System.Collections.Immutable and System.Text.Json (framework assemblies on `net10.0`) as its only dependencies, unless a change argues otherwise.
- Results are immutable. Keep allocations low in the diff engine (it works on ranges and creates strings once, for the result).
- No speed or allocation claim in README, docs or package metadata without a BenchmarkDotNet result in `docs/PERFORMANCE.md`.
- Test first: reproduce a bug with a failing test before fixing it.
- Canonical .NET library code: framework design guidelines naming, argument validation, XML docs on every public member, no dead code.
- Never release (`tools/release.sh`, a `v*` tag) or publish to nuget.org without explicit approval.

## Delivery
- No branches and no pull requests: commit on `master` and push to `master`. Run the tests before every push; a red
  CI run is yours to fix first, with a new commit (never rewrite pushed history).
- Every push to `master` runs CI (`ci.yml`) and deploys the documentation site and the playground (`pages.yml`).
- A release is a separate, explicit step, only when the user asks for it: `bash tools/release.sh <version>`
  (`RELEASING.md`). It sets the version, dates the release notes, tags `v<version>` and pushes; `release.yml` then
  publishes to nuget.org and deploys the site again with the new version.
- Between releases, record every change users notice under `## Unreleased` at the top of `docs/RELEASE_NOTES.md`, in
  the commit that makes it. Never write the package version by hand in `docs/`: write `{{version}}`, which the site
  build replaces with the latest version on nuget.org.

## OpenSpec
- Plan and record work with OpenSpec (`openspec/`, CLI `openspec` 1.4+; commands `/opsx:explore`, `/opsx:propose`, `/opsx:apply`, `/opsx:archive`). Project context and artifact rules are in `openspec/config.yaml`; keep it in step with this file.
- Every feature, behaviour change or material decision starts as a change in `openspec/changes/<kebab-name>/` (`proposal.md`, `design.md` when there is a real trade-off, delta specs under `specs/`, `tasks.md`). Trivial fixes, mechanical refactors and typos don't need one.
- Decisions go in the change's `design.md`.
- `openspec/specs/` holds the current behaviour as requirements with scenarios. It starts empty and grows from archived changes; it is not backfilled for the 1.0 surface unless a change touches it.
- Tick tasks in `tasks.md` as they are done and commit with them. Archive the change (`openspec archive <name>`) in the commit that finishes it. Run `openspec validate --all` before committing OpenSpec files.
- Regenerate the tool files (`.claude/`, `.github/prompts/`, `.github/skills/`, `.codex/`, `.opencode/`) with `openspec update`, never by hand.
