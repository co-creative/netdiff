<!-- Managed by co-creative/library-kit (kit sync): change the template there, not this file. -->
# Releasing

For maintainers. `Net.Code.DiffMatchPatch` and `Net.Code.DiffMatchPatch.Tool` are published to nuget.org by `.github/workflows/release.yml` when a version tag is
pushed, and the tag is pushed by one explicit step: `kit release`. Work goes straight to `master`; every push
there runs CI and deploys the documentation site and the playground. All co-creative libraries build and release the
same way, from `co-creative/library-kit`.

## Setup (done once)

1. nuget.org *Trusted Publishing* policy for `Net.Code.DiffMatchPatch` and `Net.Code.DiffMatchPatch.Tool`: owner `co-creative`, repository `netdiff`,
   workflow file `release.yml`, environment `release`.
2. GitHub environment `release` with the secret `NUGET_USER`: the nuget.org profile name, not the email address.
3. *Settings > Pages > Source*: *GitHub Actions*.
4. Read access for this repository to the packages `CoCreative.DocSite` and `CoCreative.LibraryKit` (each package's
   settings on GitHub, *Manage Actions access*), so CI can restore them with `GITHUB_TOKEN`.
5. Locally, `gh auth refresh -h github.com -s read:packages` once per machine; then give NuGet the token per command,
   without storing it: `export NuGetPackageSourceCredentials_CoCreative="Username=<github user>;Password=$(gh auth token -h github.com)"`
   in the shell you build in (never in a file).

## Between releases

Every change that users notice goes under `## Unreleased` at the top of `docs/RELEASE_NOTES.md`, in the commit that
makes it. The site shows the latest version on nuget.org next to its title and in place of `{{version}}` in the pages,
so the documentation never names a version by hand.

### Breaking changes

CI compares every push with the last version on nuget.org that has the same major version, and fails at *Pack* with a CP error when a
change breaks the public API. To see it before you push, build with `-c Release` and run `dnx CoCreative.LibraryKit -- pack`.

Undo a break you didn't intend. To accept one (a preview, or a version before 1.0), record it, and name it in the release notes:

```bash
dotnet pack <project> -c Release -p:KitPackageValidationBaseline=<last version> -p:ApiCompatGenerateSuppressionFile=true
```

This writes `CompatibilitySuppressions.xml` next to the project: commit it. Delete it after the release, when it has no use any more.

## Release a version

On `master`, with nothing to commit and nothing to pull:

```bash
dnx CoCreative.LibraryKit -- release 1.2.3
```

`kit release` sets `<Version>` in `Directory.Build.props` (and the package-validation baseline to the last version
on nuget.org with the same major version), turns `## Unreleased` into `## 1.2.3` with today's date (links to
`#unreleased` follow), builds, runs the tests and packs, commits "Release 1.2.3", tags `v1.2.3` and pushes
`master` and the tag together.

Then, without anything else to do:

1. The push deploys the site with the release notes.
2. The tag starts `release.yml`. It fails without publishing anything when the tag doesn't match the version or a
   test fails. Otherwise it pushes each package with its symbols (a re-run skips what is already on nuget.org), waits
   until nuget.org serves the version and deploys the site again, which then shows it.

nuget.org packages can't be deleted. To withdraw a version, unlist it on nuget.org and release a fixed version.
