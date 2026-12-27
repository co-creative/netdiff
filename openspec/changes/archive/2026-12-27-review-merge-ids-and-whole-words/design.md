## Decisions

**D1. A method on the proposal, not an option of `Merge` or `FromEdits`.** It works for every way to make a proposal,
keeps decisions, and the caller sees the ids before merging. `Merge` keeps refusing equal ids instead of renaming them:
ids that change by themselves would break the application's references and the agents' corrections.

**D2. Choice keys get the prefix too.** An unanchored edit keeps its key; without a prefix, correcting it after a merge
would put it in the other agent's group of the same name.

**D3. Words by default, within `Find`.** `FromText` already works in words, and a reviewer reads and rewrites words. A
change never leaves the text the agent named, so it cannot touch, or conflict with, text the edit did not mention.

**D4. A stored proposal without a granularity is `Character`.** That is how its changes were made, and corrections
follow the options the proposal was anchored with.

**D5. The corpus expectations stay in characters.** They were derived independently of the code. A second test checks
that words give the same places and the same text, with changes that contain those in characters.
