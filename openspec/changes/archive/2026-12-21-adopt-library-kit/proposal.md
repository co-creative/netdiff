## Why

The co-creative .NET libraries (netcsv, netgraph, netdocs, netdata and this one) each had their own copy of the
build properties, the site builder, the workflows and the release script, and they drifted. The shared library kit
(`co-creative/library-kit`: the `kit` tool and the `CoCreative.DocSite` package) now holds those parts, and
`kit check` in CI fails when a library drifts from it. This repository is the first to move onto the kit. It also
moved from `jhgbrt/diff-match-patch` to `co-creative/netdiff`.

## What Changes

- **Build.** The version moves to `Directory.Build.props`; `build/Kit.props` and `build/Kit.targets` (written by
  `kit sync`) give the language, nullable, analyzers, code style, package metadata, SourceLink, symbols, the package
  README and package validation. Package versions are central (`Directory.Packages.props`). Code style is at the
  kit's level: `.editorconfig`, a warning-free build with warnings as errors in CI, `dotnet format` clean.
- **Tests.** TUnit on Microsoft.Testing.Platform instead of xUnit, with the same tests.
- **Site.** `Net.Code.DiffMatchPatch.Site` is a host on `CoCreative.DocSite` (`DocSite.Run` with `TryItExtension`);
  the repository's own builder and theme are gone. The site gains `llms.txt` and the Markdown of each page, a
  `FOR_AGENTS.md` page, and the co-creative header and footer; it is built by `kit site`.
- **Workflows and release.** `kit.json` describes the repository; `kit sync` writes `ci.yml`, `pages.yml`,
  `release.yml`, `dependabot-merge.yml`, `.github/dependabot.yml`, `.co-creative.yml`, `nuget.config`, `global.json`
  and `RELEASING.md`. `tools/ci-extra.sh` keeps the checks of this repository (the `netstandard2.1` tests and the
  native AOT smoke test). `kit release` replaces `tools/release.sh`, and `kit site` replaces `tools/build-site.sh`.
- **Agents.** `apm.yml` takes the harness package `co-creative-library#v0.7.0`; the rules of this repository move to
  `.apm/instructions/diff-match-patch.instructions.md`, and `AGENTS.md` is compiled. The OpenSpec tool files are
  regenerated.
- **Repository.** Every link points to `github.com/co-creative/netdiff` and `co-creative.github.io/netdiff`; the
  release notes keep their history.

Not changed: the public API, the delta and patch text formats, the package ID and the namespaces, the targets and the
dependencies of the package, and the playground's behaviour.

## Impact

- Users: the new site address, the new repository address (GitHub redirects the old one), `llms.txt` and the agents
  page (`## Unreleased` in `docs/RELEASE_NOTES.md`). No API or behaviour change.
- Maintainers: restoring needs the co-creative feed (`nuget.config`; `RELEASING.md`, "Setup"); releases are
  `kit release <version>`; shared files change in the kit, not here.
