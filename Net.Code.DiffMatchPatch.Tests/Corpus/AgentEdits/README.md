# Agent-edit corpus

Real edit attempts by language-model agents, used by `AgentEditCorpusTests` to check anchoring
(review-proposal-model, task 4.8).

## How it was produced (2026-12-19)

1. Sixteen scenarios were written for the corpus. Each has the real base text (`base`), the text the
   agent is shown (`shown`), a request as a person would write it (`instruction`), and the base after
   the intended change (`intended`). `shown` differs from `base` where the scenario needs it: other
   indentation or tabs, other line wrapping, LF instead of CRLF, an older version, an outline or a
   paraphrase. The requests never ask the agent to make a mistake.
2. Three agents, Claude Haiku 5.5, Claude Sonnet 5.5 and Claude Opus 5.5, each answered all scenarios
   from the prompt in `raw/prompt.txt` alone, in the agent edit language. They never saw `base` or
   `intended`. Their answers are in `raw/answer-<model>.json`, unchanged.
3. Each `<scenario>.<model>.json` holds one scenario and that model's answer for it (`agentEdits`),
   copied from the raw answer without changes. No answer was edited by hand.

Failure patterns covered: whitespace and indentation drift, re-wrapped lines, stale base text,
non-unique anchors, truncated anchors (long passages), wrong line endings, hallucinated context, and
control scenarios where the agent sees the exact base.

## Licence

The scenario texts were written for this corpus and the answers were generated for it; both are
distributed under the licence of this repository (Apache-2.0).

## Expected outcomes

`expected.json` holds the expected anchoring outcome of every case, with default options and with
`AllowFuzzy`, and the intended regions (the base lines that differ between `base` and `intended`). It was
written before the anchoring was implemented, by `tools/expected_ladder.py`, which applies the ladder of the
edit-anchoring spec with Python and the original diff-match-patch's `match_bitap`
(`pip install --target <dir> diff-match-patch`, then `python -I tools/expected_ladder.py <dir> .`).
