## Why

On the page of `netdiff review`, the text and the review are two columns that scroll separately. A person who tried it could
not keep a change and its card together: choosing one scrolled the other to somewhere else, and a reason with three changes
always led to the first. Word shows a comment next to the text it is about, and that is what people expect.

## What Changes

- **Each change has its card next to it,** in a margin beside the text, and the page has one scroll. The chosen card is exactly
  beside its change and unfolds, with the reason and the buttons; the others stay small and make room.
- **The reasons are a short list on the left** that stays in view. Each click on a reason goes to its next change, with "2 of
  3" to show where you are, and the other changes of that reason get an outline. The chosen reason has the buttons for all its
  changes and for asking for a revision.
- **Choosing a change or its card** selects it, and scrolls only when it is not well in view. Previous and Next go through all
  changes, as now.
- **What needs attention** comes first in the left list. Changes without a reason are a group there that you go through like a
  reason.
- **Decided count, views, Undo and Apply** are in one bar at the top that stays in view. The history is folded, below the
  reasons.
- **Narrower windows:** below 1050 pixels, and side by side, the reasons are above the text and the cards stay beside it. A
  card then also leads to the next change with the same reason. On a phone, the chosen card is at the bottom of the window.
- **Icons** on the buttons, the reasons and the cards, in the style of the documentation sites, and a mark for the state of
  each change. The colours of the page become those of the sites, light and dark.

The playground keeps its layout and gets the same icons on the buttons it shares; a click on a reason goes through its changes there too.

Not in this change: a comment on text that has no change, dragging cards or changing the width of the columns, filters, and
new decisions or shortcuts.

## Capabilities

### Modified Capabilities

- `review-app`: the layout, going through the changes of a reason, and icons.

## Impact

- **Library:** none. No public API, no new dependency; targets, trimming and AOT stay as they are.
- **Tool and components:** the page gets components of its own for the margin and the list. What they share with the
  playground's panel (deciding, rewriting, asking) becomes shared parts, so that both keep the same rules.
- **Version:** minor; the command is not released yet, so nobody has to get used to another page.
- **Docs:** `CLI.md`, `PLAYGROUND.md`, release notes.
