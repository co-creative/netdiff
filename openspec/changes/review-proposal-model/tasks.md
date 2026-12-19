## 1. Targets, dependency and project rules

- [ ] 1.1 Multi-target the library to `netstandard2.1;net10.0`, add the System.Text.Json package reference for `netstandard2.1` only, and set `IsTrimmable` and `IsAotCompatible` for `net10.0`; run the whole test suite against both builds: the `net11.0` test project resolves the `net10.0` build, so add a second test run that references the library with `SetTargetFramework=netstandard2.1` (a test project property switch or a second test project), and run both in CI
- [ ] 1.2 Add the internal `ExperimentalAttribute` polyfill for `netstandard2.1` and a test `ExperimentalTests.ReviewTypesAreExperimental` that checks, by reflection, that every public type in `Net.Code.DiffMatchPatch.Review` carries `[Experimental("DMP0001")]`
- [ ] 1.3 Update AGENTS.md ("Repository" and "Rules": targets `netstandard2.1` and `net10.0`; dependencies System.Collections.Immutable and System.Text.Json, framework assemblies on `net10.0`) and the matching lines in `openspec/config.yaml` (context and the proposal rule)
- [ ] 1.4 Update `docs/INSTALL.md` (targets, dependencies, `DMP0001` and how to suppress it)

## 2. Proposal model

- [ ] 2.1 Write failing tests `ProposalTests` for the review-proposal scenarios on creation, immutability, unique ids, overlap rejection, same-offset insertions, choice groups, insertion next to a replacement, and deterministic ids
- [ ] 2.2 Implement `Proposal`, `ProposedChange`, `ChangeState`, `ChoiceGroup`, `ProposalOptions`, the base hash, the sorted change array and the decision dictionary (design R3, R4, R5, R17); turns 2.1 green
- [ ] 2.3 Write failing tests `ProposalDecisionTests` for accept, reject, modify (`ProposedText`), reopen, choose, accept-in-group refused, stale and already-applied refusals, and the `Can...` methods returning the same reasons as the exceptions; then implement the decisions (design R6)
- [ ] 2.4 Write failing tests `IntentTests` for atomic intents, split, `Requires` (accept order, blocked, withdrawal refused), cycles and unknown ids rejected, and derived status for every case of the requirement; then implement `Intent`, cohesion and status (design R7)
- [ ] 2.5 Write failing tests `ProposalRenderTests` for `Apply`, `Preview`, nothing decided and an undecided choice group; then implement `Render(PendingPolicy)` as one pass with a `StringBuilder` sized to the result

## 3. Provenance

- [ ] 3.1 Write failing tests `AttributedTextTests` for the review-provenance scenarios (accepted change, preview spans, spans cover the text as a property over generated proposals, decision metadata on origins)
- [ ] 3.2 Implement `AttributedText`, `AttributedSpan`, `SpanOrigin` (`BaseOrigin`, `ChangeOrigin`, `ExternalOrigin`) and `DecisionMetadata`, recording spans in the render pass (design R15); turns 3.1 green
- [ ] 3.3 Write failing test `AttributedTextTests.RoundTwoKeepsRoundOneOrigins`; then accept `AttributedText` as base in every factory and carry base spans through rendering

## 4. Edit anchoring

