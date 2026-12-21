## 1. Build

- [x] 1.1 `<Version>` in `Directory.Build.props`; `build/Kit.props` and `build/Kit.targets` imported; the projects
      keep their target frameworks, the licence and their real exceptions; the library is packable
- [x] 1.2 Code style at the kit's level: `CI=true dotnet build -c Release` with no warnings, `dotnet format
      --verify-no-changes` clean, no public API change
- [x] 1.3 Central package management (`Directory.Packages.props`)

## 2. Tests

- [x] 2.1 TUnit instead of xUnit, on Microsoft.Testing.Platform (`global.json`): the same 1,270 tests, 1,060 against
      the `netstandard2.1` build
- [x] 2.2 Collections compared in order, exact exception types, timing and console tests not in parallel (D1)

## 3. Site

- [x] 3.1 `Net.Code.DiffMatchPatch.Site` on `CoCreative.DocSite`: `DocSite.Run` with `TryItExtension` (D2); the old
      builder and theme removed; `TryItLinkTests` builds the site through the extension
- [x] 3.2 `docs/site.json`: repository, site address, NuGet, licence, favicon, search, `tryIt`; `llms.txt` builds
- [x] 3.3 `docs/FOR_AGENTS.md` in Get started; `{{version}}` on the home page; Reference ends with the release notes
      and All pages
- [x] 3.4 `kit site`: no errors, the playground gets the site's header, the pages differ from the old site only where
      intended

## 4. Workflows, release and repository

- [x] 4.1 `kit.json` and `kit sync`; `tools/ci-extra.sh` with the `netstandard2.1` tests and the native AOT smoke test
- [x] 4.2 `tools/release.sh` and `tools/build-site.sh` removed; README, playground tools and project comments updated
- [x] 4.3 Every link points to `co-creative/netdiff` (D4); `## Unreleased` in `docs/RELEASE_NOTES.md`

## 5. Agents

- [x] 5.1 `apm.yml` with `co-creative-library#v0.7.0` and the roslynk and microsoft-learn servers;
      `.apm/instructions/diff-match-patch.instructions.md`; `apm install` and `apm compile`
- [x] 5.2 `openspec update`; `openspec/config.yaml` describes the kit, TUnit and the site

## 6. Verify

- [x] 6.1 `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release` and `bash tools/ci-extra.sh`
- [x] 6.2 `kit check`: aligned
