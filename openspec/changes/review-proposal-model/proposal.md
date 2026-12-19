## Why

The 2.0 target is a .NET application in which agents do the heavy lifting on text (documents, contracts, configuration, templates) and people declare what they want and check the result. `v2-review-foundations` gives that application diffs people can read, patch results that say what happened, change sets with position mapping, and three-way merge. It does not give it the thing the application is built around: a reviewable set of proposed changes.

Every team that builds an AI suggestion mode writes this layer itself: anchor the agent's edits in the text, group them, let a person accept or reject them, keep them valid while the person goes on editing, and check that the agent stayed within what was asked. The hard parts are the same each time and easy to get subtly wrong (an edit applied in the wrong place, half of a rename accepted, a suggestion silently dropped after a rebase). They belong in a library with precise rules and tests.

The guiding rule for the whole change: **the reviewer reads the exceptions, not the whole diff**. The model makes the agent's claims explicit (intents), makes the human's constraints explicit (the brief), checks the one against the other mechanically, and puts what needs attention first.

## What Changes

New namespace `Net.Code.DiffMatchPatch.Review` in the existing package, marked `[Experimental("DMP0001")]` until the API settles.

- **Proposal.** An immutable `Proposal`: a base text (stored, with a SHA-256 hash), a brief, intents, changes and choice groups. A change has a stable id, a range of the base, a replacement, an insertion association, its origin (the agent edit it was anchored from, if any) and a state. Changes never overlap, except inside a choice group, where at most one can be chosen.
- **Intents.** The agent's claims, first-class: description, rationale, cohesion (`Atomic`: decided as a whole; `Divisible`: decided change by change) and `Requires` (other intents it depends on). An intent's status (pending, accepted, rejected, partial, blocked) is derived from its changes, never set.
- **Decisions.** `Accept`, `Reject`, `Modify` (accept with the reviewer's own replacement), `Choose` (one change of a choice group), `Split` (make an atomic intent divisible, recorded) and `Reopen`. The engine enforces cohesion, dependencies and choice groups; an invalid decision throws. Each decision carries an opaque metadata slot for the application (who, when, a comment).
- **Edit language and anchoring.** The library defines the edits agents send: intent, `Find`, `Replace`, optional `Before`/`After` context and `Occurrence` (`One`, `All`, `Nth`). Anchoring tries exact, then whitespace-normalised, then (only when enabled) fuzzy matching with the original's Bitap algorithm, and reports which. An edit that does not anchor (not found, ambiguous) stays in the proposal as an unanchored edit, with candidates. `AnchorReport.ToFeedback()` renders those failures as text an agent can act on; `Proposal.Reanchor` takes corrected edits. A public `Match` API with a score is added to the core for this.
- **Hybrid input.** `Proposal.FromText(base, target, intents)` diffs a full target text the agent returned, assigns each change to the intent whose claimed edits cover it, and lists the rest as **unclaimed**. Claimed edits that do not appear in the target are listed as **unrealised claims**.
- **Brief and review report.** The human's intent: `Scope` (only these ranges may change), `Protect` (these ranges must not change), `Preserve` (matches of a pattern must stay identical) and custom `IInvariant`s. `Proposal.Review()` returns a `ReviewReport` that lists violations, unclaimed changes, unrealised claims, unanchored edits and non-exact anchors before everything else.
- **Rendering and provenance.** `Proposal.Render(PendingPolicy)` projects base plus decisions into an `AttributedText`: the text and spans saying which part came from the base and which from which change of which proposal. `Apply()` and `Preview()` are the two common policies. The attributed result of one round can be the base of the next round, so provenance carries across rounds.
- **Rebase and merge of proposals.** `Proposal.Rebase(newBase)` maps every change, decision and brief range through the base's own change set (`ChangeSet.MapThrough`). A change is `Mapped`, `AlreadyApplied` (the person made the same edit) or `Stale` (the person edited inside it); a stale change that came from an agent edit is re-anchored on the new base when that succeeds, and reported either way. `Proposal.Merge(other)` combines two proposals over one base; overlapping changes from different intents become choice groups.
- **JSON.** `System.Text.Json` serialisation of proposals and agent edits with a versioned format, a JSON Schema for agent edit tools, and lenient parsing of agent output (malformed items are reported, not thrown).
- **Package.** One package. The library multi-targets `netstandard2.1` and `net10.0` and takes a dependency on `System.Text.Json` (a framework assembly on `net10.0`, a NuGet dependency only for `netstandard2.1` consumers). AGENTS.md and `openspec/config.yaml` are updated to the new dependency and target rules.

## Capabilities

### New Capabilities

- `review-proposal`: the proposal model: changes, states, intents with cohesion and dependencies, choice groups, decisions and their enforcement, rendering policies.
- `edit-anchoring`: the agent edit language, the anchoring ladder (exact, whitespace-normalised, fuzzy), unanchored edits, feedback to agents, re-anchoring, hybrid input with unclaimed changes and unrealised claims, and the public `Match` API.
- `proposal-rebase`: rebasing a proposal onto a changed base (mapped, already applied, stale, re-anchored), mapping of brief ranges, and merging two proposals into choice groups.
- `review-brief`: scope, protected ranges, preserved patterns and custom invariants; violations; the review report and its order.
- `review-provenance`: attributed text, span origins across rounds, decision metadata.
- `proposal-serialization`: the JSON format for proposals and agent edits, its versioning, the JSON Schema, and lenient parsing of agent output.

### Modified Capabilities

None. The capabilities of `v2-review-foundations` (`change-set`, `three-way-merge`, `diff-granularity`, `structured-patch-apply`) are used as specified there.

## Impact

- **Depends on** `v2-review-foundations` (ChangeSet, MapThrough, word granularity, Bitap score). It is implemented after it, in the same 2.0 release.
- **Public API:** additive on top of 2.0 (new namespace). The review types are `[Experimental("DMP0001")]`: callers get a diagnostic they can suppress, and the API can change in a 2.x minor version until the attribute is removed. Adding the public `Match` API to the core is additive and not experimental.
- **Delta and patch text formats:** unchanged. The JSON format is new and separately versioned (`"format": "dmp.proposal/1"`).
- **Dependencies and targets:** a break with the current rule "netstandard2.1, System.Collections.Immutable only", argued in design.md (R2). `netstandard2.1` stays a target. `net10.0` is added so that modern applications use the framework's own System.Text.Json. AGENTS.md and `openspec/config.yaml` change in the same pull request.
- **Divergences from the original diff-match-patch:** none in behaviour; everything here is new. Fuzzy anchoring of anchors longer than 32 characters extends the original's approach for long deletions in `patch_apply` (Bitap on the head, then an edit-distance check on the whole), recorded as divergence V10.
- **Docs and site:** new pages `REVIEW.md` (proposals, intents, decisions, rendering), `AGENT_EDITS.md` (the edit language, anchoring, feedback loop, hybrid input, JSON Schema), `REVIEW_BRIEF.md` (brief and report) and `REVIEW_REBASE.md` (rebase, merge, provenance across rounds), listed in `docs/site.json`; `index.md`, `README.md`, `INSTALL.md` (targets and dependency) and `RELEASE_NOTES.md` change.
- **Benchmarks:** anchoring, rebase, render and review of large proposals get BenchmarkDotNet benchmarks; no speed claim without a result in `docs/PERFORMANCE.md`.

## Non-goals

- Semantic intent checking ("only a rename", "meaning unchanged"). The brief checks what can be checked mechanically; anything else is an `IInvariant` the application writes.
- Calling models. The library defines what agents send and what they get back; it never talks to an LLM.
- Structured documents (JSON, XML, Markdown trees, Word files) and rich text. Plain text only; applications map their documents to text ranges.
- Real-time collaborative editing (CRDT, OT servers). Rebase is a step the application calls, not a sync protocol.
- UI. The library provides the model, the report and attributed text; rendering is the application's.
- Storage, users and permissions. Decision metadata is an opaque slot.

## Deferred

Discussed while designing this change and left for later changes of their own. Each needs an OpenSpec change before work starts.

- **Move detection.** Diffs and the render model show moved text as a deletion and an insertion. A reviewer should see "this paragraph moved" (and what changed inside it). This is an algorithm of its own, with no counterpart in the original diff-match-patch; rebase already recovers moved changes by re-anchoring (proposal-rebase), but diffs and the review UI do not show moves.
- **Formatting changes shown apart from content changes.** A view or diff option that separates whitespace and line-wrapping changes from changes to the words, so a reviewer can hide or batch-accept reformatting. Whitespace-normalised anchoring (edit-anchoring) covers only the anchoring side.
- **Re-wrapping the agent's replacement to the base's layout** when an edit anchored with whitespace normalisation (design, Open Questions).
- **A feedback-loop evaluation** that measures how often an agent repairs an unanchored edit in one retry with `ToFeedback()` against a bare "edit failed". Dropped from this change by the user (2026-12-19): it needs live model runs to mean anything.
- **Structural diffs for code** (syntax trees, e.g. Roslyn for C#). A non-goal for this library as long as it diffs plain text; recorded here because it came up as the natural next step for code review.
