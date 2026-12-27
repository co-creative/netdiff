## Why

The playground's Review tab needed two detours around the review API. The answers of two agents cannot be merged:
`FromEdits` numbers every proposal's changes `c1`, `c2`, ... and `Merge` refuses equal ids, so an application has to
rebuild one proposal with `FromChanges`, which loses its unanchored edits and decisions. And a reviewer cannot rewrite a
change: `"Buyer"` to `"Customer"` is stored as `"Buy"` to `"Custom"`, so `Modify` cannot make it `"Client"`.

## What Changes

- `Proposal.WithIdPrefix(prefix)` gives one agent's intents, changes, edits and choice keys a prefix.
- `AnchorOptions.Granularity`, `Word` by default: changes made from edits keep whole words. **BREAKING** for the
  experimental API: ranges and `NewText` can be wider than in 2.0; `Character` gives those of 2.0.
- `Merge` throws when both proposals have an unanchored edit with one id. It kept both, and `Reanchor` then lost one.
- `Merge` keeps `OverlapsChangeId` right when the change it names is left out as a duplicate.
- The playground uses `WithIdPrefix`; the second agent's edits without a place are no longer lost.

## Capabilities

### Modified Capabilities

- `edit-anchoring`, `proposal-rebase`, `proposal-serialization`

## Impact

- **Public API:** two additions, in the experimental review API; a 2.x minor version may change it.
- **Formats:** `dmp.proposal/1` gains `anchorOptions.granularity`; without it, a document is read as 2.0 wrote it.
- **Divergence from the original diff-match-patch:** none; the review API has no counterpart there.
