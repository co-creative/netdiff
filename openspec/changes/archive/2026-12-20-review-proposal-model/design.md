## Context

`v2-review-foundations` makes 2.0 of Net.Code.DiffMatchPatch: word and line diffs, structured patch results, three-way merge, a render model, and `ChangeSet` with position and range mapping (`MapPosition`, `MapRange`, `Compose`, `Invert`, `MapThrough`) as the primitive. This change builds the review layer on it, for a .NET application in which agents propose changes to text and people review them.

The model was worked out in an explore session. Its starting points:
- The reviewer should read the exceptions, not the whole diff. Agents' claims (intents) and the person's constraints (brief) are explicit and are checked against each other mechanically.
- Agents edit text well with search-and-replace anchored on context, and badly with line numbers (the experience behind the edit formats of Aider, Codex and Claude Code). The worst failure for review is an edit applied in the wrong place without anyone knowing; a failed edit is cheap by comparison.
- Track changes in word processors shows the shape of the review: suggestions accepted or rejected one by one, a reviewer who tweaks a suggestion, alternatives, and a document that keeps changing while it is reviewed.

Constraints: AGENTS.md (immutable results, low allocation in the engine, XML docs, argument validation, test first, no performance claim without a benchmark, divergences recorded) and the decision in this change to take a dependency on System.Text.Json (R2).

## Goals / Non-Goals

**Goals:**
- An immutable proposal model with stable change ids, explicit states, intents with cohesion and dependencies, and choice groups, whose decision rules are enforced, not advised.
- An edit language for agents, anchoring that reports how each edit was placed and never places one silently by guesswork, and a feedback loop for edits that do not anchor.
- A hybrid path that checks an agent's full-text output against its own claims.
- Rebase onto a changed base that keeps every change it can and marks the rest stale, never guessing.
- A brief with mechanical checks, and a review report ordered by what needs attention.
- Provenance of every character across rounds.
- A JSON format for storage and for agents, safe under trimming and AOT.

**Non-Goals:** semantic intent checks, calling models, structured documents and rich text, real-time collaboration, UI, storage and permissions (proposal.md).

## Decisions

### R1. One package, a `Review` namespace, marked experimental
The review types live in `Net.Code.DiffMatchPatch` under `Net.Code.DiffMatchPatch.Review`, marked `[Experimental("DMP0001")]`. The proposal model is the reason 2.0 exists; in a second package it would be harder to find, would need its own version kept in step, and would push engine internals to become public. The real argument for a second package, that the review API will change faster than the engine, is answered by the attribute: callers get a diagnostic they suppress knowingly, and the API may change in a 2.x minor version until the attribute is removed. `netstandard2.1` has no `ExperimentalAttribute`; an internal polyfill in `System.Diagnostics.CodeAnalysis` works, because the compiler recognizes the attribute by name.
- Alternatives: a `Net.Code.DiffMatchPatch.Review` package (rejected, above); a `.Json` add-on package (rejected by the user: one package).

### R2. System.Text.Json as a dependency, and a `net10.0` target
Persistence of proposals and the agent wire format are part of the review feature: an application that stores half-finished reviews and gives agents a tool schema needs both. JSON is what applications store and what LLMs produce reliably against a schema; a custom text format would be cheaper on dependencies but worse for both users. So the package takes a dependency on System.Text.Json, against the current rule "System.Collections.Immutable only", which allows an exception argued in a change.
- To keep the cost low, the library multi-targets `netstandard2.1;net10.0`. `net10.0` because it is the current LTS (supported until November 2028); .NET 8 left support in November 2026, and .NET 9 in May 2026. On `net10.0` and later, System.Text.Json and System.Collections.Immutable are framework assemblies: no package download, no version conflicts with the application's own references. Only `netstandard2.1` consumers (older .NET Core, Unity, Xamarin) get the NuGet package. The `net10.0` build also enables `IsTrimmable` and `IsAotCompatible`.
- Serialization uses a source-generated `JsonSerializerContext`: no reflection, trimming-safe, and faster to start.
- AGENTS.md and `openspec/config.yaml` change in the same pull request: "Targets `netstandard2.1` and `net10.0`; dependencies System.Collections.Immutable and System.Text.Json (framework assemblies on net10.0)".
- Alternatives: a custom line-oriented format (rejected: worse for applications and agents, only dependency-free); Newtonsoft.Json (rejected: a heavier dependency, not in the framework).

