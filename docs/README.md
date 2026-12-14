# All pages

The Net.Code.DiffMatchPatch documentation, published at [jhgbrt.github.io/diff-match-patch](https://jhgbrt.github.io/diff-match-patch/). The Markdown files in this folder are the source of the site; `site.json` sets the order of the navigation. Every C# example is compiled by the unit tests, and the ones that show their output are run.

## Get started

- [Overview](index.md)
- [Install](INSTALL.md): the package and the platforms it runs on.
- [Quickstart](QUICKSTART.md): compare two texts, make a patch and apply it, in one small program.

## Guide

- [Computing diffs](DIFFS.md): the `Diff` type, line mode, timeouts and cancellation.
- [Cleaning up diffs](CLEANUP.md): diffs for people and diffs for programs.
- [Making and applying patches](PATCHES.md): making patches, writing them as text, applying them.
- [Patching text that has changed](FUZZY_PATCHING.md): fuzzy matching and its settings.
- [Text formats and HTML](FORMATS.md): the delta format, the patch format and `PrettyHtml`.

## Reference

- [Coming from diff-match-patch](COMING_FROM_GOOGLE.md): the original API, function by function.
- [Performance](PERFORMANCE.md): how the engine avoids allocations, and the benchmarks.
- [Release notes](RELEASE_NOTES.md): what changed in each version.
