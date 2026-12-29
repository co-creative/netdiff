## Why

The page of `netdiff review` shows each change with its card beside it. The Review tab of the playground, the only place to try
a review without installing something, still has the older layout: the text and the review are two columns that scroll
separately, so choosing a change moves the other column to somewhere else. Visitors see pictures of one layout and try another.

## What Changes

- **The Review tab gets the layout of the tool:** the reasons on the left, the text, and a card beside each change. The text
  and the cards scroll together. The chosen card unfolds, with the reason and the buttons.
- **What only the playground has keeps a place:** the scenarios stay on top, and "Next round" is above the reasons. Under
  Input, C# and Stored there are no cards, and the text uses that width.
- **A narrow window** follows the tool: first the reasons go above the text, and on a phone the chosen card is at the bottom.
- **The keyboard** works as in the tool while the tab is open: Alt+Down, Alt+Up, Enter and Escape.
- **One implementation.** The card, the list of reasons, the script that places the cards and their styles move from the tool
  to the shared components. The older panel, which only the playground still uses, goes away.

Not in this change: asking an agent for a revision (no agent answers in the playground), rendered Markdown and side by side in
the playground, and any change of what `netdiff review` shows or does. Share links stay as they are.

## Capabilities

### Modified Capabilities

- `playground`: the layout of the Review tab.

## Impact

- **Library:** none. No public API, no new dependency; targets, trimming and AOT stay as they are.
- **Components and tool:** files move; `tools/review-check` guards that the page of the tool stays the same.
- **Playground:** `ReviewTab.razor` and its styles. The compiled components and the script are a little larger; the check
  reports the size of the first load before and after.
- **Version:** none by itself: the playground is published with the site, not in a package.
- **Docs:** `PLAYGROUND.md` with a picture, release notes.
