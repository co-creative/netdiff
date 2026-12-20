# Playground

The [playground](playground/) runs Net.Code.DiffMatchPatch in your browser. It has two modes, switched in its header:

- **Visual**: type or paste your own texts and see what the library makes of them, in four tabs (Diff, Patch, Merge
  and Review). No code needed.
- **Code**: edit and run the C# examples of these pages, or your own program, with the library built from the same
  commit as the pages.

Everything is computed in the browser by the library compiled to WebAssembly. Nothing you type is sent to a server,
and once the page has loaded it keeps working without a network.

## Visual mode

Each tab recomputes a moment after you stop typing. The sample list of a tab fills in texts that show what the tab
does; your edits replace them.

### Diff

Two texts, the granularity (`Character`, `Word` or `Line`, see [Computing diffs](DIFFS.md)) and the cleanup (see
[Cleaning up diffs](CLEANUP.md)). The result is shown as:

- **Marked**: the texts in one, deletions struck through and insertions underlined.
- **Unified**: the [`UnifiedDiff`](RENDERING.md) model: hunks, old and new line numbers, and the changes inside a
  line at the chosen granularity (`Word` when the granularity is `Line`).
- **Delta**, **Patch text** and **Unified text**: the texts `ToDelta`, `PatchList.ToText` and `UnifiedDiff.ToText`
  write for this diff (see [Text formats](FORMATS.md)).

The diff has a time limit (`DiffOptions.Timeout`), so a very different pair of large texts gives a valid but less
minimal diff instead of keeping the page busy.

### Patch

Patches are made from text 1 to text 2 and applied to text 3, which starts as a copy of text 1 for you to change.
At `Character` granularity the patches come from `Patch.Compute`; at `Word` or `Line` from `Patch.FromDiffs` with a
diff at that granularity. The match and delete thresholds are those of [Patching text that has changed](FUZZY_PATCHING.md).
The result shows where each patch landed, and a table gives each patch's status, failure reason, expected and actual
start, drift, match score and edit distance, as `PatchApplyResult` reports them.

### Merge

Base, ours and theirs are merged with `Merge.Compute` (see [Merging texts](MERGE.md)). The regions are listed in base
order. Resolve each conflict with ours, theirs, both in either order, or your own text; the merged text appears once
every conflict is resolved.

### Review

The base text, and an agent's edits as the JSON document of [Agent edits](AGENT_EDITS.md). The tab parses the document
with `AgentEditJson.Parse` (a syntax error shows its JSON path), anchors the edits with `Proposal.FromEdits` and the
anchor options you set (white space, fuzzy and its threshold), and shows:

- **Report**: `Proposal.Review()`, the items that need attention first (see [Reviewing proposed changes](REVIEW.md)).
- **Changes**: the changes by intent, with their state and how they were anchored, and the decisions: accept, reject,
  modify and reopen a change or a whole intent, split an atomic intent, and choose between alternatives. A decision
  the proposal does not allow is disabled, and its tooltip gives the library's reason.
- **Feedback**: the text `AnchorReport.ToFeedback()` writes for the agent about the edits that did not anchor.
- **Text**: the preview, or the text as applied, with every change marked; hover it to see the change, its intent and
  its state.

Under **Brief**, protect or scope a selection of the base, and add preserve patterns (one per line, a name, ` = ` and a
regular expression); see [Briefs and the review report](REVIEW_BRIEF.md). The samples are the cases of the corpus the library's tests anchor:
real answers of agents, including the ones that fail.

## Code mode

The editor holds a C# console program that uses the library. It is compiled as the documentation's examples are
compiled by the tests: the implicit usings of a console project, nullable reference types on, the preview language
version, and the experimental warning of the review API (DMP0001) turned off. Errors and warnings appear as you type;
**Run** or **Ctrl+Enter** runs the program, in the invariant culture, and shows what it printed. When the program
throws, you see its output up to that point and the exception.

The sample list holds every example of these pages that states what it prints, named after its page and heading. Each
of those examples has a **Try it** link that opens it here.

The program runs on the page's thread: a program that never ends stops the page, and a reload is the way out.

## Links

The address always holds what you see: the mode and tab, the sample while you have not changed it, otherwise your texts
(compressed) and the options you changed, merge resolutions and review decisions included. Copy it, or use **Copy
link**, to share exactly that state. A link longer than 8,000 characters is flagged, because some chat tools and servers
cut long links.

## What loads when

The Visual mode loads the .NET runtime and the library. The Code mode also loads the C# compiler (Roslyn) and the
assemblies it compiles against, the first time you open it; the page says what it is loading. Measured on 20 December
2026, compressed as GitHub Pages serves them: the Visual mode transfers about 4.6 MB, and opening the Code mode adds
about 5.0 MB.

The playground computes on texts of up to 200,000 characters each.
