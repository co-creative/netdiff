# Net.Code.DiffMatchPatch

`Net.Code.DiffMatchPatch` is a C# library for diffing, matching and patching plain text. It finds the differences between two texts, by character, word or line, turns them into patches, and applies those patches to a text that may have changed in the meantime, reporting how and where each patch applied. It also merges two edited versions of a text with explicit conflicts, maps positions through edits, gives a model of a line diff (hunks, line numbers, inline changes) that a UI can show, and has an experimental API for reviewing the changes agents propose.

It started as the C# port of Neil Fraser's [diff-match-patch](https://github.com/google/diff-match-patch). The algorithms and the text formats are the same; the API is a small object model with immutable results. The [release notes](https://co-creative.github.io/netdiff/RELEASE_NOTES.html) list where 2.0 differs from 1.0 and from the original.

**Documentation: [co-creative.github.io/netdiff](https://co-creative.github.io/netdiff/)** · **[Playground](https://co-creative.github.io/netdiff/playground/)**: diff, patch, merge and review your own texts, or run the examples, in the browser.

## Install

    dotnet add package Net.Code.DiffMatchPatch

The package targets .NET 10 and .NET Standard 2.1, so it runs on .NET Core 3.0 and later.

## Example

```csharp
using Net.Code.DiffMatchPatch;

var original = "Hello world. This is the first version of the text.";
var edited = "Hello, world! This is the second version of the text.";

// The differences, cleaned up so that a person can read them.
foreach (var diff in Diff.Compute(original, edited).MakeHumanReadable())
{
    Console.WriteLine($"{diff.Operation}: '{diff.Text}'");
}

// A patch, as text you can store or send.
var patchText = Patch.Compute(original, edited).ToText();

// Read the patch back and apply it.
var result = PatchList.Parse(patchText).Apply(original);
Console.WriteLine(result.Text == edited); // True
```

### Reviewing agent edits

```csharp
using Net.Code.DiffMatchPatch.Review;

var proposal = Proposal.FromEdits(
    "The Buyer shall pay within 30 days. The Buyer may terminate.",
    [new Intent("i1", "Use the defined term Purchaser")],
    [new AgentEdit("i1", "Buyer", "Purchaser") { Occurrence = Occurrence.All }]);

Console.WriteLine(proposal.AcceptIntent("i1").Apply());
// The Purchaser shall pay within 30 days. The Purchaser may terminate.
```

The review types are experimental: suppress `DMP0001` to use them.

The documentation covers [diffs](https://co-creative.github.io/netdiff/DIFFS.html), [cleanups](https://co-creative.github.io/netdiff/CLEANUP.html), [patches](https://co-creative.github.io/netdiff/PATCHES.html), [fuzzy patching](https://co-creative.github.io/netdiff/FUZZY_PATCHING.html), [change sets](https://co-creative.github.io/netdiff/CHANGE_SETS.html), [three-way merge](https://co-creative.github.io/netdiff/MERGE.html), [rendering diffs](https://co-creative.github.io/netdiff/RENDERING.html), [reviewing proposed changes](https://co-creative.github.io/netdiff/REVIEW.html) and [agent edits](https://co-creative.github.io/netdiff/AGENT_EDITS.html), the [text formats](https://co-creative.github.io/netdiff/FORMATS.html), and a [map from the original API](https://co-creative.github.io/netdiff/COMING_FROM_GOOGLE.html).

## Build

The shared build, site builder, workflows and release come from the co-creative library kit (`kit.json`; `RELEASING.md`). Restoring needs the co-creative package feed in `nuget.config`: see `RELEASING.md`, "Setup".

- Build and test: `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release`; the tests against the `netstandard2.1` build and the native AOT smoke test: `bash tools/ci-extra.sh`.
- Documentation site with the playground: `dotnet dnx CoCreative.LibraryKit --yes -- site _site` (the pages alone: `dotnet run --project Net.Code.DiffMatchPatch.Site -c Release -- docs _site`), then serve `_site` over HTTP (for example `python -m http.server -d _site`). The build fails on broken links and on pages missing from `docs/site.json`.
- Documentation examples: `DocumentationSnippetTests` compiles every ```` ```csharp ```` block in `docs/` and runs those that state their output in `// ...` comments. Mark a block ```` ```csharp fragment ```` to skip it.
- Benchmarks: from the `Net.Code.DiffMatchPatch.PerformanceTest` folder, `dotnet run -c Release -- --filter '*'`. See [Performance](https://co-creative.github.io/netdiff/PERFORMANCE.html).

## Licence

Apache License 2.0, like the original diff-match-patch.
