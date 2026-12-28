# All pages

The Net.Code.DiffMatchPatch documentation, published at [co-creative.github.io/netdiff](https://co-creative.github.io/netdiff/). The Markdown files in this folder are the source of the site; `site.json` sets the order of the navigation. Every C# example is compiled by the unit tests, and the ones that show their output are run.

## Get started

- [Overview](index.md)
- [Install](INSTALL.md): the package, the command and the platforms it runs on.
- [Quickstart](QUICKSTART.md): compare two texts, make a patch and apply it, in one small program.
- [For agents](FOR_AGENTS.md): the call for each task, the rules and the fix for each error, for coding agents and their reviewers.

## Review

- [Reviewing proposed changes](REVIEW.md): proposals, changes and their states, intents, choice groups, decisions, rendering with provenance, storing proposals as JSON.
- [Agent edits](AGENT_EDITS.md): the edit language for agents, how edits are placed, the feedback loop, agents that return the whole text, parsing agent output and the JSON Schema for tools.
- [Briefs and the review report](REVIEW_BRIEF.md): scope, protected ranges, preserved patterns and invariants, and the report that puts what needs attention first.
- [Rebasing and merging proposals](REVIEW_REBASE.md): keep a proposal when its base changes, and combine the proposals of two agents.

## Guide

- [Computing diffs](DIFFS.md): the `Diff` type, options, character, word and line granularity, timeouts and cancellation.
- [Cleaning up diffs](CLEANUP.md): diffs for people and diffs for programs.
- [Making and applying patches](PATCHES.md): making patches, writing them as text, applying them.
- [Patching text that has changed](FUZZY_PATCHING.md): fuzzy matching, the outcome of each patch, and the settings.
- [Change sets](CHANGE_SETS.md): edits anchored to a base text; mapping positions and ranges, compose, invert, `MapThrough`.
- [Merging texts](MERGE.md): three-way merge, regions, conflict rules and `Resolve`.
- [Rendering diffs](RENDERING.md): `UnifiedDiff` with hunks, line numbers and inline changes, and the unified diff text.
- [Text formats and HTML](FORMATS.md): the delta format, the patch format, the unified diff text and `PrettyHtml`.

## Tools

- [The netdiff command](CLI.md): review the changes to a file in a local page, report the review in a script, and write what was accepted.
- [The netdiff MCP server](MCP.md): let an agent propose changes to your files, and answer what you ask in the review.
- [The agent skill](AGENT_SKILL.md): how to install the skill that teaches a coding agent this library.
- [The playground](PLAYGROUND.md): diff, patch, merge and review your own texts in the browser, and run the examples of these pages.

## Reference

- [Coming from diff-match-patch](COMING_FROM_GOOGLE.md): the original API, function by function.
- [Performance](PERFORMANCE.md): how the engine avoids allocations, and the benchmark results.
- [Release notes](RELEASE_NOTES.md): what changed in each version.
