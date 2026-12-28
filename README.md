# Net.Code.DiffMatchPatch

[![CI](https://github.com/co-creative/netdiff/actions/workflows/ci.yml/badge.svg)](https://github.com/co-creative/netdiff/actions/workflows/ci.yml)
[![Docs](https://github.com/co-creative/netdiff/actions/workflows/pages.yml/badge.svg)](https://co-creative.github.io/netdiff/)
[![NuGet](https://img.shields.io/nuget/v/Net.Code.DiffMatchPatch.svg)](https://www.nuget.org/packages/Net.Code.DiffMatchPatch)
[![Downloads](https://img.shields.io/nuget/dt/Net.Code.DiffMatchPatch.svg)](https://www.nuget.org/packages/Net.Code.DiffMatchPatch)

`Net.Code.DiffMatchPatch` is a C# library for diffing, matching and patching plain text. It finds the differences between two texts, by character, word or line, turns them into patches, and applies those patches to a text that may have changed in the meantime, reporting how and where each patch applied. It also merges two edited versions of a text with explicit conflicts, maps positions through edits, gives a model of a line diff (hunks, line numbers, inline changes) that a UI can show, and has an experimental API for reviewing the changes agents propose.

It started as the C# port of Neil Fraser's [diff-match-patch](https://github.com/google/diff-match-patch). The algorithms and the text formats are the same; the API is a small object model with immutable results. The [release notes](https://co-creative.github.io/netdiff/RELEASE_NOTES.html) list where 2.0 differs from 1.0 and from the original.

## Install

```sh
dotnet add package Net.Code.DiffMatchPatch
```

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

### Reviewing the changes to a file

The `netdiff` command opens a stored proposal, or the differences between two versions of a file, in a page on your own machine, and writes what you accept:

```sh
dotnet tool install --global Net.Code.DiffMatchPatch.Tool
netdiff review contract.md returned.md
```

An agent can propose those changes through `netdiff mcp`, an [MCP server](https://co-creative.github.io/netdiff/MCP.html) that has no tool to accept them.

## Documentation

The documentation is at **[co-creative.github.io/netdiff](https://co-creative.github.io/netdiff/)**, with a [playground](https://co-creative.github.io/netdiff/playground/) that runs in the browser.

- [Quickstart](https://co-creative.github.io/netdiff/QUICKSTART.html): compare two texts, make a patch and apply it
- [Computing diffs](https://co-creative.github.io/netdiff/DIFFS.html), [patches](https://co-creative.github.io/netdiff/PATCHES.html) and [three-way merge](https://co-creative.github.io/netdiff/MERGE.html)
- [Reviewing proposed changes](https://co-creative.github.io/netdiff/REVIEW.html) and [agent edits](https://co-creative.github.io/netdiff/AGENT_EDITS.html)
- [Coming from diff-match-patch](https://co-creative.github.io/netdiff/COMING_FROM_GOOGLE.html): the original API, function by function
- [Release notes](https://co-creative.github.io/netdiff/RELEASE_NOTES.html): also where 2.0 differs from 1.0 and from the original

## For coding agents

The [agent guide](https://co-creative.github.io/netdiff/FOR_AGENTS.html) gives the call for each task and the rules to follow. [llms.txt](https://co-creative.github.io/netdiff/llms.txt) lists every page of the documentation as Markdown.

For Claude Code, install the guide as a skill ([other agents](https://co-creative.github.io/netdiff/AGENT_SKILL.html)):

```
/plugin marketplace add co-creative/plugins
/plugin install netdiff@co-creative
```

## Build

You need the .NET SDK that `global.json` names, and the co-creative package feed in `nuget.config` (see `RELEASING.md`, "Setup"). The shared build, site builder, workflows and release come from the co-creative library kit (`kit.json`).

- Build and test: `dotnet test --solution Net.Code.DiffMatchPatch.slnx -c Release`.
- Documentation site with the playground: `dotnet dnx CoCreative.LibraryKit --yes -- site _site`. The build fails on broken links and on pages missing from `docs/site.json`.
- The tests against the `netstandard2.1` build and the native AOT smoke test: `bash tools/ci-extra.sh`.
- Documentation examples: `DocumentationSnippetTests` compiles every ```` ```csharp ```` block in `docs/` and runs those that state their output in `// ...` comments. Mark a block ```` ```csharp fragment ```` to skip it.
- Benchmarks: from the `Net.Code.DiffMatchPatch.PerformanceTest` folder, `dotnet run -c Release -- --filter '*'`. See [Performance](https://co-creative.github.io/netdiff/PERFORMANCE.html).

## Licence

Apache License 2.0, like the original diff-match-patch.
