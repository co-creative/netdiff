## Context

The kit fixes most choices; these are the ones this repository had to make.

## Decisions

**D1. Assertions keep xUnit's meaning.** The TUnit code fixer turns `Assert.Equal` on collections into `IsEqualTo`,
which compares references, and `Assert.Throws<T>` into a check that also accepts subclasses. Collections are compared
with `IsEquivalentTo(expected, CollectionOrdering.Matching)` (same items, same order, as `Assert.Equal`), and
exceptions with `Assert.ThrowsExactly<T>` (exact type, as `Assert.Throws<T>`). An unordered `IsEquivalentTo` would
be weaker than the tests were. The tests that measure time or redirect the console run on their own
(`[NotInParallel]`, xUnit's non-parallel collections).

**D2. "Try it" through an extension, with the playground's rule.** DocSite's `tryIt` rule links every C# example
that is not a fragment; the playground runs only the examples that state their output. `TryItExtension` clears the
link of the others with `DocumentationExample.IsRunnable`, the same file the playground and the tests compile, so the
three still agree. `TryItLinkTests` builds the site through the extension and checks DocSite's `CodeQuery` against
`PlaygroundLink.Encode`.

**D3. The name on the site stays Net.Code.DiffMatchPatch.** The repository is `netdiff`; the site title, the README
heading and the package keep the package's name, and "diff-match-patch" still names the algorithm.

**D4. The archived change that named the old site address is updated.** `kit check` reports every tracked file
outside the agent folders and the release notes that names a former repository, so the one address in
`openspec/changes/archive/2026-12-20-add-playground/proposal.md` now points to netdiff.

## Risks

- `kit check` runs with the latest kit, weekly too: a new kit release fails CI here until `kit update` is run. That
  is the signal, by design.
- The site and the build need the co-creative feed. CI reads it with `GITHUB_TOKEN`, once the repository has read
  access to the packages (`RELEASING.md`, "Setup").