### R3. A proposal stores its base text and its hash
Rebase needs the old base to compute the base's change set, and rendering and provenance need it. Storing only a hash would force the application to keep the exact base itself. The hash (SHA-256 of UTF-8) identifies the base cheaply for `Merge` and detects tampering on load.

### R4. Changes carry identity; change sets do not
A `ChangeSet` is a canonical value: touching edits are combined, and two sets with the same effect are equal. Review needs the opposite: `c1` and `c2` stay separate even when they touch, and keep their ids through rebase. So the proposal keeps its own `ProposedChange` list (sorted by `Start`, insertions before non-empty changes at the same `Start`) and builds change sets from it when it needs one: for rendering (the accepted changes), for rebase (each change mapped as an edit of its own through the base's change set with `MapThrough`) and for scope checks.
- Storage: changes in an `ImmutableArray` (fast ordered iteration for render and review), decisions in an `ImmutableDictionary<string, ChangeDecision>` keyed by id, so a decision is O(log C) and does not copy the change list. A per-proposal id-to-index map is built lazily and cached (immutable after build, so safe to share).

### R5. Non-overlap is an invariant; alternatives are explicit choice groups
Rendering is a splice only if accepted changes cannot overlap, so changes never overlap, and two insertions at the same offset are not allowed (their order would be arbitrary). Alternatives are real, from an agent that offers phrasings or from two merged proposals, so overlap is allowed exactly inside a choice group, of which at most one change is chosen. `Accept` on a change in a group throws and `Choose` is the operation, because accepting one alternative must set the others aside and the API should say so. The others become `Superseded`, not `Rejected`: nobody judged them wrong, and an intent whose change lost a choice is not partially rejected. Intent status leaves superseded changes out.
- Alternatives: last-writer-wins for overlaps (rejected: a silent choice); ordering same-offset insertions by input order (rejected: the order is meaningless to a reviewer, and two agents' insertions are alternatives more often than a sequence).

### R6. Decisions are enforced; invalid ones throw
"Warn" is not an API. Cohesion, dependencies and choice groups are rules the engine enforces, and an invalid decision throws `InvalidOperationException` with the reason. The application can ask first (`CanAccept(changeId, out reason)` and the same for the other decisions) to grey out buttons. `Modify` keeps the agent's text as `ProposedText`, because "accepted with an edit" is common and the difference is review information. `Reopen` exists because reviewers change their minds.

### R7. Intents: `Atomic` by default, dependencies acyclic, status derived
An intent is the unit a person reviews: "use the defined term Purchaser" with 14 changes is one decision. `Atomic` is the default because accepting 9 of 14 renames is almost always an error; an agent grouping unrelated fixes says `Divisible`. `Split` lets the reviewer override, recorded with its metadata. Two exceptions keep the rule from getting in the way: an intent with one change behaves the same whatever its cohesion, and `Modify` is allowed on one change of an accepted atomic intent, because tweaking one place of an accepted rename is not a partial acceptance. `Choose` refuses to supersede one change of an atomic intent that has others, for the same reason `Accept` refuses one change of it. A `Stale` change counts as pending in the status and blocks `AcceptIntent` until the reviewer resolves it: after a rebase an intent can be honestly partial, and the status says so. `Requires` captures the dependency the engine cannot infer (the rename needs the definition). Status is derived (pending, accepted, rejected, partial, blocked), so it cannot disagree with the changes.

- Implementation notes (decided while implementing 2.x): `Proposal.FromChanges(baseText, intents, changes, options)` takes positioned changes with ids, every change starting `Pending`. Rejecting a `Stale` change is allowed in an atomic intent. An intent without changes is `Pending`. "A required intent cannot be withdrawn" is enforced as an invariant after each decision: every intent with accepted changes has each required intent (transitively) `Accepted` or `Partial`. `Modify` on a change of a choice group needs that change to be chosen. Rejecting the chosen change of a group makes its superseded alternatives `Pending` again; reopening a rejected alternative while another is chosen gives `Superseded`. `Choose` supersedes `Pending`, `Accepted` and `Modified` alternatives and leaves `Rejected` ones. `AcceptIntent` accepts only `Pending` changes. Accepting an accepted change is a no-op that keeps its metadata. A choice key with one change, a change outside the base and an unknown id throw `ArgumentException`. The id index is built at creation (validation needs it) and shared by derived proposals. `DecisionMetadata` is in place from 2.x (task 3.2 adds the spans).

### R8. The edit language: find and replace, context, occurrence, no positions
Agents produce text, not offsets. An edit is `Find` and `Replace` with optional `Before` and `After` context and an `Occurrence` (`One`, `All`, `Nth`). `All` makes "rename everywhere" one edit and one intent. Anchored changes are narrowed to the part that differs (common prefix and suffix removed), because small changes rebase better (fewer conflicts) and read better; the matched range stays in the origin for display and re-anchoring. A narrowed insertion takes its association from the anchor: if the anchor text precedes it, it sticks to that text (`Before`); if it sits at the very start of the anchor, it sticks to the text after (`After`). That keeps the insertion with the text the agent used to place it when the person inserts text at the same point.

### R9. The anchoring ladder: exact, whitespace-normalised, then fuzzy on request
Each method is tried only if the previous one found nothing, so an exact place is never passed over for a fuzzy one, and the method is recorded on the change. Whitespace normalisation covers the most common agent error (re-wrapped lines, changed indentation) without being fuzzy about content. Fuzzy matching is off by default because a fuzzy place is a guess; when it is on, each fuzzy change is reported in the review. Fuzzy anchoring searches with a match distance of `int.MaxValue`: Bitap's score is the share of errors plus distance from the expected place divided by the match distance (`BitapAlgorithm.MatchBitapScore`), so that distance removes the place from the score. Bitap returns one place per search; to apply `Occurrence` and to detect ambiguity, candidates are collected by searching the whole base and then, recursively, the text before and after each place found. Bitap is limited to 32 characters; longer patterns are matched on their head and accepted only if the whole pattern is within the threshold's edit distance of the matched text, which is how the original's `patch_apply` handles long deletions (divergence V10).
- Whitespace normalisation builds a normalised copy of the base and an offset map once per proposal, lazily, only when an edit needs it.

### R10. Unanchored edits are part of the proposal, and there is a repair loop
An edit that does not anchor is a state of the proposal, with its reason and candidates, so nothing an agent proposed is lost and a review UI can show it. `ToFeedback()` writes what an agent needs to correct it (reason, line and column, a quote, what to add), and `Reanchor` takes the corrected edits. The application decides whether to run the loop automatically before a person sees the proposal.

### R11. Hybrid input checks the agent's claims against its text
Some agents return the whole new text. Diffing it loses the agent's grouping and reasons, so `FromText` also takes the agent's claims (edits with intents), anchors them in the base, and assigns each diff change to a claim that covers it and whose replacement appears in the target. What the diff shows but no claim explains is **unclaimed**, and what a claim says but the text does not do is an **unrealised claim**. Both go to the top of the review: they are exactly where an agent's account of its work and its work disagree. Granularity is `Word` by default because word changes are what claims describe.

### R12. Rebase maps through the base's change set and never guesses
Rebase uses `ChangeSet.MapThrough`, the rule that three-way merge uses, so the two cannot disagree. Outcomes are `Mapped`, `AlreadyApplied` (the person made the same edit; not a conflict), `Reanchored` and `Stale`.
- `AlreadyApplied` compares results, not edits: rebase passes the old base text to `MapThrough`, so "30" to "35" is recognised whether the base's diff is (27, 2) → "35" or (28, 1) → "5".
- Adjacent edits do not conflict by default (`AdjacentEditsConflict` `false`), unlike merge. Merge reports two people's edits to a reviewer, who should see neighbouring changes; in a rebase, the person fixing the word next to a suggestion should not invalidate it. Same-offset insertions always conflict.
- A conflicting change from an agent edit is re-anchored on the new base, but only when its anchor is found exactly once (by the methods it was anchored with); that recovers moved text, where a diff sees a deletion and an insertion. A re-anchored change goes back to `Pending`, because the text around it changed and an earlier decision may not hold.
- `Rebase(newBase, ChangeSet)` lets an editor give its exact changes, which is better than recomputing them with a diff (a diff can misalign repeated text).
- Rebase diffs at `Character` granularity with semantic cleanup: the smallest edits give the fewest false conflicts, and the cleanup removes coincidental one-character matches.

### R13. Merging proposals turns conflicts into choices
Two agents over one base produce two proposals. `Merge` keeps what does not overlap, drops exact duplicates (listed), and makes overlapping changes into a choice group. Accepted changes in a new group go back to `Pending`, since they now compete. Ids must not clash: an application that runs several agents gives each a prefix; the library does not rename, because renaming would break the application's references to ids.

### R18. Intents may claim the regions they touch
The brief is the person's scope; an intent's `Within` is the agent's own claim of scope ("this intent only touches the payment clause"). Regions are anchored like edits (no offsets from agents), mapped on rebase like brief ranges, and every change of the intent is checked against them. A change outside its intent's claimed regions is reported with the unclaimed changes, because both are places where the agent's account and its work disagree. A region that does not anchor claims nothing and is reported; it does not make the intent's changes fail.
- Alternatives: no intent scope (rejected: the brief cannot express what the agent itself said it would do, and hybrid claims only cover full-text input); ranges in offsets (rejected: agents do not produce reliable offsets).

### R14. The brief is mechanical; the report is ordered by risk
Only rules that can be checked exactly are built in: scope ranges, protected ranges and preserved patterns (removed, altered or introduced matches). Everything else is an `IInvariant` the application writes. A rule that fails (regex timeout, exception) becomes a `CheckFailed` item instead of stopping the review, because a review report that throws is worse than one that says what it could not check. The report's order puts violations first, then disagreements between the agent's claims and its work (unclaimed, unrealised), then what could not be or was not exactly placed (unanchored, stale, fuzzy, whitespace-normalised), then the rest grouped by intent. Regular expressions run with a timeout to avoid catastrophic backtracking on application-supplied patterns.

### R15. Provenance comes from the render pass and carries across rounds
`Render` walks the base and the changes once to build the text; recording a span per piece costs almost nothing in that walk. A base may itself be attributed (the result of an earlier round), and its spans carry through, so "everything the agents changed in this session, and who accepted it" is one query over the final text. Text that came in through a rebase of an attributed base is `ExternalOrigin`. Decision metadata is an opaque record the library copies and never reads.

- Implementation notes (decided while implementing 3.x): a `BaseOrigin` carried across rounds keeps the offset into the first round's base (shifted when a span is split), so provenance points at the original text; `BaseStart` is an offset into the current base only when the base is a plain string. Empty text has no spans, and a rendered change with empty text (a deletion) has no span, so the base spans around it combine. `Proposal` equality includes the attributed base and its spans, so a JSON round trip of an attributed proposal compares equal. `AttributedText` has no public constructor; spans come only from rendering (and, later, from rebase and deserialization).

### R16. JSON: versioned, verified, lenient with agents, strict with storage
`"format": "dmp.proposal/1"` versions the stored format; a newer major throws, unknown properties are ignored. Loading verifies the hash and the invariants (no overlaps, known ids) and throws on violations: stored data must be trusted. Agent output is the opposite: `AgentEditJson.Parse` never throws for agent mistakes, keeps the valid edits and reports the rest with JSON paths, because one malformed edit should not lose twenty good ones. The JSON Schema and the parser are tested against each other.

### R17. Deterministic ids
Change ids are `"c1"`, `"c2"`, ... in base order and edit ids `"e1"`, ... in input order when not given; the proposal id comes from `ProposalOptions.Id` or a new GUID. Tests and snapshots stay stable, and an application that supplies ids keeps full control.

### Complexity and allocation
For a base of n characters, C changes, E edits and a pattern of length m:
- Anchoring: exact search with ordinal `IndexOf` per edit (O(n·m) worst case, vectorised in practice); whitespace normalisation O(n) once per proposal, lazily, with one `int[]` offset map; fuzzy anchoring per edit as Bitap (O(n·m/w) per threshold step). Insertion into the sorted change list with a builder, O(C log C) in total.
- Decisions: O(log C) (R4). Rendering: O(n + C), one `StringBuilder` sized to the result and one spans builder. Review: O(C log S) for S scope and protected ranges, O(n) per preserved pattern on the base and on the preview. Rebase: the diff, O((N+D)·D), plus `MapThrough`, O(C + E).
- None of this touches the diff engine's hot paths; the engine work is the diffs and Bitap calls that already exist.
- Benchmarks (tasks) cover anchoring of 1,000 edits in a 1 MB text, rendering and reviewing 10,000 changes, and rebasing after many small and one large base change. No claim is made before results are in `docs/PERFORMANCE.md`.
- Found by the benchmarks (task 9) and fixed:
  - A preserved pattern was checked against every change for every match in the base, O(matches · C): 472 ms for 10,000 changes. Matches and changes are both in base order, so a sweep gives the O(n + C) above (12.5 ms).
  - `MapThrough` with `BaseText` decided "produces the same text" by building both sides' text of a conflict group as strings. Rebase maps each change on its own, so a base rewrite of 350 KB that conflicts with 3,300 changes built 2 × 3,300 strings of 350 KB: 11.4 GB allocated. The texts are now compared piece by piece as spans, after comparing their lengths: no allocation, same result.
  - Not changed: at the default `Character` granularity, rebasing a 1 MB base after a rewrite of its middle third takes about 19 s (timed with a stopwatch; too long for the in-process benchmark), almost all of it in the diff between the bases, which has no time limit (R12: a diff that gives up gives false conflicts). `Line` or `Word` granularity, or the editor's `ChangeSet`, are the answer for large rewrites; `docs/REVIEW_REBASE.md` says so, with the benchmark.

### Immutability and thread safety
Every public type is a sealed record or readonly record struct with `ImmutableArray` or immutable dictionary members; records with arrays compare elements. Operations return new proposals. Lazily built caches (id index, normalised base) are computed with `LazyInitializer` into immutable values, so concurrent first use is safe. `IInvariant` implementations are the application's; the library calls them from the thread that calls `Review()`.

### Divergences from the original diff-match-patch
- **V10. Fuzzy anchoring of patterns longer than 32 characters** matches the head with Bitap and checks the whole with an edit-distance threshold. The original's `match_main` throws for long patterns; its `patch_apply` uses the head-and-tail approach for long deletions only. Reason: agent anchors are often longer than 32 characters. `Match.Find` itself keeps the original's limit.
- Everything else in this change has no counterpart in the original and does not change its algorithms or formats.

## Risks / Trade-offs

- [Fuzzy anchoring places an edit in the wrong place] → Off by default; every fuzzy change is in the review report with its score; exact places always win.
- [Whitespace normalisation changes the meaning of whitespace-sensitive text (code, YAML, Markdown)] → Reported as its own method; can be turned off per proposal; documented for whitespace-sensitive formats.
- [`Atomic` default frustrates agents that group loosely] → Agents declare `Divisible`; reviewers can `Split`; both recorded.
- [System.Text.Json dependency for `netstandard2.1` consumers] → `net10.0` target uses the framework assembly; the dependency is argued here and in AGENTS.md.
- [Experimental API churn] → `DMP0001` diagnostic; changes go through OpenSpec; the attribute is removed when the API is stable.
- [Character-level rebase misaligns repeated text] → `Rebase(newBase, ChangeSet)` for editors that know their changes; stale is reported, never guessed.
- [Large proposals and decision throughput] → O(log C) decisions; benchmarks before claims.
- [Re-anchoring finds the wrong one of two similar sentences] → Only exactly-one matches are accepted; re-anchored changes go back to `Pending` for a fresh decision.

## Migration Plan

1. Implement after `v2-review-foundations` on the `v2` branch, in task order: targets and dependency, the proposal model, anchoring, hybrid, rebase and merge, brief and report, provenance, JSON, docs, benchmarks.
2. Update AGENTS.md and `openspec/config.yaml` in the same pull request (task 1).
3. Release with 2.0.0 only with explicit approval (AGENTS.md).

## Open Questions

- Should whitespace normalisation preserve the base's whitespace inside the replacement (re-wrap the agent's text to the original layout)? Not in v1: the replacement is inserted as given, and the method is reported.
- Should `Occurrence.All` produce one change per place (as specified) or one change set per edit? One change per place keeps rendering and rebase per place; revisit if reviewers find large renames noisy.
- When should `DMP0001` be removed? After one application has used the API through a full review cycle without API changes.