- [ ] 4.1 Write failing tests `MatchTests` (`Match.Find` exact and the original's fuzzy example, `null` when there is no match, patterns over 32 characters throw); then make the Bitap matcher public as `Match.Find` returning `MatchResult` with the score from foundations task 5.3
- [ ] 4.2 Write failing tests `AnchoringTests` for every edit-anchoring scenario on exact edits, `All`, `Nth`, context, narrowing, and every unanchored reason (`NotFound` with candidates, `Ambiguous`, `OccurrenceOutOfRange`, `Overlaps`, `UnknownIntent`)
- [ ] 4.3 Implement `AgentEdit`, `Occurrence`, `AnchorOptions`, `AnchorOrigin`, `UnanchoredEdit`, `Proposal.FromEdits` with exact anchoring and narrowing (design R8, R10); turns the exact cases of 4.2 green
- [ ] 4.4 Implement whitespace-normalised anchoring with a lazily built normalised base and offset map (design R9); test `AnchoringTests.WhitespaceNormalized` (spec scenario, plus tabs, CRLF and leading and trailing whitespace)
- [ ] 4.5 Implement fuzzy anchoring (match distance `int.MaxValue`, candidates collected by searching before and after each place found; head match and edit-distance check for patterns over 32 characters, divergence V10); tests `AnchoringTests.FuzzyIsOptIn`, `AnchoringTests.ExactWinsOverFuzzy`, `AnchoringTests.LongPatternFuzzy` (a 60-character anchor with one changed character anchors; one with half its characters changed does not)
- [ ] 4.6 Write failing tests `AnchoringTests.InsertionAssociation` (insertion anchored on preceding text is `Before`, at the start of its anchor is `After`); then set `Association` when narrowing (design R8)
- [ ] 4.7 Write failing tests `IntentRegionTests` (change inside its region, change outside, region that does not anchor, intent without `Within`, insertion at a region boundary); then implement `RegionAnchor`, `Intent.Within`, `GetIntentRegions` and the `OutsideIntentRegion` and `UnanchoredRegion` report items (design R18)
- [ ] 4.8 Build an agent-edit corpus under `Net.Code.DiffMatchPatch.Tests/Corpus/AgentEdits/`: real edit attempts by coding agents (base text, the agent's edit, the intended result), collected from agent transcripts and public edit-format benchmarks with licences that allow it, covering the known failure patterns: whitespace and indentation drift, re-wrapped lines, stale base text, non-unique anchors, truncated anchors, wrong line endings, hallucinated context. Record the source and licence of each case
- [ ] 4.9 Write `AgentEditCorpusTests`: for each corpus case, the anchoring outcome (method, place or unanchored reason) is the expected one, and no case anchors at a place other than the intended one (a wrong place is a test failure even when the outcome is fuzzy)
- [ ] 4.10 Write failing tests `AnchorFeedbackTests` (feedback for an ambiguous and a not-found edit, empty feedback when every edit is exact, quotes cut at 40 characters, line and column with CRLF) and `ReanchorTests` (repair loop, unknown id throws, a corrected edit that still fails stays unanchored); then implement `AnchorReport`, `ToFeedback` and `Reanchor`
- [ ] 4.11 Write a feedback-loop evaluation (a console project, `Net.Code.DiffMatchPatch.Evaluation`, using System.CommandLine): for the unanchored corpus cases, compare the share of edits an agent repairs in one retry given `ToFeedback()` against a bare "edit failed"; the agent is pluggable and the evaluation runs outside CI. Publish the method and results in `docs/AGENT_EDITS.md` without claims beyond the measured result

## 5. Hybrid input

- [ ] 5.1 Write failing tests `HybridTests` (unclaimed change, unrealised claim, a claim that does not anchor, accepting everything renders the target, as a property over generated texts)
- [ ] 5.2 Implement `Proposal.FromText` with `HybridOptions` (design R11); turns 5.1 green

## 6. Rebase and merge of proposals

- [ ] 6.1 Write failing tests `RebaseTests` for every proposal-rebase scenario (moved change keeps its decision, already applied, stale with `StaleRange`, mismatched change set throws, moved sentence re-anchored and reset to `Pending`, re-anchoring off, rebase onto the same text, cancellation)
- [ ] 6.2 Implement `Rebase` (both overloads), `RebaseOptions`, `RebaseResult` and `ChangeRebaseOutcome` on `ChangeSet.MapThrough` (design R12); turns 6.1 green
- [ ] 6.3 Write failing tests `RebaseTests.BriefRangesMove` (scope moves, a modified range grows, a deleted range is removed and reported) and `RebaseTests.UnanchoredEditsRetry`; then map the brief and retry unanchored edits
- [ ] 6.4 Write failing test `RebaseTests.ExternalOriginOnAttributedBase` (spec scenario "The person's edits during rebase"); then map base spans through the base change set
- [ ] 6.5 Write failing tests `ProposalMergeTests` (two agents, duplicates, different bases, id clash, joining an existing choice group, accepted changes reset); then implement `Proposal.Merge` (design R13)

## 7. Brief and review report

- [ ] 7.1 Write failing tests `BriefTests` for every review-brief violation scenario (empty brief, out of scope, protected, pattern altered, pattern introduced, rejected change not checked, failing invariant, regex timeout, invariant naming an unknown change)
- [ ] 7.2 Implement `Brief`, `PreservePattern`, `IInvariant`, `InvariantContext`, `InvariantViolation`, `Violation` and the checks (design R14); turns 7.1 green
- [ ] 7.3 Write failing tests `ReviewReportTests` (attention first, nothing to flag, order within groups by base position, counts); then implement `Review()` and `ReviewReport`

## 8. JSON

- [ ] 8.1 Write failing tests `ProposalJsonTests` (round trip, unresolved invariant, tampered base, newer format, unknown properties ignored, invalid structure with JSON path)
- [ ] 8.2 Implement `ProposalJson` with a source-generated `JsonSerializerContext` (design R16); turns 8.1 green
- [ ] 8.3 Write failing tests `AgentEditJsonTests` (one bad edit among good ones, not JSON, bare array, occurrence forms, intents); then implement `AgentEditJson.Parse`
- [ ] 8.4 Write `AgentEditJson.Schema` and test `AgentEditJsonTests.SchemaAndParserAgree` over a checked-in corpus of schema-valid documents; implement `AnchorReport.ToFeedbackJson()` with test `AnchorFeedbackTests.Json`
- [ ] 8.5 Add an AOT smoke test project that publishes with `PublishAot` in CI and round-trips a proposal; fail on trim or AOT warnings from the library

## 9. Benchmarks

- [ ] 9.1 Benchmark `FromEdits` with 1,000 exact, 1,000 whitespace-normalised and 100 fuzzy edits in a 1 MB text
- [ ] 9.2 Benchmark `Render`, `Review()` and 1,000 decisions on a proposal with 10,000 changes
- [ ] 9.3 Benchmark `Rebase` after 100 small base changes and after one large rewrite, and `Merge` of two 5,000-change proposals
- [ ] 9.4 Benchmark `ProposalJson` serialize and deserialize of the 10,000-change proposal
- [ ] 9.5 Publish the results that back any statement in the docs in `docs/PERFORMANCE.md`; make no claim without one

## 10. Docs and release notes

- [ ] 10.1 Add `docs/REVIEW.md` (proposals, changes, states, intents, choice groups, decisions, rendering, provenance)
- [ ] 10.2 Add `docs/AGENT_EDITS.md` (the edit language, anchoring methods, unanchored edits, the feedback loop with a worked example, hybrid input, JSON Schema for tool definitions)
- [ ] 10.3 Add `docs/REVIEW_BRIEF.md` (scope, protect, preserve, invariants, the review report and its order) and `docs/REVIEW_REBASE.md` (rebase outcomes, re-anchoring, editor change sets, merging proposals, provenance across rounds)
- [ ] 10.4 List the four pages in `docs/site.json` in a new "Review" section; update `docs/index.md` and `README.md` with a short review example
- [ ] 10.5 Add the review features, the target and dependency change, `DMP0001`, and divergence V10 to the `## 2.0.0` section of `docs/RELEASE_NOTES.md`; add V10 to `docs/COMING_FROM_GOOGLE.md`
- [ ] 10.6 Check every new ```` ```csharp ```` block compiles with `DocumentationSnippetTests` (suppressing `DMP0001` in the snippet project) and the site builds without broken links

## 11. Finish

- [ ] 11.1 Run `openspec validate --all`
- [ ] 11.2 Run `dotnet test Net.Code.DiffMatchPatch.slnx -c Release` and make it pass
