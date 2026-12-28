## Context

The Review tab of the playground (`ReviewTab.razor`, `ReviewView`, `ReviewPieces`, `ReviewSteps`) computes its view from
an agent's JSON and a log of steps. It is WebAssembly on `net11.0`, styled partly by the documentation site's stylesheet,
and it can show a stored proposal but not open one. `netgraph` has the precedent for a local page: `graph view --live`
serves from `127.0.0.1` under a random address and accepts one `Host` header.

## Goals / Non-Goals

**Goals:** one implementation of the review UI for the playground and the tool; documents never leave the machine; no
document is written without a person asking for it.

**Non-Goals:** a published component package for other applications (the shared project is not packable); a general
file-comparison tool.

## Decisions

- **D1 Spike first.** Task 1 proves, in a throwaway project, that a packed and installed .NET tool can serve an
  interactive Blazor page with its static files. It also decides the tool's target: `net10.0` with roll-forward, as the
  sibling tools, if the components build for both frameworks; otherwise `net11.0`. If static files cannot be packed
  reliably, they are embedded as resources. If Blazor Server does not work in a tool at all, stop and revise this design.
  **Result (2026-12-28):** it works, on Windows and Linux: installed from a local feed, started from another folder, and
  clicked in a browser. The tool and the components target `net10.0`; the tool sets `RollForward` to `Major`, and the same
  package also ran on .NET 11 only. No resources are needed: the tool is a `Microsoft.NET.Sdk.Web` project, whose publish
  output, with `wwwroot`, `_content` and `_framework` (`RequiresAspNetWebAssets`), is what `PackAsTool` packs. The host
  must take its content root from the tool's folder (`AppContext.BaseDirectory`), not from the current folder, and serve
  the files with `MapStaticAssets`.
- **D2 Blazor Server in the tool, WebAssembly in the playground, the same components.** The server has the files, can
  tell the page that one changed, and needs no runtime download. Serving the WebAssembly build from the tool was the
  alternative: it needs an HTTP API for every file operation and a much larger package.
- **D3 The view is computed from a `Proposal`.** `ReviewView` is split: a source makes the starting proposal (from JSON in
  the playground, from a file in the tool), and the steps are replayed on it. Undo keeps working as it does now. The tool
  keeps the steps in memory and stores the resulting proposal, so undo reaches back to the start of the session.
  Replaying stays O(steps × changes); proposals are immutable, so a view can be shared between threads.
  A decision is taken on the stored proposal: when another program changed it since, that version becomes the start of
  the session, the decision is taken on it, and the earlier steps can no longer be undone here.
- **D4 The proposal's place names its document.** `<document>.proposal.json` beside `<document>`. The format needs no path
  and stays `dmp.proposal/1`. A wrapper with a path and encoding was the alternative; it would be a second format.
- **D5 Two files are a proposal without reasons.** `Proposal.FromText(first, second, [], [])`, by word: each difference is
  "unexplained" and can be decided. The first file is the base and the one `apply` writes.
- **D6 A changed document is never overwritten.** The stored hash is compared with the file before writing. When they
  differ, `apply` refuses and the page offers to rebase, showing which changes moved, are already applied or are stale.
  After `apply`, the document is the base with the accepted changes. That is reported as "applied", not as "changed", and
  applying again is refused. A rebase then continues with the changes a partial apply left out.
- **D7 Bytes outside the changes stay.** The encoding is that of the byte order mark, else UTF-8 decoded strictly; other
  files are refused unless `--encoding` is given. The mark is written back. Line endings of unchanged text are kept.
- **D8 Safe writes.** Files are written to a temporary file in the same folder and then moved over the old one. The
  proposal is read, changed and written under a lock file, because the next change adds a second writer (the agent). The
  lock files are in the person's local application data: beside the document they would be litter, and a lock file that
  is deleted after use lets two processes hold it on Linux.
- **D9 The page is private to the session.** Loopback only, a free port, a random path, one accepted `Host` header, and
  the same check on the `Origin` of the interactive connection. The document is text to the page, never markup.
- **D10 Side by side is made from the changes, not from a second diff.** The left side is the base; the right side is the
  text with the changes that are not rejected. Rows are aligned on the base's lines, and each marked part keeps its change
  id, so both views show the same changes and decisions. `UnifiedDiff` of the two texts was the alternative: it can group
  differences otherwise than the proposal does, so a part could belong to no change or to two. Making the rows is linear
  in the text and the changes. Long unchanged parts are folded. It opens first for two files; in place opens first for a
  stored proposal; the page remembers what the person chose until the command stops (the address
  changes every time, so the browser cannot remember it).
- **D11 Decisions name the person.** Each decision stores the actor and the time in its `DecisionMetadata`. The actor is
  `--as <name>`, by default the user name of the operating system. It is recorded from the first version because it cannot
  be added to old decisions, and later changes let agents take part. The docs say that the proposal file holds the name.
- **D12 An accepted difference without a reason does not fail `show`.** The library's report keeps "unclaimed" on an
  accepted change of a proposal made from two texts, so a finished review of two files would always give exit code 1. A
  person decided on it and nobody can add the reason afterwards: `show` lists it and does not count it. Every other
  warning on an accepted change, such as a broken rule of the brief, still counts. The library's report is unchanged.

## Risks / Trade-offs

- [Blazor's static files in a tool package] → the spike, and a CI check that installs the packed tool and loads the page.
- [Moving the components breaks the playground] → its tests move first and stay green; `tools/playground-check` runs.
- [The components rely on the site's stylesheet] → they get their own stylesheet with a few variables that the site and
  the tool each set.
- [Two files with many differences give a long unexplained list] → "accept all" and "reject all" for that group; reasons
  for it come in `add-agent-review-loop`.
- [Long paragraphs on one line align poorly side by side] → rows wrap, words are marked, and in place is one click away.
- [The review API is experimental] → the docs say that `show --json` can change in a minor version.
