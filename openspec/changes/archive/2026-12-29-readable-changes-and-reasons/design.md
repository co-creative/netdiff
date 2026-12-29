## Context

`Proposal.FromText` makes one change of each edit of a word diff with `DiffCleanup.None`. `HybridOptions.Cleanup =
Semantic` exists, and was tried on the agreement of the trial: 15 changes became 11, and the rewritten sentence became one.
It has two faults for a review:

- Two rewritten clauses below each other became **one** change, with the blank line and the number "5.4" in it.
- The cleanup runs before the claims are checked. A claim about a part of a joined change is then not realised.

`Revise` replaces the changes of an intent and leaves the intent as it is.

## Goals / Non-Goals

**Goals:** a change is something a person can decide on; a stored reason is about what was decided.

**Non-Goals:** judging whether a reason is true, or fits the new text. The tool asks for it; the person reads it.

## Decisions

- **D1 Join after the claims, not before.** The claims are checked on the smallest changes, as now, and only then are
  neighbours joined, when they belong to the same intent or both to none. A claim about a part keeps that part, and what
  it leaves unexplained is a change of its own. Joining across reasons would let a small claim cover a large change.
- **D2 The rule.** Two neighbours are joined when the text between them has no line break and, counted in word tokens, is at
  most as long as the larger side (old or new) of each of them. This is repeated until nothing changes. It is the rule of
  the semantic cleanup, with the line break and the intent added. "30" → "60" and "12" → "24" in one sentence stay apart.
- **D3 On by default, for words only.** Without it the result is not fit for review, which is what `FromText` is for.
  `JoinChanges = false` gives the old result. It has no effect at `Character` and `Line` granularity, and works on the
  result of `Cleanup` when that is set too.
- **D4 `Diff.Compute` does not change.** A new `DiffCleanup` value was the alternative. It cannot know the intents, and
  would put a rule for reviews in the part that follows the original.
- **D5 A reason is a description and a rationale.** `RevisedReason` holds only these. Passing a whole `Intent` would let an
  answer change what it requires, its regions or its producer.
- **D6 No new words under an old decision.** `Revise` refuses a new reason while a change of the intent is accepted, rejected
  or modified: someone decided that one on the old reason. The message says to keep the reason or have the person reopen the
  change. Sending the same reason is always allowed.
- **D7 The earlier reason is kept,** in `Intent.EarlierReasons`, oldest first, so that the record shows what the reviewer
  answered to. Serializing, rebasing, merging and prefixing ids keep it.
- **D8 The tool requires the reason.** `revise` takes `intents` beside `edits`, as `propose` does, and refuses an answer to an
  intent that is not in it. A warning afterwards would come too late: the request is gone by then. Not needed for a
  corrected edit, for a change without an intent, or where D6 forbids a new reason.
- **D9 A new reason is unread text.** The page marks it as new, and refuses a decision made at the moment it arrives, as it
  does for a new version of a change.

**Complexity.** Joining is one pass over the edits with a stack, linear in the changes plus the text between those that are
compared; it stops counting at the length that decides. It creates one string for each joined change. `Diff.Compute`, the hot
path, is not touched. All results stay immutable.

## Tried before writing this

A prototype of D1 and D2 on made-up texts (2026-12-29). In each case, accepting everything gave the target text:

| Case | Smallest | Joined |
|---|---|---|
| The returned agreement of the trial | 15 | 11; the rewritten sentence is one |
| The same, with a claim about a part of the sentence | 15 | 12; the claim keeps its part, the rest is unexplained |
| Two rewritten clauses below each other | 13 | 2, one for each clause |
| A table with changed numbers | 5 | 4 |
| Two numbers in a sentence | 2 | 2 |

## Found while building

- **The text feedback names the reason.** `GetRevisionFeedback` gives the current description and asks for it again, so that an
  agent that uses the library directly thinks of it too.
- **The same description means the same reason,** also when the agent leaves out the rationale. Otherwise repeating the
  description would drop the rationale and count as a new reason. This is in the tool; the library compares both.
- **A reason nobody asked about cannot change.** `revise` refuses it, as it refuses an edit that answers nothing.
- **A line in which every word changes is one change.** A test that relied on 40 changed words in a row now has them on lines
  of their own.
- The returned agreement of the trial gives the 11 changes of the prototype, with the installed tool.
- **The trial in Claude Desktop** (task 3.2, 2026-12-29, read back from the stored proposals; made-up documents):
  - *An agent's edits, then a request:* 8 reasons with 14 changes. The reviewer accepted 11 and asked for 45 days instead of
    60. The answer replaced both places of the term, and its reason says 45 days; the one with 60 days is kept as the earlier
    reason. The 11 decisions stayed.
  - *A returned version with a cover letter:* 11 changes. The rewritten sentence about where data is stored is one change. 6
    changes have the reason the letter gives; the 5 it does not mention, such as "or wilful misconduct" left out of a limit,
    are marked as unexplained.
  - Nothing in this change was altered after it. What the reviewer found difficult was the page itself: finding the place of a
    change, and reading Markdown as source. Those are changes of their own.

## Risks / Trade-offs

- [A joined change holds two decisions, such as two numbers close together] → the person can rewrite it, ask for a revision,
  or use `JoinChanges = false` in a program. If it happens often, the page needs a way to split; not now.
- [A rewritten paragraph on one line becomes one large change] → better than loose words, and the side-by-side view shows it
  whole.
- [Fewer changes than 2.1.0 for the same input] → experimental API, and the release notes say so.
- [Agents send the old reason again without reading it] → the page shows the reason beside the new text. The tool cannot
  judge it.
